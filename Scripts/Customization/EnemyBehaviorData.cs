namespace Customization
{
    /// <summary>敌人行为参数(JSON Behavior 段解析结果,EnemyAIComponent 消费)</summary>
    public class EnemyBehaviorData
    {
        /// <summary>发现敌人距离</summary>
        public float AggroRange { get; set; } = 300f;

        /// <summary>脱战距离(0 = AggroRange × 1.5)</summary>
        public float DeaggroRange { get; set; } = 0f;

        /// <summary>发起攻击距离</summary>
        public float AttackRange { get; set; } = 40f;

        /// <summary>AI 层攻击间隔(秒)</summary>
        public float AttackCooldown { get; set; } = 1.5f;

        /// <summary>远程保持距离(0 = 近战,无走位)</summary>
        public float PreferredRange { get; set; } = 0f;

        /// <summary>待机巡逻半径(0 = 站桩)</summary>
        public float PatrolRadius { get; set; } = 0f;

        /// <summary>有效脱战距离</summary>
        public float EffectiveDeaggroRange => DeaggroRange > 0f ? DeaggroRange : AggroRange * 1.5f;
    }
}
