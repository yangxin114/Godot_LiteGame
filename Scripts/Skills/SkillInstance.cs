using System;

namespace Skills
{
    /// <summary>
    /// SkillInstance:每持有者一份的技能运行时。
    /// 只读引用 SkillData(定义),可变状态(等级/状态)存于本实例,杜绝污染共享 .tres。
    /// </summary>
    public partial class SkillInstance
    {
        /// <summary>技能定义(模板,只读)</summary>
        public SkillData Def { get; }

        /// <summary>技能持有者</summary>
        public ISkillOwner Owner { get; }

        /// <summary>当前等级</summary>
        public int Level { get; private set; } = 1;

        /// <summary>当前状态(复用旧 ISkill.cs 的 SkillState,成员取 Ready/Casting/Cooldown/Disabled)</summary>
        public SkillState State { get; set; } = SkillState.Ready;

        public SkillInstance(SkillData def, ISkillOwner owner)
        {
            Def = def ?? throw new ArgumentNullException(nameof(def));
            Owner = owner ?? throw new ArgumentNullException(nameof(owner));
        }

        /// <summary>升级(只改本实例等级,不改 SkillData)</summary>
        public bool Upgrade()
        {
            if (Level >= Def.MaxLevel) return false;
            Level++;
            return true;
        }

        /// <summary>实际冷却(按本实例等级)</summary>
        public float ActualCooldown => Def.GetActualCooldown(Level);

        /// <summary>实际法力消耗(按本实例等级)</summary>
        public float ActualManaCost => Def.GetActualManaCost(Level);

        /// <summary>实际体力消耗</summary>
        public float ActualStaminaCost => Def.GetActualStaminaCost(Level);

        /// <summary>实际怒气消耗</summary>
        public float ActualRageCost => Def.GetActualRageCost(Level);

        /// <summary>实际伤害(模板语义,Phase B 由数值接线接管)</summary>
        public float ActualDamage => Def.GetActualDamage(Level);

        /// <summary>实际治疗(按本实例等级)</summary>
        public float ActualHealAmount => Def.GetActualHealAmount(Level);

        /// <summary>技能 Id</summary>
        public string SkillId => Def.SkillId;
    }
}
