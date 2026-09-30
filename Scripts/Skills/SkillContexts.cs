using System.Collections.Generic;
using Godot;

namespace Skills
{
    /// <summary>施放上下文:一次施放的所有输入与结果中转</summary>
    public partial class SkillCastContext
    {
        /// <summary>触发本次施放的技能实例</summary>
        public SkillInstance Instance;
        /// <summary>持有者</summary>
        public ISkillOwner Owner;
        /// <summary>解析出的目标节点(可为空)</summary>
        public Node2D TargetNode;
        /// <summary>目标点(地面/朝向落点)</summary>
        public Vector2 TargetPosition;
        /// <summary>施放朝向(方向型技能/投射物发射用)</summary>
        public Vector2 Direction;
        /// <summary>解析出的目标集合(投放/效果用)</summary>
        public List<Node2D> Targets = new();
        /// <summary>数值快照预留(Phase B 计算后写入)</summary>
        public float ResolvedDamage;
    }

    /// <summary>效果上下文:对单个目标应用效果</summary>
    public partial class SkillEffectContext
    {
        /// <summary>触发效果的技能实例</summary>
        public SkillInstance Instance;
        /// <summary>持有者</summary>
        public ISkillOwner Owner;
        /// <summary>目标节点</summary>
        public Node2D Target;
        /// <summary>作用位置</summary>
        public Vector2 Position;
        /// <summary>该条效果的配置</summary>
        public SkillEffectConfig Config;
    }
}
