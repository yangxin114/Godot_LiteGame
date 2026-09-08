using System;
using System.Collections.Generic;
using Godot;
using Logs;
using Numerical;
using Characters;

namespace Customization
{
    /// <summary>
    /// CharacterFactoryDemo:数据与实体底座的可视化验收。
    /// 生成全部内置玩家(第一排,仅第一个可用 WASD 控制)与敌人(第二排),
    /// 并打印每个实例的属性基础值,验证 Stats 写入 StatContainer。
    /// </summary>
    public partial class CharacterFactoryDemo : Node2D
    {
        private Player _controllablePlayer;

        public override void _Ready()
        {
            WorkshopLoader.LoadAll();
            SpawnPlayers();
            SpawnEnemies();
            Logger2.Info("CharacterFactoryDemo: ready, use WASD to move the first player");
        }

        private void SpawnPlayers()
        {
            float x = -500f;
            foreach (var cfg in WorkshopLoader.AllPlayers())
            {
                var player = PlayerFactory.CreatePlayer(cfg);
                if (player == null) continue;

                // 仅第一个玩家响应输入,其余只做展示
                if (_controllablePlayer == null)
                {
                    _controllablePlayer = player;
                }
                else
                {
                    player.Ready += () => player.InputComponent.InputEnabled = false;
                }

                AddChild(player);
                player.Position = new Vector2(x, 200f);
                x += 260f;
                LogStats(player.GetStatContainer(), player.Name);
            }
        }

        private void SpawnEnemies()
        {
            float x = -500f;
            foreach (var cfg in WorkshopLoader.AllEnemies())
            {
                var enemy = EnemyFactory.CreateEnemy(cfg);
                if (enemy == null) continue;
                AddChild(enemy);
                enemy.Position = new Vector2(x, 500f);
                x += 260f;
                LogStats(enemy.GetStatContainer(), enemy.Name);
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
