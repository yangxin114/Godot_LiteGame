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
using Components;

namespace Test
{
    /// <summary>
    /// EnemyAITest:敌人线 headless 自检。
    /// A0 配置解析;A1 生成装配;A2 追击;A3 近战;A4 远程;A4b 精英增益;A5 阵营过滤;A6 死亡;A7 波次;A8 局边界。
    /// 运行方式:godot --headless res://Scenes/EnemyAITest.tscn --quit-after 6000。
    /// 物理帧等待型测试,帧预算需 6000(日志噪音消除后进程帧变快,3000 会中途截断)。
    /// </summary>
    public partial class EnemyAITest : Node2D
    {
        private int _failedCount;

        public override async void _Ready()
        {
            try
            {
                Skills.SkillModules.Bootstrap();
                await A0_ConfigParsing();
                await A1_SpawnAssembly();
                await A2_Chase();
                await A3_MeleeAttack();
                await A4_RangedBehavior();
                await A4b_EliteFrenzy();
                await A5_FactionFilter();
                await A6_DeathFlow();
                await A7_WaveProgression();
                await A8_RoundBoundary();
            }
            catch (Exception ex)
            {
                _failedCount++;
                Logger2.Error($"EnemyAITest: unexpected exception - {ex}");
            }
            finally
            {
                foreach (Node child in GetChildren())
                    child.QueueFree();
                for (int i = 0; i < 120 && EntityService.Instance.Count != 0; i++)
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                if (EntityService.Instance.Count != 0)
                {
                    _failedCount++;
                    Logger2.Error($"EnemyAITest: entities remain after cleanup, count={EntityService.Instance.Count}");
                }
                GetTree().Paused = false;
                Godot.Engine.TimeScale = 1.0;
                TimeService.Instance.Reset();
                Logger2.Info(_failedCount == 0 ? "EnemyAITest: PASS" : $"EnemyAITest: FAIL ({_failedCount})");
                GetTree().Quit(_failedCount == 0 ? 0 : 1);
            }
        }

        private void Check(string label, bool condition)
        {
            Logger2.Info($"EnemyAITest: [{(condition ? "PASS" : "FAIL")}] {label}");
            if (!condition) _failedCount++;
        }

        private async Task PhysicsFrames(int count)
        {
            for (int i = 0; i < count; i++)
                await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        }

        private static float GetStat(CharacterEntity entity, string statId)
        {
            var def = StatDefDataLoader.Instance.GetStatDefById(statId);
            return def != null ? entity.GetStatContainer().Get(def) : -1f;
        }

        #region 测试小节

        private Task A0_ConfigParsing()
        {
            Logger2.Info("EnemyAITest: -- section A0 配置解析 --");

            var knight = WorkshopLoader.GetEnemy("enemy_knight");
            Check("A0 近战配置存在", knight != null);
            if (knight == null) return Task.CompletedTask;
            Check("A0 近战 Behavior 解析", knight.Behavior != null
                && knight.Behavior.AggroRange == 320f
                && knight.Behavior.AttackRange == 42f
                && knight.Behavior.AttackCooldown == 1.2f
                && knight.Behavior.PreferredRange == 0f);
            Check("A0 近战 Abilities 解析", knight.Abilities.Count == 1 && knight.Abilities[0] == "EnemyMeleeStrike");

            var karasu = WorkshopLoader.GetEnemy("enemy_karasu");
            Check("A0 远程配置存在", karasu != null);
            if (karasu != null)
            {
                Check("A0 远程 Behavior 解析", karasu.Behavior != null
                    && karasu.Behavior.PreferredRange == 250f
                    && karasu.Behavior.AttackCooldown == 2f);
                Check("A0 远程 Abilities 解析", karasu.Abilities.Count == 1 && karasu.Abilities[0] == "EnemyBolt");
            }

            var elite = WorkshopLoader.GetEnemy("enemy_yamabushi");
            Check("A0 精英配置存在", elite != null);
            if (elite != null)
                Check("A0 精英双技能解析", elite.Abilities.Count == 2
                    && elite.Abilities[0] == "EnemyEliteStrike"
                    && elite.Abilities[1] == "EnemyEliteFrenzy");

            var legacy = WorkshopLoader.GetEnemy("karasu_tengu");
            Check("A0 旧数据兼容(无 Behavior 段)", legacy == null || legacy.Behavior == null);
            return Task.CompletedTask;
        }

        private async Task A1_SpawnAssembly()
        {
            Logger2.Info("EnemyAITest: -- section A1 生成装配 --");
            var cfg = WorkshopLoader.GetEnemy("enemy_knight");
            Check("A1 配置就绪", cfg != null);
            if (cfg == null) return;

            var enemy = EnemyFactory.CreateEnemy(cfg);
            Check("A1 工厂生成", enemy != null);
            if (enemy == null) return;
            AddChild(enemy);
            enemy.Position = new Vector2(300, 0);
            await PhysicsFrames(2);

            Check("A1 阵营为 Enemy", enemy.Faction == FactionType.Enemy);
            Check("A1 血量装配", GetStat(enemy, StatDefDataLoader.CurrentHealth) == 40f);
            Check("A1 移速装配", GetStat(enemy, StatDefDataLoader.MoveSpeed) == 80f);
            Check("A1 技能系统初始化", enemy.SkillSystem != null);
            Check("A1 学会主攻技能", enemy.SkillSystem.GetSkill("EnemyMeleeStrike") != null);
            Check("A1 投射物发射器挂载", enemy.GetComponent<ProjectileSpawnerComponent>() != null);
            Check("A1 AI 组件挂载", enemy.GetComponent<EnemyAIComponent>() != null);

            var sprite = enemy.GetNodeOrNull<AnimatedSprite2D>("AnimatedSprite2D");
            Check("A1 帧资源加载(五动画契约)", sprite != null
                && sprite.SpriteFrames.HasAnimation("idle")
                && sprite.SpriteFrames.HasAnimation("walk")
                && sprite.SpriteFrames.HasAnimation("attack1")
                && sprite.SpriteFrames.HasAnimation("hurt")
                && sprite.SpriteFrames.HasAnimation("dead"));

            // 泄漏修复:不释放会残留到后续小节,AI 会持续追打各节玩家,污染伤害断言
            enemy.QueueFree();
            await PhysicsFrames(3);
        }

        private async Task A2_Chase()
        {
            Logger2.Info("EnemyAITest: -- section A2 追击 --");
            var player = PlayerFactory.CreatePlayer(new PlayerConfig
            {
                Id = "A2Player", Name = "A2Player",
                Stats = new Dictionary<string, float>
                {
                    [StatDefDataLoader.MaxHealth] = 200f,
                    [StatDefDataLoader.MoveSpeed] = 0f
                }
            });
            if (player == null) { Check("A2 玩家生成", false); return; }
            AddChild(player);
            player.Position = Vector2.Zero;

            var enemy = EnemyFactory.CreateEnemy(WorkshopLoader.GetEnemy("enemy_knight"));
            if (enemy == null) { Check("A2 敌人生成", false); player.QueueFree(); return; }
            AddChild(enemy);
            enemy.Position = new Vector2(300, 0); // aggro 320 内
            await PhysicsFrames(2);

            float before = enemy.GlobalPosition.DistanceTo(player.GlobalPosition);
            await PhysicsFrames(240); // 4s,移速 80 → 走完 ~266px 到停驻距离
            float after = enemy.GlobalPosition.DistanceTo(player.GlobalPosition);
            Check("A2 追击使距离缩短", after < before - 80f);
            Check("A2 停在攻击距离内不再贴脸", after <= 42f + 20f);

            player.QueueFree();
            enemy.QueueFree();
            await PhysicsFrames(3);
        }

        private async Task A3_MeleeAttack()
        {
            Logger2.Info("EnemyAITest: -- section A3 近战攻击 --");
            var player = PlayerFactory.CreatePlayer(new PlayerConfig
            {
                Id = "A3Player", Name = "A3Player",
                Stats = new Dictionary<string, float>
                {
                    [StatDefDataLoader.MaxHealth] = 200f,
                    [StatDefDataLoader.MoveSpeed] = 0f
                }
            });
            if (player == null) { Check("A3 玩家生成", false); return; }
            AddChild(player);
            player.Position = Vector2.Zero;

            var enemy = EnemyFactory.CreateEnemy(WorkshopLoader.GetEnemy("enemy_knight"));
            if (enemy == null) { Check("A3 敌人生成", false); player.QueueFree(); return; }
            AddChild(enemy);
            enemy.Position = new Vector2(60, 0);
            await PhysicsFrames(2);

            string pid = player.EntityId;
            int hits = 0;
            Action<DamageEvent> onDamage = e => { if (e.TargetEntityId == pid) hits++; };
            DamageService.DamageEvents.Subscribe(onDamage);
            try
            {
                await PhysicsFrames(150); // 冷却 1.2s 内至少一次攻击
                Check("A3 玩家受到近战伤害", hits >= 1);
                Check("A3 玩家血量下降", GetStat(player, StatDefDataLoader.CurrentHealth) < 200f);
            }
            finally
            {
                DamageService.DamageEvents.Unsubscribe(onDamage);
            }

            player.QueueFree();
            enemy.QueueFree();
            await PhysicsFrames(3);
        }

        private async Task A4_RangedBehavior()
        {
            Logger2.Info("EnemyAITest: -- section A4 远程行为 --");
            var player = PlayerFactory.CreatePlayer(new PlayerConfig
            {
                Id = "A4Player", Name = "A4Player",
                Stats = new Dictionary<string, float>
                {
                    [StatDefDataLoader.MaxHealth] = 200f,
                    [StatDefDataLoader.MoveSpeed] = 0f
                }
            });
            if (player == null) { Check("A4 玩家生成", false); return; }
            AddChild(player);
            player.Position = Vector2.Zero;

            var enemy = EnemyFactory.CreateEnemy(WorkshopLoader.GetEnemy("enemy_karasu"));
            if (enemy == null) { Check("A4 敌人生成", false); player.QueueFree(); return; }
            AddChild(enemy);
            enemy.Position = new Vector2(280, 0);
            await PhysicsFrames(2);

            string pid = player.EntityId;
            int hits = 0;
            Action<DamageEvent> onDamage = e => { if (e.TargetEntityId == pid) hits++; };
            DamageService.DamageEvents.Subscribe(onDamage);
            try
            {
                await PhysicsFrames(180); // 冷却 2s → ≥2 发鸦羽弹
                float dist = enemy.GlobalPosition.DistanceTo(player.GlobalPosition);
                Check("A4 保持交战距离(210~320)", dist > 180f && dist < 320f);
                Check("A4 玩家受到鸦羽弹伤害", hits >= 1);
            }
            finally
            {
                DamageService.DamageEvents.Unsubscribe(onDamage);
            }

            player.QueueFree();
            enemy.QueueFree();
            await PhysicsFrames(3);
        }

        /// <summary>A4b 精英:双技能装配 + 自体增益(凶化)生效与到期还原</summary>
        private async Task A4b_EliteFrenzy()
        {
            Logger2.Info("EnemyAITest: -- section A4b 精英增益 --");
            var enemy = EnemyFactory.CreateEnemy(WorkshopLoader.GetEnemy("enemy_yamabushi"));
            Check("A4b 精英生成", enemy != null);
            if (enemy == null) return;
            AddChild(enemy);
            enemy.Position = new Vector2(300, 0);
            await PhysicsFrames(2);

            Check("A4b 学会双技能", enemy.SkillSystem.GetSkill("EnemyEliteStrike") != null
                && enemy.SkillSystem.GetSkill("EnemyEliteFrenzy") != null);

            float before = GetStat(enemy, "attack_speed");
            var r = enemy.SkillSystem.RequestCast(new SkillCastRequest("EnemyEliteFrenzy"));
            await PhysicsFrames(3);
            float during = GetStat(enemy, "attack_speed");
            Check("A4b 增益生效(attack_speed 提升)", r == CastResult.Success && during > before);

            await PhysicsFrames(200); // 3.3s > 3s 持续
            float after = GetStat(enemy, "attack_speed");
            Check("A4b 增益到期还原", Math.Abs(after - before) < 0.01f);

            enemy.QueueFree();
            await PhysicsFrames(3);
        }

        private async Task A5_FactionFilter()
        {
            Logger2.Info("EnemyAITest: -- section A5 阵营过滤 --");
            var player = PlayerFactory.CreatePlayer(new PlayerConfig
            {
                Id = "A5Player", Name = "A5Player",
                Stats = new Dictionary<string, float>
                {
                    [StatDefDataLoader.MaxHealth] = 200f,
                    [StatDefDataLoader.MoveSpeed] = 0f
                }
            });
            if (player == null) { Check("A5 玩家生成", false); return; }
            AddChild(player);
            player.Position = Vector2.Zero;

            // 鸦天狗(280,0) 朝玩家放弹;路线上有友军骑士(140,0),敌弹必须掠过不命中
            var karasuCfg = WorkshopLoader.GetEnemy("enemy_karasu");
            var allyCfg = WorkshopLoader.GetEnemy("enemy_knight");
            var karasu = EnemyFactory.CreateEnemy(karasuCfg);
            var ally = EnemyFactory.CreateEnemy(allyCfg);
            Check("A5 敌人生成", karasu != null && ally != null);
            if (karasu == null || ally == null) { player.QueueFree(); return; }

            AddChild(ally);
            ally.Position = new Vector2(140, 0);
            // 友军作为静态路障:禁用其 AI,否则会自己追击玩家离开 140px 卡点位,
            // 火球抛物线与敌弹路线的几何前提(友军固定在弹道上)失效
            ally.GetComponent<EnemyAIComponent>()?.Disable();
            AddChild(karasu);
            karasu.Position = new Vector2(280, 0);
            await PhysicsFrames(2);

            float allyHp = GetStat(ally, StatDefDataLoader.CurrentHealth);
            await PhysicsFrames(150); // ~2.5s,覆盖一个鸦羽弹冷却周期(2s),敌弹应掠过友军

            float allyHpAfter = GetStat(ally, StatDefDataLoader.CurrentHealth);
            Check("A5 敌弹不误伤友军", Math.Abs(allyHpAfter - allyHp) < 0.01f);

            // 玩家火球:直线射 280px 处的鸦天狗会因重力下坠提前落地,
            // 改为向上补偿的抛物线弹道(速度 420、GravityScale 0.5、默认重力 980:
            // 280px 射程需 ~154px 向上补偿才能越过 140px 处的友军骑士命中鸦天狗)
            float karasuHpBefore = GetStat(karasu, StatDefDataLoader.CurrentHealth);
            var r = player.SkillSystem.RequestCast(new SkillCastRequest("FireBallSkill",
                direction: new Vector2(280f, -154f).Normalized()));
            await PhysicsFrames(120);
            // 火球可能直接击杀鸦天狗,节点被释放视为已命中,避免对已释放对象读血量抛异常
            bool karasuHit = !GodotObject.IsInstanceValid(karasu)
                || GetStat(karasu, StatDefDataLoader.CurrentHealth) < karasuHpBefore;
            float allyHpAfterCast = GetStat(ally, StatDefDataLoader.CurrentHealth);
            Check("A5 玩家投射物命中敌方目标", r == CastResult.Success
                && karasuHit);
            Check("A5 同阵营友军未受击", allyHpAfterCast >= allyHpAfter);

            // 火球暴击可能直接击杀鸦天狗,死亡延迟销毁会在等待期间释放节点:
            // 释放前校验,避免对已释放对象 QueueFree 抛 ObjectDisposedException
            foreach (Node n in new Node[] { player, ally, karasu })
                if (GodotObject.IsInstanceValid(n)) n.QueueFree();
            await PhysicsFrames(3);
        }

        private async Task A6_DeathFlow()
        {
            Logger2.Info("EnemyAITest: -- section A6 死亡流程 --");
            var cfg = WorkshopLoader.GetEnemy("enemy_knight");
            var enemy = EnemyFactory.CreateEnemy(cfg);
            if (enemy == null) { Check("A6 敌人生成", false); return; }
            AddChild(enemy);
            enemy.Position = new Vector2(300, 0);
            await PhysicsFrames(2);

            string id = enemy.EntityId;
            int deaths = 0;
            Action<DeathEvent> onDeath = e => { if (e.VictimEntityId == id) deaths++; };
            DamageService.DeathEvents.Subscribe(onDeath);
            try
            {
                DamageService.Instance.ApplyDamage(enemy, new DamageInfo(999f, "Physical"));
                Check("A6 DeathEvent 恰一次", deaths == 1);
                // 轮询实体移除:移除时延由 dead 动画长度驱动,固定帧数会随美术变化失配
                bool removed = EntityService.Instance.FindById(id) == null;
                for (int i = 0; i < 180 && !removed; i++)
                {
                    await PhysicsFrames(1);
                    removed = EntityService.Instance.FindById(id) == null;
                }
                Check("A6 实体已移除", removed);
            }
            finally
            {
                DamageService.DeathEvents.Unsubscribe(onDeath);
            }
        }

        #endregion

        #region A7/A8 波次与局边界

        private async Task A7_WaveProgression()
        {
            Logger2.Info("EnemyAITest: -- section A7 波次推进 --");
            var data = new Scenes.WaveData();
            data.Waves.Add(new Scenes.WaveEntry { EnemyId = "enemy_knight", Count = 1, SpawnInterval = 0.2f, WaveDelay = 0.5f });
            data.Waves.Add(new Scenes.WaveEntry { EnemyId = "enemy_knight", Count = 1, SpawnInterval = 0.2f, WaveDelay = 0.5f });

            var spawner = new Scenes.WaveSpawner { Name = "TestWaveSpawner", Data = data };
            var marker = new Marker2D { Name = "SpawnPoint1", Position = new Vector2(400, 0) };
            spawner.AddChild(marker);
            AddChild(spawner);
            await PhysicsFrames(2);

            int started = 0, cleared = 0, allCleared = 0;
            spawner.WaveStarted += _ => started++;
            spawner.WaveCleared += _ => cleared++;
            spawner.AllWavesCleared += () => allCleared++;

            spawner.Start();
            await PhysicsFrames(10);
            Check("A7 第一波开始", started == 1);
            Check("A7 敌人已入场", EntityService.Instance.AllInRange(FactionType.Enemy, new Vector2(400, 0), 100f).Count == 1);

            await KillEnemiesNear(new Vector2(400, 0));
            await PhysicsFrames(40); // 波间延迟 0.5s ≈ 30 帧
            Check("A7 第一波清空事件", cleared == 1);
            Check("A7 第二波开始", started == 2);

            await KillEnemiesNear(new Vector2(400, 0));
            await PhysicsFrames(20);
            Check("A7 全部波次完成", allCleared == 1 && cleared == 2);
        }

        private async Task KillEnemiesNear(Vector2 center)
        {
            foreach (var enemy in EntityService.Instance.AllInRange(FactionType.Enemy, center, 500f))
                DamageService.Instance.ApplyDamage(enemy, new DamageInfo(999f, "Physical"));
            await PhysicsFrames(5);
        }

        private async Task A8_RoundBoundary()
        {
            Logger2.Info("EnemyAITest: -- section A8 局边界 --");
            for (int i = 0; i < 120 && EntityService.Instance.Count != 0; i++)
                await PhysicsFrames(1);
            Check("A8 清场完成", EntityService.Instance.Count == 0);
            GameRoot.I.Reset();
            await A1_SpawnAssembly(); // 第二轮生成装配同样通过
        }

        #endregion
    }
}
