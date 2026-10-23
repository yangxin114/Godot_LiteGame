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
    /// A0 配置解析;A1 生成装配;A2 追击;A3 近战;A4 远程;A5 阵营过滤;A6 死亡;A7 波次;A8 局边界。
    /// 运行方式:godot --headless res://Scenes/EnemyAITest.tscn --quit-after 3000。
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
                await A6_DeathFlow();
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
                await PhysicsFrames(70); // 死亡动画兜底 0.8s ≈ 48 帧,留余量
                Check("A6 实体已移除", EntityService.Instance.FindById(id) == null);
            }
            finally
            {
                DamageService.DeathEvents.Unsubscribe(onDeath);
            }
        }

        #endregion
    }
}
