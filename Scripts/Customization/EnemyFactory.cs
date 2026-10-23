using Godot;
using Logs;
using Entities;

namespace Customization
{
    /// <summary>
    /// EnemyFactory:按 EnemyConfig 生成敌人实例(壳 = Enemy.tscn)。
    /// 注入 StatBases/碰撞半径/外观后返回,由调用方 AddChild。
    /// </summary>
    public static class EnemyFactory
    {
        private const string ShellScenePath = "res://Scenes/Characters/Enemies/Enemy.tscn";

        /// <summary>从配置生成敌人节点(尚未入树,由调用方 AddChild;壳加载失败返回 null)</summary>
        public static EnemyEntity CreateEnemy(EnemyConfig cfg)
        {
            var scene = ResourceLoader.Load<PackedScene>(ShellScenePath);
            var enemy = scene?.Instantiate<EnemyEntity>();
            if (enemy == null)
            {
                Logger2.Error($"EnemyFactory: failed to load enemy shell {ShellScenePath}");
                return null;
            }

            enemy.Name = cfg.Id;
            enemy.StatBases = cfg.Stats;
            enemy.CollisionRadius = cfg.CollisionRadius;
            enemy.XpReward = cfg.XpReward;
            enemy.SpriteFramesPath = cfg.SpriteFramesPath;
            enemy.ColorHex = cfg.ColorHex;
            enemy.Faction = Entities.FactionType.Enemy;
            enemy.Behavior = cfg.Behavior;
            enemy.Abilities = cfg.Abilities ?? new System.Collections.Generic.List<string>();
            return enemy;
        }
    }
}
