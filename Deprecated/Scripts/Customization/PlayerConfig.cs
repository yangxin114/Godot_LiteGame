using System.Collections.Generic;

namespace Customization
{
    /// <summary>玩家配置(players/*.json 解析结果)</summary>
    public class PlayerConfig
    {
        /// <summary>唯一键(Id 覆盖/引用依据)</summary>
        public string Id { get; set; } = "";
        /// <summary>显示名</summary>
        public string Name { get; set; } = "";
        /// <summary>外观 SpriteFrames 资源路径(res://)</summary>
        public string SpriteFramesPath { get; set; } = "";
        /// <summary>外观占位色(如 #RRGGBBAA),与 SpriteFramesPath 二选一</summary>
        public string ColorHex { get; set; } = "";
        /// <summary>属性字典 StatDefId -> 基础值</summary>
        public Dictionary<string, float> Stats { get; set; } = new();
        /// <summary>技能 Id 列表(引用内置技能数据)</summary>
        public List<string> Abilities { get; set; } = new();
    }
}
