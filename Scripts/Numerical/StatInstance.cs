using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace Numerical
{
    /// <summary>
    /// StatInstance 表示：
    /// “某个实体身上的某个属性”
    ///
    /// 例如：
    /// - 玩家身上的生命
    /// - 子弹身上的伤害
    ///
    /// ⚠️ 核心原则：
    /// StatInstance 只存在于 StatContainer 中
    /// </summary>
    public class StatInstance
    {
        /// <summary>
        /// 对应的属性定义
        /// </summary>
        public StatDef Def;

        /// <summary>
        /// 基础值（未修正）
        /// </summary>
        public float BaseValue;

        /// <summary>
        /// 最终值（无条件计算后缓存）
        /// </summary>
        public float FinalValue;

        /// <summary>
        /// 基础缓存是否需要重新计算
        /// </summary>
        internal bool Dirty = true;

        private readonly List<ModifierInstance> _modifiers = new();
        private readonly ReadOnlyCollection<ModifierInstance> _modifiersView;

        /// <summary>
        /// 所有影响该属性的 Modifier（公开只读视图）
        /// 增删必须走 StatContainer 的受控入口
        /// </summary>
        public IReadOnlyList<ModifierInstance> Modifiers => _modifiersView;

        /// <summary>
        /// 内部可写列表，仅 StatContainer / StatCalculator 访问
        /// </summary>
        internal List<ModifierInstance> ModifierList => _modifiers;

        /// <summary>
        /// 排序缓存（Phase → Priority 降序 → 添加顺序）
        /// SortedDirty 时由 RebuildSortedModifiers 重建
        /// </summary>
        internal readonly List<ModifierInstance> Sorted = new();

        /// <summary>
        /// 排序缓存是否失效（增删 / 过期 / 工具侧修改 Def 后置真）
        /// </summary>
        internal bool SortedDirty = true;

        /// <summary>
        /// 是否存在 UseContext Modifier（重建排序时刷新）
        /// </summary>
        internal bool HasUseContext;

        public StatInstance()
        {
            _modifiersView = new ReadOnlyCollection<ModifierInstance>(_modifiers);
        }

        /// <summary>
        /// 重建排序缓存并刷新 HasUseContext 标记
        /// 仅在失效时调用（增删 / 过期 / InvalidateModifiers）
        /// </summary>
        internal void RebuildSortedModifiers()
        {
            var indexed = new List<(ModifierInstance Mod, int Order)>(_modifiers.Count);
            for (int i = 0; i < _modifiers.Count; i++)
            {
                indexed.Add((_modifiers[i], i));
            }

            indexed.Sort((a, b) =>
            {
                int phaseCmp = PhaseOrder(a.Mod).CompareTo(PhaseOrder(b.Mod));
                if (phaseCmp != 0) return phaseCmp;
                int priorityCmp = PriorityOf(b.Mod).CompareTo(PriorityOf(a.Mod));
                if (priorityCmp != 0) return priorityCmp;
                return a.Order.CompareTo(b.Order);
            });

            Sorted.Clear();
            foreach (var item in indexed)
            {
                Sorted.Add(item.Mod);
            }

            HasUseContext = false;
            foreach (var mod in _modifiers)
            {
                if (mod.Def != null && mod.Def.UseContext)
                {
                    HasUseContext = true;
                    break;
                }
            }

            SortedDirty = false;
        }

        private static int PhaseOrder(ModifierInstance mod)
        {
            // ModifierPhase 枚举声明顺序即计算管线顺序
            return mod.Def == null ? int.MaxValue : (int)mod.Def.Phase;
        }

        private static int PriorityOf(ModifierInstance mod)
        {
            return mod.Def == null ? 0 : mod.Def.Priority;
        }
    }


}
