using System.Collections.Generic;
using Entities;

namespace Combat
{
    /// <summary>
    /// FactionRelations:最小敌对关系表(完整关系表/友伤策略留后续)。
    /// Player→[Enemy]、Enemy→[Player]、Neutral→[Player, Enemy]。
    /// </summary>
    public static class FactionRelations
    {
        private static readonly FactionType[] VsPlayer = { FactionType.Enemy };
        private static readonly FactionType[] VsEnemy = { FactionType.Player };
        private static readonly FactionType[] VsNeutral = { FactionType.Player, FactionType.Enemy };

        public static IReadOnlyList<FactionType> HostileTo(FactionType faction)
        {
            switch (faction)
            {
                case FactionType.Player: return VsPlayer;
                case FactionType.Enemy: return VsEnemy;
                default: return VsNeutral;
            }
        }
    }
}
