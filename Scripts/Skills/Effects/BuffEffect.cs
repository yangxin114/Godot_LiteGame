using System;
using Combat;
using Logs;

namespace Skills
{
    /// <summary>
    /// BuffEffect:把效果配置转为限时 StatModifier 状态(经 StatusService 管理到期还原)。
    /// UsePercent=true → Increased 加算池;false → Flat 基础加算。
    /// </summary>
    public class BuffEffect : ISkillEffect
    {
        public void Apply(SkillEffectContext ctx)
        {
            if (ctx.Target is not IDamageable target)
            {
                Logger2.Error("BuffEffect: target is not damageable, skill {0}", ctx.Instance?.SkillId ?? "?");
                return;
            }
            var def = new StatusEffectData
            {
                EffectId = $"{ctx.Instance.SkillId}_{ctx.Config.StatId}",
                EffectName = ctx.Config.StatId,
                EffectType = StatusEffectType.StatModifier,
                Power = ctx.Config.BaseValue + ctx.Config.PerLevelValue * (ctx.Instance.Level - 1),
                Duration = ctx.Config.Duration,
                MaxStacks = Math.Max(1, ctx.Config.MaxStacks),
                TickInterval = 0f,
                StatId = ctx.Config.StatId,
                UsePercent = ctx.Config.UsePercent
            };
            StatusService.Instance.Apply(target, def, ctx.Owner);
        }
    }
}
