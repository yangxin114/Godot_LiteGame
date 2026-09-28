using Godot;
using Logs;
using Numerical;
using Core;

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
            if (!Core.RandomService.Instance.Roll(def.TriggerChance))
                return false;
            return EvalCondition(def, owner);
        }

        private static bool EvalCondition(SkillData def, ISkillOwner owner)
        {
            switch (def.ConditionType)
            {
                case "HealthBelow":
                case "HealthAbove":
                {
                    var container = owner.GetStatContainer();
                    if (container == null) return false;
                    var cur = Stat(container, StatDefDataLoader.CurrentHealth);
                    var max = Stat(container, StatDefDataLoader.MaxHealth);
                    if (max <= 0f) return false;
                    bool below = def.ConditionType == "HealthBelow";
                    // HealthAbove 需显式阈值(默认 0 会恒真,视为配置错误 fail-closed)
                    if (!below && def.ConditionValue <= 0f) return false;
                    return below
                        ? cur <= max * def.ConditionValue
                        : cur >= max * def.ConditionValue;
                }
                case "None":
                    return true; // 无条件:事件命中即触发
                default:
                    Logger2.Warn($"TriggerEvaluator: unsupported condition {def.ConditionType}, failed closed");
                    return false;
            }
        }

        private static float Stat(StatContainer container, string defId)
        {
            var def = StatDefDataLoader.Instance.GetStatDefById(defId);
            return def == null ? 0f : container.Get(def);
        }
    }
}
