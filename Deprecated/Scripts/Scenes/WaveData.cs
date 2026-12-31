using Godot;

namespace Scenes
{
    /// <summary>关卡波次配置(WaveSpawner 消费)</summary>
    [GlobalClass]
    public partial class WaveData : Resource
    {
        /// <summary>波次列表(顺序即出场顺序)</summary>
        [Export] public Godot.Collections.Array<WaveEntry> Waves { get; set; } = new();
    }
}
