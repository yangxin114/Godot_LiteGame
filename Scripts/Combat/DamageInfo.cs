using Skills;

namespace Combat
{
    /// <summary>
    /// 伤害信息(不可变)。Amount > 0;Source 可为 null(环境伤害);SkillId 可为 null。
    /// </summary>
    public readonly struct DamageInfo
    {
        public readonly float Amount;
        public readonly string DamageTypeId;
        public readonly ISkillOwner Source;
        public readonly string SkillId;
        public readonly bool IsCrit;

        public DamageInfo(float amount, string damageTypeId, ISkillOwner source = null,
            string skillId = null, bool isCrit = false)
        {
            Amount = amount;
            DamageTypeId = damageTypeId;
            Source = source;
            SkillId = skillId;
            IsCrit = isCrit;
        }
    }
}
