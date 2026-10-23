using System;
using Godot;
using Logs;
using Growth;
using Core;

namespace Test
{
    /// <summary>
    /// GrowthTest:成长线 headless 自检。
    /// 覆盖:L0 档案/常量静态;L1 经验与升级;L2 击杀来源(DeathEvent);
    /// L3 属性成长;L4 技能解锁与装备;L5 AttackState 装备施放;L6 计数合并与重置。
    /// 运行方式:godot --headless res://Scenes/GrowthTest.tscn --quit-after 600。
    /// </summary>
    public partial class GrowthTest : Node2D
    {
        private bool _failed;
        private int _levelUpCount;

        public override async void _Ready()
        {
            try
            {
                L0_StaticChecks();
                L1_XpAndLevels();
                await L2_KillSource();
                L4_EquipApi();
                await L3_StatGrowth();
                await L5_EquippedCast();
                await L6_ResetAndConsolidation();
            }
            catch (Exception ex)
            {
                _failed = true;
                Logger2.Error($"GrowthTest: exception - {ex.Message}");
            }
            finally
            {
                Logger2.Info(_failed ? "GrowthTest: FAIL" : "GrowthTest: PASS");
                GetTree().Quit(_failed ? 1 : 0);
            }
        }

        /// <summary>L0: 档案加载/阈值单调/常量正确</summary>
        private void L0_StaticChecks()
        {
            Logger2.Info("GrowthTest: -- section L0 静态检查 --");
            var profile = GrowthService.Instance.Profile;
            Check("L0 成长档案加载", profile != null);
            if (profile == null) return;
            Check("L0 MaxLevel=8", profile.MaxLevel == 8);
            Check("L0 阈值表 7 条", profile.XpTable.Count == 7);
            bool monotonic = true;
            for (int i = 1; i < profile.XpTable.Count; i++)
                if (profile.XpTable[i] <= profile.XpTable[i - 1]) monotonic = false;
            Check("L0 阈值表单调递增", monotonic);
            Check("L0 1→2 级阈值 10", profile.ThresholdFor(2) == 10);
            Check("L0 8 级封顶阈值 MaxValue", profile.ThresholdFor(9) == int.MaxValue);
            Check("L0 属性成长 3 条", profile.StatGrowth.Count == 3);
            Check("L0 起始技能含火球", profile.StartingSkills.Contains("FireBallSkill"));
            Check("L0 解锁候选 4 个", profile.UnlockableSkills.Count == 4);
            Check("L0 物理层常量",
                PhysicsLayers.Environment == 1u && PhysicsLayers.Player == 2u
                && PhysicsLayers.Enemy == 4u && PhysicsLayers.Projectile == 8u);
            Check("L0 旋风斩已注册", Customization.SkillRegistry.Contains("WhirlSlash")
                && Customization.SkillRegistry.Get("WhirlSlash").RequiredLevel == 2);
            Check("L0 疾风步已注册", Customization.SkillRegistry.Contains("SwiftStep")
                && Customization.SkillRegistry.Get("SwiftStep").RequiredLevel == 3);
            Check("L0 烈焰扇已注册", Customization.SkillRegistry.Contains("FireFan")
                && Customization.SkillRegistry.Get("FireFan").DeliveryType == "Projectile"
                && Customization.SkillRegistry.Get("FireFan").ProjectileCount == 3);
            Check("L0 生机涌动已注册", Customization.SkillRegistry.Contains("VitalSurge")
                && Customization.SkillRegistry.Get("VitalSurge").RequiredLevel == 5);
        }

        /// <summary>L1: 经验累积/逐级事件/封顶(直灌 GainXp 路径)</summary>
        private void L1_XpAndLevels()
        {
            Logger2.Info("GrowthTest: -- section L1 经验与升级 --");
            GrowthService.Instance.Reset();
            int levelUps = 0;
            int lastLevel = 0;
            Action<int> onLevelUp = lv => { levelUps++; lastLevel = lv; };
            GrowthService.Instance.LevelUp += onLevelUp;
            try
            {
                Check("L1 初始 1 级 0 经验", GrowthService.Instance.Level == 1 && GrowthService.Instance.Xp == 0);
                Check("L1 1→2 级阈值 10", GrowthService.Instance.XpIntoLevelThreshold == 10);

                GrowthService.Instance.GainXp(9);
                Check("L1 差 1 点不升级", GrowthService.Instance.Level == 1 && GrowthService.Instance.Xp == 9 && levelUps == 0);

                GrowthService.Instance.GainXp(1);
                Check("L1 升到 2 级", GrowthService.Instance.Level == 2 && levelUps == 1 && lastLevel == 2);
                Check("L1 本级经验清零", GrowthService.Instance.Xp == 0);

                // 连跳:2 级需 14,3 级需 20;一次灌 14+20+5 → 连升 2 级且逐级发事件
                levelUps = 0;
                GrowthService.Instance.GainXp(39);
                Check("L1 连跳到 4 级", GrowthService.Instance.Level == 4 && levelUps == 2);
                Check("L1 连跳后本级剩 5", GrowthService.Instance.Xp == 5);

                // 封顶:直灌到满级,再灌不再升级
                GrowthService.Instance.GainXp(100000);
                Check("L1 封顶 8 级", GrowthService.Instance.Level == 8);
                levelUps = 0;
                GrowthService.Instance.GainXp(100000);
                Check("L1 满级后不再升级", GrowthService.Instance.Level == 8 && levelUps == 0);
            }
            finally
            {
                GrowthService.Instance.LevelUp -= onLevelUp;
            }
        }

        /// <summary>L2: 击杀敌人(DeathEvent 路径)产出杀敌数与经验</summary>
        private async System.Threading.Tasks.Task L2_KillSource()
        {
            Logger2.Info("GrowthTest: -- section L2 击杀来源 --");
            GrowthService.Instance.Reset();
            // GameRoot(autoload)已订阅 GrowthService;此处手动 Subscribe/Unsubscribe 为幂等补充
            GrowthService.Instance.Subscribe();
            try
            {
                var victim = new Entities.EnemyEntity { Name = "GrowthVictim", Faction = Entities.FactionType.Enemy };
                victim.StatBases[Numerical.StatDefDataLoader.MaxHealth] = 10f;
                victim.XpReward = 8;
                AddChild(victim);
                int kills = GrowthService.Instance.KillCount;
                int xp = GrowthService.Instance.Xp;
                Combat.DamageService.Instance.ApplyDamage(victim,
                    new Combat.DamageInfo(9999f, "True", null));
                Check("L2 击杀后 KillCount +1", GrowthService.Instance.KillCount == kills + 1);
                Check("L2 击杀获得 8 XP", GrowthService.Instance.Xp == xp + 8 && GrowthService.Instance.Level == 1);

                // XpReward=0 的敌人:计数增加但无经验
                var dull = new Entities.EnemyEntity { Name = "DullVictim", Faction = Entities.FactionType.Enemy };
                dull.StatBases[Numerical.StatDefDataLoader.MaxHealth] = 10f;
                AddChild(dull);
                xp = GrowthService.Instance.Xp;
                Combat.DamageService.Instance.ApplyDamage(dull,
                    new Combat.DamageInfo(9999f, "True", null));
                Check("L2 零经验敌不产 XP", GrowthService.Instance.Xp == xp && GrowthService.Instance.KillCount == 2);
            }
            finally
            {
                GrowthService.Instance.Unsubscribe();
            }

            // 清理本节测试实体
            foreach (Node child in GetChildren())
                if (child is Entities.EnemyEntity) child.QueueFree();
            await PhysicsFrames(3);
        }

        /// <summary>L4 前置: 装备技能 API(学习自动装备/显式切换/被动拒绝)</summary>
        private void L4_EquipApi()
        {
            Logger2.Info("GrowthTest: -- section L4 装备 API --");
            var owner = new Entities.EnemyEntity { Name = "EquipOwner", Faction = Entities.FactionType.Player };
            AddChild(owner);
            var system = new Skills.SkillSystem();
            AddChild(system);
            system.Initialize(owner);

            Check("L4 初始无装备", string.IsNullOrEmpty(system.EquippedSkillId));
            var fireball = Customization.SkillRegistry.Get("FireBallSkill");
            Check("L4 学习火球", system.LearnSkill(fireball));
            Check("L4 学习后自动装备火球", system.EquippedSkillId == "FireBallSkill");

            // 第二主动技能学习后不抢装备
            var whirl = new Skills.SkillData
            {
                SkillId = "TestWhirlEquip",
                CastFormType = "Standard",
                TriggerType = "OnCast",
                DeliveryType = "Instant"
            };
            Check("L4 学习第二技能", system.LearnSkill(whirl));
            Check("L4 装备不被抢占", system.EquippedSkillId == "FireBallSkill");

            Check("L4 显式切换装备", system.SetEquipped("TestWhirlEquip") && system.EquippedSkillId == "TestWhirlEquip");
            Check("L4 未学习技能拒绝装备", !system.SetEquipped("NotLearnedSkill"));
            Check("L4 装备保持不变", system.EquippedSkillId == "TestWhirlEquip");

            // 被动技能不可装备
            var passive = new Skills.SkillData
            {
                SkillId = "TestPassiveEquip",
                TriggerType = "OnKill",
                TriggerChance = 1f
            };
            system.LearnSkill(passive);
            Check("L4 被动技能拒绝装备", !system.SetEquipped("TestPassiveEquip"));
        }

        /// <summary>L6: Reset 清零;LevelManager.KillCount 与 GrowthService 一致</summary>
        private async System.Threading.Tasks.Task L6_ResetAndConsolidation()
        {
            Logger2.Info("GrowthTest: -- section L6 计数合并 --");
            GrowthService.Instance.Reset();
            Check("L6 重置回 1 级", GrowthService.Instance.Level == 1 && GrowthService.Instance.Xp == 0);
            GrowthService.Instance.Subscribe();
            try
            {
                var victim = new Entities.EnemyEntity { Name = "ConsolidateVictim", Faction = Entities.FactionType.Enemy };
                victim.StatBases[Numerical.StatDefDataLoader.MaxHealth] = 10f;
                victim.XpReward = 5;
                AddChild(victim);
                Combat.DamageService.Instance.ApplyDamage(victim,
                    new Combat.DamageInfo(9999f, "True", null));
                Check("L6 LevelManager 读同一计数",
                    Scenes.LevelManager.Instance != null
                        ? Scenes.LevelManager.Instance.KillCount == GrowthService.Instance.KillCount
                        : GrowthService.Instance.KillCount == 1);
            }
            finally
            {
                GrowthService.Instance.Unsubscribe();
            }

            // 清理本节测试实体
            foreach (Node child in GetChildren())
                if (child is Entities.EnemyEntity) child.QueueFree();
            await PhysicsFrames(3);
        }

        /// <summary>L3: 玩家属性成长与技能解锁(完整链路)</summary>
        private async System.Threading.Tasks.Task L3_StatGrowth()
        {
            Logger2.Info("GrowthTest: -- section L3 属性成长与解锁 --");
            GrowthService.Instance.Reset();
            GrowthService.Instance.Subscribe();
            _levelUpCount = 0;
            GrowthService.Instance.LevelUp += OnTestLevelUp;
            try
            {
                var player = Customization.PlayerFactory.CreatePlayer(new Customization.PlayerConfig
                {
                    Id = "GrowthPlayer",
                    Name = "GrowthPlayer",
                    Stats = new System.Collections.Generic.Dictionary<string, float>
                    {
                        [Numerical.StatDefDataLoader.MaxHealth] = 100f,
                        [Numerical.StatDefDataLoader.MoveSpeed] = 200f
                    }
                });
                Check("L3 玩家壳加载", player != null);
                if (player == null) return;
                AddChild(player);
                await PhysicsFrames(2);

                var hpDef = Numerical.StatDefDataLoader.Instance.GetStatDefById(Numerical.StatDefDataLoader.MaxHealth);
                var speedDef = Numerical.StatDefDataLoader.Instance.GetStatDefById(Numerical.StatDefDataLoader.MoveSpeed);
                var container = player.GetStatContainer();
                float baseHp = container.Get(hpDef);
                float baseSpeed = container.Get(speedDef);
                Check("L3 初始只有火球且已装备",
                    player.SkillSystem.HasSkill("FireBallSkill") && !player.SkillSystem.HasSkill("WhirlSlash")
                    && player.SkillSystem.EquippedSkillId == "FireBallSkill");

                GrowthService.Instance.GainXp(10); // 升到 2 级
                await PhysicsFrames(1);
                Check("L3 升到 2 级", GrowthService.Instance.Level == 2 && _levelUpCount == 1);
                Check("L3 生命 +12", Math.Abs(container.Get(hpDef) - (baseHp + 12f)) < 0.001f);
                Check("L3 移速 +4", Math.Abs(container.Get(speedDef) - (baseSpeed + 4f)) < 0.001f);
                Check("L3 解锁旋风斩", player.SkillSystem.HasSkill("WhirlSlash"));
                Check("L3 装备不被静默替换", player.SkillSystem.EquippedSkillId == "FireBallSkill");

                // 投射物注册仍含火球(通用注册路径)
                var spawner = player.GetComponent<Components.ProjectileSpawnerComponent>();
                Check("L3 火球仍经通用注册", spawner != null && spawner.ProjectileDatas.Count >= 1);
            }
            finally
            {
                GrowthService.Instance.LevelUp -= OnTestLevelUp;
                GrowthService.Instance.Unsubscribe();
            }

            // 清理玩家实体
            foreach (Node child in GetChildren())
                if (child is Characters.Player) child.QueueFree();
            await PhysicsFrames(3);
        }

        private void OnTestLevelUp(int newLevel) { _levelUpCount++; }

        /// <summary>L5: AttackState 施放装备技能(以冷却启动断言)</summary>
        private async System.Threading.Tasks.Task L5_EquippedCast()
        {
            Logger2.Info("GrowthTest: -- section L5 装备施放 --");
            GrowthService.Instance.Reset();
            GrowthService.Instance.Subscribe();
            try
            {
                var player = Customization.PlayerFactory.CreatePlayer(new Customization.PlayerConfig
                {
                    Id = "EquipCastPlayer",
                    Name = "EquipCastPlayer",
                    Stats = new System.Collections.Generic.Dictionary<string, float>
                    {
                        [Numerical.StatDefDataLoader.MaxHealth] = 100f,
                        [Numerical.StatDefDataLoader.MoveSpeed] = 200f
                    }
                });
                if (player == null) { Check("L5 玩家壳加载", false); return; }
                AddChild(player);
                await PhysicsFrames(2);

                GrowthService.Instance.GainXp(10); // 2 级解锁旋风斩
                await PhysicsFrames(1);
                Check("L5 旋风斩已解锁", player.SkillSystem.HasSkill("WhirlSlash"));
                Check("L5 切换装备", player.SkillSystem.SetEquipped("WhirlSlash"));

                Skills.CooldownService.Instance.Clear(player);
                player.RequestAttack(Vector2.Right, player.Position + Vector2.Right * 100f);
                player.SetState("Attack");
                await PhysicsFrames(2);
                Check("L5 装备技能进入冷却",
                    !Skills.CooldownService.Instance.IsReady(player, "WhirlSlash"));
                Check("L5 未装备技能未施放",
                    Skills.CooldownService.Instance.IsReady(player, "FireBallSkill"));
            }
            finally
            {
                GrowthService.Instance.Unsubscribe();
            }

            foreach (Node child in GetChildren())
                if (child is Characters.Player) child.QueueFree();
            await PhysicsFrames(3);
        }

        private void Check(string label, bool condition)
        {
            Logger2.Info($"GrowthTest: [{(condition ? "PASS" : "FAIL")}] {label}");
            if (!condition) _failed = true;
        }

        private async System.Threading.Tasks.Task PhysicsFrames(int count)
        {
            for (int i = 0; i < count; i++)
                await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        }
    }
}
