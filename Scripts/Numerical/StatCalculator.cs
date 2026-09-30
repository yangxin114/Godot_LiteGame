using Godot;
using System;

namespace Numerical
{
    /// <summary>
    /// StatCalculator 是整个系统
    /// 唯一允许“做数学计算”的地方
    ///
    /// ⚠️ 非常重要：
    /// 所有数值问题都只能改这里
    ///
    /// 职责分离：
    /// - Compute      返回计算值，不写任何缓存
    /// - RefreshCache 更新无条件基础缓存（FinalValue / Dirty）
    ///
    /// 管线（顺序固定）：
    /// Base → Flat 池(Σ) → Increased 池(1+Σ, 空池 ×1) → More 逐乘 → Override(无视前置)
    /// → Modifier Clamp(钳到 0 与 Value 之间) → StatDef 最终 Clamp
    /// </summary>
    public static class StatCalculator
    {
        /// <summary>
        /// 计算当前值。
        /// ctx == null 表示无条件基础值；ctx != null 时叠加匹配上下文标签的条件 Modifier。
        /// 复用排序缓存，跳过无效 / 过期项，不产生托管分配。
        /// </summary>
        public static float Compute(StatInstance stat, StatContext ctx)
        {
            float flatSum = 0f;
            float increasedSum = 0f;
            float moreProduct = 1f;
            bool hasOverride = false;
            float overrideValue = 0f;
            bool hasClampMod = false;
            float clampModValue = 0f;

            foreach (var mod in stat.Sorted)
            {
                if (mod == null || mod.Def == null || mod.IsExpired())
                    continue;

                if (mod.Def.UseContext)
                {
                    if (ctx == null || ctx.Tags == null || !ctx.Tags.Contains(mod.Def.RequiredTag))
                        continue;
                }

                float modValue = mod.ResolveValue(null);
                switch (mod.Def.Operation)
                {
                    case ModifierOp.Flat:
                        flatSum += modValue;
                        break;

                    case ModifierOp.Increased:
                        increasedSum += modValue;
                        break;

                    case ModifierOp.More:
                        moreProduct *= modValue;
                        break;

                    case ModifierOp.Override:
                        // 排序缓存内最后一个 Override 生效(高优先级后处理者最终生效)
                        hasOverride = true;
                        overrideValue = modValue;
                        break;

                    case ModifierOp.Clamp:
                        // 单一 Value 语义:钳到 0 与 Value 之间(正值钳上限,负值钳下限)
                        hasClampMod = true;
                        clampModValue = modValue;
                        break;

                    default:
                        throw new InvalidOperationException(
                            $"StatCalculator: unknown modifier operation {mod.Def.Operation}");
                }
            }

            float value;
            if (hasOverride)
            {
                value = overrideValue;
            }
            else
            {
                value = (stat.BaseValue + flatSum) * (1f + increasedSum) * moreProduct;
            }

            if (hasClampMod)
            {
                // 先 min 后 max:下界 = min(0, V),上界 = max(0, V)
                value = Mathf.Clamp(value, Mathf.Min(0f, clampModValue), Mathf.Max(0f, clampModValue));
            }

            if (stat.Def.ClampEnabled)
            {
                value = Mathf.Clamp(
                    value,
                    stat.Def.MinValue,
                    stat.Def.MaxValue
                );
            }

            return value;
        }

        /// <summary>
        /// 更新无条件基础缓存（FinalValue / Dirty）。
        /// 返回更新前的缓存值，供 ValueChanged 比较。
        /// </summary>
        public static float RefreshCache(StatInstance stat)
        {
            float old = stat.FinalValue;
            stat.FinalValue = Compute(stat, null);
            stat.Dirty = false;
            return old;
        }
    }


}
