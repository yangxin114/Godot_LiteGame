using System;
using System.Collections.Generic;

namespace Core
{
    /// <summary>
    /// EventBus&lt;T&gt;:类型化同步事件通道(主线程,非帧末队列)。
    /// 重复订阅幂等;分发使用当前委托快照,分发期间增删订阅只影响后续 Publish;
    /// 异常向上抛并中止本次剩余分发;同步嵌套 Publish 允许(调用者不得制造无限递归)。
    /// 事件体应为 readonly struct,不得持有可变列表或长生命周期节点引用。
    /// </summary>
    public class EventBus<T> where T : struct
    {
        private Action<T> _handlers;
        private readonly HashSet<Action<T>> _subscribers = new();

        // 每类型一份实例登记:ResetAll 只清订阅者引用,不释放通道类型登记
        private static readonly List<EventBus<T>> s_instances = new();

        static EventBus()
        {
            EventBus.RegisterChannelCleanup(() =>
            {
                foreach (var bus in s_instances) bus.Clear();
            });
        }

        public EventBus()
        {
            s_instances.Add(this);
        }

        /// <summary>订阅;同一 handler 重复订阅幂等,null 抛 ArgumentNullException</summary>
        public void Subscribe(Action<T> handler)
        {
            if (handler == null) throw new ArgumentNullException(nameof(handler));
            if (_subscribers.Add(handler)) _handlers += handler;
        }

        /// <summary>解绑;null 抛 ArgumentNullException,未订阅无效果</summary>
        public void Unsubscribe(Action<T> handler)
        {
            if (handler == null) throw new ArgumentNullException(nameof(handler));
            if (_subscribers.Remove(handler)) _handlers -= handler;
        }

        /// <summary>同步分发(按订阅先后顺序)</summary>
        public void Publish(T evt) => _handlers?.Invoke(evt);

        /// <summary>清空本通道全部订阅</summary>
        public void Clear()
        {
            _subscribers.Clear();
            _handlers = null;
        }
    }

    /// <summary>
    /// EventBus:非泛型清理目录。泛型通道类型首次使用时显式登记清理委托(无反射/程序集扫描);
    /// ResetAll 仅在局边界、分发之外调用,反复调用幂等。
    /// </summary>
    public static class EventBus
    {
        private static readonly List<Action> s_cleanups = new();

        /// <summary>登记通道类型清理委托(仅由 EventBus&lt;T&gt; 静态构造调用)</summary>
        public static void RegisterChannelCleanup(Action cleanup)
        {
            if (cleanup == null) throw new ArgumentNullException(nameof(cleanup));
            s_cleanups.Add(cleanup);
        }

        /// <summary>清空全部已登记通道的订阅者引用(保留类型登记)</summary>
        public static void ResetAll()
        {
            foreach (var cleanup in s_cleanups) cleanup();
        }
    }
}
