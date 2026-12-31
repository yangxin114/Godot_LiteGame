using System;
using System.Collections.Generic;

namespace Content
{
    /// <summary>
    /// 一次事件的结算上下文。携带事件名、三个开关、标签与数值，交给规则引擎判断条件。
    /// 标签统一写成“类:取值”，如 element:ember、status:chill，避免同名冲突。
    /// </summary>
    public sealed class EventContext
    {
        /// <summary>事件名，取值见 tags.json 的 Events。</summary>
        public string Event { get; init; }
        /// <summary>事件发生的游戏时间。</summary>
        public float Time { get; init; }
        /// <summary>玩家主动攻击或施放。持续伤害、魂击、隙印结清、追加反应都不算。</summary>
        public bool Manual { get; init; }
        /// <summary>这一击由联动追加产生。追加反应不触发其他联动。</summary>
        public bool Reaction { get; init; }
        /// <summary>这一击是持续伤害。</summary>
        public bool Dot { get; init; }
        /// <summary>攻击或事件的来源对象。</summary>
        public object Source { get; init; }
        /// <summary>事件的目标对象。</summary>
        public object Target { get; init; }

        /// <summary>攻击、自身与远征的标签。</summary>
        public HashSet<string> Tags { get; } = new();
        /// <summary>目标的标签，如状态标记、身份、种类。</summary>
        public HashSet<string> TargetTags { get; } = new();
        /// <summary>数值上下文，如生命比例、余毒量。</summary>
        public Dictionary<string, float> Numbers { get; } = new();

        /// <summary>附加一个标签。</summary>
        /// <param name="cls">标签类。</param>
        /// <param name="value">取值。</param>
        public EventContext With(string cls, string value) { Tags.Add(cls + ":" + value); return this; }

        /// <summary>给目标附加一个标签。</summary>
        /// <param name="cls">标签类。</param>
        /// <param name="value">取值。</param>
        public EventContext OnTarget(string cls, string value) { TargetTags.Add(cls + ":" + value); return this; }

        /// <summary>附加一个数值。</summary>
        /// <param name="key">名称。</param>
        /// <param name="value">数值。</param>
        public EventContext WithNumber(string key, float value) { Numbers[key] = value; return this; }

        /// <summary>是否带有该标签。</summary>
        /// <param name="tag">完整标签，如 element:ember。</param>
        public bool Has(string tag) => Tags.Contains(tag);

        /// <summary>目标是否带有该标签。</summary>
        /// <param name="tag">完整标签，如 status:chill。</param>
        public bool TargetHas(string tag) => TargetTags.Contains(tag);
    }

    /// <summary>
    /// 规则事件总线。同步分发，分发时使用当前订阅快照；重复订阅幂等；异常向上抛。
    /// </summary>
    public sealed class RuleEvents
    {
        Action<EventContext> handlers;
        readonly HashSet<Action<EventContext>> subscribers = new();

        /// <summary>当前订阅数量。</summary>
        public int Count => subscribers.Count;

        /// <summary>订阅事件。</summary>
        /// <param name="handler">回调。</param>
        public void Subscribe(Action<EventContext> handler)
        {
            if (handler == null) throw new ArgumentNullException(nameof(handler));
            if (subscribers.Add(handler)) handlers += handler;
        }

        /// <summary>退订事件。</summary>
        /// <param name="handler">回调。</param>
        public void Unsubscribe(Action<EventContext> handler)
        {
            if (handler == null) throw new ArgumentNullException(nameof(handler));
            if (subscribers.Remove(handler)) handlers -= handler;
        }

        /// <summary>同步分发一个事件。</summary>
        /// <param name="ctx">结算上下文。</param>
        public void Publish(EventContext ctx) => handlers?.Invoke(ctx);

        /// <summary>清空全部订阅。训练重置、离场与新开局时调用。</summary>
        public void Clear() { subscribers.Clear(); handlers = null; }
    }
}
