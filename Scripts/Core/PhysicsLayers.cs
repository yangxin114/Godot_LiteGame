namespace Core
{
    /// <summary>
    /// 物理碰撞层位约定(全局唯一出处;场景 .tscn 内数字待 P8 统一)。
    /// bit0(1)=环境/墙;bit1(2)=玩家;bit2(4)=敌人;bit3(8)=投射物。
    /// </summary>
    public static class PhysicsLayers
    {
        /// <summary>环境/墙层</summary>
        public const uint Environment = 1u << 0;

        /// <summary>玩家层</summary>
        public const uint Player = 1u << 1;

        /// <summary>敌人层</summary>
        public const uint Enemy = 1u << 2;

        /// <summary>投射物层</summary>
        public const uint Projectile = 1u << 3;
    }
}
