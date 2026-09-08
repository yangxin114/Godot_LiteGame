using System.Collections.Generic;

namespace Customization
{
    /// <summary>敌人配置(enemies/*.json 解析结果)</summary>
    public class EnemyConfig
    {
        /// <summary>唯一键</summary>
        public string Id { get; set; } = "";
        /// <summary>显示名</summary>
        public string Name { get; set; } = "";
        /// <summary>碰撞体半径(默认16)</summary>
        public float CollisionRadius { get; set; } = 16f;
        /// <summary>外观 SpriteFrames 资源路径(res://)</summary>
        public string SpriteFramesPath { get; set; } = "";
        /// <summary>外观占位色</summary>
        public string ColorHex { get; set; } = "";
        /// <summary>属性字典 StatDefId -> 基础值</summary>
        public Dictionary<string, float> Stats { get; set; } = new();
    }
}
