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

        /// <summary>学习技能</summary>
        public bool LearnSkill(SkillData def) => Manager?.LearnSkill(def) ?? false;

        /// <summary>遗忘技能</summary>
        public bool ForgetSkill(string skillId) => Manager?.ForgetSkill(skillId) ?? false;

        /// <summary>升级技能</summary>
        public bool UpgradeSkill(string skillId) => Manager?.UpgradeSkill(skillId) ?? false;

        /// <summary>获取技能实例</summary>
        public SkillInstance GetSkill(string skillId) => Manager?.GetSkill(skillId);

        /// <summary>全部已学技能</summary>
        public SkillInstance[] GetAllSkills() => Manager?.GetAllSkills() ?? new SkillInstance[0];

        /// <summary>是否已学</summary>
        public bool HasSkill(string skillId) => Manager?.HasSkill(skillId) ?? false;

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
