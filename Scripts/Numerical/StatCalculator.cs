using Godot;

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
            float value = stat.BaseValue;

            foreach (var mod in stat.Sorted)
            {
                if (mod == null || mod.Def == null || mod.IsExpired())
                    continue;

                if (mod.Def.UseContext)
                {
                    if (ctx == null || ctx.Tags == null || !ctx.Tags.Contains(mod.Def.RequiredTag))
                        continue;
                }

                value = ApplyOp(mod.Def.Operation, mod.ResolveValue(null), value);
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

        private static float ApplyOp(ModifierOp op, float modValue, float value)
        {
            switch (op)
            {
                case ModifierOp.Flat:
                    return value + modValue;

                case ModifierOp.Increased:
                    return value * (1f + modValue);

                case ModifierOp.More:
                    return value * modValue;

                case ModifierOp.Override:
                    return modValue;

                // 未实现运算：StatContainer.AddModifier 已在入口拒绝并报错，此处防御性跳过
                case ModifierOp.Clamp:
                default:
                    return value;
            }
        }
    }


}
