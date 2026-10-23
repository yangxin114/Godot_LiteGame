# P3 成长线设计（Growth Line）

日期：2026-10-23
状态：按用户标准授权执行（推荐方案即最终方案）
上游：docs/superpowers/specs/2026-10-23-beta-vertical-slice-roadmap.md（P3 条目）
前置：P1 敌人线、P2 关卡线 均已完成；本文吸收 P1+P2 跨阶段架构审查的 4 项"立即修复"结论。

## 1. 目标与范围

**目标**：击杀敌人 → 获得经验 → 升级 → 属性成长 + 技能解锁 → 新技能可施放，整条成长闭环数据驱动、可回归测试。

**范围内**：
- GrowthService：杀敌计数 / 经验 / 等级的唯一运行时来源（纯 C# 服务）；
- GrowthData（.tres）：XP 曲线、属性成长表、起始技能表；
- EnemyConfig.XpReward：敌人经验产出（JSON 数据）；
- 技能解锁：按 SkillData.RequiredLevel 自动学习 + "已装备技能"概念（替代 skills[0] 硬编码）；
- 玩家侧接线：移除 Player 火球硬编码，改为成长档案装配；升级应用属性成长；
- 4 个新技能数据（近战范围 / 自体增益 / 多发投射 / 自疗）；
- PhysicsLayers 常量提取（跨阶段审查修复项）。

**范围外**：HUD/经验条/技能栏 UI（P4）、存档持久化（P6，GrowthService 状态将作为存档快照源）、技能升级（UpgradeSkill 已有接口，数值调参归 P8）。

## 2. 现状与问题

- LevelManager.HandleDeath 自持 KillCount——未来 XP 若再挂第二处，杀敌计数分裂（跨阶段审查明确要求单一来源）；
- Player.cs 硬编码注册 fireball 投射物（OnSetup 98-107）与 FireBallSkill 兜底学习（InitializeSkillSystem 150-161），无 Slot 时永远只会火球；
- AttackState.ExecuteAttack 取 skills[0] 当"攻击技能"——学习第二技能后行为依赖装配顺序，无显式装备概念；
- SkillData.RequiredLevel / CanLearn 已存在但无人消费——解锁规则只有数据没有执行者；
- 碰撞层魔数（1u<<n）散落 ProjectileComponent/ExitDoor 等 5 处（跨阶段审查修复项）。

## 3. 总体架构

```
DeathEvent(EventBus)
    │
    ├── SkillTriggerService(既有:被动技能)
    └── GrowthService(新:杀敌计数 + XP + 等级)          ← 唯一杀敌/XP来源
            │ LevelUp / XpChanged 事件
            ▼
        Player(订阅者)
            ├── 属性成长:StatContainer.SetBase(base + FlatPerLevel)
            ├── 技能解锁:SkillRegistry 扫描 RequiredLevel ≤ 当前等级 → LearnSkill
            └── 投射物注册:学习的技能 DeliveryType=Projectile → 注册到 ProjectileSpawnerComponent
        LevelManager
            └── KillCount 改读 GrowthService.KillCount(删除自增计数)
```

- GrowthService 为纯 C# 单例服务（同 TimeService/SkillTriggerService 模式）：`Scripts/Growth/GrowthService.cs`，命名空间 Growth；
- 局边界契约与 SkillTriggerService 一致：GameRoot.ResetInternal 中 Unsubscribe → Reset → 重新 Subscribe（EventBus.ResetAll 会清订阅表）；
- LevelManager.StartRun 调用 GrowthService.Reset() 开新局统计（重试本关不清 XP/等级，与"重试不清击杀/用时"语义对齐）。

## 4. 组件设计

### 4.1 PhysicsLayers（入口修复项）

`Scripts/Core/PhysicsLayers.cs`（namespace Core，纯常量）：

```csharp
public static class PhysicsLayers
{
    public const uint Environment = 1u << 0; // bit0 墙/环境
    public const uint Player     = 1u << 1; // bit1
    public const uint Enemy      = 1u << 2; // bit2
    public const uint Projectile = 1u << 3; // bit3
}
```

替换代码侧全部魔数：ProjectileComponent.cs:87,213,224-231（BuildCollisionMask 内 environment/player/enemy 位）；ExitDoor.cs:21-22。场景 .tscn 内的数字（P8 统一处理，不在本次范围）。BuildCollisionMask 对 Neutral 施法者的既有不一致维持现状（已记入技术债，避免行为漂移）。

### 4.2 GrowthData（数据资源）

`Scripts/Growth/GrowthData.cs`（[GlobalClass] Resource，命名空间 Growth）：

```csharp
[GlobalClass]
public partial class GrowthData : Resource
{
    [Export] public int MaxLevel { get; set; } = 8;
    /// <summary>XpTable[i] = 从等级 i+1 升到 i+2 所需的本级经验(XpTable[0]=1→2 级消耗)</summary>
    [Export] public Godot.Collections.Array<int> XpTable { get; set; } = new();
    /// <summary>每级属性成长(Flat 加到基础值)</summary>
    [Export] public Godot.Collections.Array<GrowthStatEntry> StatGrowth { get; set; } = new();
    /// <summary>开局即会的技能 id(SkillRegistry 键)</summary>
    [Export] public Godot.Collections.Array<string> StartingSkills { get; set; } = new();
    /// <summary>候选解锁技能 id(等级门槛读各自 SkillData.RequiredLevel;显式清单避免误学敌人技能)</summary>
    [Export] public Godot.Collections.Array<string> UnlockableSkills { get; set; } = new();
    /// <summary>等级 i+2 的累计经验阈值(超出 MaxLevel 返回 int.MaxValue=永不升级)</summary>
    public int ThresholdFor(int levelToReach) { ... }
}

[GlobalClass]
public partial class GrowthStatEntry : Resource
{
    [Export] public string StatId { get; set; } = "";   // StatDef id,如 max_health
    [Export] public float FlatPerLevel { get; set; } = 0f;
}
```

默认档案 `Data/Growth/PlayerGrowth.tres`：
- MaxLevel=8；XpTable = [10, 14, 20, 26, 32, 38, 44]（逐级消耗，满级共 184 XP）；
- StatGrowth：max_health +12/级、physical_damage +2/级、move_speed +4/级；
- StartingSkills = ["FireBallSkill"]；
- UnlockableSkills = ["WhirlSlash", "SwiftStep", "FireFan", "VitalSurge"]（SkillData.RequiredLevel 分别 2/3/4/5；显式清单 = 只学玩家技能，敌人技能不进解锁池）。

### 4.3 GrowthService（运行时服务）

`Scripts/Growth/GrowthService.cs`，纯 C# 单例（Instance / Reset / Subscribe / Unsubscribe，同 SkillTriggerService 模式）：

```csharp
public sealed class GrowthService
{
    public static GrowthService Instance { get; }
    public GrowthData Profile { get; set; }   // 默认懒加载 PlayerGrowth.tres;测试可换档案
    public int KillCount { get; }
    public int Level { get; }                 // 1 起
    public int Xp { get; }                    // 当前等级内累计(进入新级清零)
    public int XpIntoLevelThreshold { get; }  // 升到下一级所需
    public event Action<int,int> XpChanged;   // (level, xp)
    public event Action<int> LevelUp;         // 新等级(可能一帧连跳多级,逐级各发一次)
    public void Subscribe() / Unsubscribe();  // 订阅/退订 DamageService.DeathEvents
    public void Reset();                      // Level=1,Xp=0,KillCount=0(Profile 保留)
    public void GainXp(int amount);           // 测试/规则直灌入口(溢出阈值连升)
}
```

- HandleDeath：受害者 Faction==Enemy 时 KillCount++，XpReward>0 则 GainXp(victim.XpReward)；
- 查 XP 产出：EntityService.FindById(VictimEntityId) → EnemyEntity.XpReward（找不到/非敌人=0，静默）；
- GainXp 内 `while (Xp >= ThresholdFor(Level+1) && Level < MaxLevel)` 逐级发 LevelUp（每级发一次，订阅方可做增量应用）；
- LevelManager.HandleDeath 删除自己的 KillCount++，KillCount 属性改为 `=> GrowthService.Instance.KillCount`；StartRun 调 GrowthService.Reset()。

### 4.4 EnemyConfig.XpReward

EnemyConfig 增 `public float XpReward { get; set; } = 0f`（JSON 可选字段，缺省 0）；EnemyFactory 透传到 EnemyEntity.XpReward 公有属性（默认 0）。
数据：enemy_knight 8、enemy_karasu 5、enemy_yamabushi 20（精英）。

### 4.5 装备技能概念（替代 skills[0]）

SkillSystem 增：

```csharp
public string EquippedSkillId { get; }          // null/空 = 未装备
public bool SetEquipped(string skillId);        // 未学习/被动技能(IsPassive)拒绝并 Warn
public void EquipFirstActiveIfEmpty();          // 无装备时自动装备首个主动技能
```

- LearnSkill 成功且当前无装备且该技能为主动技能时自动装备（火球开局即默认攻击技能，行为与现状等价但概念显式）；
- AttackState.ExecuteAttack 改为施放 EquippedSkillId（未装备记 Debug 跳过，不再依赖数组顺序）。

### 4.6 Player 装配改造（移除火球硬编码）

- OnSetup：ProjectileSpawnerComponent 仅添加，不再注册 fireball；
- InitializeSkillSystem：删除 FireBallSkill 兜底；改为从 `GrowthService.Instance.Profile.StartingSkills` 经 SkillRegistry.Get 装配（未知 id 剔除并 Warn），随后 ApplyGrowthState()；
- ApplyGrowthState()（初始化与 LevelUp 共用，幂等）：
  1. 属性：对每个 StatGrowth 条目按等级差 × FlatPerLevel 加到基础值（初始化时 Level=1 零增量；关卡重载 Level>1 时一次性补齐）；current_health 随 max_health 增量同步补（升级回血感）；
  2. 技能：对 Profile.UnlockableSkills 中 RequiredLevel ≤ Level 且未学习的技能逐个 LearnSkill（不自动换装备——玩家已装备技能不被静默替换）；
  3. 投射物：对已学习技能中 DeliveryType==Projectile 的 ProjectileId 查 ProjectileRegistry 注册到 spawner（通用 RegisterSkillProjectiles，火球成为普通一员）；
- _ExitTree：退订 GrowthService.LevelUp。
- 关卡重载（RestartLevel）玩家实体重建时经初始化路径全量重算——成长不丢（GrowthService 状态为局级，玩家为场景级，此拆分是本设计的关键约束）。

### 4.7 新技能数据（4 个，.tres 置于 Data/Skills/）

| 技能 | 解锁 | 配置要点 |
|---|---|---|
| WhirlSlash 旋风斩 | Lv2 | Direction+Instant，TargetingRange=70 环身 AoE，MaxTargets=6，Damage 15 Physical，CD 4s，Mana 8 |
| SwiftStep 疾风步 | Lv3 | Self+Instant，Buff：move_speed +60%（UsePercent）3 秒，CD 8s，Mana 10 |
| FireFan 烈焰扇 | Lv4 | Direction+Projectile，ProjectileId=fireball，ProjectileCount=3 散射，Damage 20 Fire，CD 8s，Mana 15 |
| VitalSurge 生机涌动 | Lv5 | Self+Instant，Heal 30，CD 12s，Mana 20 |

- 均追加进 SkillRegistry.BuiltinSkillPaths；Effects 用 sub_resource SkillEffectConfig（EnemyEliteFrenzy.tres 已有同构先例）；
- 多发投射已由 ProjectileDelivery 支持（垂直散布），无需改代码。

## 5. 数据流（一次击杀的完整链路）

1. 敌人 HP 归零 → DamageService 发 DeathEvent（恰一次）；
2. GrowthService.HandleDeath：KillCount++，GainXp(XpReward)；
3. 达阈值 → LevelUp(n)（可能连发多级）；
4. Player.OnLevelUp → ApplyGrowthState()：属性基础值上调、解锁新技能、注册新投射物；
5. LevelManager.HandleDeath 同事件内只判玩家死亡/读 KillCount（不再自增）；
6. 结算界面读 LevelManager.KillCount（链路到 GrowthService）。

## 6. 测试计划（GrowthTest.tscn，headless 自检）

- L0 静态：PlayerGrowth.tres 加载成功、阈值表单调递增、PhysicsLayers 常量值正确；
- L1 经验/升级：灌入 XP（GainXp）→ Level/事件符合 XpTable；跨多级连跳逐级发事件；MaxLevel 封顶不再升级；
- L2 杀敌来源：工厂造敌 → DamageService 击杀 → KillCount/Xp 按 XpReward 累积（验证 DeathEvent 路径而非直灌）；
- L3 属性成长：Player 初始化后 max_health 等于 基础+0；GainXp 升级 → 属性按 FlatPerLevel 增加；
- L4 技能解锁与装备：Lv1 只有火球且已装备；升到 Lv2 → WhirlSlash 已学习、装备仍是火球；SetEquipped("WhirlSlash") 后 EquippedSkillId 切换；
- L5 AttackState 装备施放：装备 WhirlSlash 后触发攻击请求 → 施放的是装备技能（以冷却启动/日志断言）；
- L6 计数合并：GrowthService.Reset 清零；LevelManager.KillCount 与 GrowthService.KillCount 一致（击杀后读）。
- 回归：FoundationTest / SkillCoreTest / CombatLoopTest / EnemyAITest / LevelFlowTest 全绿（Player 装配路径改动波及全部战斗测试）。

## 7. 风险与对策

| 风险 | 对策 |
|---|---|
| Player 场景重载丢成长 | ApplyGrowthState 全量重算（Level-1)×FlatPerLevel，初始化与升级共用同一函数 |
| GrowthService 忘随 GameRoot.Reset 重订阅 | 复制 SkillTriggerService 的 ResetInternal 挂接模式；GrowthTest 显式覆盖 Reset 后再击杀仍计数 |
| 升级连跳时增量应用算错 | 设计选全量重算而非增量叠加，天然幂等 |
| 自动学习被动技能改变了战斗行为 | 被动仅 EnemyEliteFrenzy 同构（OnKill 自增益）——玩家侧本批 4 技能全主动，被动解锁留给 P5/P8 需要时再上 |
| 装备切换无 UI（P4 才有技能栏） | 玩家开局自动装备火球（等价现状）；SetEquipped 已具备，P4 接按键/UI |

## 8. 验收标准

1. headless：GrowthTest 全绿 + 6 个既有测试场景全绿；
2. 击杀敌人 XP/等级/属性/技能解锁四环节数据驱动（改 .tres 不改代码即可调参）；
3. 代码中不再出现 fireball/FireBallSkill 硬编码（SkillRegistry/ProjectileRegistry 查询除外）与 skills[0] 顺序依赖；
4. KillCount 全局唯一来源为 GrowthService；
5. 碰撞层代码侧魔数清零（Core.PhysicsLayers 常量）。

## 9. 交付物清单

- 新增：Scripts/Core/PhysicsLayers.cs、Scripts/Growth/GrowthService.cs、Scripts/Growth/GrowthData.cs、Data/Growth/PlayerGrowth.tres、Data/Skills/WhirlSlash.tres、SwiftStep.tres、FireFan.tres、VitalSurge.tres、Scripts/Test/GrowthTest.cs、Scenes/GrowthTest.tscn；
- 修改：SkillSystem.cs（装备概念）、AttackState.cs（装备施放）、Player.cs（装配改造）、PlayerStatsManager 无改动（SetBase 复用）、EnemyConfig.cs / EnemyFactory.cs / EnemyEntity.cs（XpReward 透传）、plugins/workshop/enemies/*.json（XpReward 数值）、LevelManager.cs（KillCount/Reset 接线）、SkillRegistry.cs（路径清单）、ProjectileComponent.cs / ExitDoor.cs（常量替换）、GameRoot.cs（ResetInternal 挂接 GrowthService）。
