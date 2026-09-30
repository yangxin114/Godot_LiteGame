using Combat;
using Logs;

namespace Skills
{
    /// <summary>DamageEffect:对目标结算一次伤害(数值解析 → DamageCalculator → DamageService)</summary>
    public class DamageEffect : ISkillEffect
    {
        public void Apply(SkillEffectContext ctx)
        {
            if (ctx.Target is not IDamageable damageable)
            {
                Logger2.Error("DamageEffect: target is not damageable, skill {0}", ctx.Instance?.SkillId ?? "?");
                return;
            }
            float baseAmount = ctx.Config.BaseValue + ctx.Config.PerLevelValue * (ctx.Instance.Level - 1);
            string damageTypeId = string.IsNullOrEmpty(ctx.Config.DamageTypeId)
                ? ctx.Instance.Def.DamageTypeId
                : ctx.Config.DamageTypeId;
            var info = DamageCalculator.Calculate(baseAmount, damageTypeId, ctx.Owner, ctx.Owner, ctx.Instance.SkillId);
            var result = DamageService.Instance.ApplyDamage(damageable, info);
            if (result == DamageResult.InvalidTarget)
                Logger2.Error("DamageEffect: invalid target for skill {0}", ctx.Instance.SkillId);
        }
    }
}
