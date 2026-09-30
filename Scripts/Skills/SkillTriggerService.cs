using System.Collections.Generic;
using Combat;
using Core;
using Entities;
using Godot;
using Logs;

namespace Skills
{
    /// <summary>
    /// SkillTriggerService:被动技能(TriggerType != OnCast)注册与触发。
    /// 订阅 DamageService.DeathEvents;死亡事件 → 按 KillerEntityId 解析杀手 → 逐被动
    /// TriggerEvaluator.Roll("OnKill") → 命中经 SkillExecutor.ApplyEffectsTo 对杀手自身结算。
    /// 每个死亡事件每条被动至多执行一次。局边界:GameRoot.Reset 先退订 → 清登记 → 重订阅。
    /// </summary>
    public class SkillTriggerService
    {
        public static SkillTriggerService Instance { get; } = new();

        private readonly Dictionary<ISkillOwner, List<SkillInstance>> _passives = new();
        private bool _subscribed = false;

        private SkillTriggerService() { }

        /// <summary>登记被动技能(LearnSkill 时 TriggerType != OnCast 调用;幂等)</summary>
        public void Register(ISkillOwner owner, SkillInstance instance)
        {
            if (owner == null || instance == null) return;
            if (!_passives.TryGetValue(owner, out var list))
            {
                list = new List<SkillInstance>();
                _passives[owner] = list;
            }
            if (!list.Contains(instance)) list.Add(instance);
        }

        /// <summary>移除某持有者的指定被动(遗忘技能时调用)</summary>
        public void Unregister(ISkillOwner owner, string skillId)
        {
            if (owner == null || string.IsNullOrEmpty(skillId)) return;
            if (_passives.TryGetValue(owner, out var list))
            {
                list.RemoveAll(i => i.SkillId == skillId);
                if (list.Count == 0) _passives.Remove(owner);
            }
        }

        /// <summary>清除某持有者的全部被动(实体退出场景树时调用;幂等)</summary>
        public void ClearOwner(ISkillOwner owner)
        {
            if (owner == null) return;
            _passives.Remove(owner);
        }

        /// <summary>订阅死亡事件(幂等;GameRoot 初始化与 Reset 后调用)</summary>
        public void Subscribe()
        {
            if (_subscribed) return;
            DamageService.DeathEvents.Subscribe(OnDeath);
            _subscribed = true;
        }

        /// <summary>退订死亡事件(幂等;局边界重置前调用,确保 _subscribed 复位)</summary>
        public void Unsubscribe()
        {
            if (!_subscribed) return;
            DamageService.DeathEvents.Unsubscribe(OnDeath);
            _subscribed = false;
        }

        /// <summary>清空被动登记(局边界由 GameRoot.Reset 调用)</summary>
        public void Reset() => _passives.Clear();

        private void OnDeath(DeathEvent evt)
        {
            var killer = EntityService.Instance.FindById(evt.KillerEntityId);
            if (killer is not ISkillOwner killerOwner) return;
            if (!_passives.TryGetValue(killerOwner, out var list)) return;

            // 快照防御:效果执行期间可能学习/遗忘导致列表变化
            var snapshot = new List<SkillInstance>(list);
            foreach (var inst in snapshot)
            {
                if (TriggerEvaluator.Roll(inst.Def, "OnKill", killerOwner))
                {
                    SkillExecutor.Instance.ApplyEffectsTo(inst, killerOwner, killer, killer.GlobalPosition);
                }
            }
        }
    }
}
