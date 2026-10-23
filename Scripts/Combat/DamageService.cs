using System;
using System.Collections.Generic;
using Core;
using Numerical;
using Skills;

namespace Combat
{
    /// <summary>伤害结算结果</summary>
    public enum DamageResult
    {
        Applied,
        InvalidTarget,
        AlreadyDead
    }

    /// <summary>
    /// DamageService:唯一伤害/治疗入口(纯 C# 单例,Godot 无关)。
    /// 生命读写在本服务内经 current_health SetBase(伤害/治疗路径);成长路径另由
    /// Player.ApplyGrowth 在升级回血时写 current_health;死亡判定一次、DeathEvent 恰好一次;
    /// 死亡后伤害与治疗均 no-op。局边界由 GameRoot.Reset 调用 Reset 清空死亡集合。
    /// </summary>
    public class DamageService
    {
        public static DamageService Instance { get; } = new();

        /// <summary>伤害结算事件通道(局边界由 EventBus.ResetAll 清订阅)</summary>
        public static EventBus<DamageEvent> DamageEvents { get; } = new();

        /// <summary>治疗结算事件通道(局边界由 EventBus.ResetAll 清订阅)</summary>
        public static EventBus<HealEvent> HealEvents { get; } = new();

        /// <summary>死亡事件通道(局边界由 EventBus.ResetAll 清订阅)</summary>
        public static EventBus<DeathEvent> DeathEvents { get; } = new();

        private readonly HashSet<IDamageable> _dead = new();

        private DamageService() { }

        /// <summary>
        /// 结算一次伤害。非法目标/无属性容器 → InvalidTarget;已死亡 → AlreadyDead(no-op)。
        /// hp 钳到 0;扣到 0 时记死、发布 DeathEvent、调用 OnDeath(均为恰好一次)。
        /// </summary>
        public DamageResult ApplyDamage(IDamageable target, DamageInfo info)
        {
            if (target == null) return DamageResult.InvalidTarget;
            if (_dead.Contains(target)) return DamageResult.AlreadyDead;

            var healthDef = StatDefDataLoader.Instance.GetStatDefById(StatDefDataLoader.CurrentHealth);
            var container = target.GetStatContainer();
            if (healthDef == null || container == null) return DamageResult.InvalidTarget;

            float hp = container.Get(healthDef);
            float newHp = Math.Max(0f, hp - info.Amount);
            container.SetBase(healthDef, newHp);

            DamageEvents.Publish(new DamageEvent(
                target.EntityId, SourceIdOf(info.Source), info.Amount, info.DamageTypeId, newHp));

            if (newHp <= 0f)
            {
                _dead.Add(target);
                DeathEvents.Publish(new DeathEvent(target.EntityId, SourceIdOf(info.Source)));
                target.OnDeath(info);
            }

            return DamageResult.Applied;
        }

        /// <summary>
        /// 治疗:hp 累加并钳到 max_health(无 max 定义时不钳)。死亡目标 no-op。
        /// </summary>
        public void Heal(IDamageable target, float amount, ISkillOwner source)
        {
            if (target == null || amount <= 0f) return;
            if (_dead.Contains(target)) return;

            var healthDef = StatDefDataLoader.Instance.GetStatDefById(StatDefDataLoader.CurrentHealth);
            var container = target.GetStatContainer();
            if (healthDef == null || container == null) return;

            var maxDef = StatDefDataLoader.Instance.GetStatDefById(StatDefDataLoader.MaxHealth);
            float max = maxDef != null ? container.Get(maxDef) : float.MaxValue;
            container.SetBase(healthDef, Math.Min(max, container.Get(healthDef) + amount));

            HealEvents.Publish(new HealEvent(
                target.EntityId, SourceIdOf(source), amount, container.Get(healthDef)));
        }

        /// <summary>目标是否已死(按服务死亡集合判定)</summary>
        public bool IsDead(IDamageable target) => target != null && _dead.Contains(target);

        /// <summary>清空死亡集合(引用身份不变;局边界由 GameRoot.Reset 调用)</summary>
        public void Reset() => _dead.Clear();

        private static string SourceIdOf(ISkillOwner source)
        {
            if (source == null) return null;
            var node = source.GetNode2D();
            if (node is Entities.CharacterEntity ce) return ce.EntityId;
            return node?.Name;
        }
    }
}
