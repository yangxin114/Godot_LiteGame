using System;

namespace Core
{
    /// <summary>
    /// TimeService:游戏时间权威(纯 C#,无 Godot 依赖)。
    /// 由 GameRoot 每帧泵入未缩放 delta;冷却/Modifier 到期等玩法计时统一读 Now。
    /// 顿帧消耗未缩放秒;TimeScale 缩放游戏时间;显式暂停冻结 Now 与剩余顿帧。
    /// </summary>
    public class TimeService
    {
        /// <summary>默认实例(单世界门面;GameRoot 持有,不替换引用)</summary>
        public static TimeService Instance { get; } = new();

        /// <summary>缩放后的游戏累计秒(玩法计时权威)</summary>
        public double Now { get; private set; }

        /// <summary>宿主传入的未缩放累计模拟秒(非 UTC,不保证等于墙钟)</summary>
        public double UnscaledNow { get; private set; }

        /// <summary>上一 Tick 的缩放后游戏 delta(暂停/顿帧期间可为 0)</summary>
        public double Delta { get; private set; }

        /// <summary>剩余顿帧秒数(未缩放;新请求取 Max 不叠加)</summary>
        public double HitstopRemaining { get; private set; }

        /// <summary>当前物理帧的战斗步进时长(已乘 TimeScale;暂停或顿帧中为 0)。只读。</summary>
        public double PhysicsDelta { get; private set; }

        private float _timeScale = 1f;

        /// <summary>时间缩放;拒绝负数/NaN/Infinity,默认 1</summary>
        public float TimeScale
        {
            get => _timeScale;
            set
            {
                if (float.IsNaN(value) || float.IsInfinity(value) || value < 0f)
                    throw new ArgumentOutOfRangeException(nameof(value), "TimeScale must be a finite non-negative value");
                _timeScale = value;
            }
        }

        /// <summary>
        /// 推进一帧时钟。unscaledDelta 必须为有限非负值;非法入参抛异常且不产生部分状态更新。
        /// paused 时仍累计未缩放时间,但 Now、Delta 与剩余顿帧冻结。
        /// </summary>
        public void Tick(double unscaledDelta, bool paused = false)
        {
            if (double.IsNaN(unscaledDelta) || double.IsInfinity(unscaledDelta) || unscaledDelta < 0d)
                throw new ArgumentOutOfRangeException(nameof(unscaledDelta), "unscaledDelta must be a finite non-negative value");

            var newUnscaled = UnscaledNow + unscaledDelta;
            if (double.IsInfinity(newUnscaled))
                throw new ArgumentOutOfRangeException(nameof(unscaledDelta), "tick would overflow the unscaled clock");

            double newDelta;
            double newNow;
            double newHitstop = HitstopRemaining;
            if (paused)
            {
                newDelta = 0d;
                newNow = Now;
            }
            else
            {
                // 顿帧只吞掉未缩放时间;越过顿帧结束点时仅剩余部分推进游戏时间
                var blocked = Math.Min(HitstopRemaining, unscaledDelta);
                newHitstop = HitstopRemaining - blocked;
                newDelta = (unscaledDelta - blocked) * TimeScale;
                newNow = Now + newDelta;
                if (double.IsInfinity(newNow))
                    throw new ArgumentOutOfRangeException(nameof(unscaledDelta), "tick would overflow the game clock");
            }

            UnscaledNow = newUnscaled;
            HitstopRemaining = newHitstop;
            Delta = newDelta;
            Now = newNow;
        }

        /// <summary>
        /// 请求顿帧秒数(未缩放);取已有值与新值的较大者,不叠加。0 无效果,非法值抛异常。
        /// </summary>
        public void RequestHitstop(double seconds)
        {
            if (double.IsNaN(seconds) || double.IsInfinity(seconds) || seconds < 0d)
                throw new ArgumentOutOfRangeException(nameof(seconds), "hitstop seconds must be a finite non-negative value");
            if (seconds == 0d) return;
            HitstopRemaining = Math.Max(HitstopRemaining, seconds);
        }

        /// <summary>
        /// 计算当前物理帧的战斗步进时长。由 GameRoot 在 _PhysicsProcess 调用;
        /// 仅更新 PhysicsDelta,不推进 Now。暂停或顿帧中为 0,非法入参抛异常且不更新。
        /// </summary>
        public void TickPhysics(double unscaledPhysicsDelta, bool paused = false)
        {
            if (double.IsNaN(unscaledPhysicsDelta) || double.IsInfinity(unscaledPhysicsDelta) || unscaledPhysicsDelta < 0d)
                throw new ArgumentOutOfRangeException(nameof(unscaledPhysicsDelta), "unscaledPhysicsDelta must be a finite non-negative value");

            if (paused || HitstopRemaining > 0d)
            {
                PhysicsDelta = 0d;
                return;
            }
            PhysicsDelta = unscaledPhysicsDelta * TimeScale;
        }

        /// <summary>清零全部时间状态(局边界由 GameRoot.Reset 调用)</summary>
        public void Reset()
        {
            Now = 0d;
            UnscaledNow = 0d;
            Delta = 0d;
            HitstopRemaining = 0d;
            PhysicsDelta = 0d;
            TimeScale = 1f;
        }
    }
}
