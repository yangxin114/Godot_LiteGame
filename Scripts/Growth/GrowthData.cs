using Godot;

namespace Growth
{
    /// <summary>玩家成长档案(GrowthService 消费;数值调参只改 .tres)</summary>
    [GlobalClass]
    public partial class GrowthData : Resource
    {
        /// <summary>最高等级(封顶不再升级)</summary>
        [Export] public int MaxLevel { get; set; } = 8;

        /// <summary>XpTable[i] = 从等级 i+1 升到 i+2 所需的本级经验</summary>
        [Export] public Godot.Collections.Array<int> XpTable { get; set; } = new();

        /// <summary>每级属性成长(Flat 加基础值)</summary>
        [Export] public Godot.Collections.Array<GrowthStatEntry> StatGrowth { get; set; } = new();

        /// <summary>开局即会的技能 id(SkillRegistry 键)</summary>
        [Export] public Godot.Collections.Array<string> StartingSkills { get; set; } = new();

        /// <summary>候选解锁技能 id(等级门槛读各自 SkillData.RequiredLevel;显式清单避免误学敌人技能)</summary>
        [Export] public Godot.Collections.Array<string> UnlockableSkills { get; set; } = new();

        /// <summary>升到 levelToReach 级所需的本级经验;越界/封顶返回 int.MaxValue(永不升级)</summary>
        public int ThresholdFor(int levelToReach)
        {
            int index = levelToReach - 2;
            if (levelToReach <= 1 || levelToReach > MaxLevel || index >= XpTable.Count)
                return int.MaxValue;
            return XpTable[index] <= 0 ? int.MaxValue : XpTable[index];
        }
    }
}
