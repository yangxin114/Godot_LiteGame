namespace Combat
{
    /// <summary>
    /// 伤害结算事件(只带字符串 Id 与数值,不持节点引用)。
    /// </summary>
    public readonly struct DamageEvent
    {
        public readonly string TargetEntityId;
        public readonly string SourceEntityId;
        public readonly float Amount;
        public readonly string DamageTypeId;
        public readonly float HealthAfter;

        public DamageEvent(string targetEntityId, string sourceEntityId,
            float amount, string damageTypeId, float healthAfter)
        {
            TargetEntityId = targetEntityId;
            SourceEntityId = sourceEntityId;
            Amount = amount;
            DamageTypeId = damageTypeId;
            HealthAfter = healthAfter;
        }
    }

    /// <summary>
    /// 治疗结算事件(局边界由 EventBus.ResetAll 清订阅)。
    /// Amount 为请求治疗量,非实际回复量(实际回复可由 HealthAfter 差值推得)。
    /// </summary>
    public readonly struct HealEvent
    {
        public readonly string TargetEntityId;
        public readonly string SourceEntityId;
        public readonly float Amount;
        public readonly float HealthAfter;

        public HealEvent(string targetEntityId, string sourceEntityId, float amount, float healthAfter)
        {
            TargetEntityId = targetEntityId;
            SourceEntityId = sourceEntityId;
            Amount = amount;
            HealthAfter = healthAfter;
        }
    }

    /// <summary>
    /// 死亡事件(每个目标恰好一次;Victim/Killer 为实体 Id 字符串)。
    /// </summary>
    public readonly struct DeathEvent
    {
        public readonly string VictimEntityId;
        public readonly string KillerEntityId;

        public DeathEvent(string victimEntityId, string killerEntityId)
        {
            VictimEntityId = victimEntityId;
            KillerEntityId = killerEntityId;
        }
    }
}
