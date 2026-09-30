namespace Skills
{
    /// <summary>投放模块:决定"何时何地"作用于哪些目标并触发效果</summary>
    public interface ISkillDelivery
    {
        /// <summary>执行投放;返回 false 表示投放失败(如投射物发射器缺失),Executor 记 Failed</summary>
        bool Deliver(SkillCastContext ctx);
    }
}
