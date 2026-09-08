using Godot;
using Skills;

namespace Customization
{
    /// <summary>
    /// SkillSlot:技能装配占位节点。
    /// 本阶段仅把 SkillData 以节点形式挂在实体上(不释放技能);
    /// 后续"技能装配/战斗线"从该节点读取 Data 并驱动。
    /// </summary>
    public partial class SkillSlot : Node
    {
        /// <summary>装配的技能数据</summary>
        public SkillData Data { get; set; }
    }
}
