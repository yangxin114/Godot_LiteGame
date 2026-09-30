namespace Skills
{
    /// <summary>InstantDelivery:即时投放,对解析出的目标集合逐目标应用效果</summary>
    public class InstantDelivery : ISkillDelivery
    {
        public bool Deliver(SkillCastContext ctx)
        {
            foreach (var target in ctx.Targets)
            {
                SkillExecutor.Instance.ApplyEffectsTo(ctx.Instance, ctx.Owner, target, target.GlobalPosition);
            }
            return true;
        }
    }
}
