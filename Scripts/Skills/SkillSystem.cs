using Godot;
using Logs;

namespace Skills
{
    /// <summary>技能系统 facade:挂持有者节点下,聚合 SkillManager,对外提供简洁接口</summary>
    public partial class SkillSystem : Node
    {
        /// <summary>技能管理器</summary>
        public SkillManager Manager { get; private set; }

        private ISkillOwner _owner;
        private bool _initialized;

        /// <summary>初始化(AddChild 后调用)</summary>
        public void Initialize(ISkillOwner owner)
        {
            if (_initialized)
            {
                Logger2.Warn("SkillSystem: already initialized");
                return;
            }
            _owner = owner ?? throw new System.ArgumentNullException(nameof(owner));
            Manager = new SkillManager();
            Manager.Initialize(owner);
            AddChild(Manager);
            _initialized = true;
            Logger2.Info("SkillSystem: initialized");
        }

        /// <summary>学习技能(首个主动技能自动装备,与旧 skills[0] 行为等价)</summary>
        public bool LearnSkill(SkillData def)
        {
            bool learned = Manager?.LearnSkill(def) ?? false;
            if (learned && string.IsNullOrEmpty(EquippedSkillId) && def != null && !IsPassiveSkill(def))
                EquippedSkillId = def.SkillId;
            return learned;
        }

        /// <summary>遗忘技能(遗忘装备中的技能时清空装备)</summary>
        public bool ForgetSkill(string skillId)
        {
            bool forgot = Manager?.ForgetSkill(skillId) ?? false;
            if (forgot && EquippedSkillId == skillId)
                EquippedSkillId = "";
            return forgot;
        }

        /// <summary>升级技能</summary>
        public bool UpgradeSkill(string skillId) => Manager?.UpgradeSkill(skillId) ?? false;

        /// <summary>获取技能实例</summary>
        public SkillInstance GetSkill(string skillId) => Manager?.GetSkill(skillId);

        /// <summary>全部已学技能</summary>
        public SkillInstance[] GetAllSkills() => Manager?.GetAllSkills() ?? new SkillInstance[0];

        /// <summary>是否已学</summary>
        public bool HasSkill(string skillId) => Manager?.HasSkill(skillId) ?? false;

        /// <summary>当前装备的主动技能 id(空 = 未装备;AttackState 施放目标)</summary>
        public string EquippedSkillId { get; private set; } = "";

        /// <summary>
        /// 是否为被动技能:显式 IsPassive 标记,或触发源非 OnCast
        /// (SkillManager 会为非 OnCast 技能登记被动触发服务,无法主动施放)。
        /// </summary>
        private static bool IsPassiveSkill(SkillData def)
            => def == null || def.IsPassive
               || (!string.IsNullOrEmpty(def.TriggerType) && def.TriggerType != "OnCast");

        /// <summary>
        /// 显式装备技能:须已学习且非被动;失败告警返回 false(装备保持不变)。
        /// </summary>
        public bool SetEquipped(string skillId)
        {
            if (string.IsNullOrEmpty(skillId))
            {
                EquippedSkillId = "";
                return true;
            }
            var inst = GetSkill(skillId);
            if (inst == null)
            {
                Logger2.Warn("SkillSystem: equip failed, skill not learned - {0}", skillId);
                return false;
            }
            if (IsPassiveSkill(inst.Def))
            {
                Logger2.Warn("SkillSystem: equip failed, passive skill - {0}", skillId);
                return false;
            }
            EquippedSkillId = skillId;
            Logger2.Info("SkillSystem: equipped skill {0}", skillId);
            return true;
        }

        /// <summary>施放技能(委托 SkillManager/Executor)</summary>
        public CastResult RequestCast(SkillCastRequest request) => Manager?.RequestCast(request) ?? CastResult.NotFound;

        /// <summary>状态摘要(调试)</summary>
        public string GetStatus()
        {
            int count = Manager?.GetAllSkills().Length ?? 0;
            return $"SkillSystem - learned: {count}";
        }
    }
}
