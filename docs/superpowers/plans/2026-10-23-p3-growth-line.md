# P3 成长线实施计划

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 击杀敌人 → XP → 升级 → 属性成长 + 技能解锁 + 装备技能施放的完整成长闭环，全部数据驱动，并完成跨阶段审查修复项（PhysicsLayers、单一杀敌来源、移除火球硬编码）。

**Architecture:** 新增 Growth 命名空间（GrowthService 纯 C# 单例 + GrowthData/GrowthStatEntry 资源）；GrowthService 订阅 DeathEvent 成为全局唯一杀敌/XP/等级来源；Player 经 LevelUp 事件应用成长（属性基础值增量 + 解锁技能 + 注册投射物）；SkillSystem 增"装备技能"概念替代 skills[0] 顺序依赖。

**Tech Stack:** Godot 4.7.2 mono / C# net8.0；headless 自检测试（PASS/FAIL + 退出码）。

**上游文档:** spec = docs/superpowers/specs/2026-10-23-p3-growth-line-design.md

---

## 全局约定（每个任务都必须遵守）

- 每次改 C# 后、跑 headless 前**必须先 `dotnet build`**（headless 不重编 C#）。
- 构建命令：`dotnet build`（仓库根目录，预期 0 Error）。
- Godot 可执行文件：`C:/Users/Lewis/Desktop/GameDev/GameTools/Godot_v4.7.2-stable_mono_win64/Godot_v4.7.2-stable_mono_win64_console.exe`
- 运行模式：`"...console.exe" --headless --path . res://Scenes/GrowthTest.tscn --quit-after 600 2>&1 | grep -E "PASS|FAIL|ERROR" | tail -60`
- 成功标准：末行 `GrowthTest: PASS` 且退出码 0。
- 注释一律中文；日志用 Logger2 英文 format-string。
- 提交信息风格沿用仓库（`feat(growth): ...` / `test(growth): ...` / `refactor(core): ...`）。

---

### Task 1: PhysicsLayers 常量提取（跨阶段审查修复项）

**Files:**
- Create: `Scripts/Core/PhysicsLayers.cs`
- Modify: `Scripts/Projectiles/ProjectileComponent.cs`（87 行默认掩码、213 行投射物层、224-231 行 BuildCollisionMask）
- Modify: `Scripts/Scenes/ExitDoor.cs`（21-22 行）

- [ ] **Step 1: 创建常量类**

`Scripts/Core/PhysicsLayers.cs`：

```csharp
namespace Core
{
    /// <summary>
    /// 物理碰撞层位约定(全局唯一出处;场景 .tscn 内数字待 P8 统一)。
    /// bit0(1)=环境/墙;bit1(2)=玩家;bit2(4)=敌人;bit3(8)=投射物。
    /// </summary>
    public static class PhysicsLayers
    {
        /// <summary>环境/墙层</summary>
        public const uint Environment = 1u << 0;

        /// <summary>玩家层</summary>
        public const uint Player = 1u << 1;

        /// <summary>敌人层</summary>
        public const uint Enemy = 1u << 2;

        /// <summary>投射物层</summary>
        public const uint Projectile = 1u << 3;
    }
}
```

- [ ] **Step 2: 替换 ProjectileComponent 魔数**

`Scripts/Projectiles/ProjectileComponent.cs`：

87 行（字段默认值）：

```csharp
        private uint _collisionMask = Core.PhysicsLayers.Environment | Core.PhysicsLayers.Enemy;
```

213-214 行（SetupCollision 内）：

```csharp
            area.CollisionLayer = Core.PhysicsLayers.Projectile;
            area.CollisionMask = _collisionMask; // 按发射方阵营
```

224-232 行（BuildCollisionMask 整体替换；Neutral 分支保持既有不一致行为，属已登记技术债）：

```csharp
        /// <summary>按发射方阵营构建命中掩码:玩家方→敌人+环境;敌方→玩家+环境</summary>
        private static uint BuildCollisionMask(Node2D caster)
        {
            if (caster is CharacterEntity entity)
                return entity.Faction == FactionType.Player
                    ? Core.PhysicsLayers.Environment | Core.PhysicsLayers.Enemy
                    : Core.PhysicsLayers.Environment | Core.PhysicsLayers.Player;
            // Neutral 施法者沿用旧行为(环境+敌人):与 FactionRelations 的不一致已登记技术债
            return Core.PhysicsLayers.Environment | Core.PhysicsLayers.Enemy;
        }
```

- [ ] **Step 3: 替换 ExitDoor 魔数**

`Scripts/Scenes/ExitDoor.cs` 21-22 行：

```csharp
            CollisionLayer = Core.PhysicsLayers.Environment;
            CollisionMask = Core.PhysicsLayers.Player;
```

文件顶部补 `using Core;`（如已有则仅替换为 `PhysicsLayers.Environment` / `PhysicsLayers.Player` 短名）。

- [ ] **Step 4: 构建 + 快速回归**

Run: `dotnet build`（预期 0 Error）
Run: `"...console.exe" --headless --path . res://Scenes/SkillCoreTest.tscn --quit-after 240 2>&1 | grep -E "PASS|FAIL|ERROR" | tail -20`
Expected: `SkillCoreTest: PASS`

- [ ] **Step 5: Commit**

```bash
git add Scripts/Core/PhysicsLayers.cs Scripts/Projectiles/ProjectileComponent.cs Scripts/Scenes/ExitDoor.cs
git commit -m "refactor(core): extract PhysicsLayers constants from magic numbers"
```

---

### Task 2: GrowthData 资源 + PlayerGrowth.tres + GrowthTest 骨架（L0）

**Files:**
- Create: `Scripts/Growth/GrowthData.cs`
- Create: `Scripts/Growth/GrowthStatEntry.cs`
- Create: `Data/Growth/PlayerGrowth.tres`
- Create: `Scripts/Test/GrowthTest.cs`
- Create: `Scenes/GrowthTest.tscn`

- [ ] **Step 1: 创建数据类**

`Scripts/Growth/GrowthStatEntry.cs`（独立文件：[GlobalClass] Resource 作 .tres sub_resource 时必须文件名=类名）：

```csharp
using Godot;

namespace Growth
{
    /// <summary>单条属性成长配置(GrowthData.StatGrowth 条目)</summary>
    [GlobalClass]
    public partial class GrowthStatEntry : Resource
    {
        /// <summary>目标属性 StatDef id(如 max_health)</summary>
        [Export] public string StatId { get; set; } = "";

        /// <summary>每级 Flat 增量(加到基础值)</summary>
        [Export] public float FlatPerLevel { get; set; } = 0f;
    }
}
```

`Scripts/Growth/GrowthData.cs`：

```csharp
using Godot;

namespace Growth
{
    /// <summary>玩家成长档案(GrowthService 消费;数值调参只改 .tres)</summary>
    [GlobalClass]
    public partial class GrowthData : Resource
    {
        /// <summary>最高等级(封顶不再升级)</summary>
        [Export] public int MaxLevel { get; set; } = 8;

        /// <summary>XpTable[i] = 从等级 i+1 升到 i+2 所需的本级经验</summary>
        [Export] public Godot.Collections.Array<int> XpTable { get; set; } = new();

        /// <summary>每级属性成长(Flat 加基础值)</summary>
        [Export] public Godot.Collections.Array<GrowthStatEntry> StatGrowth { get; set; } = new();

        /// <summary>开局即会的技能 id(SkillRegistry 键)</summary>
        [Export] public Godot.Collections.Array<string> StartingSkills { get; set; } = new();

        /// <summary>候选解锁技能 id(等级门槛读各自 SkillData.RequiredLevel;显式清单避免误学敌人技能)</summary>
        [Export] public Godot.Collections.Array<string> UnlockableSkills { get; set; } = new();

        /// <summary>升到 levelToReach 级所需的本级经验;越界/封顶返回 int.MaxValue(永不升级)</summary>
        public int ThresholdFor(int levelToReach)
        {
            int index = levelToReach - 2;
            if (levelToReach <= 1 || levelToReach > MaxLevel || index >= XpTable.Count)
                return int.MaxValue;
            return XpTable[index] <= 0 ? int.MaxValue : XpTable[index];
        }
    }
}
```

- [ ] **Step 2: 创建默认档案**

`Data/Growth/PlayerGrowth.tres`（uid 由引擎导入时生成，无手写 uid；首次 headless 运行会自动补 .uid 文件）：

```
[gd_resource type="Resource" script_class="GrowthData" format=3]

[ext_resource type="Script" path="res://Scripts/Growth/GrowthStatEntry.cs" id="1_entry"]
[ext_resource type="Script" path="res://Scripts/Growth/GrowthData.cs" id="2_growth"]

[sub_resource type="Resource" id="Growth_hp"]
script = ExtResource("1_entry")
StatId = "max_health"
FlatPerLevel = 12.0

[sub_resource type="Resource" id="Growth_dmg"]
script = ExtResource("1_entry")
StatId = "physical_damage"
FlatPerLevel = 2.0

[sub_resource type="Resource" id="Growth_speed"]
script = ExtResource("1_entry")
StatId = "move_speed"
FlatPerLevel = 4.0

[resource]
script = ExtResource("2_growth")
MaxLevel = 8
XpTable = Array[int]([10, 14, 20, 26, 32, 38, 44])
StatGrowth = Array[ExtResource("1_entry")]([SubResource("Growth_hp"), SubResource("Growth_dmg"), SubResource("Growth_speed")])
StartingSkills = Array[String](["FireBallSkill"])
UnlockableSkills = Array[String](["WhirlSlash", "SwiftStep", "FireFan", "VitalSurge"])
```

- [ ] **Step 3: 创建测试骨架（L0）**

`Scenes/GrowthTest.tscn`：

```
[gd_scene format=3]

[ext_resource type="Script" path="res://Scripts/Test/GrowthTest.cs" id="1_growth"]

[node name="GrowthTest" type="Node2D"]
script = ExtResource("1_growth")
```

`Scripts/Test/GrowthTest.cs`（本任务只含 L0；后续任务追加 L1-L6 段）：

```csharp
using System;
using Godot;
using Logs;
using Growth;
using Core;

namespace Test
{
    /// <summary>
    /// GrowthTest:成长线 headless 自检。
    /// 覆盖:L0 档案/常量静态;L1 经验与升级;L2 击杀来源(DeathEvent);
    /// L3 属性成长;L4 技能解锁与装备;L5 AttackState 装备施放;L6 计数合并与重置。
    /// 运行方式:godot --headless res://Scenes/GrowthTest.tscn --quit-after 600。
    /// </summary>
    public partial class GrowthTest : Node2D
    {
        private bool _failed;

        public override async void _Ready()
        {
            try
            {
                L0_StaticChecks();
                // L1_Loop levels、L2_KillSource、L4_Equip、L3_StatGrowth、L5_EquippedCast、
                // L6_CountConsolidation 由后续任务追加
            }
            catch (Exception ex)
            {
                _failed = true;
                Logger2.Error($"GrowthTest: exception - {ex.Message}");
            }
            finally
            {
                Logger2.Info(_failed ? "GrowthTest: FAIL" : "GrowthTest: PASS");
                GetTree().Quit(_failed ? 1 : 0);
            }
        }

        /// <summary>L0: 档案加载/阈值单调/常量正确</summary>
        private void L0_StaticChecks()
        {
            Logger2.Info("GrowthTest: -- section L0 静态检查 --");
            var profile = GrowthService.Instance.Profile;
            Check("L0 成长档案加载", profile != null);
            if (profile == null) return;
            Check("L0 MaxLevel=8", profile.MaxLevel == 8);
            Check("L0 阈值表 7 条", profile.XpTable.Count == 7);
            bool monotonic = true;
            for (int i = 1; i < profile.XpTable.Count; i++)
                if (profile.XpTable[i] <= profile.XpTable[i - 1]) monotonic = false;
            Check("L0 阈值表单调递增", monotonic);
            Check("L0 1→2 级阈值 10", profile.ThresholdFor(2) == 10);
            Check("L0 8 级封顶阈值 MaxValue", profile.ThresholdFor(9) == int.MaxValue);
            Check("L0 属性成长 3 条", profile.StatGrowth.Count == 3);
            Check("L0 起始技能含火球", profile.StartingSkills.Contains("FireBallSkill"));
            Check("L0 解锁候选 4 个", profile.UnlockableSkills.Count == 4);
            Check("L0 物理层常量",
                PhysicsLayers.Environment == 1u && PhysicsLayers.Player == 2u
                && PhysicsLayers.Enemy == 4u && PhysicsLayers.Projectile == 8u);
        }

        private void Check(string label, bool condition)
        {
            Logger2.Info($"GrowthTest: [{(condition ? "PASS" : "FAIL")}] {label}");
            if (!condition) _failed = true;
        }
    }
}
```

注：`GrowthService.Instance.Profile` 此时还没实现——**先写本 Step 的测试会编译失败**，因此本任务实现顺序：Step 1/2 数据类 → Step 4 先建 `Scripts/Growth/GrowthService.cs` 最小骨架（见下）→ 再跑测试。

- [ ] **Step 4: GrowthService 最小骨架（仅 Profile 加载 + Reset，XP 逻辑 Task 3 补）**

`Scripts/Growth/GrowthService.cs`：

```csharp
using System;
using Combat;
using Entities;
using Godot;
using Logs;

namespace Growth
{
    /// <summary>
    /// GrowthService:全局唯一杀敌计数/经验/等级来源(纯 C# 单例)。
    /// 订阅 DamageService.DeathEvents;局边界契约同 SkillTriggerService:
    /// GameRoot.Reset 先 Unsubscribe → Reset → 重新 Subscribe。
    /// </summary>
    public sealed class GrowthService
    {
        /// <summary>默认成长档案路径</summary>
        private const string DefaultProfilePath = "res://Data/Growth/PlayerGrowth.tres";

        public static GrowthService Instance { get; } = new();

        private GrowthData _profile;
        private readonly Action<DeathEvent> _onDeath;
        private bool _subscribed;
        private bool _profileLoadFailed;

        private GrowthService()
        {
            _onDeath = HandleDeath;
        }

        /// <summary>成长档案(懒加载默认档案;测试可整体替换)</summary>
        public GrowthData Profile
        {
            get
            {
                if (_profile == null || !GodotObject.IsInstanceValid(_profile))
                    _profile = LoadDefaultProfile();
                return _profile;
            }
            set => _profile = value;
        }

        /// <summary>杀敌总数(局内累计)</summary>
        public int KillCount { get; private set; }

        /// <summary>当前等级(1 起)</summary>
        public int Level { get; private set; } = 1;

        /// <summary>当前等级内累计经验</summary>
        public int Xp { get; private set; }

        /// <summary>升到下一级所需(封顶为 int.MaxValue)</summary>
        public int XpIntoLevelThreshold => Profile != null ? Profile.ThresholdFor(Level + 1) : int.MaxValue;

        /// <summary>经验变化(等级, 本级内经验)</summary>
        public event Action<int, int> XpChanged;

        /// <summary>升级(新等级;跨多级时逐级各发一次)</summary>
        public event Action<int> LevelUp;

        /// <summary>订阅死亡事件(幂等;GameRoot 初始化与 Reset 后调用)</summary>
        public void Subscribe()
        {
            if (_subscribed) return;
            DamageService.DeathEvents.Subscribe(_onDeath);
            _subscribed = true;
        }

        /// <summary>退订死亡事件(幂等;局边界重置前调用)</summary>
        public void Unsubscribe()
        {
            if (!_subscribed) return;
            DamageService.DeathEvents.Unsubscribe(_onDeath);
            _subscribed = false;
        }

        /// <summary>局边界重置:等级/经验/杀敌清零(Profile 保留)</summary>
        public void Reset()
        {
            KillCount = 0;
            Level = 1;
            Xp = 0;
        }

        /// <summary>直接获得经验(规则/测试入口;溢出阈值连升,封顶截断)</summary>
        public void GainXp(int amount)
        {
            if (amount <= 0 || Profile == null) return;
            Xp += amount;
            while (Level < Profile.MaxLevel && Xp >= Profile.ThresholdFor(Level + 1))
            {
                Xp -= Profile.ThresholdFor(Level + 1);
                Level++;
                LevelUp?.Invoke(Level);
            }
            if (Level >= Profile.MaxLevel) Xp = 0; // 封顶丢弃溢出
            XpChanged?.Invoke(Level, Xp);
        }

        private GrowthData LoadDefaultProfile()
        {
            if (_profileLoadFailed) return null;
            if (!ResourceLoader.Exists(DefaultProfilePath))
            {
                _profileLoadFailed = true;
                Logger2.Error("GrowthService: default profile missing - {0}", DefaultProfilePath);
                return null;
            }
            var data = ResourceLoader.Load<GrowthData>(DefaultProfilePath);
            if (data == null)
            {
                _profileLoadFailed = true;
                Logger2.Error("GrowthService: default profile invalid - {0}", DefaultProfilePath);
            }
            return data;
        }

        private void HandleDeath(DeathEvent e)
        {
            // Task 3 实现:击杀计数 + XP 结算
        }
    }
}
```

（本任务即交付完整骨架与 GainXp；HandleDeath 留到 Task 3 填充。）

- [ ] **Step 5: 运行 L0**

Run: `dotnet build`（预期 0 Error）
Run: `"...console.exe" --headless --path . res://Scenes/GrowthTest.tscn --quit-after 600 2>&1 | grep -E "PASS|FAIL|ERROR" | tail -40`
Expected: 全部 L0 项 PASS，末行 `GrowthTest: PASS`

- [ ] **Step 6: Commit**

```bash
git add Scripts/Growth/ Data/Growth/ Scripts/Test/GrowthTest.cs Scenes/GrowthTest.tscn
git commit -m "feat(growth): growth data resources and profile with L0 checks"
```

---

### Task 3: XpReward 链路 + GameRoot/LevelManager 接线 + L1/L2/L6

**Files:**
- Modify: `Scripts/Customization/EnemyConfig.cs`（XpReward 属性）
- Modify: `Scripts/Characters/Enemies/EnemyEntity.cs`（XpReward 属性，CollisionRadius 旁）
- Modify: `Scripts/Customization/EnemyFactory.cs`（透传）
- Modify: `Scripts/Customization/WorkshopLoader.cs`（ParseEnemyFile 解析 XpReward）
- Modify: `plugins/workshop/enemies/enemy_knight.json` / `enemy_karasu.json` / `enemy_yamabushi.json`
- Modify: `Scripts/Growth/GrowthService.cs`（HandleDeath 实现）
- Modify: `Scripts/Core/GameRoot.cs`（ResetInternal 挂接）
- Modify: `Scripts/Scenes/LevelManager.cs`（KillCount 改读 + StartRun 重置）
- Modify: `Scripts/Test/GrowthTest.cs`（追加 L1/L2/L6）

- [ ] **Step 1: 写失败测试（先加 L1/L2/L6 段）**

`Scripts/Test/GrowthTest.cs` — 在 `L0_StaticChecks();` 调用之后追加调用：

```csharp
                L1_XpAndLevels();
                L2_KillSource();
                L6_ResetAndConsolidation();
```

并在类内追加三个方法（放在 L0_StaticChecks 之后）：

```csharp
        /// <summary>L1: 经验累积/逐级事件/封顶(直灌 GainXp 路径)</summary>
        private void L1_XpAndLevels()
        {
            Logger2.Info("GrowthTest: -- section L1 经验与升级 --");
            GrowthService.Instance.Reset();
            int levelUps = 0;
            int lastLevel = 0;
            Action<int> onLevelUp = lv => { levelUps++; lastLevel = lv; };
            GrowthService.Instance.LevelUp += onLevelUp;
            try
            {
                Check("L1 初始 1 级 0 经验", GrowthService.Instance.Level == 1 && GrowthService.Instance.Xp == 0);
                Check("L1 1→2 级阈值 10", GrowthService.Instance.XpIntoLevelThreshold == 10);

                GrowthService.Instance.GainXp(9);
                Check("L1 差 1 点不升级", GrowthService.Instance.Level == 1 && GrowthService.Instance.Xp == 9 && levelUps == 0);

                GrowthService.Instance.GainXp(1);
                Check("L1 升到 2 级", GrowthService.Instance.Level == 2 && levelUps == 1 && lastLevel == 2);
                Check("L1 本级经验清零", GrowthService.Instance.Xp == 0);

                // 连跳:2 级需 14,3 级需 20;一次灌 34+5 → 连升 2 级且逐级发事件
                levelUps = 0;
                GrowthService.Instance.GainXp(39); // 14 + 20 + 5 溢出
                Check("L1 连跳到 4 级", GrowthService.Instance.Level == 4 && levelUps == 2);
                Check("L1 连跳后本级剩 5", GrowthService.Instance.Xp == 5);

                // 封顶:直灌到满级,再灌不再升级
                GrowthService.Instance.GainXp(100000);
                Check("L1 封顶 8 级", GrowthService.Instance.Level == 8);
                levelUps = 0;
                GrowthService.Instance.GainXp(100000);
                Check("L1 满级后不再升级", GrowthService.Instance.Level == 8 && levelUps == 0);
            }
            finally
            {
                GrowthService.Instance.LevelUp -= onLevelUp;
            }
        }

        /// <summary>L2: 击杀敌人(DeathEvent 路径)产出杀敌数与经验</summary>
        private void L2_KillSource()
        {
            Logger2.Info("GrowthTest: -- section L2 击杀来源 --");
            GrowthService.Instance.Reset();
            GrowthService.Instance.Subscribe(); // headless 场景无 GameRoot,手动订阅(幂等)
            try
            {
                var victim = new Entities.EnemyEntity { Name = "GrowthVictim", Faction = Combat.FactionType.Enemy };
                victim.StatBases[Numerical.StatDefDataLoader.MaxHealth] = 10f;
                victim.XpReward = 8;
                AddChild(victim);
                int kills = GrowthService.Instance.KillCount;
                int xp = GrowthService.Instance.Xp;
                Combat.DamageService.Instance.ApplyDamage(victim,
                    new Combat.DamageInfo(9999f, "True", null));
                Check("L2 击杀后 KillCount +1", GrowthService.Instance.KillCount == kills + 1);
                Check("L2 击杀获得 8 XP", GrowthService.Instance.Xp == xp + 8 && GrowthService.Instance.Level == 1);

                // XpReward=0 的敌人:计数增加但无经验
                var dull = new Entities.EnemyEntity { Name = "DullVictim", Faction = Combat.FactionType.Enemy };
                dull.StatBases[Numerical.StatDefDataLoader.MaxHealth] = 10f;
                AddChild(dull);
                xp = GrowthService.Instance.Xp;
                Combat.DamageService.Instance.ApplyDamage(dull,
                    new Combat.DamageInfo(9999f, "True", null));
                Check("L2 零经验敌不产 XP", GrowthService.Instance.Xp == xp && GrowthService.Instance.KillCount == 2);
            }
            finally
            {
                GrowthService.Instance.Unsubscribe();
            }
        }

        /// <summary>L6: Reset 清零;LevelManager.KillCount 与 GrowthService 一致</summary>
        private void L6_ResetAndConsolidation()
        {
            Logger2.Info("GrowthTest: -- section L6 计数合并 --");
            GrowthService.Instance.Reset();
            Check("L6 重置回 1 级", GrowthService.Instance.Level == 1 && GrowthService.Instance.Xp == 0);
            GrowthService.Instance.Subscribe();
            try
            {
                var victim = new Entities.EnemyEntity { Name = "ConsolidateVictim", Faction = Combat.FactionType.Enemy };
                victim.StatBases[Numerical.StatDefDataLoader.MaxHealth] = 10f;
                victim.XpReward = 5;
                AddChild(victim);
                Combat.DamageService.Instance.ApplyDamage(victim,
                    new Combat.DamageInfo(9999f, "True", null));
                Check("L6 LevelManager 读同一计数",
                    Scenes.LevelManager.Instance != null
                        ? Scenes.LevelManager.Instance.KillCount == GrowthService.Instance.KillCount
                        : GrowthService.Instance.KillCount == 1);
            }
            finally
            {
                GrowthService.Instance.Unsubscribe();
            }
        }
```

- [ ] **Step 2: 跑测试确认编译失败/断言失败**

Run: `dotnet build`
Expected: CS 错误 —— `EnemyEntity` 无 `XpReward`、`LevelManager.KillCount` 无 setter 消歧（视属性改动时序）。实现后转 PASS。

- [ ] **Step 3: 实现 XpReward 链路**

`Scripts/Customization/EnemyConfig.cs` —— 在 `CollisionRadius` 属性后追加：

```csharp
        /// <summary>击杀经验产出(默认 0)</summary>
        public int XpReward { get; set; } = 0;
```

`Scripts/Characters/Enemies/EnemyEntity.cs` —— 在 `CollisionRadius` 属性（29 行附近）后追加：

```csharp
        /// <summary>击杀经验产出(工厂注入;GrowthService 消费)</summary>
        public int XpReward { get; set; } = 0;
```

`Scripts/Customization/EnemyFactory.cs` —— `enemy.CollisionRadius = cfg.CollisionRadius;` 后追加：

```csharp
            enemy.XpReward = cfg.XpReward;
```

`Scripts/Customization/WorkshopLoader.cs` —— ParseEnemyFile 内 `CollisionRadius` 解析（190-191 行）后追加：

```csharp
                if (JsonConfigLoader.TryGetFloat(root, "XpReward", out var xp) && xp > 0)
                    cfg.XpReward = (int)xp;
```

三个敌人 JSON（顶层加一行，紧跟 CollisionRadius 后）：

`plugins/workshop/enemies/enemy_knight.json`：
```json
  "CollisionRadius": 16,
  "XpReward": 8,
```
`plugins/workshop/enemies/enemy_karasu.json`：
```json
  "CollisionRadius": 14,
  "XpReward": 5,
```
`plugins/workshop/enemies/enemy_yamabushi.json`：
```json
  "XpReward": 20,
```
（yamabushi 按其文件实际 CollisionRadius 行位置插入，保持 JSON 合法。）

- [ ] **Step 4: 实现 GrowthService.HandleDeath**

`Scripts/Growth/GrowthService.cs` 替换空方法：

```csharp
        private void HandleDeath(DeathEvent e)
        {
            var victim = EntityService.Instance.FindById(e.VictimEntityId);
            if (victim is not Entities.EnemyEntity enemy) return;
            KillCount++;
            if (enemy.XpReward > 0)
                GainXp(enemy.XpReward);
        }
```

- [ ] **Step 5: GameRoot 局边界挂接**

`Scripts/Core/GameRoot.cs` ResetInternal 内（对照 SkillTriggerService 的三处挂接位置）：

顶部（`Skills.SkillTriggerService.Instance.Unsubscribe();` 之后）：

```csharp
            Growth.GrowthService.Instance.Unsubscribe();
```

中部（`Skills.SkillTriggerService.Instance.Reset();` 之后）：

```csharp
            Growth.GrowthService.Instance.Reset();
```

尾部（`Skills.SkillTriggerService.Instance.Subscribe();` 之后）：

```csharp
            Growth.GrowthService.Instance.Subscribe();
```

同时在 `Initialize()` 内 `Skills.SkillTriggerService.Instance.Subscribe();` 后追加：

```csharp
            // 成长服务订阅死亡事件(幂等;Reset 后退订重订阅)
            Growth.GrowthService.Instance.Subscribe();
```

- [ ] **Step 6: LevelManager 计数合并**

`Scripts/Scenes/LevelManager.cs`：

属性替换（44 行）：

```csharp
        /// <summary>杀敌数(唯一来源 GrowthService)</summary>
        public int KillCount => Growth.GrowthService.Instance.KillCount;
```

`StartRun` 内 `KillCount = 0;`（95 行）替换为：

```csharp
            Growth.GrowthService.Instance.Reset(); // 新局:等级/经验/杀敌全部清零
```

`HandleDeath` 内 `else if (victim.Faction == FactionType.Enemy) { KillCount++; }`（304-307 行）整段删除（Enemy 分支不再需要）。

- [ ] **Step 7: 跑测试**

Run: `dotnet build`（预期 0 Error）
Run: `"...console.exe" --headless --path . res://Scenes/GrowthTest.tscn --quit-after 600 2>&1 | grep -E "PASS|FAIL|ERROR" | tail -60`
Expected: L0-L2/L6 全 PASS，末行 `GrowthTest: PASS`

- [ ] **Step 8: Commit**

```bash
git add Scripts/Growth/GrowthService.cs Scripts/Customization/EnemyConfig.cs Scripts/Customization/EnemyFactory.cs Scripts/Customization/WorkshopLoader.cs Scripts/Characters/Enemies/EnemyEntity.cs Scripts/Core/GameRoot.cs Scripts/Scenes/LevelManager.cs plugins/workshop/enemies/ Scripts/Test/GrowthTest.cs
git commit -m "feat(growth): xp reward chain and single kill-count source via GrowthService"
```

---

### Task 4: SkillSystem 装备概念 + AttackState 装备施放

**Files:**
- Modify: `Scripts/Skills/SkillSystem.cs`
- Modify: `Scripts/Characters/Player/PlayerStates/AttackState.cs`（ExecuteAttack）
- Modify: `Scripts/Test/GrowthTest.cs`（追加装备 API 段）

- [ ] **Step 1: 写失败测试**

`Scripts/Test/GrowthTest.cs` —— `_Ready` 的调用序列中、`L6_ResetAndConsolidation();` 之前插入：

```csharp
                L4_EquipApi();
```

类内追加方法（引用 `Skills`/`Entities`/`Combat` 命名空间，文件顶部按需补 using）：

```csharp
        /// <summary>L4 前置: 装备技能 API(学习自动装备/显式切换/被动拒绝)</summary>
        private void L4_EquipApi()
        {
            Logger2.Info("GrowthTest: -- section L4 装备 API --");
            var owner = new Entities.EnemyEntity { Name = "EquipOwner", Faction = Combat.FactionType.Player };
            AddChild(owner);
            var system = new Skills.SkillSystem();
            AddChild(system);
            system.Initialize(owner);

            Check("L4 初始无装备", string.IsNullOrEmpty(system.EquippedSkillId));
            var fireball = Customization.SkillRegistry.Get("FireBallSkill");
            Check("L4 学习火球", system.LearnSkill(fireball));
            Check("L4 学习后自动装备火球", system.EquippedSkillId == "FireBallSkill");

            // 第二主动技能学习后不抢装备
            var whirl = new Skills.SkillData
            {
                SkillId = "TestWhirlEquip",
                CastFormType = "Standard",
                TriggerType = "OnCast",
                DeliveryType = "Instant"
            };
            Check("L4 学习第二技能", system.LearnSkill(whirl));
            Check("L4 装备不被抢占", system.EquippedSkillId == "FireBallSkill");

            Check("L4 显式切换装备", system.SetEquipped("TestWhirlEquip") && system.EquippedSkillId == "TestWhirlEquip");
            Check("L4 未学习技能拒绝装备", !system.SetEquipped("NotLearnedSkill"));
            Check("L4 装备保持不变", system.EquippedSkillId == "TestWhirlEquip");

            // 被动技能不可装备
            var passive = new Skills.SkillData
            {
                SkillId = "TestPassiveEquip",
                TriggerType = "OnKill",
                TriggerChance = 1f
            };
            system.LearnSkill(passive);
            Check("L4 被动技能拒绝装备", !system.SetEquipped("TestPassiveEquip"));
        }
```

- [ ] **Step 2: 跑测试确认失败**

Run: `dotnet build`
Expected: CS 错误 —— `SkillSystem` 无 `EquippedSkillId` / `SetEquipped`。

- [ ] **Step 3: 实现 SkillSystem 装备概念**

`Scripts/Skills/SkillSystem.cs` —— 类内追加（放在 `RequestCast` 之前）：

```csharp
        /// <summary>当前装备的主动技能 id(空 = 未装备;AttackState 施放目标)</summary>
        public string EquippedSkillId { get; private set; } = "";

        /// <summary>
        /// 显式装备技能:须已学习且非被动;失败告警返回 false(装备保持不变)。
        /// </summary>
        public bool SetEquipped(string skillId)
        {
            if (string.IsNullOrEmpty(skillId))
            {
                EquippedSkillId = "";
                return true;
            }
            var inst = GetSkill(skillId);
            if (inst == null)
            {
                Logger2.Warn("SkillSystem: equip failed, skill not learned - {0}", skillId);
                return false;
            }
            if (inst.Def.IsPassive)
            {
                Logger2.Warn("SkillSystem: equip failed, passive skill - {0}", skillId);
                return false;
            }
            EquippedSkillId = skillId;
            Logger2.Info("SkillSystem: equipped skill {0}", skillId);
            return true;
        }
```

`LearnSkill` 替换为：

```csharp
        /// <summary>学习技能(首个主动技能自动装备,与旧 skills[0] 行为等价)</summary>
        public bool LearnSkill(SkillData def)
        {
            bool learned = Manager?.LearnSkill(def) ?? false;
            if (learned && string.IsNullOrEmpty(EquippedSkillId) && def != null && !def.IsPassive)
                EquippedSkillId = def.SkillId;
            return learned;
        }
```

（`ForgetSkill` 需同步清装备：若遗忘的正是装备技能则 `EquippedSkillId = ""`，改为：

```csharp
        /// <summary>遗忘技能(遗忘装备中的技能时清空装备)</summary>
        public bool ForgetSkill(string skillId)
        {
            bool forgot = Manager?.ForgetSkill(skillId) ?? false;
            if (forgot && EquippedSkillId == skillId)
                EquippedSkillId = "";
            return forgot;
        }
```

- [ ] **Step 4: AttackState 改装备施放**

`Scripts/Characters/Player/PlayerStates/AttackState.cs` —— `ExecuteAttack` 中 `skills[0]` 段（59-74 行）替换为：

```csharp
            var equippedId = _player.SkillSystem?.EquippedSkillId;
            if (string.IsNullOrEmpty(equippedId))
            {
                Logger2.Debug("AttackState: 无装备技能,跳过施放");
                return;
            }

            Logger2.Info("AttackState: requesting cast skill={0} dir={1}", equippedId, direction);
            var result = _player.SkillSystem.RequestCast(
                new SkillCastRequest(equippedId, direction, targetPosition));
            Logger2.Info("AttackState: cast result={0} skill={1}", result, equippedId);
            if (result != CastResult.Success)
            {
                Logger2.Debug("AttackState: 技能施放失败 {0} - {1}", equippedId, result);
            }
```

并删除原 `var skills = _player.SkillSystem?.GetAllSkills(); ... skills.Length == 0` 的判空段（未装备判断已覆盖）。

- [ ] **Step 5: 跑测试 + 快速回归**

Run: `dotnet build`
Run: `"...console.exe" --headless --path . res://Scenes/GrowthTest.tscn --quit-after 600 2>&1 | grep -E "PASS|FAIL|ERROR" | tail -60`
Expected: `GrowthTest: PASS`
Run: `"...console.exe" --headless --path . res://Scenes/SkillCoreTest.tscn --quit-after 240 2>&1 | grep -E "PASS|FAIL|ERROR" | tail -20`
Expected: `SkillCoreTest: PASS`

- [ ] **Step 6: Commit**

```bash
git add Scripts/Skills/SkillSystem.cs Scripts/Characters/Player/PlayerStates/AttackState.cs Scripts/Test/GrowthTest.cs
git commit -m "feat(skills): equipped-skill concept replacing skills[0] order dependency"
```

---

### Task 5: 4 个新技能数据 + SkillRegistry 清单

**Files:**
- Create: `Data/Skills/WhirlSlash.tres`、`Data/Skills/SwiftStep.tres`、`Data/Skills/FireFan.tres`、`Data/Skills/VitalSurge.tres`
- Modify: `Scripts/Customization/SkillRegistry.cs`（BuiltinSkillPaths）
- Modify: `Scripts/Test/GrowthTest.cs`（L0 追加注册检查）

- [ ] **Step 1: 写失败测试（L0 追加）**

`Scripts/Test/GrowthTest.cs` —— `L0_StaticChecks` 末尾追加：

```csharp
            Check("L0 旋风斩已注册", Customization.SkillRegistry.Contains("WhirlSlash")
                && Customization.SkillRegistry.Get("WhirlSlash").RequiredLevel == 2);
            Check("L0 疾风步已注册", Customization.SkillRegistry.Contains("SwiftStep")
                && Customization.SkillRegistry.Get("SwiftStep").RequiredLevel == 3);
            Check("L0 烈焰扇已注册", Customization.SkillRegistry.Contains("FireFan")
                && Customization.SkillRegistry.Get("FireFan").DeliveryType == "Projectile"
                && Customization.SkillRegistry.Get("FireFan").ProjectileCount == 3);
            Check("L0 生机涌动已注册", Customization.SkillRegistry.Contains("VitalSurge")
                && Customization.SkillRegistry.Get("VitalSurge").RequiredLevel == 5);
```

文件顶部补 `using Customization;`（若未引用）。

- [ ] **Step 2: 跑测试确认失败**

Run: `dotnet build`（通过）→ 运行 GrowthTest
Expected: `L0 旋风斩已注册 FAIL` 等 4 项 FAIL，末行 `GrowthTest: FAIL`

- [ ] **Step 3: 创建 4 个技能 .tres**

`Data/Skills/WhirlSlash.tres`：

```
[gd_resource type="Resource" script_class="SkillData" format=3]

[ext_resource type="Script" path="res://Scripts/Skills/SkillEffectConfig.cs" id="1_effect"]
[ext_resource type="Script" path="res://Scripts/Skills/SkillData.cs" id="2_skill"]

[sub_resource type="Resource" id="Effect_whirl"]
script = ExtResource("1_effect")
Type = "Damage"
DamageTypeId = "Physical"
BaseValue = 15.0
PerLevelValue = 3.0

[resource]
script = ExtResource("2_skill")
SkillId = "WhirlSlash"
SkillName = "旋风斩"
Description = "以自身为中心挥出旋风,伤害周围敌人。"
ManaCost = 8.0
Cooldown = 4.0
CastRange = 80.0
RequiredLevel = 2
CastFormType = "Standard"
TriggerType = "OnCast"
TargetingType = "Direction"
TargetingRange = 70.0
MaxTargets = 6
DeliveryType = "Instant"
Effects = Array[ExtResource("1_effect")]([SubResource("Effect_whirl")])
```

`Data/Skills/SwiftStep.tres`：

```
[gd_resource type="Resource" script_class="SkillData" format=3]

[ext_resource type="Script" path="res://Scripts/Skills/SkillEffectConfig.cs" id="1_effect"]
[ext_resource type="Script" path="res://Scripts/Skills/SkillData.cs" id="2_skill"]

[sub_resource type="Resource" id="Effect_swift"]
script = ExtResource("1_effect")
Type = "Buff"
StatId = "move_speed"
UsePercent = true
BaseValue = 0.6
Duration = 3.0
MaxStacks = 1

[resource]
script = ExtResource("2_skill")
SkillId = "SwiftStep"
SkillName = "疾风步"
Description = "风灵附体,3 秒内移动速度提升 60%。"
ManaCost = 10.0
Cooldown = 8.0
CastRange = 0.0
RequiredLevel = 3
CastFormType = "Standard"
TriggerType = "OnCast"
TargetingType = "Self"
DeliveryType = "Instant"
Effects = Array[ExtResource("1_effect")]([SubResource("Effect_swift")])
```

`Data/Skills/FireFan.tres`：

```
[gd_resource type="Resource" script_class="SkillData" format=3]

[ext_resource type="Script" path="res://Scripts/Skills/SkillEffectConfig.cs" id="1_effect"]
[ext_resource type="Script" path="res://Scripts/Skills/SkillData.cs" id="2_skill"]

[sub_resource type="Resource" id="Effect_fan"]
script = ExtResource("1_effect")
Type = "Damage"
DamageTypeId = "Fire"
BaseValue = 20.0
PerLevelValue = 4.0

[resource]
script = ExtResource("2_skill")
SkillId = "FireFan"
SkillName = "烈焰扇"
Description = "同时掷出三个火球,呈扇形飞出。"
ManaCost = 15.0
Damage = 20.0
Cooldown = 8.0
CastRange = 300.0
RequiredLevel = 4
CastFormType = "Standard"
TriggerType = "OnCast"
TargetingType = "Direction"
DeliveryType = "Projectile"
ProjectileId = "fireball"
ProjectileCount = 3
ProjectileSpeed = 420.0
Effects = Array[ExtResource("1_effect")]([SubResource("Effect_fan")])
```

`Data/Skills/VitalSurge.tres`：

```
[gd_resource type="Resource" script_class="SkillData" format=3]

[ext_resource type="Script" path="res://Scripts/Skills/SkillEffectConfig.cs" id="1_effect"]
[ext_resource type="Script" path="res://Scripts/Skills/SkillData.cs" id="2_skill"]

[sub_resource type="Resource" id="Effect_vital"]
script = ExtResource("1_effect")
Type = "Heal"
BaseValue = 30.0
PerLevelValue = 6.0

[resource]
script = ExtResource("2_skill")
SkillId = "VitalSurge"
SkillName = "生机涌动"
Description = "汲取自然之力,立即恢复 30 点生命。"
ManaCost = 20.0
Cooldown = 12.0
CastRange = 0.0
RequiredLevel = 5
CastFormType = "Standard"
TriggerType = "OnCast"
TargetingType = "Self"
DeliveryType = "Instant"
Effects = Array[ExtResource("1_effect")]([SubResource("Effect_vital")])
```

- [ ] **Step 4: 注册进 SkillRegistry**

`Scripts/Customization/SkillRegistry.cs` —— BuiltinSkillPaths 数组（16-23 行）追加四行：

```csharp
            "res://Data/Skills/WhirlSlash.tres",
            "res://Data/Skills/SwiftStep.tres",
            "res://Data/Skills/FireFan.tres",
            "res://Data/Skills/VitalSurge.tres"
```

- [ ] **Step 5: 跑测试**

Run: `dotnet build` → `"...console.exe" --headless --path . res://Scenes/GrowthTest.tscn --quit-after 600 2>&1 | grep -E "PASS|FAIL|ERROR" | tail -60`
Expected: `GrowthTest: PASS`

- [ ] **Step 6: Commit**

```bash
git add Data/Skills/WhirlSlash.tres Data/Skills/SwiftStep.tres Data/Skills/FireFan.tres Data/Skills/VitalSurge.tres Scripts/Customization/SkillRegistry.cs Scripts/Test/GrowthTest.cs
git commit -m "feat(skills): four player skills whirl slash swift step fire fan vital surge"
```

---

### Task 6: Player 装配改造（移除火球硬编码 + 成长应用）+ L3/L5

**Files:**
- Modify: `Scripts/Characters/Player/Player.cs`（OnSetup 投射物段、InitializeSkillSystem、新增方法、_ExitTree、RequestAttack 公共化）
- Modify: `Scripts/Test/GrowthTest.cs`（追加 L3/L5）

- [ ] **Step 1: 写失败测试**

`Scripts/Test/GrowthTest.cs` —— `_Ready` 调用序列中、`L6_ResetAndConsolidation();` 之前插入：

```csharp
                await L3_StatGrowth();
                await L5_EquippedCast();
```

类内追加两个方法（async，含物理帧等待）：

```csharp
        /// <summary>L3: 玩家属性成长与技能解锁(完整链路)</summary>
        private async System.Threading.Tasks.Task L3_StatGrowth()
        {
            Logger2.Info("GrowthTest: -- section L3 属性成长与解锁 --");
            GrowthService.Instance.Reset();
            GrowthService.Instance.Subscribe();
            _levelUpCount = 0;
            GrowthService.Instance.LevelUp += OnTestLevelUp;
            try
            {
                var player = Customization.PlayerFactory.CreatePlayer(new Customization.PlayerConfig
                {
                    Id = "GrowthPlayer",
                    Name = "GrowthPlayer",
                    Stats = new System.Collections.Generic.Dictionary<string, float>
                    {
                        [Numerical.StatDefDataLoader.MaxHealth] = 100f,
                        [Numerical.StatDefDataLoader.MoveSpeed] = 200f
                    }
                });
                Check("L3 玩家壳加载", player != null);
                if (player == null) return;
                AddChild(player);
                await PhysicsFrames(2);

                var hpDef = Numerical.StatDefDataLoader.Instance.GetStatDefById(Numerical.StatDefDataLoader.MaxHealth);
                var speedDef = Numerical.StatDefDataLoader.Instance.GetStatDefById(Numerical.StatDefDataLoader.MoveSpeed);
                var container = player.GetStatContainer();
                float baseHp = container.Get(hpDef);
                float baseSpeed = container.Get(speedDef);
                Check("L3 初始只有火球且已装备",
                    player.SkillSystem.HasSkill("FireBallSkill") && !player.SkillSystem.HasSkill("WhirlSlash")
                    && player.SkillSystem.EquippedSkillId == "FireBallSkill");

                GrowthService.Instance.GainXp(10); // 升到 2 级
                await PhysicsFrames(1);
                Check("L3 升到 2 级", GrowthService.Instance.Level == 2 && _levelUpCount == 1);
                Check("L3 生命 +12", Math.Abs(container.Get(hpDef) - (baseHp + 12f)) < 0.001f);
                Check("L3 移速 +4", Math.Abs(container.Get(speedDef) - (baseSpeed + 4f)) < 0.001f);
                Check("L3 解锁旋风斩", player.SkillSystem.HasSkill("WhirlSlash"));
                Check("L3 装备不被静默替换", player.SkillSystem.EquippedSkillId == "FireBallSkill");

                // 投射物注册仍含火球(通用注册路径)
                var spawner = player.GetComponent<Components.ProjectileSpawnerComponent>();
                Check("L3 火球仍经通用注册", spawner != null && spawner.ProjectileDatas.Count >= 1);
            }
            finally
            {
                GrowthService.Instance.LevelUp -= OnTestLevelUp;
                GrowthService.Instance.Unsubscribe();
            }

            // 清理玩家实体
            foreach (Node child in GetChildren())
                if (child is Characters.Player) child.QueueFree();
            await PhysicsFrames(3);
        }

        private void OnTestLevelUp(int newLevel) { _levelUpCount++; }

        /// <summary>L5: AttackState 施放装备技能(以冷却启动断言)</summary>
        private async System.Threading.Tasks.Task L5_EquippedCast()
        {
            Logger2.Info("GrowthTest: -- section L5 装备施放 --");
            GrowthService.Instance.Reset();
            GrowthService.Instance.Subscribe();
            try
            {
                var player = Customization.PlayerFactory.CreatePlayer(new Customization.PlayerConfig
                {
                    Id = "EquipCastPlayer",
                    Name = "EquipCastPlayer",
                    Stats = new System.Collections.Generic.Dictionary<string, float>
                    {
                        [Numerical.StatDefDataLoader.MaxHealth] = 100f,
                        [Numerical.StatDefDataLoader.MoveSpeed] = 200f
                    }
                });
                if (player == null) { Check("L5 玩家壳加载", false); return; }
                AddChild(player);
                await PhysicsFrames(2);

                GrowthService.Instance.GainXp(10); // 2 级解锁旋风斩
                await PhysicsFrames(1);
                Check("L5 旋风斩已解锁", player.SkillSystem.HasSkill("WhirlSlash"));
                Check("L5 切换装备", player.SkillSystem.SetEquipped("WhirlSlash"));

                Skills.CooldownService.Instance.Clear(player);
                player.RequestAttack(Vector2.Right, player.Position + Vector2.Right * 100f);
                player.SetState("Attack");
                await PhysicsFrames(2);
                Check("L5 装备技能进入冷却",
                    !Skills.CooldownService.Instance.IsReady(player, "WhirlSlash"));
                Check("L5 未装备技能未施放",
                    Skills.CooldownService.Instance.IsReady(player, "FireBallSkill"));
            }
            finally
            {
                GrowthService.Instance.Unsubscribe();
            }

            foreach (Node child in GetChildren())
                if (child is Characters.Player) child.QueueFree();
            await PhysicsFrames(3);
        }

        private async System.Threading.Tasks.Task PhysicsFrames(int count)
        {
            for (int i = 0; i < count; i++)
                await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        }
```

类内追加字段（`_failed` 旁），供 L3 计数升级事件：

```csharp
        private int _levelUpCount;
```

同时 `L2_KillSource` / `L6_ResetAndConsolidation` 的测试实体在 finally 清理：两方法末尾追加

```csharp
            foreach (Node child in GetChildren())
                if (child is Entities.EnemyEntity) child.QueueFree();
            await PhysicsFrames(3);
```
（需把这两个方法改 async 并在 `_Ready` 调用处加 `await`。）

- [ ] **Step 2: 跑测试确认失败**

Run: `dotnet build`
Expected: CS 错误 —— `Player` 无 `RequestAttack`；运行期 FAIL：玩家技能仍为硬编码火球路径（L3 断言失败视实现时序）。

- [ ] **Step 3: 实现 Player 改造**

`Scripts/Characters/Player/Player.cs`：

3a. 文件顶部 `using` 追加：`using Growth;`、`using System.Linq;`、`using System.Collections.Generic;`

3b. `OnSetup` 投射物段（96-107 行）替换为：

```csharp
			// 添加投射物发射组件(技能投射物投放用;注册内容由 InitializeSkillSystem 后的
			// RegisterSkillProjectiles 按已学技能动态填充)
			AddComponent<ProjectileSpawnerComponent>();
```

3c. `InitializeSkillSystem`（133-162 行）替换为：

```csharp
		/// <summary>
		/// 初始化技能系统:从成长档案装配起始技能,并按当前等级补齐已解锁技能/属性成长
		/// </summary>
		private void InitializeSkillSystem()
		{
			_skillSystem = new SkillSystem();
			_skillSystem.Name = "SkillSystem";
			AddChild(_skillSystem);
			_skillSystem.Initialize(this);

			var profile = GrowthService.Instance.Profile;
			if (profile == null)
			{
				Logger2.Warn("Player.InitializeSkillSystem: 成长档案缺失,无起始技能");
				return;
			}
			foreach (var id in profile.StartingSkills)
			{
				var def = Customization.SkillRegistry.Get(id);
				if (def == null)
				{
					Logger2.Warn("Player.InitializeSkillSystem: 未知起始技能 {0}", id);
					continue;
				}
				_skillSystem.LearnSkill(def);
			}
			LearnUnlockedSkills();
			ApplyGrowth(1, GrowthService.Instance.Level);
			RegisterSkillProjectiles();
			GrowthService.Instance.LevelUp += OnGrowthLevelUp;
		}

		/// <summary>升级回调:补一档成长并尝试解锁新技能</summary>
		private void OnGrowthLevelUp(int newLevel)
		{
			ApplyGrowth(newLevel - 1, newLevel);
			LearnUnlockedSkills();
			RegisterSkillProjectiles();
		}

		/// <summary>学习档案解锁候选中已达等级门槛且未学的技能(不改变现有装备)</summary>
		private void LearnUnlockedSkills()
		{
			var profile = GrowthService.Instance.Profile;
			if (profile == null) return;
			foreach (var id in profile.UnlockableSkills)
			{
				if (_skillSystem.HasSkill(id)) continue;
				var def = Customization.SkillRegistry.Get(id);
				if (def == null)
				{
					Logger2.Warn("Player.LearnUnlockedSkills: 未知解锁技能 {0}", id);
					continue;
				}
				if (def.RequiredLevel > GrowthService.Instance.Level) continue;
				_skillSystem.LearnSkill(def);
			}
		}

		/// <summary>
		/// 应用属性成长:fromLevel→toLevel 的等级差 × FlatPerLevel 加到基础值。
		/// 初始化(1→当前等级)覆盖关卡重载补齐;升级事件(逐级)覆盖增量。
		/// max_health 成长同步补 current_health(升级回血感)。
		/// </summary>
		private void ApplyGrowth(int fromLevel, int toLevel)
		{
			var profile = GrowthService.Instance.Profile;
			if (profile == null || toLevel <= fromLevel) return;
			var container = GetStatContainer();
			if (container == null) return;
			float levels = toLevel - fromLevel;
			foreach (var entry in profile.StatGrowth)
			{
				var def = Numerical.StatDefDataLoader.Instance.GetStatDefById(entry.StatId);
				if (def == null)
				{
					Logger2.Warn("Player.ApplyGrowth: 未知成长属性 {0}", entry.StatId);
					continue;
				}
				float delta = entry.FlatPerLevel * levels;
				container.SetBase(def, container.EnsureStat(def).BaseValue + delta);
				if (entry.StatId == Numerical.StatDefDataLoader.MaxHealth)
				{
					var curDef = Numerical.StatDefDataLoader.Instance.GetStatDefById(
                        Numerical.StatDefDataLoader.CurrentHealth);
					container.SetBase(curDef, container.EnsureStat(curDef).BaseValue + delta);
				}
			}
		}

		/// <summary>按已学技能注册投射物数据(火球为普通一员,无专属硬编码)</summary>
		private void RegisterSkillProjectiles()
		{
			var spawner = GetComponent<ProjectileSpawnerComponent>();
			if (spawner == null) return;
			foreach (var inst in _skillSystem.GetAllSkills())
			{
				var def = inst.Def;
				if (def.DeliveryType != "Projectile" || string.IsNullOrEmpty(def.ProjectileId)) continue;
				if (spawner.ProjectileDatas.Any(p => p.ProjectileId == def.ProjectileId)) continue;
				var data = ProjectileRegistry.Get(def.ProjectileId);
				if (data == null)
				{
					Logger2.Warn("Player.RegisterSkillProjectiles: 投射物不在注册表 {0}", def.ProjectileId);
					continue;
				}
				spawner.ProjectileDatas.Add(data);
			}
		}
```

3d. `_ExitTree`（198-208 行）在 `base._ExitTree();` 之前追加：

```csharp
			// 退订成长回调:局内等级事件不应指向已释放实体
			GrowthService.Instance.LevelUp -= OnGrowthLevelUp;
```

3e. 攻击请求公共化（OnAttackPressed 347-361 行改走公共方法）：

```csharp
		/// <summary>程序化攻击请求(输入组件与测试/未来同伴 AI 共用同一路径)</summary>
		public void RequestAttack(Vector2 direction, Vector2 targetPosition)
		{
			_attackDirection = direction;
			_attackTargetPosition = targetPosition;
			_attackRequested = true;
		}

		/// <summary>
		/// 攻击输入事件处理:置位攻击请求(朝向鼠标;headless 无鼠标时用输入朝向兜底)
		/// </summary>
		private void OnAttackPressed()
		{
			if (DisplayServer.GetName() != "headless")
			{
				_attackTargetPosition = GetGlobalMousePosition();
				_attackDirection = (_attackTargetPosition - GlobalPosition).Normalized();
			}
			else
			{
				_attackTargetPosition = Vector2.Zero;
				_attackDirection = _inputComponent?.LastMoveDirection ?? Vector2.Right;
			}
			Logger2.Info("Player: attack request set target={0} dir={1}", _attackTargetPosition, _attackDirection);
			_attackRequested = true;
		}
```

- [ ] **Step 4: 跑测试**

Run: `dotnet build`（预期 0 Error）
Run: `"...console.exe" --headless --path . res://Scenes/GrowthTest.tscn --quit-after 600 2>&1 | grep -E "PASS|FAIL|ERROR" | tail -80`
Expected: L0-L6 全 PASS，末行 `GrowthTest: PASS`

常见排查点：
- 若 `L3 火球仍经通用注册` FAIL：确认 `InitializeSkillSystem` 在组件 Initialize 之前执行（OnInitializeStats 先于组件 Initialize），ProjectileDatas 注册早于建池；
- 若 `L5 装备技能进入冷却` FAIL：看 `AttackState: cast result=` 日志的 CastResult（资源不足→查默认 mana=100 ≥ 8）。

- [ ] **Step 5: Commit**

```bash
git add Scripts/Characters/Player/Player.cs Scripts/Test/GrowthTest.cs
git commit -m "feat(player): growth-driven skill loadout and stat growth replacing fireball hardcode"
```

---

### Task 7: 全量回归 + 规则文档 + roadmap 进度

**Files:**
- Modify: `.lingma/rules/godot_dev.md`（成长线约定 + 模块索引 + 模块索引 P3 行）
- Modify: `docs/superpowers/specs/2026-10-23-beta-vertical-slice-roadmap.md`（§6 P3 状态）
- Modify: `Scripts/Test/GrowthTest.cs`（文件头帧预算注释核对 600）

- [ ] **Step 1: 全量回归（先 dotnet build）**

依次运行（每个都要 PASS，退出码 0）：

```bash
dotnet build
"...console.exe" --headless --path . res://Scenes/FoundationTest.tscn --quit-after 240 2>&1 | grep -E "PASS|FAIL|ERROR" | tail -20
"...console.exe" --headless --path . res://Scenes/SkillCoreTest.tscn --quit-after 240 2>&1 | grep -E "PASS|FAIL|ERROR" | tail -20
"...console.exe" --headless --path . res://Scenes/GrowthTest.tscn --quit-after 600 2>&1 | grep -E "PASS|FAIL|ERROR" | tail -20
"...console.exe" --headless --path . res://Scenes/CombatLoopTest.tscn --quit-after 6000 2>&1 | grep -E "PASS|FAIL|ERROR" | tail -20
"...console.exe" --headless --path . res://Scenes/EnemyAITest.tscn --quit-after 6000 2>&1 | grep -E "PASS|FAIL|ERROR" | tail -20
"...console.exe" --headless --path . res://Scenes/LevelFlowTest.tscn --quit-after 9000 2>&1 | grep -E "PASS|FAIL|ERROR" | tail -20
```

Expected: 6 个场景全部 PASS。重点观察 CombatLoopTest（Player 装配路径改动）与 LevelFlowTest（KillCount/StartRun 接线改动）。

- [ ] **Step 2: 规则文档更新**

`.lingma/rules/godot_dev.md`：

2a. 「碰撞层约定」段首条改写为：

```markdown
- bit0(1)=环境/墙；bit1(2)=玩家；bit2(4)=敌人；bit3(8)=投射物。代码侧统一用 `Core/PhysicsLayers.cs` 常量（场景 .tscn 数字待 P8 统一）。
```

2b. 「关卡流约定」后新增一节：

```markdown
## 成长线约定（P3 成长线起）
- 杀敌计数/经验/等级唯一来源：`Growth/GrowthService.cs`（纯 C# 单例，订阅 DeathEvent；LevelManager.KillCount 只读它）。
- 成长档案：`Data/Growth/PlayerGrowth.tres`（GrowthData：XpTable 逐级消耗、StatGrowth 每级 Flat、StartingSkills/UnlockableSkills 显式技能清单——不扫全库，避免误学敌人技能）。
- 玩家成长应用在 Player 侧：LevelUp 事件 → ApplyGrowth（基础值增量，max_health 同步补 current_health）+ LearnUnlockedSkills + RegisterSkillProjectiles；初始化路径(1→当前等级)覆盖关卡重载补齐，幂等。
- 攻击技能 = SkillSystem.EquippedSkillId（学习首个主动技能自动装备；SetEquipped 显式切换；被动不可装备）。AttackState 只施放装备技能。
- 局边界：GameRoot.ResetInternal 对 GrowthService 走 Unsubscribe → Reset → Subscribe（同 SkillTriggerService 契约）；LevelManager.StartRun 调 GrowthService.Reset 开新局。
```

2c. 模块索引相应补行（Core 行后）：

```markdown
  - `Growth/GrowthService.cs` — 杀敌/XP/等级唯一来源；`Growth/GrowthData.cs` — 成长档案（Data/Growth/PlayerGrowth.tres）
```

模块索引 Skills 行追加 `装备技能概念（EquippedSkillId/SetEquipped）`。模块索引「玩家技能装配」行（初始化时序约定一节）改为：

```markdown
- 玩家技能装配：从成长档案 StartingSkills/UnlockableSkills 学习（P3 起纯数据驱动，无火球硬编码）；攻击技能取 SkillSystem.EquippedSkillId。
```

2d. 测试段帧预算行补 GrowthTest 600。

- [ ] **Step 3: roadmap 进度更新**

`docs/superpowers/specs/2026-10-23-beta-vertical-slice-roadmap.md` §6 表格 P3 行改：

```markdown
| P3 成长线 | 已完成 | spec: 2026-10-23-p3-growth-line-design.md；GrowthService/成长档案/技能解锁/装备技能/4 新技能，GrowthTest 全绿 |
```

`P3-P8 | 未开始` 行改 `P4-P8 | 未开始 |`。

- [ ] **Step 4: Commit**

```bash
git add .lingma/rules/godot_dev.md docs/superpowers/specs/2026-10-23-beta-vertical-slice-roadmap.md Scripts/Test/GrowthTest.cs
git commit -m "docs: codify growth line contracts and mark P3 complete"
```

---

## 任务间依赖

Task 1 独立；Task 2 → 3 → 4 → 5 → 6 → 7 顺序依赖（4 与 5 无相互依赖，但按序执行避免合并冲突）。

## 完成标准

- 7 个测试场景全绿（含新 GrowthTest）；
- 代码中无 fireball/FireBallSkill 硬编码（SkillRegistry/ProjectileRegistry 查询与数据文件除外）、无 skills[0] 顺序依赖、无碰撞层魔数（代码侧）；
- KillCount/XP/Level 全局唯一来源 GrowthService；
- working tree 干净，全部提交在 dev 分支。
