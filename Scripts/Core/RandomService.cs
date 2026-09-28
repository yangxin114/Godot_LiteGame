using System;

namespace Core
{
    /// <summary>
    /// RandomService:玩法随机权威(纯 C#,无 Godot 依赖)。
    /// 封装 System.Random;相同种子与相同调用序列可复现,不保证跨 .NET 版本确定性。
    /// </summary>
    public class RandomService
    {
        /// <summary>默认实例(单世界门面)</summary>
        public static RandomService Instance { get; } = new();

        private System.Random _random = new();
        private int? _resetSeed;

        /// <summary>以指定种子重建发生器并保存为重置种子</summary>
        public void Seed(int seed)
        {
            _resetSeed = seed;
            _random = new System.Random(seed);
        }

        /// <summary>重放最近一次显式种子的起点;无显式种子则重建默认发生器(不断言两次序列必不同)</summary>
        public void Reset()
        {
            _random = _resetSeed.HasValue ? new System.Random(_resetSeed.Value) : new System.Random();
        }

        /// <summary>[0,1) 均匀随机</summary>
        public double NextDouble() => _random.NextDouble();

        /// <summary>
        /// [minInclusive, maxExclusive) 浮点随机;上下界必须有限且 min&lt;=max,否则抛异常。
        /// 相等直接返回且不消耗随机;舍入命中上界时钳制到小于上界的可表示值。
        /// </summary>
        public float Range(float minInclusive, float maxExclusive)
        {
            if (float.IsNaN(minInclusive) || float.IsNaN(maxExclusive)
                || float.IsInfinity(minInclusive) || float.IsInfinity(maxExclusive)
                || minInclusive > maxExclusive)
                throw new ArgumentOutOfRangeException(nameof(minInclusive), "bounds must be finite and min <= max");
            if (minInclusive == maxExclusive) return minInclusive;
            var value = minInclusive + (maxExclusive - minInclusive) * (float)_random.NextDouble();
            if (value >= maxExclusive) value = MathF.BitDecrement(maxExclusive);
            return value;
        }

        /// <summary>[minInclusive, maxExclusive) 整数随机;相等直接返回且不消耗随机</summary>
        public int RangeInt(int minInclusive, int maxExclusive)
        {
            if (minInclusive > maxExclusive)
                throw new ArgumentOutOfRangeException(nameof(minInclusive), "min must be <= max");
            if (minInclusive == maxExclusive) return minInclusive;
            return _random.Next(minInclusive, maxExclusive);
        }

        /// <summary>
        /// 概率判定。probability&lt;=0 恒 false、&gt;=1 恒 true,均不消耗随机序列;NaN 抛异常。
        /// </summary>
        public bool Roll(float probability)
        {
            if (float.IsNaN(probability))
                throw new ArgumentOutOfRangeException(nameof(probability), "probability must not be NaN");
            if (probability <= 0f) return false;
            if (probability >= 1f) return true;
            return _random.NextDouble() < probability;
        }
    }
}
