using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace Content
{
    /// <summary>
    /// 标签表。定义伤害类型、各标签类的合法取值、事件清单与禁用词。
    /// 数据来源：res://Data/Content/tags.json。
    /// </summary>
    public sealed class TagCatalog
    {
        /// <summary>伤害类型。Key 是结算标签里的取值，Prefix 是对应属性的前缀，物理为空。</summary>
        public sealed record DamageType(string Key, string Name, string English, string Prefix);
        /// <summary>一个标签类，如来源、招式类别、状态标记。</summary>
        public sealed record TagClass(string Key, string Name, string English, string[] Values);

        /// <summary>伤害类型。</summary>
        public IReadOnlyList<DamageType> Types { get; }
        /// <summary>标签类。</summary>
        public IReadOnlyList<TagClass> Classes { get; }
        /// <summary>已注册的事件名。</summary>
        public IReadOnlyList<string> Events { get; }
        /// <summary>显示文本中不允许出现的词。</summary>
        public IReadOnlyList<string> BannedTerms { get; }

        readonly Dictionary<string, HashSet<string>> values = new();
        readonly Dictionary<string, DamageType> types = new();

        TagCatalog(List<DamageType> types, List<TagClass> classes, List<string> events, List<string> banned)
        {
            Types = types; Classes = classes; Events = events; BannedTerms = banned;
            foreach (var t in types)
            {
                if (string.IsNullOrWhiteSpace(t.Key)) throw new InvalidOperationException("Damage type without Key");
                if (!this.types.TryAdd(t.Key, t)) throw new InvalidOperationException($"Duplicate damage type {t.Key}");
            }
            foreach (var c in classes)
            {
                if (string.IsNullOrWhiteSpace(c.Key) || c.Values == null || c.Values.Length == 0) throw new InvalidOperationException($"Tag class {c.Key} has no values");
                var set = new HashSet<string>();
                foreach (var v in c.Values) if (!set.Add(v)) throw new InvalidOperationException($"Duplicate tag {c.Key}:{v}");
                if (!values.TryAdd(c.Key, set)) throw new InvalidOperationException($"Duplicate tag class {c.Key}");
            }
            if (events == null || events.Distinct().Count() != events.Count) throw new InvalidOperationException("Events must be unique");
        }

        /// <summary>标签类是否包含该取值。</summary>
        /// <param name="cls">标签类。</param>
        /// <param name="value">取值。</param>
        public bool Has(string cls, string value) => value != null && values.TryGetValue(cls, out var set) && set.Contains(value);

        /// <summary>是否为已注册的伤害类型。</summary>
        /// <param name="key">伤害类型键。</param>
        public bool HasType(string key) => key != null && types.ContainsKey(key);

        /// <summary>某标签类的全部取值。</summary>
        /// <param name="cls">标签类。</param>
        public IReadOnlyCollection<string> Values(string cls) => values.TryGetValue(cls, out var set) ? set : Array.Empty<string>();

        /// <summary>是否为已注册事件。</summary>
        /// <param name="name">事件名。</param>
        public bool IsEvent(string name) => Events.Contains(name);

        /// <summary>伤害类型对应的属性前缀。</summary>
        /// <param name="type">伤害类型键。</param>
        public string PrefixOf(string type) => types.TryGetValue(type, out var t) ? t.Prefix : throw new InvalidOperationException($"Unknown damage type {type}");

        /// <summary>查找文本中的第一个禁用词。</summary>
        /// <param name="text">显示文本。</param>
        /// <returns>命中的禁用词，没有则为 null。</returns>
        public string BannedTermIn(string text)
        {
            if (string.IsNullOrEmpty(text)) return null;
            foreach (var term in BannedTerms) if (text.Contains(term, StringComparison.Ordinal)) return term;
            return null;
        }

        /// <summary>从 tags.json 的文本构造。</summary>
        /// <param name="json">文件内容。</param>
        public static TagCatalog FromJson(string json)
        {
            var file = JsonSerializer.Deserialize<TagFile>(json) ?? throw new InvalidOperationException("Empty tags.json");
            return new TagCatalog(file.DamageTypes ?? new(), file.Classes ?? new(), file.Events ?? new(), file.BannedTerms ?? new());
        }

        /// <summary>
        /// 与属性表交叉校验：除物理外的每个伤害类型都必须有一项类型伤害和一项类型抗性。
        /// </summary>
        /// <param name="stats">属性表。</param>
        public void Validate(StatCatalog stats)
        {
            foreach (var t in Types)
            {
                if (string.IsNullOrEmpty(t.Prefix)) continue;
                if (!stats.Contains(t.Prefix + "_power") || !stats.Contains(t.Prefix + "_resist"))
                    throw new InvalidOperationException($"Damage type {t.Key} lacks power or resist stat");
            }
        }

        sealed class TagFile
        {
            public List<DamageType> DamageTypes { get; set; }
            public List<TagClass> Classes { get; set; }
            public List<string> Events { get; set; }
            public List<string> BannedTerms { get; set; }
        }
    }
}
