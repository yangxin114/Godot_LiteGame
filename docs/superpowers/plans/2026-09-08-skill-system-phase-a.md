# 技能体系优化 — Phase A(骨架)Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 把技能体系从"实体型 BaseSkill"重构为「纯数据 SkillData + 纯运行时 SkillInstance + CastForm/Delivery/Effect 模块接口与注册表 + CooldownService + EntityService」的骨架,删除旧实现,全项目编译绿。

**Architecture:** 新核心仍放 `Scripts/Skills`(namespace Skills)。`SkillData`(定义,Resource)只读模板,保留类名;`SkillInstance`(RefCounted)承载每持有者的 Level/State,杜绝共享 `.tres` 被污染。执行侧行为用三组接口 + 静态注册表(`Type→工厂`),本期只注册表不注册实现(Phase B 填)。冷却走静态 `CooldownService`(纯时间)。实体查询走静态 `EntityService`(注册/阵营/范围/最近N/归属),`CharacterEntity` 进出场景树自动注册。旧文件(BaseSkill/ISkill/SkillDataLoader/SkillCooldownManager/SkillEffectProcessor/SkillContext/ISkillTarget/FireBallSkill.tscn)删除,SkillManager/SkillSystem 重建为实例容器与薄 facade。

**Tech Stack:** C# / Godot 4(.NET);复用 `Numerical.StatContainer/StatDef`、`Customization.SkillRegistry/SkillSlot`、`Entities.CharacterEntity`。

**Spec:** `docs/superpowers/specs/2026-09-08-skill-system-optimization-design.md`(Phase A 部分,§3/§5/§7)。

**执行约定(贯穿所有任务):**
- 工作目录:执行时创建的 git worktree(分支 `feature/skill-phase-a`),命令前缀 `cd "<worktree>" && ...`。
- C#;中文注释;英文日志(Logger2,`Info($"...")` 或 `Info("...{0}", a)`);绝不 `git add -A`。
- 每次构建 `dotnet build` 期望 0 错误(6 个既有无关 warning 忽略)。
- dev 上用户未提交的 Test.csproj/project.godot 改动与本计划无关,不得触碰。
- 删除文件时连同 `.uid` 侧车文件一起 `git rm`(若存在且被跟踪)。

---

### Task A1: SkillData 补五维 schema 字段(不删旧字段)

**Files:**
- Modify: `Scripts/Skills/SkillData.cs`

- [ ] **Step 1: 在 SkillData 类内追加字段**

在 `Scripts/Skills/SkillData.cs` 的类尾部(`GetInfoString()` 之后、类结束花括号前)追加:

```csharp
        // ===== 技能体系五维配置(Phase A 起)=====

        /// <summary>是否需要目标(否则按朝向/自身释放)</summary>
        [Export] public bool RequireTarget { get; set; } = false;

        /// <summary>伤害类型 id(Physical/Fire/Cold/Lightning/Poison/Arcane,Phase B 映射到伤害系统)</summary>
        [Export] public string DamageTypeId { get; set; } = "Physical";

        /// <summary>施放形态:Standard(本阶段仅此)</summary>
        [Export] public string CastFormType { get; set; } = "Standard";

        /// <summary>触发源:OnCast/OnHit/OnKill/OnTakeDamage/Periodic</summary>
        [Export] public string TriggerType { get; set; } = "OnCast";

        /// <summary>触发概率 0-1</summary>
        [Export] public float TriggerChance { get; set; } = 1f;

        /// <summary>声明式条件:None/HealthBelow/HealthAbove/HasStatus</summary>
        [Export] public string ConditionType { get; set; } = "None";

        /// <summary>条件阈值(如 HealthBelow 的生命比例 0-1)</summary>
        [Export] public float ConditionValue { get; set; } = 0f;

        /// <summary>目标方式:Self/Direction/TargetPoint/Nearest/AroundSelf</summary>
        [Export] public string TargetingType { get; set; } = "Direction";

        /// <summary>目标最大数量</summary>
        [Export] public int MaxTargets { get; set; } = 1;

        /// <summary>目标范围(0=用 CastRange)</summary>
        [Export] public float TargetingRange { get; set; } = 0f;

        /// <summary>方向型目标扇形角(度,0=全方向/点)</summary>
        [Export] public float TargetingAngle { get; set; } = 0f;

        /// <summary>投放方式:Instant/Projectile/Aura(Phase B 扩展)</summary>
        [Export] public string DeliveryType { get; set; } = "Instant";

        /// <summary>投射物数据 id(DeliveryType=Projectile 时用)</summary>
        [Export] public string ProjectileId { get; set; } = "";

        /// <summary>投射物数量</summary>
        [Export] public int ProjectileCount { get; set; } = 1;

        /// <summary>投射物速度(0=用 ProjectileData 默认)</summary>
        [Export] public float ProjectileSpeed { get; set; } = 0f;

        /// <summary>效果配置列表(Phase B 起驱动 Damage/Buff 等)</summary>
        [Export] public Godot.Collections.Array<SkillEffectConfig> Effects { get; set; } = new();
```

- [ ] **Step 2: 新增等级化取值重载(供 SkillInstance 使用,保留旧无参方法)**

在类尾部追加(紧接上面字段之后):

```csharp
        /// <summary>按指定等级计算实际冷却(实例用,避免写共享模板)</summary>
        public float GetActualCooldown(int level) => Math.Max(0, Cooldown - CooldownReductionPerLevel * (level - 1));

        /// <summary>按指定等级计算实际法力消耗</summary>
        public float GetActualManaCost(int level) => Math.Max(0, ManaCost - ManaCostReductionPerLevel * (level - 1));

        /// <summary>按指定等级计算实际体力消耗</summary>
        public float GetActualStaminaCost(int level) => Math.Max(0, StaminaCost - StaminaCostReductionPerLevel * (level - 1));

        /// <summary>按指定等级计算实际怒气消耗</summary>
        public float GetActualRageCost(int level) => Math.Max(0, RageCost - RageCostReductionPerLevel * (level - 1));

        /// <summary>按指定等级计算实际伤害</summary>
        public float GetActualDamage(int level) => Math.Max(0, Damage + DamageIncreasePerLevel * (level - 1));

        /// <summary>按指定等级计算实际治疗</summary>
        public float GetActualHealAmount(int level) => Math.Max(0, HealAmount + HealIncreasePerLevel * (level - 1));
```

- [ ] **Step 3: 在 SkillData.cs 文件底部追加 SkillEffectConfig 资源类**

在文件末尾(StatusEffectType 枚举之后)追加:

```csharp
    /// <summary>技能效果配置(单条)</summary>
    [GlobalClass]
    public partial class SkillEffectConfig : Resource
    {
        /// <summary>效果类型:Damage/Buff/CrowdControl/Heal/DoT 等</summary>
        [Export] public string Type { get; set; } = "Damage";

        /// <summary>伤害数值来源 StatDef id(空=用 BaseValue)</summary>
        [Export] public string DamageStatId { get; set; } = "";

        /// <summary>伤害类型 id(Physical/Fire/...)</summary>
        [Export] public string DamageTypeId { get; set; } = "Physical";

        /// <summary>基础值(伤害或增益量)</summary>
        [Export] public float BaseValue { get; set; } = 0f;

        /// <summary>每级增量</summary>
        [Export] public float PerLevelValue { get; set; } = 0f;

        /// <summary>Buff/Debuff 目标属性 StatDef id</summary>
        [Export] public string StatId { get; set; } = "";

        /// <summary>是否按百分比</summary>
        [Export] public bool UsePercent { get; set; } = false;

        /// <summary>持续时长(秒,0=瞬时)</summary>
        [Export] public float Duration { get; set; } = 0f;

        /// <summary>最大叠层</summary>
        [Export] public int MaxStacks { get; set; } = 1;
    }
```

- [ ] **Step 4: 构建**

Run: `dotnet build`
Expected: Build succeeded,0 错误。

- [ ] **Step 5: Commit**

```bash
git add Scripts/Skills/SkillData.cs
git commit -m "feat(skill): SkillData 增加五维配置与等级化取值重载"
```

---

### Task A2: 运行时类型(SkillInstance / 上下文)

**Files:**
- Create: `Scripts/Skills/SkillInstance.cs`
- Create: `Scripts/Skills/SkillContexts.cs`

> 说明:`SkillState` 枚举暂不复刻——旧 `ISkill.cs`(A8 才删除)里已有同名 `SkillState`(含 Ready/Casting/Cooldown/Disabled),新代码直接复用其成员;A8 删除 `ISkill.cs` 时同步新建 `SkillEnums.cs` 定义精简版 `SkillState`,保证成员对齐。

- [ ] **Step 1: SkillInstance.cs**

```csharp
using System;

namespace Skills
{
    /// <summary>
    /// SkillInstance:每持有者一份的技能运行时。
    /// 只读引用 SkillData(定义),可变状态(等级/状态)存于本实例,杜绝污染共享 .tres。
    /// </summary>
    public partial class SkillInstance
    {
        /// <summary>技能定义(模板,只读)</summary>
        public SkillData Def { get; }

        /// <summary>技能持有者</summary>
        public ISkillOwner Owner { get; }

        /// <summary>当前等级</summary>
        public int Level { get; private set; } = 1;

        /// <summary>当前状态</summary>
        public SkillState State { get; set; } = SkillState.Ready;

        public SkillInstance(SkillData def, ISkillOwner owner)
        {
            Def = def ?? throw new ArgumentNullException(nameof(def));
            Owner = owner ?? throw new ArgumentNullException(nameof(owner));
        }

        /// <summary>升级(只改本实例等级,不改 SkillData)</summary>
        public bool Upgrade()
        {
            if (Def == null || Level >= Def.MaxLevel) return false;
            Level++;
            return true;
        }

        /// <summary>实际冷却(按本实例等级)</summary>
        public float ActualCooldown => Def.GetActualCooldown(Level);

        /// <summary>实际法力消耗(按本实例等级)</summary>
        public float ActualManaCost => Def.GetActualManaCost(Level);

        /// <summary>实际体力消耗</summary>
        public float ActualStaminaCost => Def.GetActualStaminaCost(Level);

        /// <summary>实际怒气消耗</summary>
        public float ActualRageCost => Def.GetActualRageCost(Level);

        /// <summary>实际伤害(模板语义,Phase B 由数值接线接管)</summary>
        public float ActualDamage => Def.GetActualDamage(Level);

        /// <summary>技能 Id</summary>
        public string SkillId => Def?.SkillId ?? "";
    }
}
```

- [ ] **Step 3: SkillContexts.cs**

```csharp
using System.Collections.Generic;
using Godot;

namespace Skills
{
    /// <summary>施放上下文:一次施放的所有输入与结果中转</summary>
    public partial class SkillCastContext
    {
        /// <summary>触发本次施放的技能实例</summary>
        public SkillInstance Instance;
        /// <summary>持有者</summary>
        public ISkillOwner Owner;
        /// <summary>解析出的目标节点(可为空)</summary>
        public Node2D TargetNode;
        /// <summary>目标点(地面/朝向落点)</summary>
        public Vector2 TargetPosition;
        /// <summary>解析出的目标集合(投放/效果用)</summary>
        public List<Node2D> Targets = new();
        /// <summary>数值快照预留(Phase B 计算后写入)</summary>
        public float ResolvedDamage;
    }

    /// <summary>效果上下文:对单个目标应用效果</summary>
    public partial class SkillEffectContext
    {
        /// <summary>触发效果的技能实例</summary>
        public SkillInstance Instance;
        /// <summary>持有者</summary>
        public ISkillOwner Owner;
        /// <summary>目标节点</summary>
        public Node2D Target;
        /// <summary>作用位置</summary>
        public Vector2 Position;
        /// <summary>该条效果的配置</summary>
        public SkillEffectConfig Config;
    }
}
```

- [ ] **Step 2: 构建**

Run: `dotnet build`
Expected: 本任务新增类型可编译;TriggerEvaluator(A4)会因旧 `ISkillOwner` 缺 `GetStatContainer` 报错,属预期中间态——以 Task A5 结束后的 0 错误为准。

- [ ] **Step 3: Commit**

```bash
git add Scripts/Skills/SkillInstance.cs Scripts/Skills/SkillContexts.cs
git commit -m "feat(skill): 新增 SkillInstance/SkillCastContext 骨架"
```

---

### Task A3: 行为模块接口与静态注册表

**Files:**
- Create: `Scripts/Skills/ISkillCastForm.cs`
- Create: `Scripts/Skills/ISkillDelivery.cs`
- Create: `Scripts/Skills/ISkillEffect.cs`
- Create: `Scripts/Skills/SkillRegistries.cs`

- [ ] **Step 1: ISkillCastForm.cs**

```csharp
namespace Skills
{
    /// <summary>施放形态模块:控制"如何施放/持续"(本阶段仅接口与注册;实现 Phase B/C)</summary>
    public interface ISkillCastForm
    {
        /// <summary>施放入口</summary>
        void OnCast(SkillCastContext ctx);
    }
}
```

- [ ] **Step 2: ISkillDelivery.cs**

```csharp
namespace Skills
{
    /// <summary>投放模块:决定"何时何地"作用于哪些目标并触发效果</summary>
    public interface ISkillDelivery
    {
        /// <summary>执行投放</summary>
        void Deliver(SkillCastContext ctx);
    }
}
```

- [ ] **Step 3: ISkillEffect.cs**

```csharp
namespace Skills
{
    /// <summary>效果模块:对单个目标"做什么"</summary>
    public interface ISkillEffect
    {
        /// <summary>对目标应用效果</summary>
        void Apply(SkillEffectContext ctx);
    }
}
```

- [ ] **Step 4: SkillRegistries.cs**

```csharp
using System;
using System.Collections.Generic;
using Logs;

namespace Skills
{
    /// <summary>模块注册表合集:内容作者按 Type 字符串取模块实例</summary>
    public static class CastFormRegistry
    {
        private static readonly Dictionary<string, Func<ISkillCastForm>> _factories = new();
        public static void Register(string type, Func<ISkillCastForm> factory) => _factories[type] = factory;
        public static ISkillCastForm Create(string type)
        {
            return _factories.TryGetValue(type, out var f) ? f() : null;
        }
    }

    /// <summary>投放模块注册表</summary>
    public static class DeliveryRegistry
    {
        private static readonly Dictionary<string, Func<ISkillDelivery>> _factories = new();
        public static void Register(string type, Func<ISkillDelivery> factory) => _factories[type] = factory;
        public static ISkillDelivery Create(string type)
        {
            return _factories.TryGetValue(type, out var f) ? f() : null;
        }
    }

    /// <summary>效果模块注册表</summary>
    public static class EffectRegistry
    {
        private static readonly Dictionary<string, Func<ISkillEffect>> _factories = new();
        public static void Register(string type, Func<ISkillEffect> factory) => _factories[type] = factory;
        public static ISkillEffect Create(string type)
        {
            return _factories.TryGetValue(type, out var f) ? f() : null;
        }
    }
}
```

- [ ] **Step 5: 构建**

Run: `dotnet build`
Expected: 0 错误。

- [ ] **Step 6: Commit**

```bash
git add Scripts/Skills/ISkillCastForm.cs Scripts/Skills/ISkillDelivery.cs Scripts/Skills/ISkillEffect.cs Scripts/Skills/SkillRegistries.cs
git commit -m "feat(skill): CastForm/Delivery/Effect 接口与静态注册表"
```

---

### Task A4: TriggerEvaluator 与 CooldownService

**Files:**
- Create: `Scripts/Skills/TriggerEvaluator.cs`
- Create: `Scripts/Skills/CooldownService.cs`

- [ ] **Step 1: TriggerEvaluator.cs**

```csharp
using Godot;
using Numerical;
using Logs;

namespace Skills
{
    /// <summary>触发器解析:事件名 + 概率 + 声明式条件(纯声明式,无脚本钩子)</summary>
    public static class TriggerEvaluator
    {
        /// <summary>评估技能是否应在某事件触发</summary>
        public static bool Roll(SkillData def, string eventName, ISkillOwner owner)
        {
            if (def == null || owner == null) return false;
            if (string.IsNullOrEmpty(def.TriggerType) || def.TriggerType != eventName)
                return false;
            if (def.TriggerChance < 1f && GD.Randf() > def.TriggerChance)
                return false;
            return EvalCondition(def, owner);
        }

        private static bool EvalCondition(SkillData def, ISkillOwner owner)
        {
            switch (def.ConditionType)
            {
                case "HealthBelow":
                {
                    var container = owner.GetStatContainer();
                    var cur = Stat(container, StatDefDataLoader.CurrentHealth);
                    var max = Stat(container, StatDefDataLoader.MaxHealth);
                    if (max <= 0f) return false;
                    return cur <= max * def.ConditionValue;
                }
                case "HealthAbove":
                {
                    var container = owner.GetStatContainer();
                    var cur = Stat(container, StatDefDataLoader.CurrentHealth);
                    var max = Stat(container, StatDefDataLoader.MaxHealth);
                    if (max <= 0f) return false;
                    return cur >= max * def.ConditionValue;
                }
                default:
                    return true; // None 及其它条件后续批次
            }
        }

        private static float Stat(StatContainer container, string defId)
        {
            var def = StatDefDataLoader.Instance.GetStatDefById(defId);
            return def == null ? 0f : container.Get(def);
        }
    }
}
```

- [ ] **Step 2: CooldownService.cs**

```csharp
using System.Collections.Generic;
using Godot;

namespace Skills
{
    /// <summary>
    /// CooldownService:静态纯时间冷却(秒,ticks 计时),按 (owner, skillId) 记录到期时刻。
    /// 不用 Godot Timer 节点;暂停/时间缩放语义后续由时间层统一接管。
    /// </summary>
    public static class CooldownService
    {
        private static readonly Dictionary<(ISkillOwner, string), double> _ends = new();

        private static double Now() => Time.GetTicksMsec() / 1000.0;

        /// <summary>开始冷却</summary>
        public static void Start(ISkillOwner owner, string skillId, float duration)
        {
            if (duration <= 0f || owner == null) return;
            _ends[(owner, skillId)] = Now() + duration;
        }

        /// <summary>剩余冷却秒数</summary>
        public static float Remaining(ISkillOwner owner, string skillId)
        {
            if (owner == null) return 0f;
            if (_ends.TryGetValue((owner, skillId), out var end))
            {
                var remain = end - Now();
                return remain > 0 ? (float)remain : 0f;
            }
            return 0f;
        }

        /// <summary>是否就绪(不在冷却)</summary>
        public static bool IsReady(ISkillOwner owner, string skillId) => Remaining(owner, skillId) <= 0f;

        /// <summary>清除某持有者全部冷却(离场/重置)</summary>
        public static void Clear(ISkillOwner owner)
        {
            if (owner == null) return;
            var keys = new List<(ISkillOwner, string)>();
            foreach (var kv in _ends)
            {
                if (ReferenceEquals(kv.Key.Item1, owner)) keys.Add(kv.Key);
            }
            foreach (var k in keys) _ends.Remove(k);
        }
    }
}
```

- [ ] **Step 3: 构建**

Run: `dotnet build`
Expected: TriggerEvaluator 用到 `owner.GetStatContainer()`,在 A5 重写 `ISkillOwner` 前会报错——属预期中间态;A5 完成后应 0 错误。

- [ ] **Step 4: Commit**

```bash
git add Scripts/Skills/TriggerEvaluator.cs Scripts/Skills/CooldownService.cs
git commit -m "feat(skill): TriggerEvaluator 与 CooldownService"
```

---

### Task A5: 重定义 ISkillOwner,玩家/敌人实现

**Files:**
- Rewrite: `Scripts/Skills/ISkillOwner.cs`
- Modify: `Scripts/Characters/Player/Player.cs`
- Modify: `Scripts/Characters/Enemies/EnemyEntity.cs`

- [ ] **Step 1: 重写 ISkillOwner.cs**

整体替换文件内容为:

```csharp
using Godot;
using Numerical;

namespace Skills
{
    /// <summary>技能持有者接口(技能系统需要的实体侧最小能力)</summary>
    public partial interface ISkillOwner
    {
        /// <summary>实体节点(位置/朝向/入树)</summary>
        Node2D GetNode2D();

        /// <summary>数值容器</summary>
        StatContainer GetStatContainer();
    }
}
```

- [ ] **Step 2: Player.cs 实现 ISkillOwner**

`Scripts/Characters/Player/Player.cs`:
- 类声明 `public partial class Player : CharacterEntity, IStatOwner` 改为 `public partial class Player : CharacterEntity, IStatOwner, Skills.ISkillOwner`;
- 文件内新增方法(类体任意处):

```csharp
        // ISkillOwner:技能持有者适配
        public Godot.Node2D GetNode2D() => this;
```

(`GetStatContainer()` 已存在,满足接口。)

- [ ] **Step 3: EnemyEntity.cs 实现 ISkillOwner**

`Scripts/Characters/Enemies/EnemyEntity.cs`:
- 类声明 `public partial class EnemyEntity : CharacterEntity, IStatOwner` 改为 `public partial class EnemyEntity : CharacterEntity, IStatOwner, Skills.ISkillOwner`;
- 新增方法:

```csharp
        // ISkillOwner:技能持有者适配
        public Godot.Node2D GetNode2D() => this;
```

(`GetStatContainer()` 已存在。)

- [ ] **Step 4: 构建**

Run: `dotnet build`
Expected: 0 错误——A2/A4 因旧 ISkillOwner 报的错此时应消失。

- [ ] **Step 5: Commit**

```bash
git add Scripts/Skills/ISkillOwner.cs Scripts/Characters/Player/Player.cs Scripts/Characters/Enemies/EnemyEntity.cs
git commit -m "feat(skill): ISkillOwner 重定义为实体最小接口并由玩家/敌人实现"
```

---

### Task A6: SkillManager 重建为 SkillInstance 容器

**Files:**
- Rewrite: `Scripts/Skills/SkillManager.cs`

- [ ] **Step 1: 整体替换 SkillManager.cs**

```csharp
using Godot;
using System.Collections.Generic;
using Logs;

namespace Skills
{
    /// <summary>
    /// SkillManager:技能实例容器(纯 C#,挂持有者节点下驱动生命周期)。
    /// 学习/遗忘/升级/查询;施放编排在 Phase B 由 SkillSystem/技能实例执行器接入。
    /// </summary>
    public partial class SkillManager : Node
    {
        /// <summary>技能持有者</summary>
        public ISkillOwner Owner { get; private set; }

        private readonly Dictionary<string, SkillInstance> _learned = new();
        private bool _initialized;

        /// <summary>初始化(须在 AddChild 后调用一次)</summary>
        public void Initialize(ISkillOwner owner)
        {
            if (_initialized)
            {
                Logger2.Warn("SkillManager: already initialized");
                return;
            }
            Owner = owner ?? throw new System.ArgumentNullException(nameof(owner));
            _initialized = true;
            Logger2.Info("SkillManager: initialized");
        }

        /// <summary>学习技能(创建 SkillInstance,等级从 1 起)</summary>
        public bool LearnSkill(SkillData def)
        {
            if (!_initialized) return false;
            if (def == null || string.IsNullOrEmpty(def.SkillId))
            {
                Logger2.Error("SkillManager: LearnSkill requires SkillData with SkillId");
                return false;
            }
            if (_learned.ContainsKey(def.SkillId))
            {
                Logger2.Warn($"SkillManager: skill {def.SkillId} already learned");
                return false;
            }
            _learned[def.SkillId] = new SkillInstance(def, Owner);
            Logger2.Info($"SkillManager: learned skill {def.SkillId}");
            return true;
        }

        /// <summary>遗忘技能</summary>
        public bool ForgetSkill(string skillId)
        {
            if (!_initialized) return false;
            if (_learned.Remove(skillId))
            {
                Logger2.Info($"SkillManager: forgot skill {skillId}");
                return true;
            }
            Logger2.Warn($"SkillManager: skill {skillId} not learned");
            return false;
        }

        /// <summary>升级技能(只改实例等级)</summary>
        public bool UpgradeSkill(string skillId)
        {
            if (_learned.TryGetValue(skillId, out var inst))
            {
                bool ok = inst.Upgrade();
                Logger2.Info($"SkillManager: skill {skillId} now level {inst.Level}");
                return ok;
            }
            Logger2.Warn($"SkillManager: skill {skillId} not learned");
            return false;
        }

        /// <summary>获取技能实例(未学会返回 null)</summary>
        public SkillInstance GetSkill(string skillId)
        {
            return _learned.TryGetValue(skillId, out var inst) ? inst : null;
        }

        /// <summary>全部已学技能</summary>
        public SkillInstance[] GetAllSkills()
        {
            return new List<SkillInstance>(_learned.Values).ToArray();
        }

        /// <summary>是否已学</summary>
        public bool HasSkill(string skillId) => _learned.ContainsKey(skillId);
    }
}
```

- [ ] **Step 2: 构建**

Run: `dotnet build`
Expected: 0 错误。(旧 SkillManager 的调用方只有 SkillSystem,而 SkillSystem 在本计划稍后重写;若此处编译报 SkillSystem 引用旧 API,属预期,先在本任务只验证除 SkillSystem 外的错误为 0——直接继续 A7 一并解决。)

- [ ] **Step 3: Commit**

```bash
git add Scripts/Skills/SkillManager.cs
git commit -m "feat(skill): SkillManager 重建为 SkillInstance 容器"
```

---

### Task A7: SkillSystem 重建为薄 facade

**Files:**
- Rewrite: `Scripts/Skills/SkillSystem.cs`

- [ ] **Step 1: 整体替换 SkillSystem.cs**

```csharp
using Godot;
using Logs;

namespace Skills
{
    /// <summary>技能系统 facade:挂持有者节点下,聚合 SkillManager,对外提供简洁接口</summary>
    public partial class SkillSystem : Node
    {
        /// <summary>技能管理器</summary>
        public SkillManager Manager { get; private set; }

        private ISkillOwner _owner;
        private bool _initialized;

        /// <summary>初始化(AddChild 后调用)</summary>
        public void Initialize(ISkillOwner owner)
        {
            if (_initialized)
            {
                Logger2.Warn("SkillSystem: already initialized");
                return;
            }
            _owner = owner ?? throw new System.ArgumentNullException(nameof(owner));
            Manager = new SkillManager();
            AddChild(Manager);
            Manager.Initialize(owner);
            _initialized = true;
            Logger2.Info("SkillSystem: initialized");
        }

        /// <summary>学习技能</summary>
        public bool LearnSkill(SkillData def) => Manager?.LearnSkill(def) ?? false;

        /// <summary>遗忘技能</summary>
        public bool ForgetSkill(string skillId) => Manager?.ForgetSkill(skillId) ?? false;

        /// <summary>升级技能</summary>
        public bool UpgradeSkill(string skillId) => Manager?.UpgradeSkill(skillId) ?? false;

        /// <summary>获取技能实例</summary>
        public SkillInstance GetSkill(string skillId) => Manager?.GetSkill(skillId);

        /// <summary>全部已学技能</summary>
        public SkillInstance[] GetAllSkills() => Manager?.GetAllSkills() ?? new SkillInstance[0];

        /// <summary>是否已学</summary>
        public bool HasSkill(string skillId) => Manager?.HasSkill(skillId) ?? false;

        /// <summary>状态摘要(调试)</summary>
        public string GetStatus()
        {
            int count = Manager?.GetAllSkills().Length ?? 0;
            return $"SkillSystem - learned: {count}";
        }
    }
}
```

- [ ] **Step 2: 构建**

Run: `dotnet build`
Expected: 0 错误(此时旧 SkillManager 调用面已随 A6 消除)。

- [ ] **Step 3: Commit**

```bash
git add Scripts/Skills/SkillSystem.cs
git commit -m "feat(skill): SkillSystem 重建为薄 facade"
```

---

### Task A8: 删除旧技能实现与数据加载器

删除以下文件(连同受跟踪的 `.uid` 侧车)。删除前先 grep 确认无残留引用。

**Files:**
- Create: `Scripts/Skills/SkillEnums.cs`(精简版 `SkillState`,随 ISkill.cs 删除同步加入,成员与新代码用法对齐)
- Delete: `Scripts/Skills/BaseSkill.cs`(+`.uid`)、`Scripts/Skills/ISkill.cs`、`Scripts/Skills/SkillDataLoader.cs`、`Scripts/Skills/ISkillTarget.cs`、`Scripts/Skills/SkillContext.cs`、`Scripts/Skills/SkillCooldownManager.cs`、`Scripts/Skills/SkillEffectProcessor.cs`
- Delete: `Scenes/SKills/FireBallSkill/FireBallSkill.tscn`(旧空壳场景,仅引用被删的 BaseSkill)
- Modify: `Customization/SkillSlot.cs`(去掉对旧类型无依赖处,若编译报错见 Step 2)

- [ ] **Step 0: 新建 SkillEnums.cs(替换被删 ISkill.cs 里的 SkillState)**

```csharp
namespace Skills
{
    /// <summary>技能实例状态(骨架版;Toggle/蓄力状态由施放形态模块后续扩展)</summary>
    public enum SkillState
    {
        /// <summary>就绪,可施放</summary>
        Ready,
        /// <summary>施法中</summary>
        Casting,
        /// <summary>冷却中</summary>
        Cooldown,
        /// <summary>禁用</summary>
        Disabled
    }
}
```

- [ ] **Step 1: 引用核查**

Run: `grep -rn "BaseSkill\|SkillDataLoader\|SkillEffectProcessor\|SkillCooldownManager\|SkillContext\|ISkillTarget\b\|SkillEventData\|ResourceType\|ActiveEffect\b" --include=*.cs Scripts Scenes plugins | grep -v ".godot"`
Expected: 除将删除的文件自身外,无其它引用;若有(如 Components/SkillAudio、SkillVFX 订阅旧事件),需先在本任务把它们改到不依赖旧类型再删(通常这些组件不依赖,核查确认)。

- [ ] **Step 2: 处理可能的 Customization/SkillRegistry 依赖**

`Customization/SkillRegistry.cs` 与 `SkillSlot.cs` 只引用 `Skills.SkillData`,不受删除影响;`SkillRegistry.AttachAbilities` 创建的 `SkillSlot` 其 `Data` 类型 `Skills.SkillData` 仍存在。无需改动;若编译报错,按错误最小修补。

- [ ] **Step 3: 删除文件**

```bash
git rm Scripts/Skills/BaseSkill.cs Scripts/Skills/ISkill.cs Scripts/Skills/SkillDataLoader.cs Scripts/Skills/ISkillTarget.cs Scripts/Skills/SkillContext.cs Scripts/Skills/SkillCooldownManager.cs Scripts/Skills/SkillEffectProcessor.cs Scenes/SKills/FireBallSkill/FireBallSkill.tscn
```
(带 `.uid` 侧车且被跟踪的一并 `git rm`;未跟踪/被忽略的 `.uid` 用 `rm -f`。)

- [ ] **Step 4: 构建**

Run: `dotnet build`
Expected: 0 错误。若报某符号缺失,回到 Step 1 grep 定位残留引用并修复(优先删除死引用或最小改写)。

- [ ] **Step 5: Commit**

```bash
git add -A Scripts/Skills Scenes/SKills/FireBallSkill
git commit -m "refactor(skill): 删除旧实体型技能实现与冗余数据加载器"
```

---

### Task A9: EntityService(注册/阵营/范围/最近N/归属)+ CharacterEntity 自动注册

**Files:**
- Create: `Scripts/Entities/EntityService.cs`
- Modify: `Scripts/Entities/CharacterEntity.cs`

- [ ] **Step 1: EntityService.cs**

```csharp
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
```

- [ ] **Step 2: CharacterEntity 自动注册/注销**

`Scripts/Entities/CharacterEntity.cs`:
- 在 `_Ready()` 中 `OnSetup();` 与 `InitializeEntity();` 之后追加一行注册:

```csharp
            // 注册到实体服务(供技能目标查询等)
            EntityService.Register(this);
```

- 新增 `_ExitTree()` 重写:

```csharp
        public override void _ExitTree()
        {
            EntityService.Unregister(this);
            base._ExitTree();
        }
```

(注意该类当前无 `_ExitTree`,需新增;若子类(Player/EnemyEntity)有 `_ExitTree` 且未调 base,不改子类,注销逻辑在基类 `_ExitTree` 执行——Godot 会调用每个节点的 `_ExitTree`。Player.cs 的 `_ExitTree` 存在但不调 base,无妨:基类 `_ExitTree` 仍会被引擎调用。)

- [ ] **Step 3: 构建**

Run: `dotnet build`
Expected: 0 错误。

- [ ] **Step 4: Commit**

```bash
git add Scripts/Entities/EntityService.cs Scripts/Entities/CharacterEntity.cs
git commit -m "feat(entities): EntityService 实体索引与阵营/范围/最近N查询,实体自动注册"
```

---

### Task A10: FireBallSkillData.tres 对齐新 schema + SkillRegistry 增 All()

**Files:**
- Modify: `Scenes/SKills/FireBallSkill/FireBallSkillData.tres`
- Modify: `Scripts/Customization/SkillRegistry.cs`

- [ ] **Step 1: 更新 FireBallSkillData.tres**

将 `[resource]` 段改为(保留首行 uid 与 ext_resource):

```
[resource]
script = ExtResource("1_8qb4i")
SkillId = "FireBallSkill"
SkillName = "火球术"
Description = "释放一个火球对敌人造成伤害。"
ManaCost = 5.0
RequireTarget = true
DamageTypeId = "Fire"
CastFormType = "Standard"
TriggerType = "OnCast"
TargetingType = "Direction"
DeliveryType = "Projectile"
ProjectileId = "fireball"
ProjectileCount = 1
ProjectileSpeed = 420.0
metadata/_custom_type_script = "uid://dwvr77r1747ts"
```
说明:移除旧无效字段 `BaseDamage/DamageType`(SkillData 无此二字段);伤害值在 Phase B 由 `Effects` 提供(先留空,直到 Phase B 实现 DamageEffect 再补)。

- [ ] **Step 2: SkillRegistry 增加 All()**

`Scripts/Customization/SkillRegistry.cs` 类内追加(供 SkillCoreTest 与后续库遍历):

```csharp
        /// <summary>全部已注册技能数据(加载后列表)</summary>
        public static Skills.SkillData[] All()
        {
            EnsureLoaded();
            return new List<Skills.SkillData>(_cache.Values).ToArray();
        }
```

- [ ] **Step 3: 构建**

Run: `dotnet build`
Expected: 0 错误。

- [ ] **Step 4: Commit**

```bash
git add Scenes/SKills/FireBallSkill/FireBallSkillData.tres Scripts/Customization/SkillRegistry.cs
git commit -m "feat(skill): 火球数据对齐五维 schema,SkillRegistry 增加 All()"
```

---

### Task A11: 骨架自检 SkillCoreTest(headless)

**Files:**
- Create: `Scripts/Test/SkillCoreTest.cs`
- Create: `Scenes/SkillCoreTest.tscn`

- [ ] **Step 1: SkillCoreTest.cs**

```csharp
using System;
using System.Collections.Generic;
using Godot;
using Logs;
using Skills;
using Entities;
using Customization;
using Numerical;

namespace Test
{
    /// <summary>
    /// SkillCoreTest:技能骨架 headless 自检。
    /// 覆盖:技能库加载、SkillInstance 创建/升级不污染模板、冷却服务、实体服务最近N/范围查询。
    /// </summary>
    public partial class SkillCoreTest : Node2D
    {
        private bool _failed;

        public override void _Ready()
        {
            try
            {
                Check("技能库含 FireBallSkill", SkillRegistry.Contains("FireBallSkill"));
                var def = SkillRegistry.Get("FireBallSkill");
                Check("技能定义已加载", def != null && def.DeliveryType == "Projectile");

                // owner = 技能持有实体(阵营 Player,避免污染 Enemy 查询)
                var owner = new EnemyEntity { Name = "CoreTestOwner", Faction = FactionType.Player };
                AddChild(owner); // _Ready 会建 StatContainer

                var skill = new SkillInstance(def, owner);
                Check("实例初始等级1", skill.Level == 1);
                Check("实例等级化冷却计算", skill.ActualCooldown >= 0f);
                skill.Upgrade();
                Check("实例升级到2", skill.Level == 2);
                Check("模板等级未被污染", def.Level == 1);

                // 冷却服务
                CooldownService.Start(owner, def.SkillId, 30f);
                Check("冷却中不可用", !CooldownService.IsReady(owner, def.SkillId) && CooldownService.Remaining(owner, def.SkillId) > 0f);
                CooldownService.Clear(owner);
                Check("清除后冷却归零", CooldownService.IsReady(owner, def.SkillId));

                // SkillManager 容器
                var mgr = new SkillManager();
                AddChild(mgr);
                mgr.Initialize(owner);
                mgr.LearnSkill(def);
                Check("Manager 学会技能", mgr.HasSkill(def.SkillId));
                mgr.UpgradeSkill(def.SkillId);
                Check("Manager 升级到2", mgr.GetSkill(def.SkillId)?.Level == 2);
                mgr.ForgetSkill(def.SkillId);
                Check("Manager 遗忘技能", !mgr.HasSkill(def.SkillId));

                // 实体服务
                var near = new EnemyEntity { Name = "Near", Faction = FactionType.Enemy };
                var far = new EnemyEntity { Name = "Far", Faction = FactionType.Enemy };
                AddChild(near);
                AddChild(far);
                near.Position = new Vector2(20, 0);
                far.Position = new Vector2(500, 0);
                Check("实体服务注册数 >= 3", EntityService.Count >= 3);
                var nearest = EntityService.Nearest(FactionType.Enemy, Vector2.Zero, 1);
                Check("最近N返回1个", nearest.Count == 1);
                Check("最近的是 near", nearest.Count == 1 && nearest[0] == near);
                var inRange = EntityService.AllInRange(FactionType.Enemy, Vector2.Zero, 100f);
                Check("范围内含 near 不含 far", inRange.Contains(near) && !inRange.Contains(far));
            }
            catch (Exception ex)
            {
                _failed = true;
                Logger2.Error($"SkillCoreTest: exception - {ex.Message}");
            }
            finally
            {
                // 清理测试实体
                foreach (Node child in GetChildren())
                {
                    if (child is EnemyEntity or SkillManager) child.QueueFree();
                }
                Logger2.Info(_failed ? "SkillCoreTest: FAIL" : "SkillCoreTest: PASS");
                GetTree().Quit();
            }
        }

        private void Check(string label, bool condition)
        {
            Logger2.Info($"SkillCoreTest: [{(condition ? "PASS" : "FAIL")}] {label}");
            if (!condition) _failed = true;
        }
    }
}
```

注意:`foreach (Node child in GetChildren())` 中用 `or` 模式语法需 C# 9+,csproj 默认即可;若编译器报 `Child is EnemyEntity or SkillManager` 语法问题,改用 `if (child is EnemyEntity || child is SkillManager)`。

- [ ] **Step 2: SkillCoreTest.tscn**

```
[gd_scene format=3]

[ext_resource type="Script" path="res://Scripts/Test/SkillCoreTest.cs" id="1_k9a3b"]

[node name="SkillCoreTest" type="Node2D"]
script = ExtResource("1_k9a3b")
```

- [ ] **Step 3: 构建 + headless 运行**

Run: `dotnet build` → 期望 0 错误。
Run(godot 4.x mono,若机器上有;无则标记 DONE_WITH_CONCERNS 并留待编辑器验证):
`godot --headless --path . res://Scenes/SkillCoreTest.tscn --quit-after 240`
Expected 尾部输出:
```
SkillCoreTest: [PASS] ... (全部 PASS)
SkillCoreTest: PASS
```
若运行环境无 godot,在报告中如实说明"未能 headless 运行",不得伪造结果。

- [ ] **Step 4: Commit**

```bash
git add Scripts/Test/SkillCoreTest.cs Scenes/SkillCoreTest.tscn
git commit -m "test(skill): 技能骨架 SkillCoreTest 自检"
```

---

## 收尾核对(对照 spec Phase A)

- §3 核心类型:SkillData(定义)+ SkillInstance(A2)+ CastForm/Delivery/Effect 接口(A3)+ 上下文(A2)+ 服务(A4/A9)。
- §5 注册表:模块注册表(A3);实体注册表 EntityService(A9);SkillRegistry 升级为技能库(A10);SkillDataLoader 退役(A8)。
- §7 迁移:BaseSkill/ISkill/SkillDataLoader/SkillCooldownManager/SkillContext/SkillEffectProcessor/ISkillTarget 删除(A8);SkillManager(A6)/SkillSystem(A7)重建;SkillData 保留加五维 schema(A1);SkillSlot 保留。
- 验收:编译 0 错误贯穿各任务;SkillCoreTest headless 自检(A11)。
- 实体侧服务(Damage/Targeting/Projectile)、StatusEffect、StatScaling、输入/表现/CDR 属 Phase B/C,不在本计划。
