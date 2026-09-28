using System;
using System.Collections.Generic;
using Logs;
using Core;

namespace Numerical
{
    /// <summary>
    /// StatContainer 是某个实体的“数值大脑”
    ///
    /// 玩家 / 敌人 / 子弹 / 召唤物
    /// 全部使用同一套逻辑
    /// </summary>
    public class StatContainer
    {
        private readonly Dictionary<string, StatInstance> _stats = new();

        public IStatOwner Owner;

        /// <summary>
        /// 属性变更事件：(StatDef, oldValue, newValue)
        /// 仅无条件基础值变化时触发；带上下文查询的条件结果不发此事件
        /// </summary>
        public event Action<StatDef, float, float> ValueChanged;

        /// <summary>
        /// 修饰器添加事件
        /// </summary>
        public event Action<ModifierInstance> ModifierAdded;

        /// <summary>
        /// 修饰器移除事件
        /// </summary>
        public event Action<ModifierInstance> ModifierRemoved;

        /// <summary>
        /// 获取属性最终值。
        /// ctx == null 走无条件缓存路径；ctx != null 先保证基础缓存有效，
        /// 再即时计算条件值（不缓存 ctx，条件结果不发 ValueChanged）。
        /// </summary>
        public float Get(StatDef def, StatContext ctx = null)
        {
            var stat = EnsureStat(def);

            // 先清理过期的修饰器，避免影响计算
            CleanExpiredModifiers(stat);

            if (stat.Dirty)
            {
                EnsureSorted(stat);
                float old = StatCalculator.RefreshCache(stat);
                if (Math.Abs(old - stat.FinalValue) > 1e-6f)
                {
                    ValueChanged?.Invoke(def, old, stat.FinalValue);
                    Logger2.Info("AttributeContainer", "ValueChanged {0} {1} -> {2}", def.Id, old, stat.FinalValue);
                }
            }

            if (ctx != null && stat.HasUseContext)
            {
                EnsureSorted(stat);
                return StatCalculator.Compute(stat, ctx);
            }

            return stat.FinalValue;
        }

        /// <summary>
        /// 设置基础值（只使结果缓存失效，不重排）
        /// </summary>
        public void SetBase(StatDef def, float value)
        {
            var attr = EnsureStat(def);
            attr.BaseValue = value;
            attr.Dirty = true;
        }

        /// <summary>
        /// 添加 Modifier
        /// </summary>
        public void AddModifier(ModifierInstance mod)
        {
            if (mod == null || mod.Def == null || mod.Def.Target == null)
            {
                Logger2.Warn("StatContainer", "Attempt to add invalid modifier");
                return;
            }

            // 未实现运算必须明确报错，不能静默视为已支持
            if (mod.Def.Operation == ModifierOp.Clamp)
            {
                Logger2.Error("StatContainer", "ModifierOp.Clamp is not implemented, modifier rejected. Def={0}", mod.Def.Target.Id);
                return;
            }

            var attr = EnsureStat(mod.Def.Target);

            // 已过期的旧实例先清掉，再做唯一性判断
            CleanExpiredModifiers(attr);

            // 设置应用时间
            mod.ApplyTime = Core.TimeService.Instance.Now;

            // 处理叠加/唯一性规则
            switch (mod.Def.StackMode)
            {
                case ModifierStackMode.RefreshDuration:
                {
                    // 相同 Def+Source（含 null）只保留一个有效实例：重置应用时间，不新增、不再发 ModifierAdded
                    var existing = attr.ModifierList.Find(m => m.Def == mod.Def && m.Source == mod.Source);
                    if (existing != null)
                    {
                        existing.ApplyTime = mod.ApplyTime;
                        existing.Expired = false;
                        attr.Dirty = true;
                        Logger2.Debug("StatContainer", "Modifier duration refreshed, ApplyTime reset. Def={0}", mod.Def.Target.Id);
                        return;
                    }
                    break;
                }

                case ModifierStackMode.UniquePerSource:
                {
                    if (mod.Source != null)
                    {
                        var existing = attr.ModifierList.Find(m => m.Def == mod.Def && m.Source == mod.Source);
                        if (existing != null)
                        {
                            Logger2.Debug("StatContainer", "Modifier unique per source exists, ignoring add. Def={0}", mod.Def.Target.Id);
                            return;
                        }
                    }
                    break;
                }

                case ModifierStackMode.UniqueGlobal:
                {
                    var existing = attr.ModifierList.Find(m => m.Def == mod.Def);
                    if (existing != null)
                    {
                        Logger2.Debug("StatContainer", "Modifier unique global exists, ignoring add. Def={0}", mod.Def.Target.Id);
                        return;
                    }
                    break;
                }
            }

            // 默认可堆叠
            attr.ModifierList.Add(mod);
            attr.Dirty = true;
            attr.SortedDirty = true;
            ModifierAdded?.Invoke(mod);
            Logger2.Info("StatContainer", "ModifierAdded {0} from {1}", mod.Def.Target.Id, mod.Source?.ToString() ?? "null");
        }

        /// <summary>
        /// 移除修饰器
        /// </summary>
        public void RemoveModifier(ModifierInstance mod)
        {
            if (mod == null || mod.Def == null || mod.Def.Target == null) return;
            if (!_stats.TryGetValue(mod.Def.Target.Id, out var attr)) return;
            if (attr.ModifierList.Remove(mod))
            {
                attr.Dirty = true;
                attr.SortedDirty = true;
                ModifierRemoved?.Invoke(mod);
                Logger2.Info("StatContainer", "ModifierRemoved {0}", mod.Def.Target.Id);
            }
        }

        /// <summary>
        /// 工具侧就地修改了 ModifierDef 的排序/上下文字段（Phase / Priority / UseContext 等）后调用，
        /// 使该属性的排序与上下文缓存失效。
        /// 玩法代码不应就地修改共享 ModifierDef，修改应替换实例或走受控入口。
        /// </summary>
        public void InvalidateModifiers(StatDef def)
        {
            if (def == null) return;
            if (!_stats.TryGetValue(def.Id, out var stat)) return;
            stat.SortedDirty = true;
            stat.Dirty = true;
        }

        /// <summary>
        /// 清理过期的修饰器。
        /// 先完成列表变更与失效标记，再通知 ModifierRemoved，
        /// 避免回调在遍历中破坏索引或重入查询。
        /// </summary>
        private void CleanExpiredModifiers(StatInstance stat)
        {
            List<ModifierInstance> removed = null;
            for (int i = stat.ModifierList.Count - 1; i >= 0; i--)
            {
                var m = stat.ModifierList[i];
                if (m.IsExpired())
                {
                    stat.ModifierList.RemoveAt(i);
                    stat.Dirty = true;
                    stat.SortedDirty = true;
                    removed ??= new List<ModifierInstance>();
                    removed.Add(m);
                }
            }

            if (removed == null) return;

            foreach (var m in removed)
            {
                ModifierRemoved?.Invoke(m);
                Logger2.Debug("StatContainer", "Auto-removed expired modifier on {0}", stat.Def?.Id ?? "?");
            }
        }

        /// <summary>
        /// 确保排序缓存有效
        /// </summary>
        private static void EnsureSorted(StatInstance stat)
        {
            if (stat.SortedDirty)
            {
                stat.RebuildSortedModifiers();
            }
        }

        /// <summary>
        /// 确保属性存在（从定义生成实例）
        /// </summary>
        public StatInstance EnsureStat(StatDef def)
        {
            if (!_stats.TryGetValue(def.Id, out var stat))
            {
                stat = new StatInstance
                {
                    Def = def,
                    BaseValue = def.DefaultValue,
                    FinalValue = def.DefaultValue,
                    Dirty = true
                };
                _stats[def.Id] = stat;
                Logger2.Info("StatContainer", "EnsureStat created {0}", def.Id);
            }
            return stat;
        }

        /// <summary>
        /// 从一组 StatDef 初始化容器
        /// </summary>
        public void InitializeFromDefs(IEnumerable<StatDef> defs)
        {
            foreach (var d in defs)
            {
                EnsureStat(d);
            }
        }
    }



}
