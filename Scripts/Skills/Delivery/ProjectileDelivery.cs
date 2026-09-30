using Logs;

namespace Skills
{
    /// <summary>ProjectileDelivery:投射物投放(Task 10 接发射器,当前未实现 → 失败)</summary>
    public class ProjectileDelivery : ISkillDelivery
    {
        public bool Deliver(SkillCastContext ctx)
        {
            Logger2.Error("ProjectileDelivery: projectile launching not implemented until Task 10, skill {0}",
                ctx.Instance?.SkillId ?? "?");
            return false;
        }
    }
}
