using System;
using Core;
using Numerical;
using Skills;

namespace Combat
{
    /// <summary>
    /// DamageCalculator:伤害计算内核(纯静态)。
    /// 方差 ±0.1(RandomService 采样);暴击按攻击方 critical_chance/critical_damage;
    /// 返回最终 DamageInfo,由 DamageService 唯一结算。
    /// </summary>
    public static class DamageCalculator
    {
        /// <summary>计算最终伤害(amount 经方差/暴击修正;attacker 提供属性,source 写入事件来源)</summary>
        public static DamageInfo Calculate(float baseAmount, string damageTypeId,
            ISkillOwner attacker, ISkillOwner source, string skillId)
        {
            float amount = Math.Max(0f, baseAmount);
            bool isCrit = false;
            var container = attacker?.GetStatContainer();
            if (container != null)
            {
                float variance = RandomService.Instance.Range(-0.1f, 0.1f);
                amount *= 1f + variance;

                float critChance = Stat(container, StatDefDataLoader.CriticalChance);
                isCrit = RandomService.Instance.Roll(Math.Clamp(critChance, 0f, 1f));
                if (isCrit)
                {
                    float critDamage = Math.Max(1f, Stat(container, StatDefDataLoader.CriticalDamage));
                    amount *= critDamage;
                }
            }
            return new DamageInfo(Math.Max(0f, amount), damageTypeId, source, skillId, isCrit);
        }

        private static float Stat(StatContainer container, string defId)
        {
            var def = StatDefDataLoader.Instance.GetStatDefById(defId);
            return def == null ? 0f : container.Get(def);
        }
    }
}
