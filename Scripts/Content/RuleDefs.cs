using System;
using System.Collections.Generic;

namespace Content
{
    /// <summary>规则来源。Type 取值见 RuleSchema.Sources；Requires 是前置规则 Id；Tide 仅潮型规则使用。</summary>
    public sealed record SourceDef(string Type, List<string> Requires, string Tide);
    /// <summary>规则内的属性修饰符，字段含义与 StatBlock.Add 一致。</summary>
    public sealed record ModifierDef(string Stat, ModOp Op, float Value, float Duration, string[] Tags);
    /// <summary>条件。Check 取值见 RuleSchema.Checks；Is 是标签或 Id；Value 是阈值；Not 为 true 时条件取反。</summary>
    public sealed record ConditionDef(string Check, string Is, float? Value, bool Not = false);
    /// <summary>
    /// 计数。Events 形态累计次数，Skills 形态要求依次施放全部技能，两者都需要 Window。
    /// ResetOn 每项写一个事件名；写成“事件|类:取值”时只在该事件带有此标签才清零；写成“#触发器Id”时在同规则该触发器触发后清零。
    /// </summary>
    public sealed record CountDef(int? Events, float? MinGap, float? Window, string[] ResetOn, string[] Skills);
    /// <summary>触发限制。</summary>
    public sealed record LimitDef(float? Cooldown, float? PerTargetCooldown, bool OncePerCast, int? PerWindow, float? Window, int? Targets, bool NeedsTarget);
    /// <summary>效果。Effect 取值见 RuleSchema.Effects，其余字段按效果选用，未使用的保持 null。</summary>
    public sealed record EffectDef(string Effect, float? Radius, float? Power, string Element, string[] Tags, float? Repeat, float? Interval,
        string Status, int? TargetLimit, float? Duration, string Tag, bool? Follow, string Stat, ModOp? Op, float? Value, string ConsumeOn,
        string ConsumeMark, float? Cooldown, string Skill, string At, string Target, bool? Pierce = null, float? Speed = null);
    /// <summary>触发器：事件、条件、计数、限制与效果。</summary>
    public sealed record TriggerDef(string Id, string On, List<ConditionDef> Where, CountDef Count, LimitDef Limit, List<EffectDef> Do, bool Cost);
    /// <summary>一条规则。Lore 取 L1 至 L4，默认 L1；Chapter 是最早投放的章节，默认 1。</summary>
    public sealed record RuleDef(string Id, string Name, string English, SourceDef Source, List<ModifierDef> Mods, List<TriggerDef> Triggers,
        List<ModifierDef> Costs, string Path, string Lore, int Chapter);
    /// <summary>规则文件的根对象。</summary>
    public sealed record RuleFile(List<RuleDef> Rules);

    /// <summary>规则格式中由代码固定的取值集合。新增取值需要代码支持。</summary>
    public static class RuleSchema
    {
        /// <summary>允许的来源类型。</summary>
        public static readonly HashSet<string> Sources = new()
        { "talent", "perk", "resonance", "reaction", "combo", "seal", "legacy", "gaze", "affix", "relic", "item", "tide", "mutation" };
        /// <summary>允许的条件。</summary>
        public static readonly HashSet<string> Checks = new()
        { "source_is", "skill_is", "element_is", "manual", "reaction", "target_kind", "target_role", "target_state", "target_status", "zone_tag", "zone_owner",
          "player_hp_below", "souls_carried_min", "weapon_is", "weapon_class_is", "self_state", "hit_is", "volley_is", "has_rule", "self_has_mark", "move_type_is", "tide_is" };
        /// <summary>允许的效果。</summary>
        public static readonly HashSet<string> Effects = new()
        { "damage_area", "damage_target", "consume_status", "zone", "remove_zone", "heal", "barrier", "buff", "dash_cooldown", "settle_rift", "mana", "essence",
          "coin", "cast_skill", "mark", "status", "pull", "push", "projectile", "volley", "unmark" };
        /// <summary>条件 Check 到标签类的对应。条件判断 ctx 或目标是否带有“类:Is”。</summary>
        public static readonly Dictionary<string, (string Class, bool OnTarget)> TagChecks = new()
        {
            ["source_is"] = ("source", false), ["skill_is"] = ("skill", false), ["element_is"] = ("element", false),
            ["target_kind"] = ("kind", true), ["target_role"] = ("role", true), ["target_state"] = ("state", true), ["target_status"] = ("status", true),
            ["zone_tag"] = ("zone", false), ["zone_owner"] = ("zone_owner", false), ["weapon_is"] = ("weapon", false),
            ["self_has_mark"] = ("mark", false), ["move_type_is"] = ("move", false), ["self_state"] = ("self", false), ["hit_is"] = ("hit", false), ["volley_is"] = ("volley", false),
            ["weapon_class_is"] = ("weapon_class", false),
        };
        /// <summary>收益与代价必须成对的来源。</summary>
        public static readonly HashSet<string> PairedSources = new() { "gaze", "mutation" };
        /// <summary>单个角色同时生效的触发器上限。</summary>
        public const int MaxTriggers = 64;
        /// <summary>L4 在首发五章内不投放，因此需要的最小章节号。</summary>
        public const int Lore4Chapter = 6;

        /// <summary>规范化可知层级，空值按 L1。</summary>
        /// <param name="lore">层级文本。</param>
        public static string NormalizeLore(string lore) => string.IsNullOrEmpty(lore) ? "L1" : lore.ToUpperInvariant();

        /// <summary>某一章允许投放的最高可知层级：第一章 L1，第二章 L2，第三章起 L3，Lore4Chapter 起 L4。</summary>
        /// <param name="chapter">章节号，从 1 开始。</param>
        public static string MaxLore(int chapter) => chapter >= Lore4Chapter ? "L4" : chapter >= 3 ? "L3" : chapter == 2 ? "L2" : "L1";
    }
}
