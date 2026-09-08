using System;
using System.Collections.Generic;

namespace Skills
{
    /// <summary>施放形态注册表:Type 字符串 → 工厂</summary>
    public static class CastFormRegistry
    {
        private static readonly Dictionary<string, Func<ISkillCastForm>> _factories = new();
        public static void Register(string type, Func<ISkillCastForm> factory) => _factories[type] = factory;
        /// <summary>按类型创建施放形态实例;未注册类型返回 null</summary>
        public static ISkillCastForm Create(string type)
        {
            return _factories.TryGetValue(type, out var f) ? f() : null;
        }
    }

    /// <summary>投放模块注册表</summary>
    public static class DeliveryRegistry
    {
        private static readonly Dictionary<string, Func<ISkillDelivery>> _factories = new();
        public static void Register(string type, Func<ISkillDelivery> factory) => _factories[type] = factory;
        /// <summary>按类型创建投放模块实例;未注册类型返回 null</summary>
        public static ISkillDelivery Create(string type)
        {
            return _factories.TryGetValue(type, out var f) ? f() : null;
        }
    }

    /// <summary>效果模块注册表</summary>
    public static class EffectRegistry
    {
        private static readonly Dictionary<string, Func<ISkillEffect>> _factories = new();
        public static void Register(string type, Func<ISkillEffect> factory) => _factories[type] = factory;
        /// <summary>按类型创建效果模块实例;未注册类型返回 null</summary>
        public static ISkillEffect Create(string type)
        {
            return _factories.TryGetValue(type, out var f) ? f() : null;
        }
    }
}
