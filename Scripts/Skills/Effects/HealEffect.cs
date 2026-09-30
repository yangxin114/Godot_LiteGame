using Combat;
using Logs;

namespace Skills
{
    /// <summary>HealEffect:对目标治疗(经 DamageService.Heal 钳到 max_health)</summary>
    public class HealEffect : ISkillEffect
    {
        public void Apply(SkillEffectContext ctx)
        {
            if (ctx.Target is not IDamageable target)
            {
                Logger2.Error("HealEffect: target is not damageable, skill {0}", ctx.Instance?.SkillId ?? "?");
                return;
            }
            float amount = ctx.Config.BaseValue + ctx.Config.PerLevelValue * (ctx.Instance.Level - 1);
            DamageService.Instance.Heal(target, amount, ctx.Owner);
        }
    }
}
