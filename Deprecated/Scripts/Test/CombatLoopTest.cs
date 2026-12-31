using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using Logs;
using Core;
using Skills;
using Entities;
using Numerical;
using Combat;
using Customization;
using Characters;
using Components;

namespace Test
{
    /// <summary>
    /// CombatLoopTest:战斗执行闭环端到端 headless 自检。
    /// S1 火球闭环:工厂玩家 + EnemyEntity 相距 200px,RequestCast 火球,真实物理帧飞行击杀(≤180 帧),
    ///   DeathEvent 恰一次、敌人移出实体索引、投射物回收回池;
    /// S2 限时 Buff:attack_speed +20% 2s,到期还原基线;
    /// S3 被动回血:OnKill 被动击杀回血恰一次;
    /// S4 两局边界:清场 → GameRoot.Reset → 第二轮火球闭环同样通过;
    /// S5 连续施放:冷却到期后第二次施放同样成功(回归:玩家只放一发火球);
    /// S6 输入链路:真实玩家场景经 InputHandler 模拟攻击两次,火球均发射。
    /// 运行方式:godot --headless res://Scenes/CombatLoopTest.tscn --quit-after 6000。
    /// 物理帧等待型测试,帧预算需 6000(日志噪音消除后进程帧变快,3000 会中途截断)。
    /// </summary>
    public partial class CombatLoopTest : Node2D
    {
        private int _failedCount;
        private Player _player;

        public override async void _Ready()
        {
            try
            {
                Skills.SkillModules.Bootstrap(); // 幂等;确保施放形态/投放/效果工厂已注册
                await S1_FireballLoop();
                await S2_TimedBuff();
                await S3_PassiveHeal();
                await S4_RoundBoundary();
                await S5_RepeatedCast();
                await S6_InputCastLoop();
            }
            catch (Exception ex)
            {
                _failedCount++;
                Logger2.Error($"CombatLoopTest: unexpected exception - {ex}");
            }
            finally
            {
                foreach (Node child in GetChildren())
                    child.QueueFree();
                for (int i = 0; i < 10 && EntityService.Instance.Count != 0; i++)
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                if (EntityService.Instance.Count != 0)
                {
                    _failedCount++;
                    Logger2.Error($"CombatLoopTest: entities remain after cleanup, count={EntityService.Instance.Count}");
                }
                GetTree().Paused = false;
                Godot.Engine.TimeScale = 1.0;
                TimeService.Instance.Reset();
                SetAutoProcess(true);
                Logger2.Info(_failedCount == 0 ? "CombatLoopTest: PASS" : $"CombatLoopTest: FAIL ({_failedCount})");
                GetTree().Quit(_failedCount == 0 ? 0 : 1);
            }
        }

        private void Check(string label, bool condition)
        {
            Logger2.Info($"CombatLoopTest: [{(condition ? "PASS" : "FAIL")}] {label}");
            if (!condition) _failedCount++;
        }

        /// <summary>手动推进时间的小节用:关/开 GameRoot 自动泵</summary>
        private static void SetAutoProcess(bool enabled)
        {
            var root = GameRoot.I;
            if (root != null && GodotObject.IsInstanceValid(root))
            {
                root.SetProcess(enabled);
                root.SetPhysicsProcess(enabled);
            }
        }

        private async Task Frames(int count)
        {
            for (int i = 0; i < count; i++)
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }

        private async Task PhysicsFrames(int count)
        {
            for (int i = 0; i < count; i++)
                await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        }

        #region 测试小节

        /// <summary>
        /// S1 火球闭环:玩家(0,0) → 敌人(200,0),火球沿 +X 飞行真实命中。
        /// 敌人 max_health=20(单发 25±10% 必杀;计划原文 60 需多轮冷却,验收记录注明偏差);
        /// CollisionRadius=60 补偿 0.5 重力下坠(200px 处约 55px),碰撞形状节点需在 AddChild 前挂好。
        /// </summary>
        private async Task S1_FireballLoop()
        {
            Logger2.Info("CombatLoopTest: -- section S1 火球闭环 --");

            var player = PlayerFactory.CreatePlayer(new PlayerConfig
            {
                Id = "LoopPlayer",
                Name = "LoopPlayer",
                Stats = new Dictionary<string, float>
                {
                    [StatDefDataLoader.MaxHealth] = 100f,
                    [StatDefDataLoader.MoveSpeed] = 200f
                }
            });
            if (player == null)
            {
                Check("S1 玩家壳加载", false);
                return;
            }
            AddChild(player);
            player.Position = Vector2.Zero;
            _player = player;

            var enemy = new EnemyEntity { Name = "FireballTarget", Faction = FactionType.Enemy };
            enemy.StatBases[StatDefDataLoader.MaxHealth] = 20f;
            enemy.CollisionRadius = 60f;
            // 代码构造的敌人没有场景内碰撞形状节点;入树前补上,ApplyCollision 才会写入形状,Area2D 物理检测才生效
            var shapeNode = new CollisionShape2D { Name = "CollisionShape2D" };
            enemy.AddChild(shapeNode);
            AddChild(enemy);
            enemy.Position = new Vector2(200, 0);

            await PhysicsFrames(2); // 等实体就绪与碰撞形状应用

            string enemyId = enemy.EntityId;
            int deaths = 0;
            Action<DeathEvent> onDeath = e => { if (e.VictimEntityId == enemyId) deaths++; };
            DamageService.DeathEvents.Subscribe(onDeath);
            try
            {
                Check("S1 玩家学会火球", player.SkillSystem.GetSkill("FireBallSkill") != null);

                var spawner = player.GetComponent<ProjectileSpawnerComponent>();
                var result = player.SkillSystem.RequestCast(new SkillCastRequest("FireBallSkill", direction: Vector2.Right));
                Check("S1 施放返回 Success", result == CastResult.Success);
                Check("S1 发射后激活数=1", spawner != null && spawner.ActiveProjectileCount == 1);

                bool killed = false;
                for (int i = 0; i < 180 && !killed; i++)
                {
                    await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
                    killed = !GodotObject.IsInstanceValid(enemy) || DamageService.Instance.IsDead(enemy);
                }
                Check("S1 敌人被火球击杀(≤180 物理帧)", killed);
                Check("S1 DeathEvent 恰一次", deaths == 1);

                await Frames(3); // 处理帧:过期投射物由生成器回收
                Check("S1 投射物已回收回池", spawner != null && spawner.ActiveProjectileCount == 0);

                // 等死亡流程完成销毁:轮询实体索引,上限 180 处理帧(死亡兜底 0.8s + 富余)
                bool removed = EntityService.Instance.Count == 1;
                for (int i = 0; i < 180 && !removed; i++)
                {
                    await Frames(1);
                    removed = EntityService.Instance.Count == 1;
                }
                Check("S1 敌人已移出实体索引(仅剩玩家)", removed);
            }
            finally
            {
                DamageService.DeathEvents.Unsubscribe(onDeath);
            }
        }

        /// <summary>S2 限时 Buff:attack_speed +0.2(Increased)2s,到期还原基线</summary>
        private Task S2_TimedBuff()
        {
            Logger2.Info("CombatLoopTest: -- section S2 限时 Buff --");
            var time = TimeService.Instance;
            var status = StatusService.Instance;
            var attackDef = StatDefDataLoader.Instance.GetStatDefById(StatDefDataLoader.AttackSpeed);
            // 运行期 AddChild 的节点无 Owner,FindChild 找不到,直接用 S1 玩家引用
            var player = _player;
            if (player == null || !GodotObject.IsInstanceValid(player) || attackDef == null)
            {
                Check("S2 前置就绪(玩家与攻击速度定义)", false);
                return Task.CompletedTask;
            }

            SetAutoProcess(false);
            try
            {
                time.Reset();
                status.Reset();
                float baseline = player.GetStatContainer().Get(attackDef);
                Check("S2 基线 attack_speed=1", Math.Abs(baseline - 1f) < 0.001f);

                var buffDef = new StatusEffectData
                {
                    EffectId = "loop_haste",
                    EffectType = StatusEffectType.StatModifier,
                    Power = 0.2f,
                    Duration = 2f,
                    MaxStacks = 1,
                    StatId = StatDefDataLoader.AttackSpeed,
                    UsePercent = true
                };
                status.Apply(player, buffDef, player);
                Check("S2 Buff 应用后 1.2", Math.Abs(player.GetStatContainer().Get(attackDef) - 1.2f) < 0.001f);

                time.Tick(1.0);
                status.Update(time.Now);
                Check("S2 未到期保持 1.2", Math.Abs(player.GetStatContainer().Get(attackDef) - 1.2f) < 0.001f);

                time.Tick(1.0);
                status.Update(time.Now);
                Check("S2 恰好到期还原基线", Math.Abs(player.GetStatContainer().Get(attackDef) - baseline) < 0.001f);
            }
            finally
            {
                time.Reset();
                status.Reset();
                SetAutoProcess(true);
            }
            return Task.CompletedTask;
        }

        /// <summary>S3 被动回血:OnKill 被动在击杀事件中恰触发一次(端到端复验)</summary>
        private async Task S3_PassiveHeal()
        {
            Logger2.Info("CombatLoopTest: -- section S3 被动回血 --");
            var hpDef = StatDefDataLoader.Instance.GetStatDefById(StatDefDataLoader.CurrentHealth);

            var passiveOwner = new EnemyEntity { Name = "PassiveOwner", Faction = FactionType.Player };
            passiveOwner.StatBases[StatDefDataLoader.MaxHealth] = 200f;
            AddChild(passiveOwner);
            var passiveMgr = new SkillManager();
            AddChild(passiveMgr);
            passiveMgr.Initialize(passiveOwner);

            var healCfg = new SkillEffectConfig { Type = "Heal", BaseValue = 10f };
            var onKillDef = new SkillData
            {
                SkillId = "LoopOnKillHeal",
                TriggerType = "OnKill",
                TriggerChance = 1f,
                Effects = new Godot.Collections.Array<SkillEffectConfig> { healCfg }
            };
            Check("S3 学会 OnKill 被动", passiveMgr.LearnSkill(onKillDef));

            float OwnerHp() => passiveOwner.GetStatContainer().Get(hpDef);
            DamageService.Instance.ApplyDamage(passiveOwner, new DamageInfo(80f, "True", null));
            Check("S3 自伤后 120", Math.Abs(OwnerHp() - 120f) < 0.001f);

            var victim = new EnemyEntity { Name = "PassiveVictim", Faction = FactionType.Enemy };
            victim.StatBases[StatDefDataLoader.MaxHealth] = 10f;
            AddChild(victim);
            victim.Position = new Vector2(800, 0);
            await PhysicsFrames(2);

            DamageService.Instance.ApplyDamage(victim, new DamageInfo(9999f, "True", passiveOwner));
            Check("S3 击杀回血恰一次", Math.Abs(OwnerHp() - 130f) < 0.001f);
            DamageService.Instance.ApplyDamage(victim, new DamageInfo(9999f, "True", passiveOwner));
            Check("S3 已死目标不重复触发", Math.Abs(OwnerHp() - 130f) < 0.001f);
        }

        /// <summary>S4 两局边界:清场 → GameRoot.Reset → 第二轮火球闭环同样通过</summary>
        private async Task S4_RoundBoundary()
        {
            Logger2.Info("CombatLoopTest: -- section S4 两局边界 --");

            foreach (Node child in GetChildren())
                child.QueueFree();
            for (int i = 0; i < 10 && EntityService.Instance.Count != 0; i++)
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            Check("S4 清场后实体索引空", EntityService.Instance.Count == 0);

            var root = GameRoot.I;
            Check("S4 GameRoot 存在", root != null && GodotObject.IsInstanceValid(root));
            if (root == null)
            {
                Check("S4 无法 Reset,跳过第二轮", false);
                return;
            }

            SetAutoProcess(false);
            root.Reset();
            SetAutoProcess(true);
            Check("S4 Reset 后时间清零", TimeService.Instance.Now == 0d);

            await S1_FireballLoop(); // 第二轮闭环(事件经 GameRoot 重订阅契约)
        }


        /// <summary>
        /// S5 连续施放:第二轮 S1 的玩家冷却到期后再次施放应同样成功。
        /// 回归目标:实机玩家"只放一发火球,之后点击不再攻击"。
        /// </summary>
        private async Task S5_RepeatedCast()
        {
            Logger2.Info("CombatLoopTest: -- section S5 连续施放 --");
            var player = _player;
            var spawner = player?.GetComponent<ProjectileSpawnerComponent>();
            if (player == null || !GodotObject.IsInstanceValid(player) || spawner == null)
            {
                Check("S5 前置就绪(玩家与发射器)", false);
                return;
            }

            // 前置:S4 第二轮 S1 刚施放过,先等冷却结束再开始本小节
            await PhysicsFrames(400);

            var r1 = player.SkillSystem.RequestCast(new SkillCastRequest("FireBallSkill", direction: Vector2.Right));
            Check("S5 第一次施放 Success", r1 == CastResult.Success);
            Check("S5 第一次发射后激活数=1", spawner.ActiveProjectileCount == 1);

            // 冷却 6s:等 420 物理帧(7s),期间无敌人,火球出界/寿命到期后回收
            await PhysicsFrames(420);
            Check("S5 冷却等待后投射物已回收", spawner.ActiveProjectileCount == 0);

            var r2 = player.SkillSystem.RequestCast(new SkillCastRequest("FireBallSkill", direction: Vector2.Right));
            Check($"S5 冷却后第二次施放 Success(实际 {r2})", r2 == CastResult.Success);
            Check("S5 第二次发射后激活数=1", spawner.ActiveProjectileCount == 1);
        }

        /// <summary>
        /// S6 输入链路:实例化真实玩家场景(与 Lvl1 同源),经 InputHandlerComponent.SimulateAttack
        /// 走 输入 → 状态机 → AttackState → RequestCast 全链路,冷却后第二次攻击同样发射。
        /// </summary>
        private async Task S6_InputCastLoop()
        {
            Logger2.Info("CombatLoopTest: -- section S6 输入链路 --");
            var scene = GD.Load<PackedScene>("res://Scenes/Characters/Players/Player.tscn");
            var player = scene?.Instantiate<Player>();
            if (player == null)
            {
                Check("S6 玩家场景实例化", false);
                return;
            }
            AddChild(player);
            player.Position = Vector2.Zero;
            await PhysicsFrames(5); // 等实体就绪与组件启动

            var input = player.InputComponent;
            var spawner = player.GetComponent<ProjectileSpawnerComponent>();
            Check("S6 组件就绪(输入/发射器/火球技能)",
                input != null && spawner != null && player.SkillSystem.GetSkill("FireBallSkill") != null);

            // headless 下 OnAttackPressed 用 LastMoveDirection 兜底(默认 Right)
            input.SimulateAttack();
            await PhysicsFrames(5); // 状态机检测 → AttackState.Enter → 施放 → 发射
            Check("S6 第一次模拟攻击后激活数=1", spawner.ActiveProjectileCount == 1);

            await PhysicsFrames(420); // 冷却 6s,期间火球出界/寿命到期回收
            Check("S6 冷却等待后投射物已回收", spawner.ActiveProjectileCount == 0);

            input.SimulateAttack();
            await PhysicsFrames(5);
            Check("S6 第二次模拟攻击后激活数=1", spawner.ActiveProjectileCount == 1);
        }

        #endregion
    }
}
