using Godot;
using Numerical;

namespace Skills
{
    /// <summary>技能持有者接口(技能系统需要的实体侧最小能力)</summary>
    public partial interface ISkillOwner
    {
        /// <summary>实体节点(位置/朝向/入树)</summary>
        Node2D GetNode2D();

        /// <summary>数值容器</summary>
        StatContainer GetStatContainer();
    }
}
