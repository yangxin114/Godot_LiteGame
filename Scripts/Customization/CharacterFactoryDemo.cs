using System;
using System.Collections.Generic;
using Godot;
using Logs;
using Numerical;

namespace Customization
{
    /// <summary>
    /// CharacterFactoryDemo:数据与实体底座的可视化验收。
    /// 生成全部内置玩家(第一排,仅第一个可用 WASD 控制)与敌人(第二排),
    /// 并打印每个实例的属性基础值,验证 Stats 写入 StatContainer。
    /// </summary>
    public partial class CharacterFactoryDemo : Node2D
    {
        public override void _Ready()
        {
            WorkshopLoader.LoadAll();
            int spawnedPlayers = SpawnPlayers();
            int spawnedEnemies = SpawnEnemies();
            Logger2.Info($"CharacterFactoryDemo: spawned players={spawnedPlayers}, enemies={spawnedEnemies}");
            Logger2.Info("CharacterFactoryDemo: ready, use WASD to move the first player");
        }

        private int SpawnPlayers()
        {
            float x = -500f;
            bool isFirst = true;
            int spawned = 0;
            foreach (var cfg in WorkshopLoader.AllPlayers())
            {
                var player = PlayerFactory.CreatePlayer(cfg);
                if (player == null) continue;

                // 仅第一个玩家响应输入,其余只做展示(捕获组件实例避免 null 解引用)
                if (!isFirst)
                {
                    player.Ready += () =>
                    {
                        if (player.InputComponent is { } input)
                            input.InputEnabled = false;
                    };
                }
                isFirst = false;

                AddChild(player);
                player.Position = new Vector2(x, 200f);
                x += 260f;

                var container = player.GetStatContainer();
                LogStats(container, player.Name);
                VerifyConfigured(player.Name, cfg.Stats, container);
                spawned++;
            }
            return spawned;
        }

        private int SpawnEnemies()
        {
            float x = -500f;
            int spawned = 0;
            foreach (var cfg in WorkshopLoader.AllEnemies())
            {
                var enemy = EnemyFactory.CreateEnemy(cfg);
                if (enemy == null) continue;
                AddChild(enemy);
                enemy.Position = new Vector2(x, 500f);
                x += 260f;

                var container = enemy.GetStatContainer();
                LogStats(container, enemy.Name);
                VerifyConfigured(enemy.Name, cfg.Stats, container);
                spawned++;
            }
            return spawned;
        }

        /// <summary>核对配置中每个属性都真实写入容器(缺失/为0则告警)</summary>
        private static void VerifyConfigured(string label, Dictionary<string, float> configured, StatContainer container)
        {
            foreach (var kv in configured)
            {
                var def = StatDefDataLoader.Instance.GetStatDefById(kv.Key);
                if (def == null) continue;
                float current = container.Get(def);
                if (Math.Abs(current - kv.Value) > 0.001f)
                    Logger2.Warn($"CharacterFactoryDemo: [{label}] stat {kv.Key} expected {kv.Value} but got {current}");
            }
        }

        /// <summary>打印核心与扩展属性基础值(演示 Stats 写入生效)</summary>
        private void LogStats(StatContainer container, string label)
        {
            if (container == null) return;
            float hp = TryGet(container, StatDefDataLoader.MaxHealth);
            float speed = TryGet(container, StatDefDataLoader.MoveSpeed);
            float atk = TryGet(container, StatDefDataLoader.PhysicalDamage);
            float armor = TryGet(container, StatDefDataLoader.Armor);
            Logger2.Info($"CharacterFactoryDemo: [{label}] max_health={hp}, move_speed={speed}, physical_damage={atk}, armor={armor}");
        }

        private static float TryGet(StatContainer container, string defId)
        {
            var def = StatDefDataLoader.Instance.GetStatDefById(defId);
            return def == null ? 0f : container.Get(def);
        }
    }
}
