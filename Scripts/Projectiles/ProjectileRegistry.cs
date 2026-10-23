using System.Collections.Generic;

namespace Projectiles
{
    /// <summary>
    /// 投射物注册表:内置投射物定义,技能系统经 ProjectileId 对接
    /// 内置投射物 BaseDamage/ExplosionDamage 均为 0,伤害完全由技能载荷驱动
    /// </summary>
    public static class ProjectileRegistry
    {
        private static readonly Dictionary<string, ProjectileData> _builtins = new();
        private static bool _initialized = false;

        /// <summary>获取内置投射物数据(不存在返回 null)</summary>
        public static ProjectileData Get(string projectileId)
        {
            EnsureInitialized();
            return _builtins.TryGetValue(projectileId, out var data) ? data : null;
        }

        /// <summary>是否包含指定投射物</summary>
        public static bool Contains(string projectileId)
        {
            EnsureInitialized();
            return _builtins.ContainsKey(projectileId);
        }

        private static void EnsureInitialized()
        {
            if (_initialized) return;
            _initialized = true;

            // 沿用原演示数值(面积/速度/生存期);伤害归零由技能载荷结算
            _builtins["fireball"] = new ProjectileData
            {
                ProjectileId = "fireball",
                Name = "火球",
                Description = "内置火球投射物(伤害由技能载荷驱动)",
                PrefabPath = "res://Prefabs/Projectiles/Fireball.tscn",
                Type = ProjectileType.Normal,
                Rarity = ProjectileRarity.Rare,
                InitialSpeed = 400f,
                MaxSpeed = 600f,
                GravityScale = 0.5f,
                // 火球无空气阻力(默认 0.1 会在 420px/s 下迅速衰减为垂直坠落),只保留抛物线重力
                DragCoefficient = 0f,
                MaxLifetime = 3.0f,
                Trajectory = TrajectoryType.Parabolic,
                ArcHeight = 100f,
                Pattern = SpawnPattern.Single,
                CollisionRadius = 15f,
                BaseDamage = 0f,
                DamageType = DamageType.Fire,
                HasExplosion = true,
                ExplosionDelay = 0f,
                ExplosionRadius = 80f,
                ExplosionDamage = 0f,
                KnockbackForce = 200f
            };

            // 敌方占位弹幕:直线无重力,伤害由技能载荷结算
            _builtins["enemy_bolt"] = new ProjectileData
            {
                ProjectileId = "enemy_bolt",
                Name = "鸦羽弹",
                Description = "敌方占位弹幕(伤害由技能载荷驱动)",
                PrefabPath = "res://Prefabs/Projectiles/EnemyBolt.tscn",
                Type = ProjectileType.Normal,
                Rarity = ProjectileRarity.Common,
                InitialSpeed = 300f,
                MaxSpeed = 320f,
                GravityScale = 0f,
                DragCoefficient = 0f,
                MaxLifetime = 2.5f,
                Trajectory = TrajectoryType.Linear,
                Pattern = SpawnPattern.Single,
                CollisionRadius = 12f,
                BaseDamage = 0f,
                DamageType = DamageType.Magical,
                HasExplosion = false,
                KnockbackForce = 80f
            };
        }
    }
}
