using System;
using Components;
using Entities;
using Godot;
using Logs;
using Projectiles;

namespace Skills
{
    /// <summary>投射物投放:经施法者实体的 ProjectileSpawnerComponent 发射载荷投射物</summary>
    public class ProjectileDelivery : ISkillDelivery
    {
        public bool Deliver(SkillCastContext ctx)
        {
            var spawner = GetSpawner(ctx.Owner);
            if (spawner == null)
            {
                Logger2.Error("ProjectileDelivery: caster has no ProjectileSpawnerComponent, skill {0}",
                    ctx.Instance?.SkillId ?? "?");
                return false;
            }

            var data = ProjectileRegistry.Get(ctx.Instance.Def.ProjectileId);
            if (data == null)
            {
                Logger2.Error("ProjectileDelivery: projectile {0} not in registry, skill {1}",
                    ctx.Instance.Def.ProjectileId, ctx.Instance.SkillId);
                return false;
            }

            // 速度覆盖:技能定义的速度优先于注册表默认
            var spawnData = data;
            if (ctx.Instance.Def.ProjectileSpeed > 0f &&
                Math.Abs(ctx.Instance.Def.ProjectileSpeed - data.InitialSpeed) > 0.01f)
            {
                spawnData = (ProjectileData)data.Duplicate();
                spawnData.InitialSpeed = ctx.Instance.Def.ProjectileSpeed;
            }

            // 载荷:命中时由技能执行器结算效果列表
            var payload = new ProjectilePayload
            {
                SkillId = ctx.Instance.SkillId,
                Damage = ctx.ResolvedDamage,
                DamageTypeId = ctx.Instance.Def.DamageTypeId,
                Instance = ctx.Instance,
                Owner = ctx.Owner
            };

            Vector2? direction = ctx.Direction != Vector2.Zero ? ctx.Direction : (Vector2?)null;
            Vector2? targetPos = ctx.TargetPosition != default ? ctx.TargetPosition : (Vector2?)null;

            int count = Math.Max(1, ctx.Instance.Def.ProjectileCount);
            if (count == 1)
            {
                return spawner.SpawnProjectile(spawnData, targetPos, direction, payload);
            }

            // 多发:垂直散布偏移(以目标点/朝向前方为基准线)
            var baseDir = direction ?? Vector2.Right;
            var ownerPos = ctx.Owner?.GetNode2D()?.GlobalPosition ?? Vector2.Zero;
            var aimPos = targetPos ?? ownerPos + baseDir * 200f;
            var perp = new Vector2(-baseDir.Y, baseDir.X);

            bool ok = true;
            for (int i = 0; i < count; i++)
            {
                var offset = perp * (i - (count - 1) / 2f) * data.CollisionRadius * 2f;
                ok &= spawner.SpawnProjectile(spawnData, aimPos + offset, direction, payload);
            }
            return ok;
        }

        private static ProjectileSpawnerComponent GetSpawner(ISkillOwner owner)
        {
            var node = owner?.GetNode2D();
            return (node as CharacterEntity)?.GetComponent<ProjectileSpawnerComponent>();
        }
    }
}
