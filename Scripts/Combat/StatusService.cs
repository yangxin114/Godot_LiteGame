using System;
using System.Collections.Generic;
using Core;
using Logs;
using Numerical;
using Skills;

namespace Combat
{
    /// <summary>
    /// StatusInstance:状态效果运行时实例(限时 Buff/Debuff/DoT/HoT/StatModifier)。
    /// </summary>
    public class StatusInstance
    {
        public StatusEffectData Def;
        public IDamageable Target;
        public ISkillOwner Source;
        public string DamageTypeId;
        public double ApplyTime;
        public double ExpireTime;        // Duration&lt;=0 → PositiveInfinity(永久)
        public double LastTickTime;
        public int Stacks;
        public ModifierInstance Modifier; // 仅 StatModifier:挂到目标容器的运行时实例
    }

    /// <summary>
    /// StatusService:状态层唯一入口(纯 C# 单例,Godot 无关)。
    /// 服务时钟驱动:GameRoot _Process 泵后调用 Update(now),暂停时 Now 冻结自然停走。
    /// 同 EffectId+Target+Source 重复应用 → 刷新时长/叠层(上限 MaxStacks);
    /// 到期主动移除 Modifier 与实例;DoT/HoT 按 TickInterval 经 DamageService 结算。
    /// </summary>
    public class StatusService
    {
        public static StatusService Instance { get; } = new(TimeService.Instance);

        private readonly TimeService _time;
        private readonly Dictionary<IDamageable, List<StatusInstance>> _byTarget = new();
        private readonly List<IDamageable> _updateBuffer = new();

        public StatusService(TimeService time)
        {
            _time = time;
        }

        /// <summary>
        /// 应用状态效果。target/def 无效或 EffectId 为空 → null;
        /// StatModifier 的 StatId 解析失败 → 记 Warn 后仍登记实例(不含修饰器)。
        /// </summary>
        public StatusInstance Apply(IDamageable target, StatusEffectData def, ISkillOwner source,
            string damageTypeId = "Physical")
        {
            if (target == null || def == null) return null;
            if (string.IsNullOrEmpty(def.EffectId))
            {
                Logger2.Warn("StatusService: apply rejected, def has no EffectId");
                return null;
            }

            var now = _time.Now;
            if (!_byTarget.TryGetValue(target, out var list))
            {
                list = new List<StatusInstance>();
                _byTarget[target] = list;
            }

            // 同 EffectId+Target+Source 重复应用 → 刷新时长/叠层,不新增实例
            foreach (var existing in list)
            {
                if (existing.Def.EffectId == def.EffectId && ReferenceEquals(existing.Source, source))
                {
                    existing.ApplyTime = now;
                    existing.ExpireTime = ExpireTimeOf(def, now);
                    existing.Stacks = Math.Min(existing.Stacks + 1, Math.Max(1, def.MaxStacks));
                    return existing;
                }
            }

            var instance = new StatusInstance
            {
                Def = def,
                Target = target,
                Source = source,
                DamageTypeId = damageTypeId,
                ApplyTime = now,
                ExpireTime = ExpireTimeOf(def, now),
                LastTickTime = now,
                Stacks = 1
            };

            if (def.EffectType == StatusEffectType.StatModifier)
            {
                var statDef = StatDefDataLoader.Instance.GetStatDefById(def.StatId);
                if (statDef == null)
                {
                    Logger2.Warn("StatusService: unknown StatId {0}, modifier skipped", def.StatId);
                }
                else
                {
                    // Duration 交 StatusService 主动管理,容器侧不过期,避免刷新时长后容器提前清除
                    var modDef = new ModifierDef
                    {
                        Target = statDef,
                        Operation = def.UsePercent ? ModifierOp.Increased : ModifierOp.Flat,
                        Phase = def.UsePercent ? ModifierPhase.Increase : ModifierPhase.Base,
                        Value = def.Power,
                        StackMode = ModifierStackMode.UniquePerSource,
                        Duration = 0f
                    };
                    instance.Modifier = new ModifierInstance { Def = modDef, Source = source as IStatOwner };
                    target.GetStatContainer()?.AddModifier(instance.Modifier);
                }
            }

            list.Add(instance);
            return instance;
        }

        /// <summary>
        /// 状态泵:到期移除(先移除修饰器再移除实例);DoT/HoT 按 TickInterval 结算。
        /// 逐目标反向遍历,期间目标被 ClearAll 时安全中止。
        /// </summary>
        public void Update(double now)
        {
            _updateBuffer.Clear();
            _updateBuffer.AddRange(_byTarget.Keys);
            foreach (var target in _updateBuffer)
            {
                if (!_byTarget.TryGetValue(target, out var list)) continue;
                for (int i = list.Count - 1; i >= 0; i--)
                {
                    var inst = list[i];
                    if (IsPeriodic(inst) && inst.Def.TickInterval > 0f
                        && !DamageService.Instance.IsDead(inst.Target))
                    {
                        while (now >= inst.LastTickTime + inst.Def.TickInterval)
                        {
                            inst.LastTickTime += inst.Def.TickInterval;
                            Tick(inst);
                            if (!list.Contains(inst) || DamageService.Instance.IsDead(inst.Target)) break;
                        }
                    }
                    if (!list.Contains(inst)) continue; // 触发期间目标被 ClearAll
                    if (now >= inst.ExpireTime)
                    {
                        RemoveModifier(inst);
                        list.RemoveAt(i);
                    }
                }
            }
        }

        /// <summary>清除目标全部状态(含修饰器移除;实体退出/局边界调用,幂等)</summary>
        public void ClearAll(IDamageable target)
        {
            if (target == null || !_byTarget.TryGetValue(target, out var list)) return;
            for (int i = list.Count - 1; i >= 0; i--) RemoveModifier(list[i]);
            list.Clear();
            _byTarget.Remove(target);
        }

        /// <summary>清空全部状态(引用身份不变;局边界由 GameRoot.Reset 调用)</summary>
        public void Reset()
        {
            _updateBuffer.Clear();
            _updateBuffer.AddRange(_byTarget.Keys);
            foreach (var target in _updateBuffer) ClearAll(target);
            _updateBuffer.Clear();
        }

        private static double ExpireTimeOf(StatusEffectData def, double now)
            => def.Duration > 0f ? now + def.Duration : double.PositiveInfinity;

        private static bool IsPeriodic(StatusInstance inst)
            => inst.Def.EffectType == StatusEffectType.DamageOverTime
            || inst.Def.EffectType == StatusEffectType.HealOverTime;

        private void Tick(StatusInstance inst)
        {
            if (inst.Def.EffectType == StatusEffectType.DamageOverTime)
            {
                DamageService.Instance.ApplyDamage(inst.Target,
                    new DamageInfo(inst.Def.Power, inst.DamageTypeId, inst.Source));
            }
            else
            {
                DamageService.Instance.Heal(inst.Target, inst.Def.Power, inst.Source);
            }
        }

        private static void RemoveModifier(StatusInstance inst)
        {
            if (inst.Modifier == null) return;
            inst.Target.GetStatContainer()?.RemoveModifier(inst.Modifier);
            inst.Modifier = null;
        }
    }
}
