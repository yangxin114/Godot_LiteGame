using Numerical;

namespace Combat
{
    /// <summary>
    /// 可受伤实体能力接口:DamageService 仅通过该接口读写生命与触发死亡。
    /// EntityId 用于事件体(与 CharacterEntity.EntityId 同源)。
    /// </summary>
    public interface IDamageable
    {
        string EntityId { get; }
        StatContainer GetStatContainer();
        void OnDeath(DamageInfo info);
    }
}
