using Godot;

namespace Skills
{
    /// <summary>技能效果配置(单条)</summary>
    /// <remarks>
    /// 必须独占一个脚本文件:C# 脚本按"文件名=类名"解析,
    /// 与 SkillData 同文件时无法作为 .tres 的 sub_resource script 引用(反序列化失败)。
    /// </remarks>
    [GlobalClass]
    public partial class SkillEffectConfig : Resource
    {
        /// <summary>效果类型:Damage/Buff/CrowdControl/Heal/DoT 等</summary>
        [Export] public string Type { get; set; } = "Damage";

        /// <summary>伤害数值来源 StatDef id(空=用 BaseValue)</summary>
        [Export] public string DamageStatId { get; set; } = "";

        /// <summary>伤害类型 id(Physical/Fire/...)</summary>
        [Export] public string DamageTypeId { get; set; } = "Physical";

        /// <summary>基础值(伤害或增益量;百分比语义:0.2 = +20%)</summary>
        [Export] public float BaseValue { get; set; } = 0f;

        /// <summary>每级增量</summary>
        [Export] public float PerLevelValue { get; set; } = 0f;

        /// <summary>Buff/Debuff 目标属性 StatDef id</summary>
        [Export] public string StatId { get; set; } = "";

        /// <summary>是否按百分比</summary>
        [Export] public bool UsePercent { get; set; } = false;

        /// <summary>持续时长(秒,0=瞬时)</summary>
        [Export] public float Duration { get; set; } = 0f;

        /// <summary>最大叠层</summary>
        [Export] public int MaxStacks { get; set; } = 1;
    }
}
