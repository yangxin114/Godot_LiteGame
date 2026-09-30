namespace Skills
{
    /// <summary>StandardCastForm:标准施放形态(B-1 无引导时间,施放即时进入投放)</summary>
    public class StandardCastForm : ISkillCastForm
    {
        public void OnCast(SkillCastContext ctx)
        {
            // B-1 不实现施法时间/打断;蓄力/引导由后续施放形态扩展
        }
    }
}
