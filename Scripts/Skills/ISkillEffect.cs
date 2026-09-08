namespace Skills
{
    /// <summary>效果模块:对单个目标"做什么"</summary>
    public interface ISkillEffect
    {
        /// <summary>对目标应用效果</summary>
        void Apply(SkillEffectContext ctx);
    }
}
