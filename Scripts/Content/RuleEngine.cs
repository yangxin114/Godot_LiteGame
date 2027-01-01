using System;
using System.Collections.Generic;
using System.Linq;

namespace Content
{
    /// <summary>效果执行接口。规则引擎只决定“何时触发”，由游戏层解释每个效果。</summary>
    public interface IRuleEffects
    {
        /// <summary>这个执行器能解释的效果名。规则里出现其他效果时，校验与引擎装载都会拒绝。</summary>
        IReadOnlyCollection<string> Effects { get; }
        /// <summary>执行一个效果。</summary>
        /// <param name="effect">效果定义。</param>
        /// <param name="firing">本次触发的上下文。</param>
        void Apply(EffectDef effect, RuleFiring firing);
    }

    /// <summary>一次触发的完整上下文，交给效果执行器。</summary>
    public sealed class RuleFiring
    {
        /// <summary>触发的规则。</summary>
        public RuleDef Rule { get; init; }
        /// <summary>触发的触发器。</summary>
        public TriggerDef Trigger { get; init; }
        /// <summary>引起触发的事件。</summary>
        public EventContext Context { get; init; }
        /// <summary>单次最多影响的目标数，null 表示不限。</summary>
        public int? Targets { get; init; }
    }

    /// <summary>规则中单个触发器的运行时状态：冷却、计数与窗口。</summary>
    sealed class TriggerState
    {
        public float ReadyAt = float.NegativeInfinity, WindowStart = float.NegativeInfinity;
        public int WindowFires;
        public object CastKey;
        public readonly List<float> Stamps = new();
        public readonly Dictionary<string, float> SkillStamps = new();
        public readonly Dictionary<object, float> TargetReadyAt = new(ReferenceEqualityComparer.Instance);
    }

    /// <summary>
    /// 规则引擎。持有已激活的规则，接收事件，按“条件 → 计数 → 限制 → 效果”的顺序处理。
    /// 规则的永久修饰符写入属性容器，移除规则时一并移除。
    /// </summary>
    public sealed class RuleEngine
    {
        readonly StatBlock stats;
        readonly IRuleEffects effects;
        readonly Dictionary<string, RuleDef> active = new();
        readonly Dictionary<string, TriggerState[]> states = new();
        readonly Dictionary<string, object> sources = new();

        /// <summary>构造。</summary>
        /// <param name="stats">属性容器，规则的永久修饰符写入这里。</param>
        /// <param name="effects">效果执行器。</param>
        public RuleEngine(StatBlock stats, IRuleEffects effects) { this.stats = stats; this.effects = effects; }

        /// <summary>当前生效的规则 Id。</summary>
        public IEnumerable<string> ActiveRules => active.Keys;
        /// <summary>当前生效的触发器总数。</summary>
        public int TriggerCount { get; private set; }
        /// <summary>本次远征的潮型，null 表示尚未确定。</summary>
        public string Tide { get; private set; }

        /// <summary>
        /// 激活一条规则。前置规则必须已激活；触发器总数不得超过上限；潮型规则只能有一种潮型。
        /// </summary>
        /// <param name="rule">规则。</param>
        public void Add(RuleDef rule)
        {
            if (rule?.Source == null) throw new InvalidOperationException("Rule without Source");
            if (active.ContainsKey(rule.Id)) return;
            if (rule.Source.Requires != null)
                foreach (var id in rule.Source.Requires)
                    if (!active.ContainsKey(id)) throw new InvalidOperationException($"Rule {rule.Id} requires {id}");
            int count = rule.Triggers?.Count ?? 0;
            if (TriggerCount + count > RuleSchema.MaxTriggers) throw new InvalidOperationException($"Rule {rule.Id} exceeds {RuleSchema.MaxTriggers} triggers");
            if (rule.Source.Type == "tide")
            {
                if (string.IsNullOrEmpty(rule.Source.Tide)) throw new InvalidOperationException($"Tide rule {rule.Id} has no Tide");
                if (Tide != null && Tide != rule.Source.Tide) throw new InvalidOperationException($"Rule {rule.Id} needs tide {rule.Source.Tide}, expedition has {Tide}");
                Tide = rule.Source.Tide;
            }
            foreach (var trigger in rule.Triggers ?? new())
                foreach (var effect in trigger.Do ?? new())
                    if (!effects.Effects.Contains(effect.Effect))
                        throw new InvalidOperationException($"Rule {rule.Id} trigger {trigger.Id}: no executor for effect {effect.Effect}");
            active.Add(rule.Id, rule);
            var source = new object();
            sources.Add(rule.Id, source);
            TriggerCount += count;
            if (rule.Mods != null)
                foreach (var m in rule.Mods) stats.Add(m.Stat, m.Op, m.Value, 0, m.Tags, source);
            states[rule.Id] = new TriggerState[count];
            for (int i = 0; i < count; i++) states[rule.Id][i] = new TriggerState();
        }

        /// <summary>Flat and relative modifiers the active rules add to one stat. Combat, gear comparison and the panel all read through here.</summary>
        public void Modifiers(string stat, out float flat, out float increased)
        {
            flat = 0; increased = 0;
            foreach (var rule in active.Values)
                foreach (var m in rule.Mods ?? new())
                    if (m.Stat == stat) { if (m.Op == ModOp.Flat) flat += m.Value; else if (m.Op != ModOp.Override) increased += m.Value; }
        }

        /// <summary>移除一条规则及其修饰符和运行时状态。</summary>
        /// <param name="id">规则 Id。</param>
        /// <returns>是否移除了规则。</returns>
        public bool Remove(string id)
        {
            if (!active.Remove(id)) return false;
            stats.RemoveBySource(sources[id]);
            sources.Remove(id);
            TriggerCount -= states[id].Length;
            states.Remove(id);
            return true;
        }

        /// <summary>移除全部规则与修饰符，潮型复位。离场与新开局时调用。</summary>
        public void Clear()
        {
            foreach (var source in sources.Values) stats.RemoveBySource(source);
            active.Clear(); states.Clear(); sources.Clear();
            TriggerCount = 0; Tide = null;
        }

        /// <summary>
        /// 处理一个事件。对所有规则的匹配触发器逐个求值并触发。
        /// </summary>
        /// <param name="ctx">结算上下文。</param>
        public void Handle(EventContext ctx)
        {
            if (ctx == null) return;
            foreach (var pair in active)
            {
                // 校验规则 10：联动追加产生的命中不再触发其他联动
                if (ctx.Reaction && pair.Value.Source.Type == "reaction") continue;
                var triggers = pair.Value.Triggers;
                if (triggers == null) continue;
                var ruleStates = states[pair.Key];
                for (int i = 0; i < triggers.Count; i++)
                {
                    var trigger = triggers[i];
                    var state = ruleStates[i];
                    var count = trigger.Count;
                    // ResetOn 指定事件或带标签的事件，在事件名筛选之前处理；“#触发器”在对应触发器触发后处理
                    if (count?.ResetOn != null && ResetsOn(count.ResetOn, ctx)) { state.Stamps.Clear(); state.SkillStamps.Clear(); }
                    if (trigger.On != ctx.Event || !Passes(trigger.Where, ctx)) continue;
                    var limit = trigger.Limit ?? new LimitDef(null, null, false, null, null, null, false);
                    if (limit.NeedsTarget && ctx.Target == null) continue;
                    if (!SatisfiesCount(count, state, ctx)) continue;
                    if (!WithinLimits(limit, state, ctx)) continue;
                    state.Stamps.Clear(); state.SkillStamps.Clear();
                    ApplyLimits(limit, state, ctx);
                    var firing = new RuleFiring { Rule = pair.Value, Trigger = trigger, Context = ctx, Targets = limit.Targets };
                    foreach (var effect in trigger.Do ?? new()) effects.Apply(effect, firing);
                    // 同规则里写明“#本触发器”的计数随之清零
                    for (int j = 0; j < triggers.Count; j++)
                        if (j != i && triggers[j].Count?.ResetOn != null && triggers[j].Count.ResetOn.Contains("#" + trigger.Id)) { ruleStates[j].Stamps.Clear(); ruleStates[j].SkillStamps.Clear(); }
                }
            }
        }
        /// <summary>判断事件是否命中任一重置项：事件名，或事件名加“类:取值”标签。</summary>
        static bool ResetsOn(string[] resetOn, EventContext ctx)
        {
            foreach (var reset in resetOn)
            {
                if (reset.StartsWith('#')) continue;
                int bar = reset.IndexOf('|');
                if (reset == ctx.Event || bar > 0 && reset.Substring(0, bar) == ctx.Event && ctx.Has(reset.Substring(bar + 1))) return true;
            }
            return false;
        }
        /// <summary>判断触发器的全部条件，全部满足才通过。</summary>
        bool Passes(List<ConditionDef> where, EventContext ctx)
        {
            if (where == null) return true;
            foreach (var c in where)
            {
                if (c == null) continue;
                bool ok = c.Check switch
                {
                    "manual" => ctx.Manual,
                    "reaction" => ctx.Reaction == (c.Is != "false"),
                    "player_hp_below" => Number(ctx, "hp_ratio") < (c.Value ?? 0),
                    "souls_carried_min" => Number(ctx, "souls") >= (c.Value ?? 0),
                    "has_rule" => c.Is != null && active.ContainsKey(c.Is),
                    "tide_is" => Tide == c.Is,
                    _ => RuleSchema.TagChecks.TryGetValue(c.Check, out var tag)
                            && (tag.OnTarget ? ctx.TargetHas(tag.Class + ":" + c.Is) : ctx.Has(tag.Class + ":" + c.Is)),
                };
                if (ok == c.Not) return false;
            }
            return true;
        }

        static float Number(EventContext ctx, string key) => ctx.Numbers.TryGetValue(key, out var v) ? v : 0;

        /// <summary>
        /// 更新计数状态并判断是否满足。没有 Count 的触发器恒满足。
        /// 累计次数形态：窗口内的事件数达到 Events，且相邻两次间隔不小于 MinGap。
        /// 依次完成形态：窗口内出现过 Skills 列表里的全部技能。
        /// </summary>
        static bool SatisfiesCount(CountDef count, TriggerState state, EventContext ctx)
        {
            if (count == null) return true;
            if (count.Skills is { Length: > 0 })
            {
                string skill = count.Skills.FirstOrDefault(s => ctx.Has("skill:" + s));
                if (skill == null) return false;
                foreach (var key in state.SkillStamps.Keys.ToArray()) if (ctx.Time - state.SkillStamps[key] > count.Window) state.SkillStamps.Remove(key);
                state.SkillStamps[skill] = ctx.Time;
                return count.Skills.All(s => state.SkillStamps.ContainsKey(s));
            }
            state.Stamps.RemoveAll(t => ctx.Time - t > count.Window);
            if (state.Stamps.Count > 0 && ctx.Time - state.Stamps[^1] < (count.MinGap ?? 0)) return false;
            state.Stamps.Add(ctx.Time);
            return state.Stamps.Count >= count.Events;
        }

        /// <summary>判断冷却、每次施放、窗口次数与目标冷却是否允许触发。</summary>
        static bool WithinLimits(LimitDef limit, TriggerState state, EventContext ctx)
        {
            if (ctx.Time < state.ReadyAt) return false;
            if (limit.PerTargetCooldown != null)
            {
                // Dead or removed targets never fire again; drop their entries once expired so the table stays bounded.
                if (state.TargetReadyAt.Count > 0)
                    foreach (var gone in state.TargetReadyAt.Where(p => p.Value <= ctx.Time).Select(p => p.Key).ToArray()) state.TargetReadyAt.Remove(gone);
                if (ctx.Target != null && ctx.Time < TargetReady(state, ctx.Target)) return false;
            }
            if (limit.OncePerCast && SameCast(CastKey(ctx), state.CastKey)) return false;
            if (limit.PerWindow != null && state.WindowFires >= limit.PerWindow && ctx.Time - state.WindowStart <= (limit.Window ?? 0)) return false;
            return true;
        }

        /// <summary>记录本次触发带来的冷却、施放标识与窗口次数。</summary>
        static void ApplyLimits(LimitDef limit, TriggerState state, EventContext ctx)
        {
            if (limit.Cooldown != null) state.ReadyAt = ctx.Time + limit.Cooldown.Value;
            if (limit.PerTargetCooldown != null && ctx.Target != null) state.TargetReadyAt[ctx.Target] = ctx.Time + limit.PerTargetCooldown.Value;
            if (limit.OncePerCast) state.CastKey = CastKey(ctx);
            if (limit.PerWindow != null)
            {
                if (ctx.Time - state.WindowStart > (limit.Window ?? 0)) { state.WindowStart = ctx.Time; state.WindowFires = 0; }
                state.WindowFires++;
            }
        }

        static bool SameCast(object a, object b) => a != null && b != null && Equals(a, b);

        static float TargetReady(TriggerState state, object target) => state.TargetReadyAt.TryGetValue(target, out var t) ? t : float.NegativeInfinity;

        /// <summary>每次施放的标识：优先取上下文里的 cast_id，否则取事件来源对象。</summary>
        static object CastKey(EventContext ctx) => ctx.Numbers.TryGetValue("cast_id", out var id) ? id : ctx.Source;
    }
}
