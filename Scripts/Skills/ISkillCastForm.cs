namespace Skills
{
    /// <summary>施放形态模块:控制"如何施放/持续"(本阶段仅接口与注册;实现 Phase B/C)</summary>
    public interface ISkillCastForm
    {
        /// <summary>施放入口</summary>
        void OnCast(SkillCastContext ctx);
    }
}
