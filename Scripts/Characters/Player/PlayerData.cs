using Numerical;
using Godot;
using System;
using System.Collections.Generic;
using System.Text.Json;

namespace Characters
{
    /// <summary>玩家运行时数据(名称/核心属性/扩展属性),由工厂从配置构造</summary>
    [GlobalClass]
    public partial class PlayerData : Resource
    {
        /// <summary>玩家名称</summary>
        [Export] public string Name { get; set; }

        /// <summary>移动速度（像素/秒，默认 200）</summary>
        [Export] public float MoveSpeed { get; set; }

        /// <summary>当前生命值</summary>
        [Export] public float CurrentHP { get; set; }

        /// <summary>最大生命值</summary>
        [Export] public float MaxHP { get; set; }

        /// <summary>扩展属性集合 StatDefId -> 基础值(来自 JSON Stats 的非核心属性)</summary>
        public Dictionary<string, float> ExtraStats { get; set; } = new();

    }
}