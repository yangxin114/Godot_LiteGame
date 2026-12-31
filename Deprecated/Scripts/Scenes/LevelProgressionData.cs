using Godot;

namespace Scenes
{
    /// <summary>关卡推进配置(LevelManager 消费)</summary>
    [GlobalClass]
    public partial class LevelProgressionData : Resource
    {
        /// <summary>有序关卡场景路径(顺序即通关顺序)</summary>
        [Export] public Godot.Collections.Array<string> LevelPaths { get; set; } = new();

        /// <summary>起始关卡下标(0=正常开局;测试可跳关)</summary>
        [Export] public int StartLevelIndex { get; set; } = 0;
    }
}
