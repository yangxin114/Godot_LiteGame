using Godot;
using System.Collections.Generic;
using Logs;

namespace Skills
{
    /// <summary>
    /// SkillManager:技能实例容器(纯 C#,挂持有者节点下驱动生命周期)。
    /// 学习/遗忘/升级/查询;施放编排在 Phase B 由技能实例执行器接入。
    /// </summary>
    public partial class SkillManager : Node
    {
        /// <summary>技能持有者</summary>
        public ISkillOwner SkillOwner { get; private set; }

        private readonly Dictionary<string, SkillInstance> _learned = new();
        private bool _initialized;

        /// <summary>初始化(创建后调用一次,须先于学习/升级等使用;不依赖场景树,与 AddChild 无先后约束)</summary>
        public void Initialize(ISkillOwner owner)
        {
            if (_initialized)
            {
                Logger2.Warn("SkillManager: already initialized");
                return;
            }
            SkillOwner = owner ?? throw new System.ArgumentNullException(nameof(owner));
            _initialized = true;
            Logger2.Info("SkillManager: initialized");
        }

        /// <summary>节点退出场景树时清理,避免悬挂引用</summary>
        public override void _ExitTree()
        {
            SkillOwner = null;
            _learned.Clear();
            _initialized = false;
        }

        /// <summary>学习技能(创建 SkillInstance,等级从 1 起)</summary>
        public bool LearnSkill(SkillData def)
        {
            if (!_initialized) return false;
            if (def == null || string.IsNullOrEmpty(def.SkillId))
            {
                Logger2.Error("SkillManager: LearnSkill requires SkillData with SkillId");
                return false;
            }
            if (_learned.ContainsKey(def.SkillId))
            {
                Logger2.Warn($"SkillManager: skill {def.SkillId} already learned");
                return false;
            }
            _learned[def.SkillId] = new SkillInstance(def, SkillOwner);
            // 被动技能(非 OnCast)登记触发服务,由死亡事件驱动
            if (!string.IsNullOrEmpty(def.TriggerType) && def.TriggerType != "OnCast")
            {
                SkillTriggerService.Instance.Register(SkillOwner, _learned[def.SkillId]);
            }
            Logger2.Info($"SkillManager: learned skill {def.SkillId}");
            return true;
        }

        /// <summary>遗忘技能</summary>
        public bool ForgetSkill(string skillId)
        {
            if (!_initialized) return false;
            if (_learned.Remove(skillId))
            {
                SkillTriggerService.Instance.Unregister(SkillOwner, skillId);
                Logger2.Info($"SkillManager: forgot skill {skillId}");
                return true;
            }
            Logger2.Warn($"SkillManager: skill {skillId} not learned");
            return false;
        }

        /// <summary>升级技能(只改实例等级)</summary>
        public bool UpgradeSkill(string skillId)
        {
            if (_learned.TryGetValue(skillId, out var inst))
            {
                if (inst.Upgrade())
                {
                    Logger2.Info($"SkillManager: skill {skillId} now level {inst.Level}");
                    return true;
                }
                Logger2.Warn($"SkillManager: skill {skillId} already max level");
                return false;
            }
            Logger2.Warn($"SkillManager: skill {skillId} not learned");
            return false;
        }

        /// <summary>获取技能实例(未学会返回 null)</summary>
        public SkillInstance GetSkill(string skillId)
        {
            return _learned.TryGetValue(skillId, out var inst) ? inst : null;
        }

        /// <summary>全部已学技能</summary>
        public SkillInstance[] GetAllSkills()
        {
            return new List<SkillInstance>(_learned.Values).ToArray();
        }

        /// <summary>是否已学</summary>
        public bool HasSkill(string skillId) => _learned.ContainsKey(skillId);

        /// <summary>施放技能(委托 SkillExecutor 编排;未初始化视为未学)</summary>
        public CastResult RequestCast(SkillCastRequest request)
        {
            if (!_initialized) return CastResult.NotFound;
            return SkillExecutor.Instance.Execute(this, request);
        }
    }
}
