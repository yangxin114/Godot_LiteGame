using System;
using System.Collections.Generic;
using Godot;
using Logs;
using Skills;

namespace Customization
{
    /// <summary>
    /// SkillRegistry:内置技能数据的静态注册表。
    /// 通过显式 .tres 路径加载(SkillId 为键),headless 场景同样可用。
    /// </summary>
    public static class SkillRegistry
    {
        /// <summary>内置技能数据文件清单(后续新增技能 .tres 时在此追加)</summary>
        private static readonly string[] BuiltinSkillPaths =
        {
            "res://Scenes/SKills/FireBallSkill/FireBallSkillData.tres",
            "res://Data/Skills/EnemyMeleeStrike.tres",
            "res://Data/Skills/EnemyBolt.tres",
            "res://Data/Skills/EnemyEliteStrike.tres",
            "res://Data/Skills/EnemyEliteFrenzy.tres",
            "res://Data/Skills/WhirlSlash.tres",
            "res://Data/Skills/SwiftStep.tres",
            "res://Data/Skills/FireFan.tres",
            "res://Data/Skills/VitalSurge.tres",
            "res://Data/Skills/FrostNova.tres",
            "res://Data/Skills/ChainBolt.tres",
            "res://Data/Skills/StarRain.tres"
        };

        /// <summary>登记一个已在内存中的技能数据（合成目录与测试用）。规则与 Register(string) 相同。</summary>
        public static SkillData Register(SkillData data)
        {
            if (data == null || string.IsNullOrEmpty(data.SkillId))
                throw new InvalidOperationException("SkillRegistry: invalid skill data");
            if (_paths.TryGetValue(data.SkillId, out var known) && known != InMemory)
                throw new InvalidOperationException($"SkillRegistry: duplicate skill id {data.SkillId} in {known}");
            _paths[data.SkillId] = InMemory; _cache[data.SkillId] = data;
            return data;
        }
        const string InMemory = "<memory>";

        private static readonly Dictionary<string, SkillData> _cache = new();
        private static readonly Dictionary<string, string> _paths = new();
        private static bool _initialized;

        /// <summary>登记一个技能资源。同一 Id 只允许来自同一个文件，重复登记直接报错而不是覆盖。</summary>
        public static SkillData Register(string path)
        {
            if (string.IsNullOrEmpty(path)) throw new ArgumentException("skill resource path required", nameof(path));
            var data = ResourceLoader.Load<SkillData>(path);
            if (data == null || string.IsNullOrEmpty(data.SkillId))
                throw new InvalidOperationException($"SkillRegistry: invalid skill resource {path}");
            if (_paths.TryGetValue(data.SkillId, out var known) && known != path)
                throw new InvalidOperationException($"SkillRegistry: duplicate skill id {data.SkillId} in {known} and {path}");
            _paths[data.SkillId] = path;
            _cache[data.SkillId] = data;
            return data;
        }

        private static void EnsureLoaded()
        {
            if (_initialized) return;
            foreach (var path in BuiltinSkillPaths)
            {
                if (!ResourceLoader.Exists(path))
                {
                    Logger2.Warn($"SkillRegistry: skill resource not found {path}");
                    continue;
                }
                var data = ResourceLoader.Load<SkillData>(path);
                if (data == null || string.IsNullOrEmpty(data.SkillId))
                {
                    Logger2.Warn($"SkillRegistry: invalid skill resource {path}");
                    continue;
                }
                if (_paths.TryGetValue(data.SkillId, out var known) && known != path)
                    throw new InvalidOperationException($"SkillRegistry: duplicate skill id {data.SkillId} in {known} and {path}");
                _cache[data.SkillId] = data;
                _paths[data.SkillId] = path;
                Logger2.Debug($"SkillRegistry: registered skill {data.SkillId}");
            }
            // 全部加载完才置位:加载中途失败时本次会话仍可重试,而非永久跳过(重试友好)
            _initialized = true;
        }

        /// <summary>按技能 Id 查找内置技能数据;不存在返回 null(未知 id 由调用方告警)</summary>
        public static SkillData Get(string skillId)
        {
            EnsureLoaded();
            return _cache.TryGetValue(skillId, out var data) ? data : null;
        }

        /// <summary>判断技能 Id 是否存在</summary>
        public static bool Contains(string skillId)
        {
            EnsureLoaded();
            return _cache.ContainsKey(skillId);
        }

        /// <summary>已注册技能数量(供测试)</summary>
        public static int Count()
        {
            EnsureLoaded();
            return _cache.Count;
        }

        /// <summary>全部已注册技能数据(加载后列表)</summary>
        public static Skills.SkillData[] All()
        {
            EnsureLoaded();
            return new List<Skills.SkillData>(_cache.Values).ToArray();
        }

        /// <summary>把能力列表装配到实体:未知 id 剔除并告警,命中的生成 SkillSlot 子节点</summary>
        public static void AttachAbilities(Node target, IEnumerable<string> abilityIds)
        {
            if (target == null) return;
            abilityIds ??= Array.Empty<string>();
            int attached = 0;
            foreach (var id in abilityIds)
            {
                var data = Get(id);
                if (data == null)
                {
                    Logger2.Warn($"SkillRegistry: unknown skill {id}, dropped");
                    continue;
                }
                // 目标已有同 SkillId 的 SkillSlot 子节点则跳过,避免重复装配
                if (HasSlot(target, id))
                {
                    Logger2.Debug($"SkillRegistry: skill {id} already attached to {target.Name}, skipped");
                    continue;
                }
                var slot = new SkillSlot { Name = $"Skill_{id}", Data = data };
                target.AddChild(slot);
                attached++;
                Logger2.Debug($"SkillRegistry: attached skill {id} to {target.Name}");
            }
            Logger2.Info($"SkillRegistry: {target.Name} attached {attached} skills");
        }

        private static bool HasSlot(Node target, string skillId)
        {
            foreach (var child in target.GetChildren())
            {
                if (child is SkillSlot slot && slot.Data?.SkillId == skillId)
                    return true;
            }
            return false;
        }
    }
}
