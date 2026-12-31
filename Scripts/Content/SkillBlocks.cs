using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace Content
{
    /// <summary>
    /// 积木参数。可以写成常数，也可以写成由变量和常数组成的表达式，如 power、power*0.65、delay+0.5。
    /// 表达式从左到右计算，不区分优先级。变量由游戏层按术法提供，取值见 SkillSchema.Variables。
    /// </summary>
    [JsonConverter(typeof(BlockValueJson))]
    public sealed class BlockValue
    {
        readonly (char Op, float Number, string Name)[] terms;

        BlockValue((char Op, float Number, string Name)[] terms) { this.terms = terms; }

        /// <summary>解析一个参数表达式。</summary>
        /// <param name="text">表达式。</param>
        public static BlockValue Parse(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) throw new InvalidOperationException("Empty block value");
            var parts = Regex.Split(text.Replace(" ", ""), @"([*+])");
            if (parts.Length % 2 == 0) throw new InvalidOperationException($"Invalid block value {text}");
            var list = new List<(char, float, string)>();
            for (int i = 0; i < parts.Length; i += 2)
            {
                string part = parts[i];
                bool number = float.TryParse(part, NumberStyles.Float, CultureInfo.InvariantCulture, out var value);
                if (part.Length == 0 || !number && !Regex.IsMatch(part, "^[a-z_]+$")) throw new InvalidOperationException($"Invalid block value {text}");
                list.Add((i == 0 ? '+' : parts[i - 1][0], value, number ? null : part));
            }
            return new(list.ToArray());
        }

        /// <summary>表达式里引用的变量名。</summary>
        public IEnumerable<string> Names => terms.Where(t => t.Name != null).Select(t => t.Name);

        /// <summary>按给定的变量求值。</summary>
        /// <param name="variables">变量取值。</param>
        public float Eval(Func<string, float> variables)
        {
            float value = 0;
            foreach (var t in terms)
            {
                float x = t.Name == null ? t.Number : variables(t.Name);
                value = t.Op == '*' ? value * x : value + x;
            }
            return value;
        }

        public override string ToString() => string.Concat(terms.Select(t => (t.Op == '*' ? "*" : "") + (t.Name ?? t.Number.ToString(CultureInfo.InvariantCulture))));
    }

    /// <summary>积木参数的 JSON 读取：数字按常数，字符串按表达式。</summary>
    public sealed class BlockValueJson : JsonConverter<BlockValue>
    {
        /// <summary>读取参数。</summary>
        public override BlockValue Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options) => BlockValue.Parse(
            reader.TokenType == JsonTokenType.Number ? reader.GetDouble().ToString(CultureInfo.InvariantCulture) : reader.GetString());

        /// <summary>写出参数。</summary>
        public override void Write(Utf8JsonWriter writer, BlockValue value, JsonSerializerOptions options) => writer.WriteStringValue(value.ToString());
    }

    /// <summary>积木的生效条件。写出的项全部满足才执行，没写的项不限制。</summary>
    public sealed record BlockWhen(int? Branch, int? Awaken, bool? Manual);

    /// <summary>末轮缩放：星陨收星专精让最后一轮范围缩小、威力翻倍。</summary>
    public sealed record FinalScale(BlockValue Radius, BlockValue Power);

    /// <summary>
    /// 一块积木。Block 取值见 SkillSchema.Blocks，其余字段按积木选用，未使用的保持 null。
    /// </summary>
    public sealed record BlockDef(string Block, BlockWhen When, BlockValue Count, BlockValue Delay, BlockValue Interval, BlockValue Radius, BlockValue Power,
        BlockValue Time, BlockValue Value, BlockValue Speed, BlockValue Spread, BlockValue Duration, bool? Follow, bool? LesserOnly, bool? IdleOnly,
        string Mark, BlockWhen Detonate, BlockWhen PoisonBlade, BlockValue LoneBonus, BlockWhen LoneBonusWhen, BlockWhen FinalWhen, FinalScale Final);

    /// <summary>
    /// 一个术法的积木组合。Targeting 决定手动施放时的瞄准方式；Reach 是副技自动施放的搜索范围；
    /// Requires 是施放前提；Blocks 按顺序执行。
    /// </summary>
    public sealed record SkillPlan(string Id, string Targeting, string Reach, string[] Requires, List<BlockDef> Blocks);

    /// <summary>技能文件 skills.json 的根对象。</summary>
    public sealed record SkillFile(List<SkillPlan> Skills);

    /// <summary>积木格式中由代码固定的取值集合。新增取值需要代码支持。</summary>
    public static class SkillSchema
    {
        /// <summary>允许的积木。</summary>
        public static readonly HashSet<string> Blocks = new()
        { "fan", "chain", "delayed_zones", "area_damage", "slow", "stagger", "consume_mark", "flash", "haste", "heal", "barrier", "refresh_roll" };
        /// <summary>手动施放的瞄准方式：self 以自身为中心，direction 沿瞄准方向，point 落在瞄准点。</summary>
        public static readonly HashSet<string> Targetings = new() { "self", "direction", "point" };
        /// <summary>副技自动施放的搜索范围：area 取术法范围，range 取射程，projectile 取自动范围与弹速乘 0.85 的较小值，auto_range 取自动范围。</summary>
        public static readonly HashSet<string> Reaches = new() { "area", "range", "projectile", "auto_range" };
        /// <summary>施放前提：enemy_in_range 范围内须有可见敌人，hp_missing 生命未满。</summary>
        public static readonly HashSet<string> Requires = new() { "enemy_in_range", "hp_missing" };
        /// <summary>参数表达式可用的变量。</summary>
        public static readonly HashSet<string> Variables = new()
        { "power", "area", "heal", "step_time", "haste_value", "shots", "waves", "targets", "speed", "spread", "delay", "interval", "range", "duration", "slow_time" };
        /// <summary>每种积木必须填写的参数。</summary>
        public static readonly Dictionary<string, string[]> Required = new()
        {
            ["fan"] = new[] { "Count", "Power", "Speed", "Spread", "Radius" },
            ["chain"] = new[] { "Count", "Radius", "Power" },
            ["delayed_zones"] = new[] { "Count", "Delay", "Radius", "Power" },
            ["area_damage"] = new[] { "Radius", "Power" },
            ["slow"] = new[] { "Radius", "Duration" },
            ["stagger"] = new[] { "Radius", "Duration" },
            ["flash"] = new[] { "Radius" },
            ["haste"] = new[] { "Time", "Value" },
            ["heal"] = new[] { "Power" },
            ["barrier"] = new[] { "Power" },
        };
    }

    /// <summary>
    /// 积木表。加载技能文件并保证 Id 唯一、取值合法、参数齐全，且与技能目录一一对应。
    /// </summary>
    public sealed class SkillCatalog
    {
        /// <summary>按术法 Id 索引的积木组合。</summary>
        public IReadOnlyDictionary<string, SkillPlan> ById { get; }

        /// <summary>用积木组合列表构造并校验。</summary>
        /// <param name="plans">积木组合。</param>
        public SkillCatalog(IEnumerable<SkillPlan> plans)
        {
            var byId = new Dictionary<string, SkillPlan>();
            foreach (var entry in plans)
            {
                var plan = entry;
                if (plan?.Blocks == null || string.IsNullOrWhiteSpace(plan.Id)) throw new InvalidOperationException("Skill plan without Id or Blocks");
                plan = plan with { Requires = plan.Requires ?? Array.Empty<string>() };
                if (!byId.TryAdd(plan.Id, plan)) throw new InvalidOperationException($"Duplicate skill plan {plan.Id}");
                void Fail(string message) => throw new InvalidOperationException($"skill {plan.Id}: {message}");
                if (!SkillSchema.Targetings.Contains(plan.Targeting)) Fail($"unknown Targeting {plan.Targeting}");
                if (!SkillSchema.Reaches.Contains(plan.Reach)) Fail($"unknown Reach {plan.Reach}");
                if ((plan.Requires ?? Array.Empty<string>()).Any(r => !SkillSchema.Requires.Contains(r))) Fail("unknown Requires");
                if (plan.Blocks.Count == 0) Fail("no blocks");
                for (int i = 0; i < plan.Blocks.Count; i++)
                {
                    var block = plan.Blocks[i];
                    if (block == null || !SkillSchema.Blocks.Contains(block.Block)) { Fail($"block {i}: unknown {block?.Block}"); continue; }
                    void Block(string message) => Fail($"block {i} {block.Block}: {message}");
                    if (!SkillSchema.Required.TryGetValue(block.Block, out var required)) required = Array.Empty<string>();
                    foreach (var name in required)
                        if (typeof(BlockDef).GetProperty(name)?.GetValue(block) is not BlockValue value) Block($"needs {name}");
                    if (block.Block == "consume_mark" && string.IsNullOrEmpty(block.Mark)) Block("needs Mark");
                    if (block.Block == "delayed_zones" && (block.Final == null) != (block.FinalWhen == null)) Block("Final and FinalWhen go together");
                    if (block.Block == "chain" && (block.LoneBonus == null) != (block.LoneBonusWhen == null)) Block("LoneBonus and LoneBonusWhen go together");
                    foreach (var property in typeof(BlockDef).GetProperties())
                    {
                        if (property.GetValue(block) is not BlockValue arg) continue;
                        foreach (var name in arg.Names) if (!SkillSchema.Variables.Contains(name)) Block($"unknown variable {name} in {property.Name}");
                    }
                }
            }
            ById = byId;
        }

        /// <summary>要求积木表与技能目录一一对应。</summary>
        /// <param name="skillIds">技能目录里的术法 Id。</param>
        public void Cover(IEnumerable<string> skillIds)
        {
            foreach (var id in skillIds) if (!ById.ContainsKey(id)) throw new InvalidOperationException($"skill {id} has no plan");
            foreach (var id in ById.Keys) if (!skillIds.Contains(id)) throw new InvalidOperationException($"skill plan {id} has no skill");
        }

        /// <summary>从 skills.json 的文本构造。</summary>
        /// <param name="json">文件内容。</param>
        public static SkillCatalog FromJson(string json)
        {
            var file = JsonSerializer.Deserialize<SkillFile>(json, ContentLoader.JsonOptions) ?? throw new InvalidOperationException("Empty skills.json");
            return new(file.Skills ?? throw new InvalidOperationException("skills.json has no Skills"));
        }
    }
}
