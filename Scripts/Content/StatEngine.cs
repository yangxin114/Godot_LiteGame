using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace Content
{
    /// <summary>
    /// 修饰符运算类型。Flat 加数值，Increased 同组相加后乘到结果上，More 各自相乘，Override 直接覆盖。
    /// </summary>
    public enum ModOp { Flat, Increased, More, Override }

    /// <summary>
    /// 属性定义。Id 写入存档，发布后不可改；Base 为基值，Cap 为截断上限。
    /// 数据来源：res://Data/Content/stats.json。
    /// </summary>
    public sealed record StatDef(string Id, string Name, string English, float Base, float Cap, bool Flat, string Group, string Hint, string Info);

    /// <summary>
    /// 一条属性修饰符。Tags 非空时只在结算上下文含全部标签时生效；Duration 大于 0 时到期自动移除。
    /// </summary>
    public sealed class StatModifier
    {
        /// <summary>作用的属性 Id。</summary>
        public string Stat { get; internal set; }
        /// <summary>运算类型。</summary>
        public ModOp Op { get; internal set; }
        /// <summary>数值，百分比用小数。</summary>
        public float Value { get; internal set; }
        /// <summary>持续秒数，0 表示直到来源移除。</summary>
        public float Duration { get; internal set; }
        /// <summary>生效所需的上下文标签。</summary>
        public string[] Tags { get; internal set; } = Array.Empty<string>();
        /// <summary>来源对象，用于批量移除。</summary>
        public object Source { get; internal set; }
        /// <summary>已持续的秒数。</summary>
        public float Age { get; internal set; }

        /// <summary>判断在给定的上下文标签下是否生效。</summary>
        /// <param name="tags">结算上下文标签，可为 null。</param>
        /// <returns>全部所需标签都在上下文中时为 true。</returns>
        internal bool Matches(ICollection<string> tags)
        {
            if (Tags.Length == 0) return true;
            if (tags == null) return false;
            foreach (var t in Tags) if (!tags.Contains(t)) return false;
            return true;
        }
    }

    /// <summary>
    /// 属性表。加载属性定义并保证 Id 唯一、数值合法。
    /// </summary>
    public sealed class StatCatalog
    {
        /// <summary>全部属性，按文件顺序。</summary>
        public IReadOnlyList<StatDef> Stats { get; }
        readonly Dictionary<string, StatDef> byId;

        /// <summary>用属性列表构造并校验。</summary>
        /// <param name="stats">属性定义。</param>
        public StatCatalog(IEnumerable<StatDef> stats)
        {
            Stats = stats.ToList();
            byId = new Dictionary<string, StatDef>();
            foreach (var s in Stats)
            {
                if (string.IsNullOrWhiteSpace(s.Id) || string.IsNullOrWhiteSpace(s.Name)) throw new InvalidOperationException("Stat without Id or Name");
                if (!float.IsFinite(s.Base) || !float.IsFinite(s.Cap) || s.Base < 0 || s.Cap < s.Base) throw new InvalidOperationException($"Invalid stat {s.Id}");
                if (!byId.TryAdd(s.Id, s)) throw new InvalidOperationException($"Duplicate stat {s.Id}");
            }
        }

        /// <summary>按 Id 取属性定义，不存在时抛异常。</summary>
        /// <param name="id">属性 Id。</param>
        public StatDef this[string id] => byId.TryGetValue(id, out var s) ? s : throw new InvalidOperationException($"Unknown stat {id}");

        /// <summary>是否包含该属性。</summary>
        /// <param name="id">属性 Id。</param>
        public bool Contains(string id) => byId.ContainsKey(id);

        /// <summary>从 stats.json 的文本构造。</summary>
        /// <param name="json">文件内容。</param>
        public static StatCatalog FromJson(string json)
        {
            var file = JsonSerializer.Deserialize<StatFile>(json) ?? throw new InvalidOperationException("Empty stats.json");
            return new StatCatalog(file.Stats ?? throw new InvalidOperationException("stats.json has no Stats"));
        }

        sealed class StatFile { public List<StatDef> Stats { get; set; } }
    }

    /// <summary>
    /// 属性容器。基值加修饰符，结果按属性表上限截断。
    /// 计算：先覆盖，否则 (基值 + Flat) × (1 + ΣIncreased) × Π(1 + More)。
    /// </summary>
    public sealed class StatBlock
    {
        readonly StatCatalog catalog;
        readonly Dictionary<string, List<StatModifier>> mods = new();
        readonly Dictionary<string, float> baseValues = new();
        readonly Dictionary<string, float> cache = new();

        /// <summary>构造。</summary>
        /// <param name="catalog">属性表。</param>
        public StatBlock(StatCatalog catalog) { this.catalog = catalog; }

        /// <summary>当前修饰符数量。</summary>
        public int Count { get; private set; }

        /// <summary>读取属性值。</summary>
        /// <param name="id">属性 Id。</param>
        /// <param name="tags">结算上下文标签，决定条件修饰符是否生效。</param>
        /// <returns>截断后的属性值。</returns>
        public float Get(string id, ICollection<string> tags = null)
        {
            var def = catalog[id];
            if (tags == null || tags.Count == 0)
            {
                if (cache.TryGetValue(id, out var cached)) return cached;
                var value = Compute(def, null);
                cache[id] = value;
                return value;
            }
            return Compute(def, tags);
        }

        float Compute(StatDef def, ICollection<string> tags)
        {
            float value = baseValues.TryGetValue(def.Id, out var b) ? b : def.Base, increased = 0, more = 1, over = 0;
            bool overridden = false;
            if (mods.TryGetValue(def.Id, out var list))
                foreach (var m in list)
                {
                    if (!m.Matches(tags)) continue;
                    switch (m.Op)
                    {
                        case ModOp.Flat: value += m.Value; break;
                        case ModOp.Increased: increased += m.Value; break;
                        case ModOp.More: more *= 1 + m.Value; break;
                        default: overridden = true; over = m.Value; break;
                    }
                }
            return Math.Clamp(overridden ? over : value * (1 + increased) * more, 0, def.Cap);
        }

        /// <summary>添加修饰符。</summary>
        /// <param name="stat">属性 Id。</param>
        /// <param name="op">运算类型。</param>
        /// <param name="value">数值。</param>
        /// <param name="duration">持续秒数，0 表示直到移除。</param>
        /// <param name="tags">生效所需的上下文标签。</param>
        /// <param name="source">来源对象，用于批量移除。</param>
        /// <returns>修饰符，调用方保存以便移除。</returns>
        public StatModifier Add(string stat, ModOp op, float value, float duration = 0, string[] tags = null, object source = null)
        {
            if (!float.IsFinite(value)) throw new InvalidOperationException($"Non-finite modifier on {stat}");
            var m = new StatModifier { Stat = stat, Op = op, Value = value, Duration = Math.Max(0, duration), Tags = tags ?? Array.Empty<string>(), Source = source };
            if (!mods.TryGetValue(stat, out var list)) mods[stat] = list = new List<StatModifier>();
            list.Add(m);
            Count++;
            cache.Clear();
            return m;
        }

        /// <summary>移除一条修饰符。</summary>
        /// <param name="m">修饰符。</param>
        public void Remove(StatModifier m)
        {
            if (m != null && mods.TryGetValue(m.Stat, out var list) && list.Remove(m)) { Count--; cache.Clear(); }
        }

        /// <summary>移除某个来源的全部修饰符。</summary>
        /// <param name="source">来源对象。</param>
        /// <returns>移除的数量。</returns>
        public int RemoveBySource(object source)
        {
            int removed = 0;
            foreach (var list in mods.Values) removed += list.RemoveAll(x => x.Source == source);
            if (removed > 0) { Count -= removed; cache.Clear(); }
            return removed;
        }

        /// <summary>覆盖某项属性的基值。用于角色基值与成长。</summary>
        /// <param name="id">属性 Id。</param>
        /// <param name="value">新的基值。</param>
        public void SetBase(string id, float value) { _=catalog[id]; baseValues[id] = value; cache.Clear(); }

        /// <summary>清空全部修饰符与基值覆盖。</summary>
        public void Clear() { mods.Clear(); baseValues.Clear(); cache.Clear(); Count = 0; }

        /// <summary>推进时间并移除到期的修饰符。</summary>
        /// <param name="dt">本帧秒数。</param>
        public void Tick(float dt)
        {
            bool expired = false;
            foreach (var list in mods.Values)
                for (int i = list.Count - 1; i >= 0; i--)
                {
                    var m = list[i];
                    if (m.Duration <= 0) continue;
                    m.Age += dt;
                    if (m.Age < m.Duration) continue;
                    list.RemoveAt(i); Count--; expired = true;
                }
            if (expired) cache.Clear();
        }
    }
}
