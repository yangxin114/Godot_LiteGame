# P1 敌人线 Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 让场上出现数据驱动、会追击/攻击/放弹/死亡的敌人，并具备波次生成能力（3 小怪 + 1 精英 + WaveSpawner）。

**Architecture:** 复用现有实体组件/技能/战斗服务，新增 EnemyAIComponent（Idle/Chase 两态 + 动作）、EnemyConfig.Behavior/Abilities 数据链、投射物阵营过滤、WaveSpawner 场景节点。全部参数走 JSON/tres，代码零敌人硬编码。

**Tech Stack:** Godot 4.7.2 mono + C#（net8.0），headless 自检测试。
**Spec:** `docs/superpowers/specs/2026-10-23-p1-enemy-line-design.md`

**测试运行命令**（下文简称 RUN，替换 `<scene>` 为场景路径）：

```
"C:/Users/Lewis/Desktop/GameDev/GameTools/Godot_v4.7.2-stable_mono_win64/Godot_v4.7.2-stable_mono_win64_console.exe" --headless --path . res://<scene> --quit-after 3000 2>&1 | grep -E "PASS|FAIL|ERROR" | tail -40
```

预期：结尾出现 `EnemyAITest: PASS`（或既有测试的 PASS），退出码 0。注意：日志里 InputMap "jump" 报错是既有噪音，忽略。

**碰撞层约定**（本计划落地后写入规则文档）：bit0(1)=环境/墙，bit1(2)=玩家，bit2(4)=敌人，bit3(8)=投射物。

---

### Task 1: EnemyBehaviorData + EnemyConfig 扩展 + JSON 解析 + 测试场景骨架

**Files:**
- Create: `Scripts/Customization/EnemyBehaviorData.cs`
- Modify: `Scripts/Customization/EnemyConfig.cs`
- Modify: `Scripts/Customization/WorkshopLoader.cs`（ParseEnemyFile 附近）
- Create: `plugins/workshop/enemies/enemy_knight.json`、`enemy_karasu.json`、`enemy_yamabushi.json`
- Create: `Scripts/Test/EnemyAITest.cs`、`Scenes/EnemyAITest.tscn`

- [ ] **Step 1: 创建 EnemyBehaviorData.cs**

```csharp
namespace Customization
{
    /// <summary>敌人行为参数(JSON Behavior 段解析结果,EnemyAIComponent 消费)</summary>
    public class EnemyBehaviorData
    {
        /// <summary>发现敌人距离</summary>
        public float AggroRange { get; set; } = 300f;

        /// <summary>脱战距离(0 = AggroRange × 1.5)</summary>
        public float DeaggroRange { get; set; } = 0f;

        /// <summary>发起攻击距离</summary>
        public float AttackRange { get; set; } = 40f;

        /// <summary>AI 层攻击间隔(秒)</summary>
        public float AttackCooldown { get; set; } = 1.5f;

        /// <summary>远程保持距离(0 = 近战,无走位)</summary>
        public float PreferredRange { get; set; } = 0f;

        /// <summary>待机巡逻半径(0 = 站桩)</summary>
        public float PatrolRadius { get; set; } = 0f;

        /// <summary>有效脱战距离</summary>
        public float EffectiveDeaggroRange => DeaggroRange > 0f ? DeaggroRange : AggroRange * 1.5f;
    }
}
```

- [ ] **Step 2: 扩展 EnemyConfig.cs**（在 `Stats` 属性后追加）

```csharp
        /// <summary>行为参数(缺省 null = AI 走默认参数)</summary>
        public EnemyBehaviorData Behavior { get; set; }

        /// <summary>技能 id 列表(第一项 = AI 主攻技能;Self 目标 Instant 技能 = 自体增益)</summary>
        public List<string> Abilities { get; set; } = new();
```

- [ ] **Step 3: WorkshopLoader.cs 解析扩展**。在 `ParseEnemyFile` 方法内 `ParseStats(root, cfg.Stats);` 之后、`return cfg;` 之前加两行：

```csharp
                ParseBehavior(root, cfg);
                ParseAbilities(root, cfg);
```

在 `ParseEnemyFile` 方法之后新增两个私有方法：

```csharp
        private static void ParseBehavior(JsonElement root, EnemyConfig cfg)
        {
            if (!root.TryGetProperty("Behavior", out var behavior) || behavior.ValueKind != JsonValueKind.Object)
                return;
            var b = new EnemyBehaviorData();
            if (JsonConfigLoader.TryGetFloat(behavior, "AggroRange", out var aggro) && aggro > 0) b.AggroRange = aggro;
            if (JsonConfigLoader.TryGetFloat(behavior, "DeaggroRange", out var deaggro) && deaggro > 0) b.DeaggroRange = deaggro;
            if (JsonConfigLoader.TryGetFloat(behavior, "AttackRange", out var atk) && atk > 0) b.AttackRange = atk;
            if (JsonConfigLoader.TryGetFloat(behavior, "AttackCooldown", out var cd) && cd > 0) b.AttackCooldown = cd;
            if (JsonConfigLoader.TryGetFloat(behavior, "PreferredRange", out var pref) && pref >= 0) b.PreferredRange = pref;
            if (JsonConfigLoader.TryGetFloat(behavior, "PatrolRadius", out var patrol) && patrol >= 0) b.PatrolRadius = patrol;
            cfg.Behavior = b;
        }

        private static void ParseAbilities(JsonElement root, EnemyConfig cfg)
        {
            if (!root.TryGetProperty("Abilities", out var arr) || arr.ValueKind != JsonValueKind.Array) return;
            foreach (var item in arr.EnumerateArray())
            {
                var id = item.GetString();
                if (!string.IsNullOrWhiteSpace(id)) cfg.Abilities.Add(id.Trim());
            }
        }
```

- [ ] **Step 4: 创建三个敌人 JSON**

`plugins/workshop/enemies/enemy_knight.json`：

```json
{
  "Id": "enemy_knight",
  "Name": "尸鬼武士",
  "CollisionRadius": 16,
  "SpriteFramesPath": "res://UI/EnemyKnightSpriteFrames.tres",
  "Stats": {
    "max_health": 40,
    "move_speed": 80,
    "physical_damage": 8,
    "armor": 2
  },
  "Behavior": {
    "AggroRange": 320,
    "AttackRange": 42,
    "AttackCooldown": 1.2,
    "PreferredRange": 0
  },
  "Abilities": ["EnemyMeleeStrike"]
}
```

`plugins/workshop/enemies/enemy_karasu.json`：

```json
{
  "Id": "enemy_karasu",
  "Name": "鸦天狗",
  "CollisionRadius": 14,
  "SpriteFramesPath": "res://UI/EnemyKarasuSpriteFrames.tres",
  "Stats": {
    "max_health": 25,
    "move_speed": 70,
    "armor": 0
  },
  "Behavior": {
    "AggroRange": 400,
    "AttackRange": 400,
    "AttackCooldown": 2.0,
    "PreferredRange": 250
  },
  "Abilities": ["EnemyBolt"]
}
```

`plugins/workshop/enemies/enemy_yamabushi.json`：

```json
{
  "Id": "enemy_yamabushi",
  "Name": "山武法师",
  "CollisionRadius": 18,
  "SpriteFramesPath": "res://UI/EnemyYamabushiSpriteFrames.tres",
  "Stats": {
    "max_health": 150,
    "move_speed": 75,
    "physical_damage": 12,
    "armor": 4
  },
  "Behavior": {
    "AggroRange": 340,
    "AttackRange": 46,
    "AttackCooldown": 1.8,
    "PreferredRange": 0
  },
  "Abilities": ["EnemyEliteStrike", "EnemyEliteFrenzy"]
}
```

注：SpriteFramesPath 指向的 .tres 在 Task 9 生成，此前加载告警并回退占位色，属预期。

- [ ] **Step 5: 创建测试场景骨架**

`Scripts/Test/EnemyAITest.cs`：

```csharp
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using Logs;
using Core;
using Skills;
using Entities;
using Numerical;
using Combat;
using Customization;
using Components;

namespace Test
{
    /// <summary>
    /// EnemyAITest:敌人线 headless 自检。
    /// A0 配置解析;A1 生成装配;A2 追击;A3 近战;A4 远程;A5 阵营过滤;A6 死亡;A7 波次;A8 局边界。
    /// 运行方式:godot --headless res://Scenes/EnemyAITest.tscn --quit-after 3000。
    /// </summary>
    public partial class EnemyAITest : Node2D
    {
        private int _failedCount;

        public override async void _Ready()
        {
            try
            {
                Skills.SkillModules.Bootstrap();
                await A0_ConfigParsing();
            }
            catch (Exception ex)
            {
                _failedCount++;
                Logger2.Error($"EnemyAITest: unexpected exception - {ex}");
            }
            finally
            {
                foreach (Node child in GetChildren())
                    child.QueueFree();
                for (int i = 0; i < 120 && EntityService.Instance.Count != 0; i++)
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                if (EntityService.Instance.Count != 0)
                {
                    _failedCount++;
                    Logger2.Error($"EnemyAITest: entities remain after cleanup, count={EntityService.Instance.Count}");
                }
                GetTree().Paused = false;
                Godot.Engine.TimeScale = 1.0;
                TimeService.Instance.Reset();
                Logger2.Info(_failedCount == 0 ? "EnemyAITest: PASS" : $"EnemyAITest: FAIL ({_failedCount})");
                GetTree().Quit(_failedCount == 0 ? 0 : 1);
            }
        }

        private void Check(string label, bool condition)
        {
            Logger2.Info($"EnemyAITest: [{(condition ? "PASS" : "FAIL")}] {label}");
            if (!condition) _failedCount++;
        }

        private async Task PhysicsFrames(int count)
        {
            for (int i = 0; i < count; i++)
                await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        }

        private static float GetStat(CharacterEntity entity, string statId)
        {
            var def = StatDefDataLoader.Instance.GetStatDefById(statId);
            return def != null ? entity.GetStatContainer().Get(def) : -1f;
        }

        #region 测试小节

        private Task A0_ConfigParsing()
        {
            Logger2.Info("EnemyAITest: -- section A0 配置解析 --");

            var knight = WorkshopLoader.GetEnemy("enemy_knight");
            Check("A0 近战配置存在", knight != null);
            if (knight == null) return Task.CompletedTask;
            Check("A0 近战 Behavior 解析", knight.Behavior != null
                && knight.Behavior.AggroRange == 320f
                && knight.Behavior.AttackRange == 42f
                && knight.Behavior.AttackCooldown == 1.2f
                && knight.Behavior.PreferredRange == 0f);
            Check("A0 近战 Abilities 解析", knight.Abilities.Count == 1 && knight.Abilities[0] == "EnemyMeleeStrike");

            var karasu = WorkshopLoader.GetEnemy("enemy_karasu");
            Check("A0 远程配置存在", karasu != null);
            if (karasu != null)
            {
                Check("A0 远程 Behavior 解析", karasu.Behavior != null
                    && karasu.Behavior.PreferredRange == 250f
                    && karasu.Behavior.AttackCooldown == 2f);
                Check("A0 远程 Abilities 解析", karasu.Abilities.Count == 1 && karasu.Abilities[0] == "EnemyBolt");
            }

            var elite = WorkshopLoader.GetEnemy("enemy_yamabushi");
            Check("A0 精英配置存在", elite != null);
            if (elite != null)
                Check("A0 精英双技能解析", elite.Abilities.Count == 2
                    && elite.Abilities[0] == "EnemyEliteStrike"
                    && elite.Abilities[1] == "EnemyEliteFrenzy");

            var legacy = WorkshopLoader.GetEnemy("example_karasu_tengu");
            Check("A0 旧数据兼容(无 Behavior 段)", legacy == null || legacy.Behavior == null);
            return Task.CompletedTask;
        }

        #endregion
    }
}
```

`Scenes/EnemyAITest.tscn`：

```
[gd_scene load_steps=2 format=3]

[ext_resource type="Script" path="res://Scripts/Test/EnemyAITest.cs" id="1_test"]

[node name="EnemyAITest" type="Node2D"]
script = ExtResource("1_test")
```

- [ ] **Step 6: 运行验证**

Run: `RUN Scenes/EnemyAITest.tscn`
预期：`A0` 各项 PASS，结尾 `EnemyAITest: PASS`（Abilities 引用的技能尚不存在，仅 A0 不触及技能加载，应全绿）。

- [ ] **Step 7: Commit**

```bash
git add Scripts/Customization/EnemyBehaviorData.cs Scripts/Customization/EnemyConfig.cs Scripts/Customization/WorkshopLoader.cs plugins/workshop/enemies/enemy_knight.json plugins/workshop/enemies/enemy_karasu.json plugins/workshop/enemies/enemy_yamabushi.json Scripts/Test/EnemyAITest.cs Scenes/EnemyAITest.tscn
git commit -m "feat(enemies): behavior and abilities schema with json parsing"
```

---

### Task 2: EnemyFactory 阵营与注入

**Files:**
- Modify: `Scripts/Customization/EnemyFactory.cs`
- Modify: `Scripts/Test/EnemyAITest.cs`（追加 A1 小节）

- [ ] **Step 1: 在 EnemyAITest.cs 追加 A1 小节**（`#region 测试小节` 内、A0 之后），并在 `_Ready` 的 `await A0_ConfigParsing();` 后加 `await A1_SpawnAssembly();`

```csharp
        private async Task A1_SpawnAssembly()
        {
            Logger2.Info("EnemyAITest: -- section A1 生成装配 --");
            var cfg = WorkshopLoader.GetEnemy("enemy_knight");
            Check("A1 配置就绪", cfg != null);
            if (cfg == null) return;

            var enemy = EnemyFactory.CreateEnemy(cfg);
            Check("A1 工厂生成", enemy != null);
            if (enemy == null) return;
            AddChild(enemy);
            enemy.Position = new Vector2(300, 0);
            await PhysicsFrames(2);

            Check("A1 阵营为 Enemy", enemy.Faction == FactionType.Enemy);
            Check("A1 血量装配", GetStat(enemy, StatDefDataLoader.CurrentHealth) == 40f);
            Check("A1 移速装配", GetStat(enemy, StatDefDataLoader.MoveSpeed) == 80f);
        }
```

- [ ] **Step 2: 运行验证失败**

Run: `RUN Scenes/EnemyAITest.tscn`
预期：`A1 阵营为 Enemy` FAIL（当前默认 Neutral）——TDD 红灯。

- [ ] **Step 3: 修改 EnemyFactory.CreateEnemy**，在 `enemy.ColorHex = cfg.ColorHex;` 之后追加：

```csharp
            enemy.Faction = Entities.FactionType.Enemy;
            enemy.Behavior = cfg.Behavior;
            enemy.Abilities = cfg.Abilities ?? new System.Collections.Generic.List<string>();
```

同时在文件头 `using` 区确认已有 `using Entities;`（已有）。

- [ ] **Step 4: 运行验证通过**

Run: `RUN Scenes/EnemyAITest.tscn`
预期：`EnemyAITest: PASS`。

- [ ] **Step 5: Commit**

```bash
git add Scripts/Customization/EnemyFactory.cs Scripts/Test/EnemyAITest.cs
git commit -m "feat(enemies): factory sets enemy faction and injects behavior"
```

---

### Task 3: EnemyEntity 技能装配/发射器/死亡流程

**Files:**
- Modify: `Scripts/Characters/Enemies/EnemyEntity.cs`
- Create: `Scripts/Skills/Data/Skills` 目录下 4 个技能 .tres（见 Task 7 前 2 个先建：本任务只建 EnemyMeleeStrike）
- Modify: `Scripts/Customization/SkillRegistry.cs`（注册新技能路径）
- Modify: `Scripts/Test/EnemyAITest.cs`（A1 扩展 + A6 小节）

- [ ] **Step 1: 创建 `Data/Skills/EnemyMeleeStrike.tres`**

```
[gd_resource type="Resource" script_class="SkillData" format=3]

[ext_resource type="Script" uid="uid://dwvr77r1747ts" path="res://Scripts/Skills/SkillData.cs" id="1_melee"]

[resource]
script = ExtResource("1_melee")
SkillId = "EnemyMeleeStrike"
SkillName = "尸鬼斩"
Description = "近身挥击,对最近敌人造成物理伤害。"
Damage = 8.0
RequireTarget = true
DamageTypeId = "Physical"
CastFormType = "Standard"
TriggerType = "OnCast"
TargetingType = "Nearest"
MaxTargets = 1
TargetingRange = 60.0
DeliveryType = "Instant"
Cooldown = 1.2
CastRange = 60.0
```

- [ ] **Step 2: SkillRegistry.cs 注册**。`BuiltinSkillPaths` 数组追加：

```csharp
            "res://Scenes/SKills/FireBallSkill/FireBallSkillData.tres",
            "res://Data/Skills/EnemyMeleeStrike.tres"
```

- [ ] **Step 3: EnemyAITest.cs 扩展 A1 并新增 A6**。A1 小节末尾（`Check("A1 移速装配", ...)` 之后）追加：

```csharp
            Check("A1 技能系统初始化", enemy.SkillSystem != null);
            Check("A1 学会主攻技能", enemy.SkillSystem.GetSkill("EnemyMeleeStrike") != null);
            Check("A1 投射物发射器挂载", enemy.GetComponent<ProjectileSpawnerComponent>() != null);
            Check("A1 AI 组件挂载", enemy.GetComponent<EnemyAIComponent>() != null);
```

`_Ready` 中 `await A1_SpawnAssembly();` 后加 `await A6_DeathFlow();`。新增小节：

```csharp
        private async Task A6_DeathFlow()
        {
            Logger2.Info("EnemyAITest: -- section A6 死亡流程 --");
            var cfg = WorkshopLoader.GetEnemy("enemy_knight");
            var enemy = EnemyFactory.CreateEnemy(cfg);
            if (enemy == null) { Check("A6 敌人生成", false); return; }
            AddChild(enemy);
            enemy.Position = new Vector2(300, 0);
            await PhysicsFrames(2);

            string id = enemy.EntityId;
            int deaths = 0;
            Action<DeathEvent> onDeath = e => { if (e.VictimEntityId == id) deaths++; };
            DamageService.DeathEvents.Subscribe(onDeath);
            try
            {
                DamageService.Instance.ApplyDamage(enemy, new DamageInfo(999f, "Physical"));
                Check("A6 DeathEvent 恰一次", deaths == 1);
                await PhysicsFrames(70); // 死亡动画兜底 0.8s ≈ 48 帧,留余量
                Check("A6 实体已移除", EntityService.Instance.FindById(id) == null);
            }
            finally
            {
                DamageService.DeathEvents.Unsubscribe(onDeath);
            }
        }
```

- [ ] **Step 4: 运行验证失败**

Run: `RUN Scenes/EnemyAITest.tscn`
预期：`A1 技能系统初始化`、`A1 学会主攻技能`、`A1 AI 组件挂载` FAIL（`SkillSystem`/`EnemyAIComponent` 尚不存在——编译错误亦可，属红灯）。若编译报 `EnemyAIComponent` 未定义，先建 Task 5 Step 1 的空壳文件（仅类声明与注释），再回本步骤。

- [ ] **Step 5: 修改 EnemyEntity.cs**（完整改动）：

文件头 using 区追加：

```csharp
using Skills;
using Combat;
using Customization;
```

注入字段区（`ColorHex` 属性后）追加：

```csharp
        /// <summary>行为参数(工厂注入;null = AI 默认参数)</summary>
        public EnemyBehaviorData Behavior { get; set; }

        /// <summary>技能 id 列表(工厂注入;第一项 = 主攻技能)</summary>
        public List<string> Abilities { get; set; } = new();
```

运行时字段区（`_movementComponent` 后）追加：

```csharp
        private Skills.SkillSystem _skillSystem;
        private EnemyAIComponent _aiComponent;
```

公开访问器（`GetNode2D()` 后）追加：

```csharp
        /// <summary>技能系统访问器(未装配时为 null)</summary>
        public Skills.SkillSystem SkillSystem => _skillSystem;
```

`OnSetup()` 内 `anim.AnimatedSpritePath = "AnimatedSprite2D";` 之后追加：

```csharp
            // 投射物发射器(小池:敌人弹幕量小;池耗尽时现场新建兜底已存在)
            var spawner = AddComponent<ProjectileSpawnerComponent>();
            spawner.PoolSize = 8;

            _aiComponent = AddComponent<EnemyAIComponent>();
```

`OnInitializeStats()` 内 `InitStats();` 之后追加 `InitializeSkillSystem();`，并新增方法：

```csharp
        /// <summary>按 Abilities 装配技能系统(镜像 Player;无技能则跳过)</summary>
        private void InitializeSkillSystem()
        {
            if (Abilities == null || Abilities.Count == 0) return;

            _skillSystem = new Skills.SkillSystem { Name = "SkillSystem" };
            AddChild(_skillSystem);
            _skillSystem.Initialize(this);

            SkillRegistry.AttachAbilities(this, Abilities);
            foreach (var child in GetChildren())
                if (child is SkillSlot slot && slot.Data != null)
                    _skillSystem.LearnSkill(slot.Data);
        }
```

死亡流程：重写 `OnDeath`（新增，位于 `ApplyCollision` 之前）：

```csharp
        /// <summary>死亡流程:停 AI/关碰撞 → 播 dead → 服务时钟延迟销毁</summary>
        protected override void OnDeath(DamageInfo info)
        {
            _aiComponent?.Disable();
            CollisionLayer = 0;
            CollisionMask = 0;
            _movementComponent?.Stop();

            float delay = 0.8f;
            var anim = GetComponent<AnimationComponent2D>();
            if (anim != null && anim.HasAnimation("dead"))
            {
                anim.Play("dead", true);
                var len = anim.GetAnimationLength("dead");
                if (len > 0f) delay = len;
            }
            ScheduleDestroy(delay);
        }

        /// <summary>按服务时钟延迟销毁(禁自驱时间)</summary>
        private async void ScheduleDestroy(float delaySeconds)
        {
            double deadline = TimeService.Instance.Now + delaySeconds;
            while (TimeService.Instance.Now < deadline)
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            if (GodotObject.IsInstanceValid(this) && !IsQueuedForDeletion())
                QueueFree();
        }
```

（基类 `CharacterEntity.OnDeath` 的 `Destroy()` 行为被替换；`_ExitTree` 的 EntityService 注销链路不变。）

- [ ] **Step 6: 若编译因 EnemyAIComponent 未定义失败**，创建占位文件 `Scripts/Characters/Enemies/EnemyAIComponent.cs`：

```csharp
using Components;
using Entities;

namespace Entities
{
    /// <summary>敌人 AI 组件(Task 5 实现;本占位保证编译)</summary>
    public class EnemyAIComponent : LogicComponent
    {
    }
}
```

- [ ] **Step 7: 运行验证通过**

Run: `RUN Scenes/EnemyAITest.tscn`
预期：A1/A6 全 PASS（A6 死亡动画缺失走 0.8s 兜底）。

- [ ] **Step 8: 回归既有测试**

Run: `RUN Scenes/CombatLoopTest.tscn`
预期：`CombatLoopTest: PASS`（EnemyEntity 新增组件不得破坏 S1-S6）。

- [ ] **Step 9: Commit**

```bash
git add Scripts/Characters/Enemies/EnemyEntity.cs Scripts/Characters/Enemies/EnemyAIComponent.cs Scripts/Customization/SkillRegistry.cs Data/Skills/EnemyMeleeStrike.tres Scripts/Test/EnemyAITest.cs
git commit -m "feat(enemies): skill assembly projectile spawner and death flow"
```

---

### Task 4: 投射物阵营过滤

**Files:**
- Modify: `Scripts/Projectiles/ProjectileComponent.cs`
- Modify: `Scripts/Test/EnemyAITest.cs`（A5 小节）

- [ ] **Step 1: EnemyAITest.cs 追加 A5**（`_Ready` 中 `await A6_DeathFlow();` 前插入 `await A5_FactionFilter();`，小节放在 A6 region 前）：

```csharp
        private async Task A5_FactionFilter()
        {
            Logger2.Info("EnemyAITest: -- section A5 阵营过滤 --");
            var player = PlayerFactory.CreatePlayer(new PlayerConfig
            {
                Id = "A5Player", Name = "A5Player",
                Stats = new Dictionary<string, float>
                {
                    [StatDefDataLoader.MaxHealth] = 200f,
                    [StatDefDataLoader.MoveSpeed] = 0f
                }
            });
            if (player == null) { Check("A5 玩家生成", false); return; }
            AddChild(player);
            player.Position = Vector2.Zero;

            // 鸦天狗(280,0) 朝玩家放弹;路线上有友军骑士(140,0),敌弹必须掠过不命中
            var karasuCfg = WorkshopLoader.GetEnemy("enemy_karasu");
            var allyCfg = WorkshopLoader.GetEnemy("enemy_knight");
            var karasu = EnemyFactory.CreateEnemy(karasuCfg);
            var ally = EnemyFactory.CreateEnemy(allyCfg);
            Check("A5 敌人生成", karasu != null && ally != null);
            if (karasu == null || ally == null) { player.QueueFree(); return; }

            AddChild(ally);
            ally.Position = new Vector2(140, 0);
            AddChild(karasu);
            karasu.Position = new Vector2(280, 0);
            await PhysicsFrames(2);

            float allyHp = GetStat(ally, StatDefDataLoader.CurrentHealth);
            await PhysicsFrames(150); // >2 个鸦羽弹冷却周期(2s)

            float allyHpAfter = GetStat(ally, StatDefDataLoader.CurrentHealth);
            Check("A5 敌弹不误伤友军", Math.Abs(allyHpAfter - allyHp) < 0.01f);

            // 玩家火球沿 +X 命中敌人
            float karasuHpBefore = GetStat(karasu, StatDefDataLoader.CurrentHealth);
            var r = player.SkillSystem.RequestCast(new SkillCastRequest("FireBallSkill", direction: Vector2.Right));
            await PhysicsFrames(120);
            float karasuHpAfterCast = GetStat(karasu, StatDefDataLoader.CurrentHealth);
            float allyHpAfterCast = GetStat(ally, StatDefDataLoader.CurrentHealth);
            Check("A5 玩家投射物命中敌阵", r == CastResult.Success
                && (karasuHpAfterCast < karasuHpBefore || allyHpAfterCast < allyHpAfter));

            foreach (Node n in new Node[] { player, ally, karasu }) n.QueueFree();
            await PhysicsFrames(3);
        }
```

- [ ] **Step 2: 运行验证失败**

Run: `RUN Scenes/EnemyAITest.tscn`
预期：`A5 敌弹不误伤友军` FAIL 或 `A5 玩家投射物命中敌阵` FAIL（当前敌弹会命中友军——注意 A5 需 Task 6 的 EnemyBolt 技能才真正放弹；本任务先验证不崩溃与玩家侧命中，敌弹过滤断言在 Task 6 后才严格成立。执行者按当时实际输出判断）。

- [ ] **Step 3: ProjectileComponent.cs 修改**

字段区新增（与其他 private 字段一起）：

```csharp
        /// <summary>命中掩码(按发射方阵营动态决定;约定 bit0=环境 bit1=玩家 bit2=敌人)</summary>
        private uint _collisionMask = (1u << 0) | (1u << 2);
```

`Configure(...)` 方法内 `Caster = caster;` 之后追加：

```csharp
            _collisionMask = BuildCollisionMask(caster);
            if (_collisionBody != null)
                _collisionBody.CollisionMask = _collisionMask;
```

`SetupCollision()` 中替换两行：

```csharp
            area.CollisionLayer = 1u << 3; // 投射物层
            area.CollisionMask = _collisionMask; // 按发射方阵营
```

类内新增静态方法（`SetupCollision` 之后）：

```csharp
        /// <summary>按发射方阵营构建命中掩码:玩家方→敌人+环境;敌方→玩家+环境</summary>
        private static uint BuildCollisionMask(Node2D caster)
        {
            const uint environment = 1u << 0;
            if (caster is CharacterEntity entity)
                return entity.Faction == FactionType.Player
                    ? environment | (1u << 2)
                    : environment | (1u << 1);
            return environment | (1u << 2);
        }
```

`CanHitTarget` 整体替换为：

```csharp
        private bool CanHitTarget(Node2D target)
        {
            // 避免命中发射者自己
            if (target == Caster) return false;

            // 阵营过滤:实体目标必须与发射方敌对;墙/装饰等非实体保持可命中
            if (Caster is CharacterEntity source && target is CharacterEntity targetEntity)
                return FactionRelations.HostileTo(source.Faction, targetEntity.Faction);
            return true;
        }
```

文件约 599 行处的爆炸查询 `query.CollisionMask = 1 << 0 | 1 << 2; // 玩家层 + 环境层` 替换为：

```csharp
            query.CollisionMask = _collisionMask;
```

注意确认文件头 using 含 `using Combat;`（FactionRelations/FactionType；DamageService 已用则已有）与 `using Entities;`（CharacterEntity）。

- [ ] **Step 4: 回归**

Run: `RUN Scenes/CombatLoopTest.tscn` 与 `RUN Scenes/EnemyAITest.tscn`
预期：CombatLoopTest PASS（玩家火球仍命中敌人+墙）；EnemyAITest 除 A5 敌弹断言（依赖 Task 6）外全 PASS。

- [ ] **Step 5: Commit**

```bash
git add Scripts/Projectiles/ProjectileComponent.cs Scripts/Test/EnemyAITest.cs
git commit -m "feat(projectiles): faction-based collision mask and hit filtering"
```

---

### Task 5: EnemyAIComponent（追击/近战）

**Files:**
- Modify: `Scripts/Characters/Enemies/EnemyAIComponent.cs`（替换 Task 3 占位为完整实现）
- Modify: `Scripts/Test/EnemyAITest.cs`（A2/A3 小节）

- [ ] **Step 1: EnemyAITest.cs 追加 A2/A3**（`_Ready` 中 `await A5_FactionFilter();` 前插入 `await A2_Chase(); await A3_MeleeAttack();`）：

```csharp
        private async Task A2_Chase()
        {
            Logger2.Info("EnemyAITest: -- section A2 追击 --");
            var player = PlayerFactory.CreatePlayer(new PlayerConfig
            {
                Id = "A2Player", Name = "A2Player",
                Stats = new Dictionary<string, float>
                {
                    [StatDefDataLoader.MaxHealth] = 200f,
                    [StatDefDataLoader.MoveSpeed] = 0f
                }
            });
            if (player == null) { Check("A2 玩家生成", false); return; }
            AddChild(player);
            player.Position = Vector2.Zero;

            var enemy = EnemyFactory.CreateEnemy(WorkshopLoader.GetEnemy("enemy_knight"));
            if (enemy == null) { Check("A2 敌人生成", false); player.QueueFree(); return; }
            AddChild(enemy);
            enemy.Position = new Vector2(300, 0); // aggro 320 内
            await PhysicsFrames(2);

            float before = enemy.GlobalPosition.DistanceTo(player.GlobalPosition);
            await PhysicsFrames(240); // 4s,移速 80 → 走完 ~266px 到停驻距离
            float after = enemy.GlobalPosition.DistanceTo(player.GlobalPosition);
            Check("A2 追击使距离缩短", after < before - 80f);
            Check("A2 停在攻击距离内不再贴脸", after <= 42f + 20f);

            player.QueueFree();
            enemy.QueueFree();
            await PhysicsFrames(3);
        }

        private async Task A3_MeleeAttack()
        {
            Logger2.Info("EnemyAITest: -- section A3 近战攻击 --");
            var player = PlayerFactory.CreatePlayer(new PlayerConfig
            {
                Id = "A3Player", Name = "A3Player",
                Stats = new Dictionary<string, float>
                {
                    [StatDefDataLoader.MaxHealth] = 200f,
                    [StatDefDataLoader.MoveSpeed] = 0f
                }
            });
            if (player == null) { Check("A3 玩家生成", false); return; }
            AddChild(player);
            player.Position = Vector2.Zero;

            var enemy = EnemyFactory.CreateEnemy(WorkshopLoader.GetEnemy("enemy_knight"));
            if (enemy == null) { Check("A3 敌人生成", false); player.QueueFree(); return; }
            AddChild(enemy);
            enemy.Position = new Vector2(60, 0);
            await PhysicsFrames(2);

            string pid = player.EntityId;
            int hits = 0;
            Action<DamageEvent> onDamage = e => { if (e.VictimEntityId == pid) hits++; };
            DamageService.DamageEvents.Subscribe(onDamage);
            try
            {
                await PhysicsFrames(150); // 冷却 1.2s 内至少一次攻击
                Check("A3 玩家受到近战伤害", hits >= 1);
                Check("A3 玩家血量下降", GetStat(player, StatDefDataLoader.CurrentHealth) < 200f);
            }
            finally
            {
                DamageService.DamageEvents.Unsubscribe(onDamage);
            }

            player.QueueFree();
            enemy.QueueFree();
            await PhysicsFrames(3);
        }
```

（若 `DamageEvent` 的成员名与 `VictimEntityId` 不符，以 `Scripts/Combat/CombatEvents.cs` 实际定义为准调整。）

- [ ] **Step 2: 运行验证失败**

Run: `RUN Scenes/EnemyAITest.tscn` 预期：A2/A3 FAIL（AI 是空壳，敌人不动不打）。

- [ ] **Step 3: 完整实现 EnemyAIComponent.cs**（整体替换占位文件）：

```csharp
using System;
using Components;
using Core;
using Logs;
using Skills;
using Combat;

namespace Entities
{
    /// <summary>
    /// EnemyAIComponent:数据驱动的敌人行为组件(Idle/Chase 两态 + 动作)。
    /// 参数来自 EnemyEntity.Behavior;移动经 MovementComponent2D;攻击经 SkillSystem.RequestCast。
    /// 主攻技能 = Abilities[0];Self 目标 Instant 技能视为自体增益,固定 8s 冷却自动施放。
    /// </summary>
    public class EnemyAIComponent : LogicComponent
    {
        private const float SelfBuffCooldownSeconds = 8f;
        private const float KiteHysteresis = 40f;

        private enum AiState { Idle, Chase }

        private AiState _state = AiState.Idle;
        private CharacterEntity _target;
        private EnemyEntity _enemy;
        private EnemyBehaviorData _behavior;
        private MovementComponent2D _movement;
        private AnimationComponent2D _animation;
        private string _primarySkillId;
        private string _selfBuffSkillId;
        private float _attackCooldownRemaining;
        private float _selfBuffCooldownRemaining;
        private float _patrolRetargetAt;
        private Vector2? _home;

        public override void Initialize(CharacterEntity entity)
        {
            base.Initialize(entity);
            _enemy = entity as EnemyEntity;
            if (_enemy == null)
            {
                Logger2.Error("EnemyAIComponent: entity is not EnemyEntity, disabled");
                IsEnabled = false;
                return;
            }
            _behavior = _enemy.Behavior ?? new EnemyBehaviorData();
        }

        public override void Start()
        {
            _movement = Entity.GetComponent<MovementComponent2D>();
            _animation = Entity.GetComponent<AnimationComponent2D>();
            ResolveSkillIds();
        }

        public override void PhysicsUpdate(float delta)
        {
            if (!IsEnabled || _enemy == null) return;

            _attackCooldownRemaining = Math.Max(0f, _attackCooldownRemaining - delta);
            _selfBuffCooldownRemaining = Math.Max(0f, _selfBuffCooldownRemaining - delta);

            UpdateTarget();

            bool attacked = false;
            switch (_state)
            {
                case AiState.Idle:
                    attacked = UpdateIdle();
                    break;
                case AiState.Chase:
                    attacked = UpdateChase();
                    break;
            }
            UpdateLocomotionAnimation(attacked);
        }

        private void ResolveSkillIds()
        {
            var abilities = _enemy.Abilities;
            if (abilities == null || abilities.Count == 0) return;
            _primarySkillId = abilities[0];
            for (int i = 1; i < abilities.Count; i++)
            {
                var inst = _enemy.SkillSystem?.GetSkill(abilities[i]);
                if (inst?.Def == null) continue;
                if (inst.Def.TargetingType == "Self" && inst.Def.DeliveryType == "Instant")
                    _selfBuffSkillId = abilities[i];
            }
        }

        /// <summary>目标获取/失效(脱战距离外视为失效)</summary>
        private void UpdateTarget()
        {
            if (_target != null)
            {
                bool invalid = !GodotObject.IsInstanceValid(_target) || _target.IsQueuedForDeletion()
                    || _target.GlobalPosition.DistanceTo(Entity.GlobalPosition) > _behavior.EffectiveDeaggroRange;
                if (invalid) _target = null;
            }
            if (_target == null)
            {
                var found = EntityService.Instance.Nearest(FactionType.Player, Entity.GlobalPosition, 1, _behavior.AggroRange);
                if (found.Count > 0) _target = found[0];
            }
        }

        private bool UpdateIdle()
        {
            if (_target != null)
            {
                _state = AiState.Chase;
                return false;
            }
            if (_behavior.PatrolRadius > 0f && _movement != null)
            {
                if (TimeService.Instance.Now < _patrolRetargetAt && _movement.IsMoving) return false;
                _home ??= Entity.GlobalPosition;
                var offset = new Vector2(
                    RandomService.Instance.Range(-_behavior.PatrolRadius, _behavior.PatrolRadius),
                    RandomService.Instance.Range(-_behavior.PatrolRadius, _behavior.PatrolRadius));
                _movement.MoveToPosition(_home.Value + offset, 8f);
                _patrolRetargetAt = (float)TimeService.Instance.Now + 2f + (float)RandomService.Instance.NextDouble() * 2f;
            }
            else
            {
                _movement?.Stop();
            }
            return false;
        }

        /// <summary>Chase:走位 + 攻击;返回是否施放了主攻技能</summary>
        private bool UpdateChase()
        {
            if (_target == null)
            {
                _state = AiState.Idle;
                _movement?.Stop();
                return false;
            }

            var toTarget = _target.GlobalPosition - Entity.GlobalPosition;
            float dist = toTarget.Length();
            var dir = dist > 0.001f ? toTarget / dist : Vector2.Right;

            TryCastSelfBuff();
            bool attacked = TryAttack(dist, dir);

            if (_movement != null)
            {
                if (_behavior.PreferredRange > 0f)
                {
                    if (dist < _behavior.PreferredRange - KiteHysteresis)
                        _movement.Move(-dir); // 后撤保持距离
                    else if (dist > _behavior.PreferredRange + KiteHysteresis)
                        _movement.MoveTowards(_target.GlobalPosition);
                    else
                        _movement.Stop();
                }
                else
                {
                    if (dist > _behavior.AttackRange * 0.8f)
                        _movement.MoveTowards(_target.GlobalPosition);
                    else
                        _movement.Stop();
                }
            }
            return attacked;
        }

        private bool TryAttack(float dist, Vector2 dir)
        {
            if (_primarySkillId == null || _attackCooldownRemaining > 0f) return false;
            if (dist > _behavior.AttackRange) return false;

            var request = new SkillCastRequest(_primarySkillId, direction: dir,
                targetPosition: _target.GlobalPosition, targetNode: _target);
            if (_enemy.SkillSystem?.RequestCast(request) != CastResult.Success) return false;

            _attackCooldownRemaining = _behavior.AttackCooldown;
            return true;
        }

        private void TryCastSelfBuff()
        {
            if (_selfBuffSkillId == null || _selfBuffCooldownRemaining > 0f) return;
            if (_enemy.SkillSystem?.RequestCast(new SkillCastRequest(_selfBuffSkillId)) != CastResult.Success) return;
            _selfBuffCooldownRemaining = SelfBuffCooldownSeconds;
        }

        private void UpdateLocomotionAnimation(bool attacked)
        {
            if (_animation == null) return;
            if (attacked && _animation.HasAnimation("attack1"))
            {
                _animation.Play("attack1", true);
                return;
            }
            bool moving = _movement != null && _movement.IsMoving;
            if (moving && _animation.HasAnimation("walk")) _animation.Play("walk");
            else if (!moving && _animation.HasAnimation("idle")) _animation.Play("idle");
        }
    }
}
```

注意：`EnemyBehaviorData` 在 `Customization` 命名空间——文件头补 `using Customization;`。

- [ ] **Step 4: 运行验证通过**

Run: `RUN Scenes/EnemyAITest.tscn`
预期：A2/A3 PASS，整体 PASS（A5 敌弹断言仍允许依赖 Task 6）。

- [ ] **Step 5: Commit**

```bash
git add Scripts/Characters/Enemies/EnemyAIComponent.cs Scripts/Test/EnemyAITest.cs
git commit -m "feat(enemies): data-driven ai component with chase and melee attack"
```

---

### Task 6: EnemyBolt 远程技能与走位

**Files:**
- Create: `Data/Skills/EnemyBolt.tres`
- Create: `Prefabs/Projectiles/EnemyBolt.tscn`
- Modify: `Scripts/Projectiles/ProjectileRegistry.cs`
- Modify: `Scripts/Customization/SkillRegistry.cs`
- Modify: `Scripts/Test/EnemyAITest.cs`（A4 小节）

- [ ] **Step 1: EnemyAITest.cs 追加 A4**（`_Ready` 中 `await A5_FactionFilter();` 前插入 `await A4_RangedBehavior();`）：

```csharp
        private async Task A4_RangedBehavior()
        {
            Logger2.Info("EnemyAITest: -- section A4 远程行为 --");
            var player = PlayerFactory.CreatePlayer(new PlayerConfig
            {
                Id = "A4Player", Name = "A4Player",
                Stats = new Dictionary<string, float>
                {
                    [StatDefDataLoader.MaxHealth] = 200f,
                    [StatDefDataLoader.MoveSpeed] = 0f
                }
            });
            if (player == null) { Check("A4 玩家生成", false); return; }
            AddChild(player);
            player.Position = Vector2.Zero;

            var enemy = EnemyFactory.CreateEnemy(WorkshopLoader.GetEnemy("enemy_karasu"));
            if (enemy == null) { Check("A4 敌人生成", false); player.QueueFree(); return; }
            AddChild(enemy);
            enemy.Position = new Vector2(280, 0);
            await PhysicsFrames(2);

            string pid = player.EntityId;
            int hits = 0;
            Action<DamageEvent> onDamage = e => { if (e.VictimEntityId == pid) hits++; };
            DamageService.DamageEvents.Subscribe(onDamage);
            try
            {
                await PhysicsFrames(180); // 冷却 2s → ≥2 发鸦羽弹
                float dist = enemy.GlobalPosition.DistanceTo(player.GlobalPosition);
                Check("A4 保持交战距离(210~320)", dist > 180f && dist < 320f);
                Check("A4 玩家受到鸦羽弹伤害", hits >= 1);
            }
            finally
            {
                DamageService.DamageEvents.Unsubscribe(onDamage);
            }

            player.QueueFree();
            enemy.QueueFree();
            await PhysicsFrames(3);
        }
```

- [ ] **Step 2: 运行验证失败**

Run: `RUN Scenes/EnemyAITest.tscn` 预期：A4 两项 FAIL（无 EnemyBolt 技能）。

- [ ] **Step 3: 创建 `Data/Skills/EnemyBolt.tres`**

```
[gd_resource type="Resource" script_class="SkillData" format=3]

[ext_resource type="Script" uid="uid://dwvr77r1747ts" path="res://Scripts/Skills/SkillData.cs" id="1_bolt"]

[resource]
script = ExtResource("1_bolt")
SkillId = "EnemyBolt"
SkillName = "鸦羽弹"
Description = "射出一发灵力弹幕。"
Damage = 6.0
DamageTypeId = "Magical"
CastFormType = "Standard"
TriggerType = "OnCast"
TargetingType = "Direction"
DeliveryType = "Projectile"
ProjectileId = "enemy_bolt"
ProjectileCount = 1
ProjectileSpeed = 300.0
Cooldown = 2.0
CastRange = 450.0
```

- [ ] **Step 4: 创建 `Prefabs/Projectiles/EnemyBolt.tscn`**（复用火球贴图，冷青占位色调）

```
[gd_scene load_steps=2 format=3]

[ext_resource type="Texture2D" path="res://Asserts/Players/Fire Wizard/Fireball.png" id="1_bolt"]

[node name="EnemyBolt" type="Node2D"]

[node name="Sprite" type="Sprite2D" parent="."]
texture = ExtResource("1_bolt")
modulate = Color(0.35, 0.85, 1, 1)
```

- [ ] **Step 5: ProjectileRegistry.cs 注册**（`EnsureInitialized` 内 fireball 条目后追加）：

```csharp
            _builtins["enemy_bolt"] = new ProjectileData
            {
                ProjectileId = "enemy_bolt",
                Name = "鸦羽弹",
                Description = "敌方占位弹幕(伤害由技能载荷驱动)",
                PrefabPath = "res://Prefabs/Projectiles/EnemyBolt.tscn",
                Type = ProjectileType.Normal,
                Rarity = ProjectileRarity.Common,
                InitialSpeed = 300f,
                MaxSpeed = 320f,
                GravityScale = 0f,
                DragCoefficient = 0f,
                MaxLifetime = 2.5f,
                Trajectory = TrajectoryType.Linear,
                Pattern = SpawnPattern.Single,
                CollisionRadius = 12f,
                BaseDamage = 0f,
                DamageType = DamageType.Magical,
                HasExplosion = false,
                KnockbackForce = 80f
            };
```

- [ ] **Step 6: SkillRegistry.cs 的 `BuiltinSkillPaths` 追加**：

```csharp
            "res://Data/Skills/EnemyBolt.tres"
```

- [ ] **Step 7: 运行验证通过 + 回归**

Run: `RUN Scenes/EnemyAITest.tscn` 与 `RUN Scenes/CombatLoopTest.tscn`
预期：A4 PASS、A5 敌弹不误伤友军 PASS、两项整体 PASS。

- [ ] **Step 8: Commit**

```bash
git add Data/Skills/EnemyBolt.tres Prefabs/Projectiles/EnemyBolt.tscn Scripts/Projectiles/ProjectileRegistry.cs Scripts/Customization/SkillRegistry.cs Scripts/Test/EnemyAITest.cs
git commit -m "feat(enemies): enemy bolt projectile skill with kiting behavior"
```

---

### Task 7: 精英技能组（强化打击 + 自体增益）

**Files:**
- Create: `Data/Skills/EnemyEliteStrike.tres`、`Data/Skills/EnemyEliteFrenzy.tres`
- Modify: `Scripts/Customization/SkillRegistry.cs`
- Modify: `Scripts/Test/EnemyAITest.cs`（A4b 小节）

- [ ] **Step 1: EnemyAITest.cs 追加 A4b**（`_Ready` 中 `await A4_RangedBehavior();` 后插入 `await A4b_EliteFrenzy();`）：

```csharp
        private async Task A4b_EliteFrenzy()
        {
            Logger2.Info("EnemyAITest: -- section A4b 精英增益 --");
            var enemy = EnemyFactory.CreateEnemy(WorkshopLoader.GetEnemy("enemy_yamabushi"));
            Check("A4b 精英生成", enemy != null);
            if (enemy == null) return;
            AddChild(enemy);
            enemy.Position = new Vector2(300, 0);
            await PhysicsFrames(2);

            Check("A4b 学会双技能", enemy.SkillSystem.GetSkill("EnemyEliteStrike") != null
                && enemy.SkillSystem.GetSkill("EnemyEliteFrenzy") != null);

            float before = GetStat(enemy, "attack_speed");
            var r = enemy.SkillSystem.RequestCast(new SkillCastRequest("EnemyEliteFrenzy"));
            await PhysicsFrames(3);
            float during = GetStat(enemy, "attack_speed");
            Check("A4b 增益生效(attack_speed 提升)", r == CastResult.Success && during > before);

            await PhysicsFrames(200); // 3.3s > 3s 持续
            float after = GetStat(enemy, "attack_speed");
            Check("A4b 增益到期还原", Math.Abs(after - before) < 0.01f);

            enemy.QueueFree();
            await PhysicsFrames(3);
        }
```

- [ ] **Step 2: 运行验证失败**

Run: `RUN Scenes/EnemyAITest.tscn` 预期：`A4b 学会双技能` FAIL（技能未注册）。

- [ ] **Step 3: 创建两个技能 .tres**

`Data/Skills/EnemyEliteStrike.tres`：

```
[gd_resource type="Resource" script_class="SkillData" format=3]

[ext_resource type="Script" uid="uid://dwvr77r1747ts" path="res://Scripts/Skills/SkillData.cs" id="1_elite"]

[resource]
script = ExtResource("1_elite")
SkillId = "EnemyEliteStrike"
SkillName = "凶灵重斩"
Description = "强化挥击,对最近敌人造成大量物理伤害。"
Damage = 12.0
RequireTarget = true
DamageTypeId = "Physical"
CastFormType = "Standard"
TriggerType = "OnCast"
TargetingType = "Nearest"
MaxTargets = 1
TargetingRange = 70.0
DeliveryType = "Instant"
Cooldown = 1.8
CastRange = 70.0
```

`Data/Skills/EnemyEliteFrenzy.tres`：

```
[gd_resource type="Resource" script_class="SkillData" format=3]

[ext_resource type="Script" uid="uid://dwvr77r1747ts" path="res://Scripts/Skills/SkillData.cs" id="1_frenzy"]
[ext_resource type="Script" path="res://Scripts/Skills/SkillData.cs" id="2_effect"]

[sub_resource type="Resource" id="Effect_frenzy"]
script = ExtResource("2_effect")
Type = "Buff"
StatId = "attack_speed"
UsePercent = true
BaseValue = 30.0
PerLevelValue = 0.0
Duration = 3.0
MaxStacks = 1

[resource]
script = ExtResource("1_frenzy")
SkillId = "EnemyEliteFrenzy"
SkillName = "凶化"
Description = "自身攻击速度提升 30%,持续 3 秒。"
CastFormType = "Standard"
TriggerType = "OnCast"
TargetingType = "Self"
DeliveryType = "Instant"
Cooldown = 8.0
CastRange = 0.0
Effects = [SubResource("Effect_frenzy")]
```

（`SkillEffectConfig` 与 `SkillData` 同在 `SkillData.cs`，故两个 ext_resource 指向同一脚本文件。）

- [ ] **Step 4: SkillRegistry.cs 的 `BuiltinSkillPaths` 追加两行**：

```csharp
            "res://Data/Skills/EnemyEliteStrike.tres",
            "res://Data/Skills/EnemyEliteFrenzy.tres"
```

- [ ] **Step 5: 运行验证通过**

Run: `RUN Scenes/EnemyAITest.tscn` 预期：A4b 全 PASS。

- [ ] **Step 6: Commit**

```bash
git add Data/Skills/EnemyEliteStrike.tres Data/Skills/EnemyEliteFrenzy.tres Scripts/Customization/SkillRegistry.cs Scripts/Test/EnemyAITest.cs
git commit -m "feat(enemies): elite strike and self frenzy skills"
```

---

### Task 8: WaveData + WaveSpawner 波次生成器

**Files:**
- Create: `Scripts/Scenes/WaveEntry.cs`、`Scripts/Scenes/WaveData.cs`、`Scripts/Scenes/WaveSpawner.cs`
- Modify: `Scripts/Test/EnemyAITest.cs`（A7/A8 小节）

- [ ] **Step 1: EnemyAITest.cs 追加 A7/A8**（`_Ready` 中 `await A6_DeathFlow();` 后插入 `await A7_WaveProgression(); await A8_RoundBoundary();`）：

```csharp
        private async Task A7_WaveProgression()
        {
            Logger2.Info("EnemyAITest: -- section A7 波次推进 --");
            var data = new Scenes.WaveData();
            data.Waves.Add(new Scenes.WaveEntry { EnemyId = "enemy_knight", Count = 1, SpawnInterval = 0.2f, WaveDelay = 0.5f });
            data.Waves.Add(new Scenes.WaveEntry { EnemyId = "enemy_knight", Count = 1, SpawnInterval = 0.2f, WaveDelay = 0.5f });

            var spawner = new Scenes.WaveSpawner { Name = "TestWaveSpawner", Data = data };
            var marker = new Marker2D { Name = "SpawnPoint1", Position = new Vector2(400, 0) };
            spawner.AddChild(marker);
            AddChild(spawner);
            await PhysicsFrames(2);

            int started = 0, cleared = 0, allCleared = 0;
            spawner.WaveStarted += _ => started++;
            spawner.WaveCleared += _ => cleared++;
            spawner.AllWavesCleared += () => allCleared++;

            spawner.Start();
            await PhysicsFrames(10);
            Check("A7 第一波开始", started == 1);
            Check("A7 敌人已入场", EntityService.Instance.AllInRange(FactionType.Enemy, new Vector2(400, 0), 100f).Count == 1);

            await KillEnemiesNear(new Vector2(400, 0));
            await PhysicsFrames(40); // 波间延迟 0.5s ≈ 30 帧
            Check("A7 第一波清空事件", cleared == 1);
            Check("A7 第二波开始", started == 2);

            await KillEnemiesNear(new Vector2(400, 0));
            await PhysicsFrames(20);
            Check("A7 全部波次完成", allCleared == 1 && cleared == 2);
        }

        private async Task KillEnemiesNear(Vector2 center)
        {
            foreach (var enemy in EntityService.Instance.AllInRange(FactionType.Enemy, center, 500f))
                DamageService.Instance.ApplyDamage(enemy, new DamageInfo(999f, "Physical"));
            await PhysicsFrames(5);
        }

        private async Task A8_RoundBoundary()
        {
            Logger2.Info("EnemyAITest: -- section A8 局边界 --");
            for (int i = 0; i < 120 && EntityService.Instance.Count != 0; i++)
                await PhysicsFrames(1);
            Check("A8 清场完成", EntityService.Instance.Count == 0);
            GameRoot.I.Reset();
            await A1_SpawnAssembly(); // 第二轮生成装配同样通过
        }
```

- [ ] **Step 2: 运行验证失败**

Run: `RUN Scenes/EnemyAITest.tscn` 预期：编译失败（WaveData/WaveSpawner 不存在）。

- [ ] **Step 3: 创建 `Scripts/Scenes/WaveEntry.cs`**

```csharp
using Godot;

namespace Scenes
{
    /// <summary>波次条目(一种敌人一次成批出现;一个条目 = 一波)</summary>
    [GlobalClass]
    public partial class WaveEntry : Resource
    {
        /// <summary>敌人配置 id(WorkshopLoader.GetEnemy)</summary>
        [Export] public string EnemyId { get; set; } = "";

        /// <summary>本波数量</summary>
        [Export] public int Count { get; set; } = 3;

        /// <summary>同波内逐个放出的间隔(秒)</summary>
        [Export] public float SpawnInterval { get; set; } = 0.5f;

        /// <summary>上一波清空后到本波的延迟(秒)</summary>
        [Export] public float WaveDelay { get; set; } = 2f;
    }
}
```

- [ ] **Step 4: 创建 `Scripts/Scenes/WaveData.cs`**

```csharp
using Godot;

namespace Scenes
{
    /// <summary>关卡波次配置(WaveSpawner 消费)</summary>
    [GlobalClass]
    public partial class WaveData : Resource
    {
        /// <summary>波次列表(顺序即出场顺序)</summary>
        [Export] public Godot.Collections.Array<WaveEntry> Waves { get; set; } = new();
    }
}
```

- [ ] **Step 5: 创建 `Scripts/Scenes/WaveSpawner.cs`**

```csharp
using System;
using System.Collections.Generic;
using Godot;
using Logs;
using Core;
using Customization;
using Combat;

namespace Scenes
{
    /// <summary>
    /// WaveSpawner:按 WaveData 逐波放出敌人(经 WorkshopLoader/EnemyFactory)。
    /// 计时走 TimeService 服务时钟;存活表自持(订阅 DeathEvent 移除,不依赖 EntityService 计数)。
    /// 事件:WaveStarted(波序号)/WaveCleared(波序号)/AllWavesCleared。
    /// </summary>
    public partial class WaveSpawner : Node2D
    {
        [Export] public WaveData Data { get; set; }

        /// <summary>入树即开波(关卡用;测试默认 false 手动 Start)</summary>
        [Export] public bool AutoStart { get; set; } = false;

        public event Action<int> WaveStarted;
        public event Action<int> WaveCleared;
        public event Action AllWavesCleared;

        private readonly List<Entities.EnemyEntity> _alive = new();
        private readonly List<Marker2D> _spawnPoints = new();
        private readonly Action<DeathEvent> _onDeath;
        private bool _running;
        private bool _waitingNextWave;
        private int _waveIndex = -1;
        private int _nextWaveIndex;
        private int _spawnedInWave;
        private int _spawnCount;
        private double _nextSpawnAt;
        private double _waveDelayUntil;

        public int AliveCount => _alive.Count;
        public bool IsFinished { get; private set; }

        public WaveSpawner()
        {
            _onDeath = HandleDeath;
        }

        public override void _Ready()
        {
            foreach (var child in GetChildren())
                if (child is Marker2D marker) _spawnPoints.Add(marker);
            if (_spawnPoints.Count == 0)
                Logger2.Warn("WaveSpawner: no Marker2D spawn points found, enemies spawn at spawner origin");
            DamageService.DeathEvents.Subscribe(_onDeath);
            if (AutoStart && Data != null && Data.Waves.Count > 0)
                CallDeferred(nameof(Start));
        }

        public override void _ExitTree()
        {
            DamageService.DeathEvents.Unsubscribe(_onDeath);
            base._ExitTree();
        }

        /// <summary>开始逐波生成(重复调用忽略)</summary>
        public void Start()
        {
            if (_running || Data == null || Data.Waves.Count == 0) return;
            _running = true;
            _waitingNextWave = true;
            _nextWaveIndex = 0;
            _waveDelayUntil = TimeService.Instance.Now; // 立即开第一波
            Logger2.Info("WaveSpawner: started with {0} waves", Data.Waves.Count);
        }

        /// <summary>清空内部状态(存活敌人不销毁,由场景卸载/GameRoot.Reset 契约处理)</summary>
        public void Reset()
        {
            _running = false;
            _waitingNextWave = false;
            IsFinished = false;
            _waveIndex = -1;
            _spawnedInWave = 0;
            _alive.Clear();
        }

        public override void _Process(double delta)
        {
            if (!_running || IsFinished) return;
            var now = TimeService.Instance.Now;

            if (_waitingNextWave)
            {
                if (now >= _waveDelayUntil) StartWave(_nextWaveIndex);
                return;
            }

            var entry = Data.Waves[_waveIndex];

            while (_spawnedInWave < entry.Count && now >= _nextSpawnAt)
            {
                SpawnOne(entry);
                _spawnedInWave++;
                _nextSpawnAt += Math.Max(0.05, entry.SpawnInterval);
            }

            if (_spawnedInWave >= entry.Count && _alive.Count == 0)
            {
                WaveCleared?.Invoke(_waveIndex);
                int next = _waveIndex + 1;
                if (next >= Data.Waves.Count)
                {
                    IsFinished = true;
                    _running = false;
                    AllWavesCleared?.Invoke();
                }
                else
                {
                    _waitingNextWave = true;
                    _nextWaveIndex = next;
                    _waveDelayUntil = now + Math.Max(0f, Data.Waves[next].WaveDelay);
                }
            }
        }

        private void StartWave(int index)
        {
            _waitingNextWave = false;
            _waveIndex = index;
            _spawnedInWave = 0;
            _nextSpawnAt = TimeService.Instance.Now;
            WaveStarted?.Invoke(index);
            Logger2.Info("WaveSpawner: wave {0} started ({1} x {2})",
                index, Data.Waves[index].Count, Data.Waves[index].EnemyId);
        }

        private void SpawnOne(WaveEntry entry)
        {
            var cfg = WorkshopLoader.GetEnemy(entry.EnemyId);
            if (cfg == null)
            {
                Logger2.Error("WaveSpawner: unknown enemy id {0}, entry skipped", entry.EnemyId);
                return;
            }
            var enemy = EnemyFactory.CreateEnemy(cfg);
            if (enemy == null) return;
            enemy.Position = NextSpawnPosition();
            AddChild(enemy);
            _alive.Add(enemy);
        }

        private Vector2 NextSpawnPosition()
        {
            if (_spawnPoints.Count == 0) return GlobalPosition;
            var marker = _spawnPoints[_spawnCount % _spawnPoints.Count];
            _spawnCount++;
            return marker.GlobalPosition + new Vector2(
                RandomService.Instance.Range(-30f, 30f),
                RandomService.Instance.Range(-30f, 30f));
        }

        private void HandleDeath(DeathEvent e)
        {
            for (int i = _alive.Count - 1; i >= 0; i--)
            {
                var enemy = _alive[i];
                if (enemy == null || !GodotObject.IsInstanceValid(enemy) || enemy.EntityId == e.VictimEntityId)
                    _alive.RemoveAt(i);
            }
        }
    }
}
```

- [ ] **Step 6: 运行验证通过**

Run: `RUN Scenes/EnemyAITest.tscn`
预期：A7/A8 全 PASS，整体 `EnemyAITest: PASS`。

- [ ] **Step 7: Commit**

```bash
git add Scripts/Scenes/WaveEntry.cs Scripts/Scenes/WaveData.cs Scripts/Scenes/WaveSpawner.cs Scripts/Test/EnemyAITest.cs
git commit -m "feat(levels): wave spawner with data-driven wave progression"
```

---

### Task 9: 占位 SpriteFrames 生成

**Files:**
- Create: `Scripts/Tools/EnemySpriteFramesGenerator.cs`、`Scenes/Tools/EnemySpriteFramesGenerator.tscn`
- 生成: `UI/EnemyKnightSpriteFrames.tres`、`UI/EnemyKarasuSpriteFrames.tres`、`UI/EnemyYamabushiSpriteFrames.tres`
- Modify: `Scripts/Test/EnemyAITest.cs`（A1 帧资源断言）

- [ ] **Step 1: EnemyAITest.cs 的 A1 小节末尾追加**：

```csharp
            var sprite = enemy.GetNodeOrNull<AnimatedSprite2D>("AnimatedSprite2D");
            Check("A1 帧资源加载(idle/dead 可用)", sprite != null
                && sprite.SpriteFrames.HasAnimation("idle")
                && sprite.SpriteFrames.HasAnimation("dead"));
```

- [ ] **Step 2: 创建 `Scripts/Tools/EnemySpriteFramesGenerator.cs`**

```csharp
using Godot;
using Logs;

namespace Tools
{
    /// <summary>
    /// EnemySpriteFramesGenerator:把 Asserts/Enemy 动作条图切成 SpriteFrames .tres(占位美术)。
    /// 128×128 帧格;动画名契约 idle/walk/attack1/hurt/dead(dead/hurt 不循环)。
    /// 运行:godot --headless res://Scenes/Tools/EnemySpriteFramesGenerator.tscn --quit-after 30
    /// </summary>
    public partial class EnemySpriteFramesGenerator : Node
    {
        private const int CellSize = 128;

        private static readonly (string anim, string file, float speed)[] Actions =
        {
            ("idle", "Idle.png", 4f),
            ("walk", "Walk.png", 6f),
            ("attack1", "Attack_1.png", 8f),
            ("hurt", "Hurt.png", 6f),
            ("dead", "Dead.png", 4f)
        };

        private static readonly (string dir, string output)[] Targets =
        {
            ("Knight_1", "res://UI/EnemyKnightSpriteFrames.tres"),
            ("Karasu_tengu", "res://UI/EnemyKarasuSpriteFrames.tres"),
            ("Yamabushi_tengu", "res://UI/EnemyYamabushiSpriteFrames.tres")
        };

        public override void _Ready()
        {
            int generated = 0;
            foreach (var (dir, output) in Targets)
            {
                var frames = BuildFrames($"res://Asserts/Enemy/{dir}");
                if (frames == null) continue;
                var err = ResourceSaver.Save(frames, output);
                if (err != Error.Ok)
                {
                    Logger2.Error($"EnemySpriteFramesGenerator: save failed {output} - {err}");
                    continue;
                }
                generated++;
                Logger2.Info($"EnemySpriteFramesGenerator: saved {output}");
            }
            Logger2.Info($"EnemySpriteFramesGenerator: done, {generated}/{Targets.Length} generated");
            GetTree().Quit(generated == Targets.Length ? 0 : 1);
        }

        private static SpriteFrames BuildFrames(string dir)
        {
            var frames = new SpriteFrames();
            foreach (var (anim, file, speed) in Actions)
            {
                var path = $"{dir}/{file}";
                if (!ResourceLoader.Exists(path))
                {
                    Logger2.Warn($"EnemySpriteFramesGenerator: missing {path}, animation {anim} skipped");
                    continue;
                }
                var texture = ResourceLoader.Load<Texture2D>(path);
                int count = (int)(texture.GetWidth() / CellSize);
                if (count <= 0) continue;
                frames.AddAnimation(anim);
                frames.SetAnimationSpeed(anim, speed);
                frames.SetAnimationLoop(anim, anim != "dead" && anim != "hurt");
                for (int i = 0; i < count; i++)
                    frames.AddFrame(anim, new AtlasTexture
                    {
                        Atlas = texture,
                        Region = new Rect2(i * CellSize, 0, CellSize, CellSize)
                    });
            }
            return frames.HasAnimation("idle") ? frames : null;
        }
    }
}
```

- [ ] **Step 3: 创建 `Scenes/Tools/EnemySpriteFramesGenerator.tscn`**

```
[gd_scene load_steps=2 format=3]

[ext_resource type="Script" path="res://Scripts/Tools/EnemySpriteFramesGenerator.cs" id="1_gen"]

[node name="EnemySpriteFramesGenerator" type="Node"]
script = ExtResource("1_gen")
```

- [ ] **Step 4: 运行生成器**

Run: `RUN Scenes/Tools/EnemySpriteFramesGenerator.tscn`（--quit-after 30 即可，生成器自行 Quit）
预期：`saved res://UI/EnemyKnightSpriteFrames.tres` ×3，`done, 3/3 generated`，退出码 0。

- [ ] **Step 5: 运行验证**

Run: `RUN Scenes/EnemyAITest.tscn`
预期：`A1 帧资源加载` PASS，整体 PASS。

- [ ] **Step 6: Commit**

```bash
git add Scripts/Tools/EnemySpriteFramesGenerator.cs Scenes/Tools/EnemySpriteFramesGenerator.tscn UI/EnemyKnightSpriteFrames.tres UI/EnemyKnightSpriteFrames.tres.import UI/EnemyKarasuSpriteFrames.tres UI/EnemyKarasuSpriteFrames.tres.import UI/EnemyYamabushiSpriteFrames.tres UI/EnemyYamabushiSpriteFrames.tres.import Scripts/Test/EnemyAITest.cs
git commit -m "feat(enemies): placeholder sprite frames generated from action strips"
```

（若 .import 文件未生成则从 git add 中去掉对应项。）

---

### Task 10: Lvl1 接线 + 规则文档 + 全量回归

**Files:**
- Create: `Data/Levels/Lvl1Waves.tres`
- Modify: `Scenes/Lvl1.tscn`（追加 WaveSpawner 与出生点）
- Modify: `.lingma/rules/godot_dev.md`（碰撞层约定 + 敌人线模块索引）

- [ ] **Step 1: 创建 `Data/Levels/Lvl1Waves.tres`**

```
[gd_resource type="Resource" script_class="WaveData" format=3]

[ext_resource type="Script" path="res://Scripts/Scenes/WaveData.cs" id="1_wd"]
[ext_resource type="Script" path="res://Scripts/Scenes/WaveEntry.cs" id="2_we"]

[sub_resource type="Resource" id="Wave1"]
script = ExtResource("2_we")
EnemyId = "enemy_knight"
Count = 3
SpawnInterval = 0.8
WaveDelay = 1.0

[sub_resource type="Resource" id="Wave2"]
script = ExtResource("2_we")
EnemyId = "enemy_karasu"
Count = 3
SpawnInterval = 0.8
WaveDelay = 2.0

[sub_resource type="Resource" id="Wave3"]
script = ExtResource("2_we")
EnemyId = "enemy_knight"
Count = 5
SpawnInterval = 0.6
WaveDelay = 2.0

[sub_resource type="Resource" id="Wave4"]
script = ExtResource("2_we")
EnemyId = "enemy_yamabushi"
Count = 1
SpawnInterval = 0.5
WaveDelay = 2.0

[resource]
script = ExtResource("1_wd")
Waves = [SubResource("Wave1"), SubResource("Wave2"), SubResource("Wave3"), SubResource("Wave4")]
```

- [ ] **Step 2: 修改 `Scenes/Lvl1.tscn`**。在文件头部 ext_resource 块（其他 `[ext_resource ...]` 行之后）追加两行：

```
[ext_resource type="Script" path="res://Scripts/Scenes/WaveSpawner.cs" id="20_wavespawner"]
[ext_resource type="Resource" path="res://Data/Levels/Lvl1Waves.tres" id="21_wavedata"]
```

注意：若 Lvl1.tscn 头部有 `load_steps=N`，将其 +2；新增 ext_resource 的 id 若与既有 id 冲突，改用不冲突的 id 并同步下文引用。在文件末尾（最后一个 `[node ...]` 之后）追加：

```
[node name="WaveSpawner" type="Node2D" parent="."]
script = ExtResource("20_wavespawner")
Data = ExtResource("21_wavedata")
AutoStart = true

[node name="SpawnPoint1" type="Marker2D" parent="WaveSpawner"]
position = Vector2(240, 240)

[node name="SpawnPoint2" type="Marker2D" parent="WaveSpawner"]
position = Vector2(1680, 240)

[node name="SpawnPoint3" type="Marker2D" parent="WaveSpawner"]
position = Vector2(240, 840)

[node name="SpawnPoint4" type="Marker2D" parent="WaveSpawner"]
position = Vector2(1680, 840)
```

- [ ] **Step 3: 更新 `.lingma/rules/godot_dev.md`**。在合适章节（模块索引附近）追加：

```markdown
## 碰撞层约定(P1 敌人线起)
- bit0(1)=环境/墙;bit1(2)=玩家;bit2(4)=敌人;bit3(8)=投射物。
- 投射物命中掩码按发射方阵营动态决定(玩家方→敌人+环境;敌方→玩家+环境),逻辑过滤经 FactionRelations.HostileTo。
- 敌人行为/技能全部数据驱动:EnemyConfig.Behavior + Abilities(plugins/workshop/enemies/*.json)。
- 波次生成走 WaveSpawner(WaveData .tres);计时必须走 TimeService 服务时钟。
- 敌人死亡流程:OnDeath 播 dead 动画 → 服务时钟延迟销毁,期间 AI 禁用、碰撞关闭。
```

- [ ] **Step 4: 全量回归**

依次 Run 以下场景，全部预期 PASS：
- `Scenes/FoundationTest.tscn`（--quit-after 沿用其文档值）
- `Scenes/SkillCoreTest.tscn`
- `Scenes/ConfigLoaderTest.tscn`
- `Scenes/InputComponentTest.tscn`
- `Scenes/StartMenuTest.tscn`
- `Scenes/CombatLoopTest.tscn`
- `Scenes/EnemyAITest.tscn`

- [ ] **Step 5: 编辑器手动验收**

用 Godot 打开项目运行主场景：开始菜单 → 进入关卡 → 确认 4 波敌人依次出现、骑士追击近战、鸦天狗放弹且不误伤友军、精英带增益、玩家可被击杀、玩家火球可清场。记录任何异常回修。

- [ ] **Step 6: Commit**

```bash
git add Data/Levels/Lvl1Waves.tres Scenes/Lvl1.tscn .lingma/rules/godot_dev.md
git commit -m "feat(levels): wire wave spawner into lvl1 with placeholder waves"
```

---

## 完成标准（对照 spec 验收）

1. `EnemyAITest` A0-A8 全绿；既有 6 个测试场景全绿。
2. Lvl1 编辑器运行可完整交战（见 Task 10 Step 5）。
3. 敌人行为/数值/技能无代码硬编码（全部 JSON/tres）。
4. 碰撞层约定已写入 `.lingma/rules/godot_dev.md`。
5. 完成后更新总路线图 `docs/superpowers/specs/2026-10-23-beta-vertical-slice-roadmap.md` 的进度表（P1 → 已完成）。
