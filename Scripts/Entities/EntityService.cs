using System.Collections.Generic;
using Godot;

namespace Entities
{
    /// <summary>
    /// EntityService:实体索引服务(实例化;注册/阵营/空间范围/最近N/归属),由 GameRoot.Reset 清空。
    /// CharacterEntity 进/出场景树时自动注册/注销;查询使用 GlobalPosition;
    /// 空间索引起步用线性+阵营桶,规模上来后可换网格。
    /// 运行期改阵营必须走 UpdateFaction;入树前(初始化阶段)直接设置 Faction 仍允许。
    /// </summary>
    public class EntityService
    {
        /// <summary>默认实例(单世界门面;GameRoot 持有,不替换引用)</summary>
        public static EntityService Instance { get; } = new();

        private readonly HashSet<CharacterEntity> _all = new();
        private readonly Dictionary<FactionType, List<CharacterEntity>> _byFaction = new();
        private readonly Dictionary<CharacterEntity, Node2D> _owners = new();
        // 注册时保存的阵营:注销按注册阵营移除,避免运行期改阵营后残留旧桶
        private readonly Dictionary<CharacterEntity, FactionType> _registeredFaction = new();

        /// <summary>
        /// 注册实体(幂等)。拒绝 null/无效/已销毁/排队释放实体。
        /// </summary>
        public void Register(CharacterEntity e)
        {
            if (!CanBeRegistered(e) || !_all.Add(e)) return;
            var faction = e.Faction;
            if (!_byFaction.TryGetValue(faction, out var list))
            {
                list = new List<CharacterEntity>();
                _byFaction[faction] = list;
            }
            list.Add(e);
            _registeredFaction[e] = faction;
        }

        /// <summary>注销实体(幂等):按注册阵营移除桶,清理其归属及以其为主人的关联</summary>
        public void Unregister(CharacterEntity e)
        {
            if (e == null || !_all.Remove(e)) return;
            if (_registeredFaction.TryGetValue(e, out var faction)
                && _byFaction.TryGetValue(faction, out var list))
            {
                list.Remove(e);
            }
            _registeredFaction.Remove(e);
            _owners.Remove(e);

            // 主人注销时清除以其为主人的召唤物归属
            var owned = new List<CharacterEntity>();
            foreach (var kv in _owners)
            {
                if (ReferenceEquals(kv.Value, e)) owned.Add(kv.Key);
            }
            foreach (var summon in owned) _owners.Remove(summon);
        }

        /// <summary>
        /// 设置归属(召唤物→主人;owner=null 表示解除)。summon 必须已注册,否则无操作。
        /// </summary>
        public void SetOwner(CharacterEntity summon, Node2D owner)
        {
            if (summon == null || !_all.Contains(summon)) return;
            if (owner == null) _owners.Remove(summon);
            else _owners[summon] = owner;
        }

        /// <summary>
        /// 获取归属(无则 null)。主人已释放/排队释放/已销毁时返回 null 并清除悬挂条目。
        /// </summary>
        public Node2D GetOwner(CharacterEntity e)
        {
            if (e == null) return null;
            if (!_owners.TryGetValue(e, out var owner)) return null;
            if (owner == null || !GodotObject.IsInstanceValid(owner) || owner.IsQueuedForDeletion()
                || (owner is CharacterEntity ce && ce.IsDestroyed))
            {
                _owners.Remove(e);
                return null;
            }
            return owner;
        }

        /// <summary>
        /// 运行期统一更新阵营:同步实体属性与索引桶。未注册实体直接改属性即可(入树前设置仍允许)。
        /// </summary>
        public void UpdateFaction(CharacterEntity e, FactionType newFaction)
        {
            if (e == null || !_all.Contains(e)) return;
            var oldFaction = _registeredFaction.TryGetValue(e, out var f) ? f : e.Faction;
            if (_byFaction.TryGetValue(oldFaction, out var oldList)) oldList.Remove(e);
            if (!_byFaction.TryGetValue(newFaction, out var newList))
            {
                newList = new List<CharacterEntity>();
                _byFaction[newFaction] = newList;
            }
            newList.Add(e);
            _registeredFaction[e] = newFaction;
            e.Faction = newFaction;
        }

        /// <summary>范围内某阵营的实体(radius 为负返回空)</summary>
        public List<CharacterEntity> AllInRange(FactionType faction, Vector2 center, float radius)
        {
            var result = new List<CharacterEntity>();
            if (radius < 0f) return result;
            if (_byFaction.TryGetValue(faction, out var list))
            {
                foreach (var e in list)
                {
                    if (IsQueryable(e) && e.GlobalPosition.DistanceTo(center) <= radius) result.Add(e);
                }
            }
            return result;
        }

        /// <summary>
        /// 距离最近的前 count 个某阵营实体(可按 maxRange 过滤)。
        /// count&lt;=0 或 maxRange 为负返回空。
        /// </summary>
        public List<CharacterEntity> Nearest(FactionType faction, Vector2 center, int count, float maxRange = float.MaxValue)
        {
            var result = new List<CharacterEntity>();
            if (count <= 0 || maxRange < 0f) return result;
            if (!_byFaction.TryGetValue(faction, out var list)) return result;
            foreach (var e in list)
            {
                if (!IsQueryable(e)) continue;
                float d = e.GlobalPosition.DistanceTo(center);
                if (d <= maxRange) result.Add(e);
            }
            result.Sort((a, b) => a.GlobalPosition.DistanceTo(center).CompareTo(b.GlobalPosition.DistanceTo(center)));
            if (result.Count > count) result.RemoveRange(count, result.Count - count);
            return result;
        }

        /// <summary>当前注册实体数(测试/调试)</summary>
        public int Count => _all.Count;

        /// <summary>按实体 Id 线性查找(无则 null;死亡事件解析施法者等用)</summary>
        public CharacterEntity FindById(string entityId)
        {
            if (string.IsNullOrEmpty(entityId)) return null;
            foreach (var e in _all)
            {
                if (e.EntityId == entityId) return e;
            }
            return null;
        }

        /// <summary>清空全部索引与归属(局边界由 GameRoot.Reset 调用)</summary>
        public void Reset()
        {
            _all.Clear();
            _byFaction.Clear();
            _owners.Clear();
            _registeredFaction.Clear();
        }

        private static bool CanBeRegistered(CharacterEntity e)
        {
            return e != null && GodotObject.IsInstanceValid(e) && !e.IsDestroyed && !e.IsQueuedForDeletion();
        }

        private bool IsQueryable(CharacterEntity e)
        {
            return CanBeRegistered(e) && _all.Contains(e);
        }
    }
}
