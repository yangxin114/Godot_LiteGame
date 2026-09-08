namespace Skills
{
    /// <summary>技能实例状态(骨架版;Toggle/蓄力状态由施放形态模块后续扩展)</summary>
    public enum SkillState
    {
        /// <summary>就绪,可施放</summary>
        Ready,
        /// <summary>施法中</summary>
        Casting,
        /// <summary>冷却中</summary>
        Cooldown,
        /// <summary>禁用</summary>
        Disabled
    }
}
