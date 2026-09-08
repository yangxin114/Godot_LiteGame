using System.Collections.Generic;
using Godot;

namespace Skills
{
    /// <summary>
    /// CooldownService:静态纯时间冷却(秒,ticks 计时),按 (owner, skillId) 记录到期时刻。
    /// 不用 Godot Timer 节点;暂停/时间缩放语义后续由时间层统一接管。
    /// </summary>
    public static class CooldownService
    {
        private static readonly Dictionary<(ISkillOwner, string), double> _ends = new();

        private static double Now() => Time.GetTicksMsec() / 1000.0;

        /// <summary>开始冷却</summary>
        public static void Start(ISkillOwner owner, string skillId, float duration)
        {
            if (duration <= 0f || owner == null) return;
            _ends[(owner, skillId)] = Now() + duration;
        }

        /// <summary>剩余冷却秒数(已过期自动清除条目,防字典无限增长)</summary>
        public static float Remaining(ISkillOwner owner, string skillId)
        {
            if (owner == null) return 0f;
            if (_ends.TryGetValue((owner, skillId), out var end))
            {
                var remain = end - Now();
                if (remain > 0) return (float)remain;
                _ends.Remove((owner, skillId));
            }
            return 0f;
        }

        /// <summary>是否就绪(不在冷却)</summary>
        public static bool IsReady(ISkillOwner owner, string skillId) => Remaining(owner, skillId) <= 0f;

        /// <summary>清除某持有者全部冷却(离场/重置)</summary>
        public static void Clear(ISkillOwner owner)
        {
            if (owner == null) return;
            var keys = new List<(ISkillOwner, string)>();
            foreach (var kv in _ends)
            {
                if (ReferenceEquals(kv.Key.Item1, owner)) keys.Add(kv.Key);
            }
            foreach (var k in keys) _ends.Remove(k);
        }
    }
}
