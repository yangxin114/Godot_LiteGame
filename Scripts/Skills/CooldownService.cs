using System;
using System.Collections.Generic;

namespace Skills
{
    /// <summary>
    /// CooldownService:纯时间冷却服务(实例化),按 (owner, skillId) 记录到期时刻。
    /// 时间读 Core.TimeService(权威时钟);不用 Godot Timer 节点,暂停/慢动作语义由时间层统一。
    /// </summary>
    public class CooldownService
    {
        /// <summary>默认实例(使用默认时钟;GameRoot 持有,不替换引用)</summary>
        public static CooldownService Instance { get; } = new(Core.TimeService.Instance);

        private readonly Core.TimeService _time;
        private readonly Dictionary<(ISkillOwner, string), double> _ends = new();

        /// <summary>可注入时钟的构造(隔离逻辑测试用);默认 Instance 使用默认时钟</summary>
        public CooldownService(Core.TimeService time)
        {
            _time = time ?? throw new ArgumentNullException(nameof(time));
        }

        /// <summary>
        /// 开始冷却:记录到期时刻,重复 Start 替换该技能到期点(不累计)。
        /// null owner/空 skillId/非正 duration 无操作(不取消旧冷却,取消走 Clear);
        /// NaN/Infinity duration 抛 ArgumentOutOfRangeException。
        /// </summary>
        public void Start(ISkillOwner owner, string skillId, float duration)
        {
            if (owner == null || string.IsNullOrEmpty(skillId)) return;
            if (float.IsNaN(duration) || float.IsInfinity(duration))
                throw new ArgumentOutOfRangeException(nameof(duration), "duration must be a finite value");
            if (duration <= 0f) return;
            _ends[(owner, skillId)] = _time.Now + duration;
        }

        /// <summary>剩余冷却秒数(到期自动删除条目,防字典无限增长)</summary>
        public float Remaining(ISkillOwner owner, string skillId)
        {
            if (owner == null || string.IsNullOrEmpty(skillId)) return 0f;
            if (_ends.TryGetValue((owner, skillId), out var end))
            {
                var remain = end - _time.Now;
                if (remain > 0) return (float)remain;
                _ends.Remove((owner, skillId));
            }
            return 0f;
        }

        /// <summary>是否就绪(不在冷却)</summary>
        public bool IsReady(ISkillOwner owner, string skillId) => Remaining(owner, skillId) <= 0f;

        /// <summary>清除某持有者全部冷却(幂等,不影响其他 owner)</summary>
        public void Clear(ISkillOwner owner)
        {
            if (owner == null) return;
            var keys = new List<(ISkillOwner, string)>();
            foreach (var kv in _ends)
            {
                if (ReferenceEquals(kv.Key.Item1, owner)) keys.Add(kv.Key);
            }
            foreach (var k in keys) _ends.Remove(k);
        }

        /// <summary>清空全部冷却(局边界由 GameRoot.Reset 调用)</summary>
        public void Reset() => _ends.Clear();
    }
}
