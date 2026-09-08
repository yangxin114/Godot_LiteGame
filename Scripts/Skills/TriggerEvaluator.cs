using Godot;
using Numerical;

namespace Skills
{
    /// <summary>触发器解析:事件名 + 概率 + 声明式条件(纯声明式,无脚本钩子)</summary>
    public static class TriggerEvaluator
    {
        /// <summary>评估技能是否应在某事件触发</summary>
        public static bool Roll(SkillData def, string eventName, ISkillOwner owner)
        {
            if (def == null || owner == null) return false;
            if (string.IsNullOrEmpty(def.TriggerType) || def.TriggerType != eventName)
                return false;
            if (def.TriggerChance < 1f && GD.Randf() > def.TriggerChance)
                return false;
            return EvalCondition(def, owner);
        }

        private static bool EvalCondition(SkillData def, ISkillOwner owner)
        {
            switch (def.ConditionType)
            {
                case "HealthBelow":
                {
                    var container = owner.GetStatContainer();
                    var cur = Stat(container, StatDefDataLoader.CurrentHealth);
                    var max = Stat(container, StatDefDataLoader.MaxHealth);
                    if (max <= 0f) return false;
                    return cur <= max * def.ConditionValue;
                }
                case "HealthAbove":
                {
                    var container = owner.GetStatContainer();
                    var cur = Stat(container, StatDefDataLoader.CurrentHealth);
                    var max = Stat(container, StatDefDataLoader.MaxHealth);
                    if (max <= 0f) return false;
                    return cur >= max * def.ConditionValue;
                }
                default:
                    return true; // None 及其它条件后续批次
            }
        }

        private static float Stat(StatContainer container, string defId)
        {
            var def = StatDefDataLoader.Instance.GetStatDefById(defId);
            return def == null ? 0f : container.Get(def);
        }
    }
}
