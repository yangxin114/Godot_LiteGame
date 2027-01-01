using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace Content
{
    /// <summary>校验时要引用的游戏内容 Id：技能与武器。</summary>
    public sealed class ContentRefs
    {
        /// <summary>已注册的技能 Id。</summary>
        public HashSet<string> Skills { get; init; } = new();
        /// <summary>已注册的武器 Id。</summary>
        public HashSet<string> Weapons { get; init; } = new();
        /// <summary>来源类型到其效果执行器支持的效果。登记了的来源只能使用这些效果；未登记的来源只按格式校验。</summary>
        public Dictionary<string, HashSet<string>> Executors { get; init; } = new();
    }

    /// <summary>
    /// 规则内容校验。对应设计文档第 5 节的 15 条规则：第 8、10 条与第 14 条的单一潮型由规则引擎在运行时保证，
    /// 其余在加载时检查，任何一条失败都抛出异常并指出文件与 Id。
    /// </summary>
    public static class ContentValidator
    {
        /// <summary>
        /// 解析并校验全部规则文件，返回按文件顺序排列的规则。
        /// </summary>
        /// <param name="files">文件名与内容。</param>
        /// <param name="stats">属性表。</param>
        /// <param name="tags">标签表。</param>
        /// <param name="refs">技能与武器 Id。</param>
        public static List<RuleDef> Validate(IEnumerable<(string File, string Json)> files, StatCatalog stats, TagCatalog tags, ContentRefs refs)
        {
            var rules = new List<(string File, RuleDef Rule)>();
            foreach (var (file, json) in files)
            {
                RuleFile parsed;
                try { parsed = JsonSerializer.Deserialize<RuleFile>(json, ContentLoader.JsonOptions); }
                catch (JsonException e) { throw new InvalidOperationException($"{file}: invalid JSON: {e.Message}"); }
                if (parsed?.Rules == null) throw new InvalidOperationException($"{file}: no Rules");
                foreach (var rule in parsed.Rules) rules.Add((file, rule));
            }

            // 1. Id 全局唯一
            var byId = new Dictionary<string, RuleDef>();
            foreach (var (file, rule) in rules)
            {
                if (rule?.Source == null || string.IsNullOrWhiteSpace(rule.Id)) throw new InvalidOperationException($"{file}: rule without Id or Source");
                if (!byId.TryAdd(rule.Id, rule)) throw new InvalidOperationException($"{file}: duplicate rule {rule.Id}");
            }
            // 9. 类型成对
            tags.Validate(stats);
            // 本批内容里由效果产生的自由标签：地面区域与自身标记
            var zoneTags = rules.SelectMany(r => r.Rule.Triggers ?? new()).SelectMany(t => t.Do ?? new()).Where(e => e.Effect == "zone" && !string.IsNullOrEmpty(e.Tag)).Select(e => e.Tag).ToHashSet();
            var marks = rules.SelectMany(r => r.Rule.Triggers ?? new()).SelectMany(t => t.Do ?? new()).Where(e => e.Effect == "mark" && !string.IsNullOrEmpty(e.Tag)).Select(e => e.Tag).ToHashSet();

            foreach (var (file, rule) in rules)
            {
                void Fail(string message) => throw new InvalidOperationException($"{file}: rule {rule.Id}: {message}");
                int chapter = rule.Chapter > 0 ? rule.Chapter : 1;
                if (!RuleSchema.Sources.Contains(rule.Source.Type)) Fail($"unknown source {rule.Source.Type}");
                // 2. 前置存在且无循环
                if (rule.Source.Requires != null)
                    foreach (var id in rule.Source.Requires) if (!byId.ContainsKey(id)) Fail($"requires unknown rule {id}");
                // 3、6. 修饰符引用存在的属性，且单独生效时不超过上限
                foreach (var m in rule.Mods ?? new()) CheckModifier(m, stats, Fail);
                foreach (var m in rule.Costs ?? new()) CheckModifier(m, stats, Fail);
                bool hasCost = (rule.Costs?.Count ?? 0) > 0, hasBenefit = (rule.Mods?.Count ?? 0) > 0;
                foreach (var trigger in rule.Triggers ?? new())
                {
                    if (trigger == null) Fail("null trigger");
                    // 4. 已注册的事件、条件、效果与运算
                    if (!tags.IsEvent(trigger.On)) Fail($"trigger {trigger.Id}: unknown event {trigger.On}");
                    foreach (var c in trigger.Where ?? new())
                        if (c == null || !RuleSchema.Checks.Contains(c.Check)) Fail($"trigger {trigger.Id}: unknown check {c?.Check}");
                    // 5. 引用的 Id 与标签存在
                    CheckReferences(rule.Source.Type, trigger, stats, tags, refs, zoneTags, marks, Fail);
                    // 7. 计数必须带窗口
                    if (trigger.Count != null)
                    {
                        bool events = trigger.Count.Events.HasValue, skills = trigger.Count.Skills is { Length: > 0 };
                        if (events == skills) Fail($"trigger {trigger.Id}: Count needs exactly one of Events or Skills");
                        if (!(trigger.Count.Window > 0)) Fail($"trigger {trigger.Id}: Count needs Window");
                        if (events && trigger.Count.Events < 1) Fail($"trigger {trigger.Id}: Events must be at least 1");
                        if (trigger.Count.MinGap < 0 || trigger.Count.Skills?.Any(string.IsNullOrWhiteSpace) == true) Fail($"trigger {trigger.Id}: invalid Count");
                        foreach (var reset in trigger.Count.ResetOn ?? Array.Empty<string>())
                        {
                            // “#触发器Id”指向同规则内的触发器，“事件|类:取值”还要求标签已登记
                            if (reset.StartsWith('#')) { if (!rule.Triggers.Any(t => t.Id == reset.Substring(1))) Fail($"trigger {trigger.Id}: unknown ResetOn {reset}"); continue; }
                            var parts = reset.Split('|');
                            if (!tags.IsEvent(parts[0]) || parts.Length > 2 || parts.Length == 2 && !(parts[1].Contains(':') && tags.Has(parts[1].Split(':')[0], parts[1].Split(':')[1])))
                                Fail($"trigger {trigger.Id}: unknown ResetOn {reset}");
                        }
                    }
                    if (trigger.Limit != null && (trigger.Limit.Cooldown < 0 || trigger.Limit.PerTargetCooldown < 0 || trigger.Limit.PerWindow < 1 || trigger.Limit.Targets < 1)) Fail($"trigger {trigger.Id}: invalid Limit");
                    // 10. 联动不触发联动由引擎保证
                    hasCost |= trigger.Cost;
                    hasBenefit |= !trigger.Cost && (trigger.Do?.Count ?? 0) > 0;
                }
                // 11. 注视与异变必须收益与代价成对；异变第二章起投放
                if (RuleSchema.PairedSources.Contains(rule.Source.Type) && !(hasCost && hasBenefit)) Fail($"{rule.Source.Type} rules need both a benefit and a cost");
                if (rule.Source.Type == "mutation" && chapter < 2) Fail("mutation rules start at chapter 2");
                // 12. 可知层级不超前
                int lore = Level(RuleSchema.NormalizeLore(rule.Lore)), allowed = Level(RuleSchema.MaxLore(chapter));
                if (lore < 1 || lore > 4) Fail($"unknown Lore {rule.Lore}");
                if (lore > allowed) Fail($"Lore {rule.Lore} cannot appear in chapter {chapter}");
                // 13. 血源内容第四章起
                if (rule.Path == "blood" && chapter < 4) Fail("blood path rules start at chapter 4");
                if (!string.IsNullOrEmpty(rule.Path) && !tags.Has("path", rule.Path)) Fail($"unknown path {rule.Path}");
                // 14. 潮型规则必须声明合法潮型
                if (rule.Source.Type == "tide" && !tags.Has("tide", rule.Source.Tide)) Fail($"tide rule needs a valid Tide, got {rule.Source.Tide}");
                // 15. 显示文本不含禁用词
                string banned = tags.BannedTermIn(rule.Name) ?? tags.BannedTermIn(rule.English);
                if (banned != null) Fail($"text contains banned term {banned}");
            }
            // 2. 循环前置
            foreach (var rule in byId.Values)
            {
                var seen = new HashSet<string> { rule.Id };
                var stack = new Stack<string>(rule.Source.Requires ?? new());
                while (stack.Count > 0)
                {
                    string id = stack.Pop();
                    if (!seen.Add(id)) throw new InvalidOperationException($"rule {rule.Id}: Requires cycle at {id}");
                    if (byId.TryGetValue(id, out var next)) foreach (var r in next.Source.Requires ?? new()) stack.Push(r);
                }
            }
            return rules.Select(r => r.Rule).ToList();
        }

        static void CheckModifier(ModifierDef m, StatCatalog stats, Action<string> fail)
        {
            if (m == null || !stats.Contains(m.Stat)) { fail($"unknown stat {m?.Stat}"); return; }
            var def = stats[m.Stat];
            float value = m.Op switch { ModOp.Flat => def.Base + m.Value, ModOp.Increased => def.Base * (1 + m.Value), ModOp.More => def.Base * (1 + m.Value), _ => m.Value };
            if (value > def.Cap + 1e-6f) fail($"modifier on {m.Stat} reaches {value:0.##} above cap {def.Cap:0.##}");
        }

        static void CheckReferences(string source, TriggerDef trigger, StatCatalog stats, TagCatalog tags, ContentRefs refs, HashSet<string> zoneTags, HashSet<string> marks, Action<string> fail)
        {
            void Need(bool ok, string what) { if (!ok) fail($"trigger {trigger.Id}: unknown {what}"); }
            foreach (var c in trigger.Where ?? new())
            {
                if (c == null) continue;
                if (RuleSchema.TagChecks.TryGetValue(c.Check, out var tag))
                {
                    Need(c.Is != null && (tag.Class switch
                    {
                        "skill" => refs.Skills.Contains(c.Is),
                        "weapon" => refs.Weapons.Contains(c.Is),
                        "zone" => zoneTags.Contains(c.Is),
                        "zone_owner" => c.Is != null,
                        "mark" => marks.Contains(c.Is),
                        "element" => tags.HasType(c.Is),
                        _ => tags.Has(tag.Class, c.Is),
                    }), $"{c.Check} {c.Is}");
                }
                else if (c.Check == "tide_is") Need(tags.Has("tide", c.Is), $"tide {c.Is}");
                else if (c.Check == "has_rule") Need(c.Is != null, "rule Id");
            }
            foreach (var e in trigger.Do ?? new())
            {
                if (e == null || !RuleSchema.Effects.Contains(e.Effect)) { fail($"trigger {trigger.Id}: unknown effect {e?.Effect}"); continue; }
                if (refs.Executors.TryGetValue(source, out var supported) && !supported.Contains(e.Effect)) { fail($"trigger {trigger.Id}: {source} rules have no executor for effect {e.Effect}"); continue; }
                if (e.Effect == "buff") { Need(tags.IsEvent(e.ConsumeOn) || e.ConsumeOn == null, $"ConsumeOn {e.ConsumeOn}"); Need(e.Stat != null && stats.Contains(e.Stat) && e.Op != null, $"buff stat {e.Stat} or Op"); }
                if (e.Effect is "damage_area" or "damage_target") Need(e.Element == null || tags.HasType(e.Element), $"Element {e.Element}");
                if (e.Effect is "status" or "consume_status") Need(tags.Has("status", e.Status ?? e.Tag), $"status {e.Status ?? e.Tag}");
                if (e.Effect == "cast_skill") Need(refs.Skills.Contains(e.Skill), $"skill {e.Skill}");
                if (e.Effect == "damage_target") Need(e.ConsumeMark == null || marks.Contains(e.ConsumeMark), $"mark {e.ConsumeMark}");
                if (e.Effect == "projectile") Need(e.Power != null && e.Speed != null, "projectile Power or Speed");
                if (e.Effect == "unmark") Need(e.Tag != null && marks.Contains(e.Tag), $"mark {e.Tag}");
            }
        }

        static int Level(string lore) => lore switch { "L1" => 1, "L2" => 2, "L3" => 3, "L4" => 4, _ => 0 };
    }
}
