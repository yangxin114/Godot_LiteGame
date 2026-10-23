using System.Collections.Generic;
using Combat;
using Entities;
using Godot;
using Logs;
using Numerical;

namespace Skills
{
    /// <summary>施放结果</summary>
    public enum CastResult
    {
        Success,
        NotFound,
        NotReady,
        OnCooldown,
        NoResource,
        NotTriggered,
        InvalidTarget,
        Failed
    }

    /// <summary>
    /// SkillExecutor:施放编排,唯一 Cast 入口(纯 C# 单例)。
    /// 顺序:查实例 → 状态 Ready → 冷却就绪 → 目标解析 → 资源校验 → OnCast 触发评估
    /// → 提交资源 → CastForm → Delivery → 效果 → 启动冷却 → 状态复原。
    /// 目标解析与触发评估先于资源提交,失败路径不消耗任何资源。
    /// </summary>
    public class SkillExecutor
    {
        public static SkillExecutor Instance { get; } = new();

        private SkillExecutor() { }

        public CastResult Execute(SkillManager manager, SkillCastRequest request)
        {
            if (manager == null) return CastResult.NotFound;
            var instance = manager.GetSkill(request.SkillId);
            if (instance == null) return CastResult.NotFound;
            if (instance.State != SkillState.Ready) return CastResult.NotReady;

            var def = instance.Def;
            var owner = instance.Owner;
            if (!CooldownService.Instance.IsReady(owner, def.SkillId))
            {
                Logger2.Info("SkillExecutor: skill {0} on cooldown, remaining={1}", def.SkillId, CooldownService.Instance.Remaining(owner, def.SkillId));
                return CastResult.OnCooldown;
            }

            var ctx = new SkillCastContext
            {
                Instance = instance,
                Owner = owner,
                Direction = request.Direction,
                TargetPosition = request.TargetPosition,
                TargetNode = request.TargetNode
            };
            if (!ResolveTargets(ctx)) return CastResult.InvalidTarget;

            float cost = instance.ActualManaCost;
            var container = owner.GetStatContainer();
            StatDef manaDef = null;
            if (cost > 0f)
            {
                manaDef = StatDefDataLoader.Instance.GetStatDefById(StatDefDataLoader.CurrentMana);
                if (container == null || manaDef == null || container.Get(manaDef) < cost)
                    return CastResult.NoResource;
            }

            if (!TriggerEvaluator.Roll(def, "OnCast", owner)) return CastResult.NotTriggered;

            if (cost > 0f)
                container.SetBase(manaDef, container.Get(manaDef) - cost);

            instance.State = SkillState.Casting;
            try
            {
                var form = CastFormRegistry.Create(def.CastFormType);
                if (form == null)
                {
                    Logger2.Error("SkillExecutor: cast form {0} not registered", def.CastFormType);
                    return CastResult.Failed;
                }
                var delivery = DeliveryRegistry.Create(def.DeliveryType);
                if (delivery == null)
                {
                    Logger2.Error("SkillExecutor: delivery {0} not registered", def.DeliveryType);
                    return CastResult.Failed;
                }
                form.OnCast(ctx);
                if (!delivery.Deliver(ctx))
                {
                    Logger2.Error("SkillExecutor: delivery {0} failed for skill {1}", def.DeliveryType, def.SkillId);
                    return CastResult.Failed;
                }
                CooldownService.Instance.Start(owner, def.SkillId, instance.ActualCooldown);
                return CastResult.Success;
            }
            finally
            {
                instance.State = SkillState.Ready;
            }
        }

        /// <summary>
        /// 对单个目标应用技能全部效果(投射物命中等复用的效果通道)。
        /// Effects 为空 → 回退模板 ActualDamage/ActualHealAmount。
        /// </summary>
        public void ApplyEffectsTo(SkillInstance instance, ISkillOwner owner, Node2D target, Vector2 position)
        {
            if (instance == null || owner == null || target == null) return;
            var def = instance.Def;

            if (def.Effects == null || def.Effects.Count == 0)
            {
                if (instance.ActualDamage > 0f && target is IDamageable damageable)
                {
                    var info = DamageCalculator.Calculate(instance.ActualDamage, def.DamageTypeId, owner, owner, def.SkillId);
                    DamageService.Instance.ApplyDamage(damageable, info);
                }
                if (instance.ActualHealAmount > 0f && target is IDamageable healable)
                    DamageService.Instance.Heal(healable, instance.ActualHealAmount, owner);
                return;
            }

            foreach (var config in def.Effects)
            {
                var effect = EffectRegistry.Create(config.Type);
                if (effect == null)
                {
                    Logger2.Error("SkillExecutor: effect {0} not registered", config.Type);
                    continue;
                }
                effect.Apply(new SkillEffectContext
                {
                    Instance = instance,
                    Owner = owner,
                    Target = target,
                    Position = position,
                    Config = config
                });
            }
        }

        private static bool ResolveTargets(SkillCastContext ctx)
        {
            var def = ctx.Instance.Def;
            var ownerNode = ctx.Owner.GetNode2D();
            var targets = new List<Node2D>();

            if (ctx.TargetNode != null)
            {
                if (!GodotObject.IsInstanceValid(ctx.TargetNode) || ctx.TargetNode.IsQueuedForDeletion())
                {
                    Logger2.Warn("SkillExecutor: target node invalid for skill {0}", def.SkillId);
                    return false;
                }
                targets.Add(ctx.TargetNode);
            }
            else
            {
                switch (def.TargetingType)
                {
                    case "Self":
                        if (ownerNode != null) targets.Add(ownerNode);
                        break;
                    case "Nearest":
                        targets.AddRange(QueryHostiles(FactionOf(ownerNode),
                            ownerNode?.GlobalPosition ?? Vector2.Zero,
                            def.TargetingRange > 0f ? def.TargetingRange : float.MaxValue,
                            def.MaxTargets));
                        break;
                    default: // Direction/TargetPoint:仅 Instant 投放需要目标集合,投射物由命中结算
                        if (def.DeliveryType == "Instant")
                        {
                            float radius = def.TargetingRange > 0f ? def.TargetingRange : def.CastRange;
                            Vector2 center = def.TargetingType == "TargetPoint"
                                ? ctx.TargetPosition
                                : ownerNode?.GlobalPosition ?? ctx.TargetPosition;
                            targets.AddRange(QueryHostiles(FactionOf(ownerNode), center, radius, def.MaxTargets));
                        }
                        break;
                }
            }

            if (def.RequireTarget && def.DeliveryType != "Projectile" && targets.Count == 0)
            {
                Logger2.Warn("SkillExecutor: skill {0} requires a target", def.SkillId);
                return false;
            }

            ctx.Targets = targets;
            return true;
        }

        private static FactionType FactionOf(Node2D node)
            => node is CharacterEntity ce ? ce.Faction : FactionType.Neutral;

        private static List<Node2D> QueryHostiles(FactionType faction, Vector2 center, float radius, int maxCount)
        {
            var result = new List<Node2D>();
            if (maxCount <= 0) return result;
            foreach (var hostile in FactionRelations.HostileTo(faction))
                result.AddRange(EntityService.Instance.AllInRange(hostile, center, radius));
            result.Sort((a, b) => a.GlobalPosition.DistanceTo(center).CompareTo(b.GlobalPosition.DistanceTo(center)));
            if (result.Count > maxCount) result.RemoveRange(maxCount, result.Count - maxCount);
            return result;
        }
    }
}
