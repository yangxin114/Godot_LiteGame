using Godot;
using System;
using System.Collections.Generic;
using Logs;

namespace Test
{
    /// <summary>
    /// P4 HUD 无头测试。帧预算 --quit-after 900。
    /// 各节自建实体并清理;GameRoot(autoload)已订阅各服务,本测试的 Subscribe/Unsubscribe 仅补齐缺口。
    /// </summary>
    public partial class HudTest : Node2D
    {
        private bool _failed;

        public override async void _Ready()
        {
            try
            {
                await H0_Foundation();
                await H7_SkillHotkeys();
                await H1_HealthBar();
                await H2_ManaBar();
                await H3_XpBar();
                await H4_SkillBar();
                await H5_FloatingText();
                await H6_BossBar();
            }
            catch (Exception ex)
            {
                _failed = true;
                Logger2.Error("HudTest: exception - {0}", ex.Message);
            }
            finally
            {
                Logger2.Info(_failed ? "HudTest: FAIL" : "HudTest: PASS");
                GetTree().Quit(_failed ? 1 : 0);
            }
        }

        private void Check(string label, bool ok)
        {
            Logger2.Info("HudTest: [{0}] {1}", ok ? "PASS" : "FAIL", label);
            if (!ok) _failed = true;
        }

        /// <summary>H0: 基础检查(mana 默认初始化 + HealEvents 通道)</summary>
        private async System.Threading.Tasks.Task H0_Foundation()
        {
            Logger2.Info("HudTest: -- section H0 基础 --");
            var player = Customization.PlayerFactory.CreatePlayer(new Customization.PlayerConfig
            {
                Id = "HudPlayer0",
                Name = "HudPlayer0",
                Stats = new Dictionary<string, float>
                {
                    [Numerical.StatDefDataLoader.MaxHealth] = 100f,
                    [Numerical.StatDefDataLoader.MoveSpeed] = 200f
                }
            });
            Check("H0 玩家壳加载", player != null);
            if (player == null) return;
            AddChild(player);
            await PhysicsFrames(2);

            var manaDef = Numerical.StatDefDataLoader.Instance.GetStatDefById(Numerical.StatDefDataLoader.CurrentMana);
            var maxManaDef = Numerical.StatDefDataLoader.Instance.GetStatDefById(Numerical.StatDefDataLoader.MaxMana);
            var container = player.GetStatContainer();
            Check("H0 mana 默认 100/100",
                manaDef != null && maxManaDef != null
                && Math.Abs(container.Get(manaDef) - 100f) < 0.001f
                && Math.Abs(container.Get(maxManaDef) - 100f) < 0.001f);

            // HealEvents:治疗发布事件且不改伤害语义
            Combat.HealEvent got = default;
            int heals = 0;
            Action<Combat.HealEvent> onHeal = e => { got = e; heals++; };
            Combat.DamageService.HealEvents.Subscribe(onHeal);
            try
            {
                Combat.DamageService.Instance.ApplyDamage(player,
                    new Combat.DamageInfo(30f, "Physical", null));
                Combat.DamageService.Instance.Heal(player, 20f, null);
                Check("H0 HealEvent 发布一次", heals == 1);
                Check("H0 HealEvent 数值/血量", Math.Abs(got.Amount - 20f) < 0.001f
                    && Math.Abs(got.HealthAfter - 90f) < 0.001f);
            }
            finally
            {
                Combat.DamageService.HealEvents.Unsubscribe(onHeal);
            }

            player.QueueFree();
            await PhysicsFrames(3);
        }

        private async System.Threading.Tasks.Task PhysicsFrames(int count)
        {
            for (int i = 0; i < count; i++)
                await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        }

        /// <summary>H7: 数字键切换装备技能</summary>
        private async System.Threading.Tasks.Task H7_SkillHotkeys()
        {
            Logger2.Info("HudTest: -- section H7 技能快捷键 --");
            Growth.GrowthService.Instance.Reset();
            Growth.GrowthService.Instance.Subscribe();
            try
            {
                var player = Customization.PlayerFactory.CreatePlayer(new Customization.PlayerConfig
                {
                    Id = "HotkeyPlayer",
                    Name = "HotkeyPlayer",
                    Stats = new Dictionary<string, float>
                    {
                        [Numerical.StatDefDataLoader.MaxHealth] = 100f,
                        [Numerical.StatDefDataLoader.MoveSpeed] = 200f
                    }
                });
                if (player == null) { Check("H7 玩家壳加载", false); return; }
                AddChild(player);
                await PhysicsFrames(2);

                Check("H7 skill 动作已注册",
                    Godot.InputMap.HasAction("skill_1") && Godot.InputMap.HasAction("skill_6"));
                Check("H7 初始装备火球", player.SkillSystem.EquippedSkillId == "FireBallSkill");

                Growth.GrowthService.Instance.GainXp(10); // 2 级解锁旋风斩
                await PhysicsFrames(1);
                Check("H7 旋风斩已解锁", player.SkillSystem.HasSkill("WhirlSlash"));

                Godot.Input.ActionPress("skill_2");
                await PhysicsFrames(3);
                Godot.Input.ActionRelease("skill_2");
                await PhysicsFrames(1);
                Check("H7 skill_2 切换装备旋风斩", player.SkillSystem.EquippedSkillId == "WhirlSlash");

                Godot.Input.ActionPress("skill_1");
                await PhysicsFrames(3);
                Godot.Input.ActionRelease("skill_1");
                Check("H7 skill_1 切回火球", player.SkillSystem.EquippedSkillId == "FireBallSkill");

                Godot.Input.ActionPress("skill_9"); // 不存在的动作:不应抛异常
                await PhysicsFrames(2);
                Godot.Input.ActionRelease("skill_9");
                Check("H7 越界槽位无副作用", player.SkillSystem.EquippedSkillId == "FireBallSkill");
            }
            finally
            {
                Growth.GrowthService.Instance.Unsubscribe();
            }

            foreach (Node child in GetChildren())
                if (child is Characters.Player) child.QueueFree();
            await PhysicsFrames(3);
        }

        /// <summary>H1: 血条数值与文本</summary>
        private async System.Threading.Tasks.Task H1_HealthBar()
        {
            Logger2.Info("HudTest: -- section H1 血条 --");
            Growth.GrowthService.Instance.Reset(); // H7 已升 2 级,重置避免成长加成污染血量
            var hud = new UI.HudLayer();
            AddChild(hud);
            var player = Customization.PlayerFactory.CreatePlayer(new Customization.PlayerConfig
            {
                Id = "HpPlayer",
                Name = "HpPlayer",
                Stats = new Dictionary<string, float>
                {
                    [Numerical.StatDefDataLoader.MaxHealth] = 100f,
                    [Numerical.StatDefDataLoader.MoveSpeed] = 200f
                }
            });
            if (player == null) { Check("H1 玩家壳加载", false); hud.QueueFree(); return; }
            AddChild(player);
            await PhysicsFrames(2);
            hud.BindPlayer(player);

            Check("H1 初始血条满", Math.Abs(hud.HealthFraction - 1f) < 0.001f && hud.HealthText == "100/100");

            Combat.DamageService.Instance.ApplyDamage(player, new Combat.DamageInfo(30f, "Physical", null));
            await PhysicsFrames(1);
            Check("H1 受击后血条 70%", Math.Abs(hud.HealthFraction - 0.7f) < 0.001f && hud.HealthText == "70/100");

            Combat.DamageService.Instance.Heal(player, 20f, null);
            await PhysicsFrames(1);
            Check("H1 治疗后血条 90%", Math.Abs(hud.HealthFraction - 0.9f) < 0.001f && hud.HealthText == "90/100");

            hud.QueueFree();
            player.QueueFree();
            await PhysicsFrames(3);
        }

        /// <summary>H2: 蓝条随施法消耗</summary>
        private async System.Threading.Tasks.Task H2_ManaBar()
        {
            Logger2.Info("HudTest: -- section H2 蓝条 --");
            Growth.GrowthService.Instance.Reset(); // 同 H1:等级重置,成长不污染属性
            var hud = new UI.HudLayer();
            AddChild(hud);
            var player = Customization.PlayerFactory.CreatePlayer(new Customization.PlayerConfig
            {
                Id = "MpPlayer",
                Name = "MpPlayer",
                Stats = new Dictionary<string, float>
                {
                    [Numerical.StatDefDataLoader.MaxHealth] = 100f,
                    [Numerical.StatDefDataLoader.MoveSpeed] = 200f
                }
            });
            if (player == null) { Check("H2 玩家壳加载", false); hud.QueueFree(); return; }
            AddChild(player);
            await PhysicsFrames(2);
            hud.BindPlayer(player);

            Check("H2 初始蓝条满", Math.Abs(hud.ManaFraction - 1f) < 0.001f && hud.ManaText == "100/100");

            var result = player.SkillSystem.RequestCast(
                new Skills.SkillCastRequest("FireBallSkill", direction: Vector2.Right));
            await PhysicsFrames(1);
            Check("H2 施放成功", result == Skills.CastResult.Success);
            // FireBallSkillData.tres ManaCost=5:100-5=95(计划稿按 8 写的 92,以实际数据为准)
            Check("H2 施放后蓝条 95", Math.Abs(hud.ManaFraction - 0.95f) < 0.001f && hud.ManaText == "95/100");

            hud.QueueFree();
            player.QueueFree();
            await PhysicsFrames(3);
        }

        /// <summary>H3: 经验条与等级</summary>
        private async System.Threading.Tasks.Task H3_XpBar()
        {
            Logger2.Info("HudTest: -- section H3 经验 --");
            Growth.GrowthService.Instance.Reset();
            Growth.GrowthService.Instance.Subscribe();
            var hud = new UI.HudLayer();
            AddChild(hud);
            var player = Customization.PlayerFactory.CreatePlayer(new Customization.PlayerConfig
            {
                Id = "XpPlayer",
                Name = "XpPlayer",
                Stats = new Dictionary<string, float>
                {
                    [Numerical.StatDefDataLoader.MaxHealth] = 100f,
                    [Numerical.StatDefDataLoader.MoveSpeed] = 200f
                }
            });
            if (player == null) { Check("H3 玩家壳加载", false); hud.QueueFree(); Growth.GrowthService.Instance.Unsubscribe(); return; }
            AddChild(player);
            await PhysicsFrames(2);
            hud.BindPlayer(player);

            Check("H3 初始 1 级 0 经验", hud.LevelText == "Lv 1" && Math.Abs(hud.XpFraction) < 0.001f);

            Growth.GrowthService.Instance.GainXp(10); // 恰好升 2 级,余 0
            await PhysicsFrames(1);
            Check("H3 升级后 2 级", hud.LevelText == "Lv 2");

            Growth.GrowthService.Instance.GainXp(7); // 2→3 级需 14,进 7 → 半条
            await PhysicsFrames(1);
            Check("H3 经验条 50%", Math.Abs(hud.XpFraction - 0.5f) < 0.001f);

            hud.QueueFree();
            player.QueueFree();
            Growth.GrowthService.Instance.Unsubscribe();
            await PhysicsFrames(3);
        }

        /// <summary>H4: 技能栏槽位/冷却/装备高亮</summary>
        private async System.Threading.Tasks.Task H4_SkillBar()
        {
            Logger2.Info("HudTest: -- section H4 技能栏 --");
            Growth.GrowthService.Instance.Reset();
            Growth.GrowthService.Instance.Subscribe();
            var hud = new UI.HudLayer();
            AddChild(hud);
            var player = Customization.PlayerFactory.CreatePlayer(new Customization.PlayerConfig
            {
                Id = "SkillBarPlayer",
                Name = "SkillBarPlayer",
                Stats = new Dictionary<string, float>
                {
                    [Numerical.StatDefDataLoader.MaxHealth] = 100f,
                    [Numerical.StatDefDataLoader.MoveSpeed] = 200f
                }
            });
            if (player == null) { Check("H4 玩家壳加载", false); hud.QueueFree(); Growth.GrowthService.Instance.Unsubscribe(); return; }
            AddChild(player);
            await PhysicsFrames(2);
            hud.BindPlayer(player);

            Check("H4 初始 1 槽(火球)", hud.SkillSlotCount == 1 && hud.GetSlotSkillName(0) == "FireBallSkill");
            Check("H4 初始 0 槽装备", hud.IsSlotEquipped(0));
            Check("H4 待机无冷却", hud.GetSlotCooldownFraction(0) < 0.001f);

            Growth.GrowthService.Instance.GainXp(10); // 升 2 级解锁旋风斩
            await PhysicsFrames(2);
            Check("H4 升级后 2 槽", hud.SkillSlotCount == 2 && hud.GetSlotSkillName(1) == "WhirlSlash");

            player.SkillSystem.SetEquipped("WhirlSlash");
            await PhysicsFrames(2);
            Check("H4 高亮切到 1 槽", !hud.IsSlotEquipped(0) && hud.IsSlotEquipped(1));

            Skills.CooldownService.Instance.Clear(player);
            var result = player.SkillSystem.RequestCast(
                new Skills.SkillCastRequest("WhirlSlash", direction: Vector2.Right));
            await PhysicsFrames(2);
            Check("H4 施放成功", result == Skills.CastResult.Success);
            float fraction = hud.GetSlotCooldownFraction(1);
            Check("H4 冷却遮罩遮蔽中", fraction > 0.01f && fraction <= 1f);

            // 清掉静态 CooldownService 里该玩家的残留冷却条目,避免释放后留下悬空记录
            Skills.CooldownService.Instance.Clear(player);
            hud.QueueFree();
            player.QueueFree();
            Growth.GrowthService.Instance.Unsubscribe();
            await PhysicsFrames(3);
        }

        /// <summary>H5: 浮动伤害/治疗数字</summary>
        private async System.Threading.Tasks.Task H5_FloatingText()
        {
            Logger2.Info("HudTest: -- section H5 浮动数字 --");
            var hud = new UI.HudLayer();
            AddChild(hud);
            var player = Customization.PlayerFactory.CreatePlayer(new Customization.PlayerConfig
            {
                Id = "FloatPlayer",
                Name = "FloatPlayer",
                Stats = new Dictionary<string, float>
                {
                    [Numerical.StatDefDataLoader.MaxHealth] = 100f,
                    [Numerical.StatDefDataLoader.MoveSpeed] = 200f
                }
            });
            if (player == null) { Check("H5 玩家壳加载", false); hud.QueueFree(); return; }
            AddChild(player);
            player.Position = new Vector2(300, 200);
            await PhysicsFrames(2);
            hud.BindPlayer(player);
            await PhysicsFrames(2); // 等 _Process 至少跑一帧

            Combat.DamageService.Instance.ApplyDamage(player, new Combat.DamageInfo(25f, "Fire", null));
            await PhysicsFrames(2);
            Check("H5 伤害数字生成 1 个", hud.FloatingTextCount == 1);
            var dmgLabel = hud.GetFloatingText(0);
            Check("H5 伤害数字文本", dmgLabel != null && dmgLabel.Text == "25");
            Check("H5 伤害数字火色", dmgLabel != null
                && Math.Abs(dmgLabel.Modulate.R - 1f) < 0.05f
                && Math.Abs(dmgLabel.Modulate.G - 0.6f) < 0.05f);
            Check("H5 数字位置近似实体", dmgLabel != null
                && dmgLabel.GlobalPosition.DistanceTo(new Vector2(300, 200)) < 60f);

            Combat.DamageService.Instance.Heal(player, 10f, null);
            await PhysicsFrames(2);
            Check("H5 治疗数字生成", hud.FloatingTextCount >= 2);
            var healLabel = hud.GetFloatingText(hud.FloatingTextCount - 1);
            Check("H5 治疗数字文本/绿色", healLabel != null && healLabel.Text == "+10"
                && healLabel.Modulate.G > 0.8f && healLabel.Modulate.R < 0.5f);

            // 上限 32:连发 40 次伤害,存活不超过上限(旧的被挤掉)
            for (int i = 0; i < 40; i++)
                Combat.DamageService.Instance.ApplyDamage(player, new Combat.DamageInfo(1f, "Physical", null));
            await PhysicsFrames(2);
            Check("H5 同屏上限 32", hud.FloatingTextCount <= 32);

            hud.QueueFree();
            player.QueueFree();
            await PhysicsFrames(3);
        }

        /// <summary>H6: Boss 血条追踪与死亡隐藏</summary>
        private async System.Threading.Tasks.Task H6_BossBar()
        {
            Logger2.Info("HudTest: -- section H6 Boss血条 --");
            var hud = new UI.HudLayer();
            AddChild(hud);
            var player = Customization.PlayerFactory.CreatePlayer(new Customization.PlayerConfig
            {
                Id = "BossBarPlayer",
                Name = "BossBarPlayer",
                Stats = new Dictionary<string, float>
                {
                    [Numerical.StatDefDataLoader.MaxHealth] = 100f,
                    [Numerical.StatDefDataLoader.MoveSpeed] = 200f
                }
            });
            if (player == null) { Check("H6 玩家壳加载", false); hud.QueueFree(); return; }
            AddChild(player);
            await PhysicsFrames(2);
            hud.BindPlayer(player);
            await PhysicsFrames(2);

            var boss = new Entities.EnemyEntity { Name = "HudBoss", Faction = Entities.FactionType.Enemy };
            boss.StatBases[Numerical.StatDefDataLoader.MaxHealth] = 200f;
            boss.CollisionRadius = 60f;
            var shapeNode = new CollisionShape2D { Name = "CollisionShape2D" };
            boss.AddChild(shapeNode);
            AddChild(boss);
            await PhysicsFrames(2);

            Check("H6 初始 Boss 条隐藏", !hud.BossBarVisible);
            hud.TrackEnemy(boss.EntityId, "测试首领");
            await PhysicsFrames(2);
            Check("H6 追踪后可见", hud.BossBarVisible && hud.BossName == "测试首领");
            Check("H6 Boss 满血", Math.Abs(hud.BossFraction - 1f) < 0.001f);

            Combat.DamageService.Instance.ApplyDamage(boss, new Combat.DamageInfo(50f, "Physical", null));
            await PhysicsFrames(2);
            Check("H6 Boss 75%", Math.Abs(hud.BossFraction - 0.75f) < 0.001f);

            Combat.DamageService.Instance.ApplyDamage(boss, new Combat.DamageInfo(999f, "True", null));
            await PhysicsFrames(2);
            Check("H6 死亡后隐藏", !hud.BossBarVisible);

            hud.QueueFree();
            player.QueueFree();
            await PhysicsFrames(3);
        }
    }
}
