using Godot;

namespace Growth
{
    /// <summary>单条属性成长配置(GrowthData.StatGrowth 条目)</summary>
    [GlobalClass]
    public partial class GrowthStatEntry : Resource
    {
        /// <summary>目标属性 StatDef id(如 max_health)</summary>
        [Export] public string StatId { get; set; } = "";

        /// <summary>每级 Flat 增量(加到基础值)</summary>
        [Export] public float FlatPerLevel { get; set; } = 0f;
    }
}
