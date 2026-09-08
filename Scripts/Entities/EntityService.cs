using System.Collections.Generic;
using Godot;

namespace Entities
{
    /// <summary>
    /// EntityService:静态实体索引(注册/阵营/空间范围/最近N/归属)。
    /// CharacterEntity 进/出场景树时自动注册;空间索引起步用线性+阵营桶,规模上来后可换网格。
    /// </summary>
    public static class EntityService
    {
        private static readonly HashSet<CharacterEntity> _all = new();
        private static readonly Dictionary<FactionType, List<CharacterEntity>> _byFaction = new();
        private static readonly Dictionary<CharacterEntity, Node2D> _owners = new();

        /// <summary>注册实体(幂等)</summary>
        public static void Register(CharacterEntity e)
        {
            if (e == null || !_all.Add(e)) return;
            if (!_byFaction.TryGetValue(e.Faction, out var list))
            {
                list = new List<CharacterEntity>();
                _byFaction[e.Faction] = list;
            }
            list.Add(e);
        }

        /// <summary>注销实体</summary>
        public static void Unregister(CharacterEntity e)
        {
            if (e == null || !_all.Remove(e)) return;
            if (_byFaction.TryGetValue(e.Faction, out var list)) list.Remove(e);
            _owners.Remove(e);
        }

        /// <summary>设置归属(召唤物→主人;非召唤不必调用)</summary>
        public static void SetOwner(CharacterEntity summon, Node2D owner) => _owners[summon] = owner;

        /// <summary>获取归属(无则 null)</summary>
        public static Node2D GetOwner(CharacterEntity e)
        {
            return _owners.TryGetValue(e, out var o) ? o : null;
        }

        /// <summary>范围内某阵营的实体</summary>
        public static List<CharacterEntity> AllInRange(FactionType faction, Vector2 center, float radius)
        {
            var result = new List<CharacterEntity>();
            if (_byFaction.TryGetValue(faction, out var list))
            {
                foreach (var e in list)
                {
                    if (IsValid(e) && e.Position.DistanceTo(center) <= radius) result.Add(e);
                }
            }
            return result;
        }

        /// <summary>距离最近的前 count 个某阵营实体(可按 maxRange 过滤)</summary>
        public static List<CharacterEntity> Nearest(FactionType faction, Vector2 center, int count, float maxRange = float.MaxValue)
        {
            var result = new List<CharacterEntity>();
            if (!_byFaction.TryGetValue(faction, out var list)) return result;
            foreach (var e in list)
            {
                if (!IsValid(e)) continue;
                float d = e.Position.DistanceTo(center);
                if (d <= maxRange) result.Add(e);
            }
            result.Sort((a, b) => a.Position.DistanceTo(center).CompareTo(b.Position.DistanceTo(center)));
            if (result.Count > count) result.RemoveRange(count, result.Count - count);
            return result;
        }

        /// <summary>当前注册实体数(测试/调试)</summary>
        public static int Count => _all.Count;

        private static bool IsValid(CharacterEntity e) => GodotObject.IsInstanceValid(e);
    }
}
