namespace Skills
{
    /// <summary>投放模块:决定"何时何地"作用于哪些目标并触发效果</summary>
    public interface ISkillDelivery
    {
        /// <summary>执行投放</summary>
        void Deliver(SkillCastContext ctx);
    }
}
