using Logs;

namespace Skills
{
    /// <summary>
    /// SkillModules:三模块注册表启动(幂等,GameRoot.Initialize 调用)。
    /// 施放形态 Standard;投放 Instant/Projectile;效果 Damage/Heal/Buff。
    /// </summary>
    public static class SkillModules
    {
        private static bool _bootstrapped;

        public static void Bootstrap()
        {
            if (_bootstrapped) return;
            CastFormRegistry.Register("Standard", () => new StandardCastForm());
            DeliveryRegistry.Register("Instant", () => new InstantDelivery());
            DeliveryRegistry.Register("Projectile", () => new ProjectileDelivery());
            EffectRegistry.Register("Damage", () => new DamageEffect());
            EffectRegistry.Register("Heal", () => new HealEffect());
            EffectRegistry.Register("Buff", () => new BuffEffect());
            _bootstrapped = true;
            Logger2.Info("SkillModules: bootstrapped");
        }
    }
}
