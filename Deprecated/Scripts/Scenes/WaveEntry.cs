using Godot;

namespace Scenes
{
    /// <summary>波次条目(一种敌人一次成批出现;一个条目 = 一波)</summary>
    [GlobalClass]
    public partial class WaveEntry : Resource
    {
        /// <summary>敌人配置 id(WorkshopLoader.GetEnemy)</summary>
        [Export] public string EnemyId { get; set; } = "";

        /// <summary>本波数量</summary>
        [Export] public int Count { get; set; } = 3;

        /// <summary>同波内逐个放出的间隔(秒)</summary>
        [Export] public float SpawnInterval { get; set; } = 0.5f;

        /// <summary>上一波清空后到本波的延迟(秒)</summary>
        [Export] public float WaveDelay { get; set; } = 2f;
    }
}
