namespace Projectiles
{
    /// <summary>
    /// 投射物载荷:技能发射时注入的结算数据
    /// 命中目标时由 ProjectileComponent 转交 SkillExecutor 应用技能效果
    /// </summary>
    public class ProjectilePayload
    {
        /// <summary>发射该投射物的技能ID</summary>
        public string SkillId { get; set; } = "";

        /// <summary>载荷伤害(由技能效果解析写入;为 0 且带实例时走效果列表结算)</summary>
        public float Damage { get; set; } = 0f;

        /// <summary>伤害类型ID</summary>
        public string DamageTypeId { get; set; } = "";

        /// <summary>技能实例(命中时对其应用效果列表)</summary>
        public Skills.SkillInstance Instance { get; set; }

        /// <summary>技能持有者(伤害来源)</summary>
        public Skills.ISkillOwner Owner { get; set; }
    }
}
