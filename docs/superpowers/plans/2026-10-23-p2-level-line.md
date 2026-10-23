# P2 关卡线 Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 打通「开始菜单 → 3 关清波推图 → 死亡/胜利结算 → 重开循环」的完整关卡流程，编辑器内全程无手动干预。

**Architecture:** 新增常驻根节点 LevelManager（手动单例，状态机 Idle/Running/LevelCleared/Victory/Defeat），通过 SceneManager.SceneChanged 钩子挂接每关的 WaveSpawner（AllWavesCleared）与 ExitDoor（玩家进入），关卡序列/波次全走 .tres 数据。结算界面为 CanvasLayer additive 加载，按钮只转发意图给 LevelManager。

**Tech Stack:** Godot 4.7.2 mono + C#（net8.0），headless 自检测试。
**Spec:** `docs/superpowers/specs/2026-10-23-p2-level-line-design.md`

**测试运行命令**（下文简称 RUN，`<scene>` 为场景路径，`<frames>` 为帧数上限）：

```
"C:/Users/Lewis/Desktop/GameDev/GameTools/Godot_v4.7.2-stable_mono_win64/Godot_v4.7.2-stable_mono_win64_console.exe" --headless --path . res://<scene> --quit-after <frames> 2>&1 | grep -E "PASS|FAIL|ERROR" | tail -40
```

- 既有测试一律 `<frames>`=3000；`LevelFlowTest` 用 **9000**（含多关推进与波次等待）。
- **每次 headless 运行前必须 `dotnet build`**（headless 不重编 C# 程序集）。
- 已知噪音（P2 Task 7 修复前仍会出现）：InputMap `jump` 缺动作报错；SceneManager `_ExitTree` remove_child 时序警告。

**碰撞层约定**（沿用 P1）：bit0(1)=环境/墙，bit1(2)=玩家，bit2(4)=敌人，bit3(8)=投射物。

**已核实的代码事实**（实现者无需重复验证）：
- `CharacterEntity : CharacterBody2D`（Scripts/Entities/CharacterEntity.cs:23）→ Area2D `BodyEntered` 可检测玩家。
- SceneManager（Scripts/Scenes/SceneManager.cs）：手动单例 Node，AutoLoadStart 创建；`ChangeSceneAsync(string path, float transitionDuration = 0.4f)` 返回 `Task<Error>`；事件 `SceneChanged : event Action<string>`（newPath）；`SceneExists(path)`；`LoadAdditive(path)` 返回 Node；`UnloadAdditive(Node)`；`ClearSceneStack()`。
- AutoLoadStart（Scripts/AutoLoadStart.cs）：autoload，依次创建 GameRoot/AudioManager/SceneManager（均 `GetTree().Root.CallDeferred("add_child", ...)`）。
- `DamageService.DeathEvents` 为静态 `EventBus<DeathEvent>`，`DeathEvent{string VictimEntityId, string KillerEntityId}`；`DamageService.Instance.ApplyDamage(IDamageable, DamageInfo)`、`IsDead(IDamageable)`。
- `EntityService.Instance`：`AllInRange(FactionType, Vector2, float)→List<CharacterEntity>`、`FindById(string)`、`Count`。
- `TimeService.Instance.Now`（GameRoot._Process 驱动，游戏内唯一时间权威）。
- StartMenu 开始按钮（Scripts/UI/StartMenu.cs:117-139）当前 `PushSceneAsync("res://Scenes/Lvl1.tscn", 0.5f)`。
- Lvl1.tscn：format=4，无 load_steps；root `Lvl1` Node2D；子节点 Map/DefaultPlayer/Camera2D/WaveSpawner(+4 Marker2D)。
- project.godot 已有 `[input]` 段（move_left 等）；`res://icon.svg` 存在。
- WaveSpawner（Scripts/Scenes/WaveSpawner.cs）：`AllWavesCleared : event Action`、`IsFinished`、`_running` 私有字段（Stop() 将新增）。

---

### Task 1: LevelProgressionData + 波次数据 + Lvl2/Lvl3 场景 + 测试骨架

**Files:**
- Create: `Scripts/Scenes/LevelProgressionData.cs`
- Create: `Data/Levels/Progression.tres`、`Data/Levels/Lvl2Waves.tres`、`Data/Levels/Lvl3Waves.tres`
- Create: `Scenes/Lvl2.tscn`、`Scenes/Lvl3.tscn`
- Create: `Scripts/Test/LevelFlowTest.cs`、`Scenes/LevelFlowTest.tscn`

- [ ] **Step 1: 创建 LevelProgressionData.cs**

```csharp
using Godot;

namespace Scenes
{
    /// <summary>关卡推进配置(LevelManager 消费)</summary>
    [GlobalClass]
    public partial class LevelProgressionData : Resource
    {
        /// <summary>有序关卡场景路径(顺序即通关顺序)</summary>
        [Export] public Godot.Collections.Array<string> LevelPaths { get; set; } = new();

        /// <summary>起始关卡下标(0=正常开局;测试可跳关)</summary>
        [Export] public int StartLevelIndex { get; set; } = 0;
    }
}
```

- [ ] **Step 2: 创建 Progression.tres**

```
[gd_resource type="Resource" script_class="LevelProgressionData" format=3]

[ext_resource type="Script" path="res://Scripts/Scenes/LevelProgressionData.cs" id="1_lpd"]

[resource]
script = ExtResource("1_lpd")
LevelPaths = PackedStringArray("res://Scenes/Lvl1.tscn", "res://Scenes/Lvl2.tscn", "res://Scenes/Lvl3.tscn")
StartLevelIndex = 0
```

- [ ] **Step 3: 创建 Lvl2Waves.tres / Lvl3Waves.tres**（结构同 Lvl1Waves.tres，仅换条目）

`Data/Levels/Lvl2Waves.tres`（4 波：knight×4 → karasu×4 → knight×3 → karasu×3）：

```
[gd_resource type="Resource" script_class="WaveData" format=3]

[ext_resource type="Script" path="res://Scripts/Scenes/WaveData.cs" id="1_wd"]
[ext_resource type="Script" path="res://Scripts/Scenes/WaveEntry.cs" id="2_we"]

[sub_resource type="Resource" id="Wave1"]
script = ExtResource("2_we")
EnemyId = "enemy_knight"
Count = 4
SpawnInterval = 0.8
WaveDelay = 1.0

[sub_resource type="Resource" id="Wave2"]
script = ExtResource("2_we")
EnemyId = "enemy_karasu"
Count = 4
SpawnInterval = 0.7
WaveDelay = 2.0

[sub_resource type="Resource" id="Wave3"]
script = ExtResource("2_we")
EnemyId = "enemy_knight"
Count = 3
SpawnInterval = 0.6
WaveDelay = 2.0

[sub_resource type="Resource" id="Wave4"]
script = ExtResource("2_we")
EnemyId = "enemy_karasu"
Count = 3
SpawnInterval = 0.7
WaveDelay = 2.0

[resource]
script = ExtResource("1_wd")
Waves = [SubResource("Wave1"), SubResource("Wave2"), SubResource("Wave3"), SubResource("Wave4")]
```

`Data/Levels/Lvl3Waves.tres`（3 波占位末关，P5 换 Boss）：

```
[gd_resource type="Resource" script_class="WaveData" format=3]

[ext_resource type="Script" path="res://Scripts/Scenes/WaveData.cs" id="1_wd"]
[ext_resource type="Script" path="res://Scripts/Scenes/WaveEntry.cs" id="2_we"]

[sub_resource type="Resource" id="Wave1"]
script = ExtResource("2_we")
EnemyId = "enemy_karasu"
Count = 5
SpawnInterval = 0.6
WaveDelay = 1.0

[sub_resource type="Resource" id="Wave2"]
script = ExtResource("2_we")
EnemyId = "enemy_knight"
Count = 6
SpawnInterval = 0.5
WaveDelay = 2.0

[sub_resource type="Resource" id="Wave3"]
script = ExtResource("2_we")
EnemyId = "enemy_yamabushi"
Count = 2
SpawnInterval = 1.0
WaveDelay = 2.0

[resource]
script = ExtResource("1_wd")
Waves = [SubResource("Wave1"), SubResource("Wave2"), SubResource("Wave3")]
```

- [ ] **Step 4: 复制 Lvl1.tscn 生成 Lvl2.tscn / Lvl3.tscn**

对每个新文件，基于 `Scenes/Lvl1.tscn` 文本做四处改动（可用 bash 复制后 sed/手工编辑，编辑后用 grep 自检）：

1. 头部 `[gd_scene format=4 uid="uid://cyjbplc35cp7w"]` → 删除 `uid="..."` 属性（避免与 Lvl1 重复 uid，Godot 导入时会补新 uid）。
2. 根节点行 `[node name="Lvl1" type="Node2D"]` → `name="Lvl2"`（Lvl3 同理）。
3. WaveSpawner 的 wavedata 引用行 `path="res://Data/Levels/Lvl1Waves.tres"` → `Lvl2Waves.tres`（Lvl3 同理）；ext_resource id `21_wavedata` 保持不变。
4. 全文删除所有 `unique_id=数字` 属性（sed -E 's/ unique_id=[0-9]+//g'，这些是 4.7 编辑器内部对象 id，跨场景复制会冲突）。

自检：`grep -c "unique_id" Scenes/Lvl2.tscn` 为 0；`grep "Lvl2Waves" Scenes/Lvl2.tscn` 命中 1 处；两个文件能被 headless 加载（Task 1 Step 6 的 smoke 会验证 Lvl2）。

- [ ] **Step 5: 创建测试骨架**

`Scripts/Test/LevelFlowTest.cs`：

```csharp
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using Logs;
using Core;
using Combat;
using Entities;
using Scenes;
using Customization;

namespace Test
{
    /// <summary>
    /// LevelFlowTest:关卡线 headless 自检。
    /// L0 配置;L2 出口门;L1 开局;L3 清波推进;L4 死亡重开;L5 结算统计。
    /// 测试节点 reparent 到根:关卡流程会切换当前场景,测试节点必须比场景存活更久。
    /// 运行:godot --headless res://Scenes/LevelFlowTest.tscn --quit-after 9000。
    /// </summary>
    public partial class LevelFlowTest : Node
    {
        private int _failedCount;

        public override void _Ready()
        {
            CallDeferred(nameof(RunAll));
        }

        private async void RunAll()
        {
            // 脱离当前场景挂到根节点:后续场景切换会释放 CurrentScene
            var parent = GetParent();
            if (parent != null && parent != GetTree().Root)
            {
                parent.RemoveChild(this);
                GetTree().Root.AddChild(this);
            }

            try
            {
                Skills.SkillModules.Bootstrap();
                await L0_ConfigParsing();
            }
            catch (Exception ex)
            {
                _failedCount++;
                Logger2.Error($"LevelFlowTest: unexpected exception - {ex}");
            }
            finally
            {
                await Teardown();
                Logger2.Info(_failedCount == 0 ? "LevelFlowTest: PASS" : $"LevelFlowTest: FAIL ({_failedCount})");
                GetTree().Quit(_failedCount == 0 ? 0 : 1);
            }
        }

        private void Check(string label, bool condition)
        {
            Logger2.Info($"LevelFlowTest: [{(condition ? "PASS" : "FAIL")}] {label}");
            if (!condition) _failedCount++;
        }

        private async Task PhysicsFrames(int count)
        {
            for (int i = 0; i < count; i++)
                await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        }

        private async Task Teardown()
        {
            // 回主菜单:场景切换回收关卡实体,并让 LevelManager 回到 Idle
            if (LevelManager.Instance != null)
                await LevelManager.Instance.BackToMenu();
            for (int i = 0; i < 120 && EntityService.Instance.Count != 0; i++)
                await PhysicsFrames(2);
            if (EntityService.Instance.Count != 0)
            {
                _failedCount++;
                Logger2.Error($"LevelFlowTest: entities remain after teardown, count={EntityService.Instance.Count}");
            }
            GetTree().Paused = false;
            Godot.Engine.TimeScale = 1.0;
            TimeService.Instance.Reset();
        }

        private Task L0_ConfigParsing()
        {
            Logger2.Info("LevelFlowTest: -- section L0 配置解析 --");

            var prog = GD.Load<LevelProgressionData>("res://Data/Levels/Progression.tres");
            Check("L0 Progression 存在", prog != null);
            if (prog == null) return Task.CompletedTask;
            Check("L0 三关路径", prog.LevelPaths.Count == 3
                && prog.LevelPaths[0] == "res://Scenes/Lvl1.tscn"
                && prog.LevelPaths[1] == "res://Scenes/Lvl2.tscn"
                && prog.LevelPaths[2] == "res://Scenes/Lvl3.tscn");
            Check("L0 关卡文件均存在", FileAccess.FileExists("res://Scenes/Lvl1.tscn")
                && FileAccess.FileExists("res://Scenes/Lvl2.tscn")
                && FileAccess.FileExists("res://Scenes/Lvl3.tscn"));
            Check("L0 起始下标", prog.StartLevelIndex == 0);

            var w2 = GD.Load<WaveData>("res://Data/Levels/Lvl2Waves.tres");
            Check("L0 Lvl2Waves 存在", w2 != null);
            if (w2 != null)
                Check("L0 Lvl2 波次", w2.Waves.Count == 4 && w2.Waves[0].EnemyId == "enemy_knight"
                    && w2.Waves[1].EnemyId == "enemy_karasu" && w2.Waves[3].EnemyId == "enemy_karasu");

            var w3 = GD.Load<WaveData>("res://Data/Levels/Lvl3Waves.tres");
            Check("L0 Lvl3Waves 存在", w3 != null);
            if (w3 != null)
                Check("L0 Lvl3 波次", w3.Waves.Count == 3 && w3.Waves[2].EnemyId == "enemy_yamabushi"
                    && w3.Waves[2].Count == 2);
            return Task.CompletedTask;
        }
    }
}
```

`Scenes/LevelFlowTest.tscn`：

```
[gd_scene load_steps=2 format=3]

[ext_resource type="Script" path="res://Scripts/Test/LevelFlowTest.cs" id="1_test"]

[node name="LevelFlowTest" type="Node"]
script = ExtResource("1_test")
```

注意：此时 `LevelManager` 尚不存在（Task 3），`Teardown` 里的 `LevelManager.Instance` 引用会编译失败——先临时把 Teardown 中那两行注释掉（标注 `// Task 3 恢复`），Task 3 Step 1 恢复。

- [ ] **Step 6: 运行验证**

Run: `RUN Scenes/LevelFlowTest.tscn 9000`
预期：L0 各项 PASS，结尾 `LevelFlowTest: PASS`（Teardown 的 BackToMenu 暂缺但实体数为 0，不影响）。
另做一次 Lvl2 冒烟：`"...console.exe" --headless --path . res://Scenes/Lvl2.tscn --quit-after 3000 2>&1 | grep -E "WaveSpawner|ERROR" | tail -10`，预期 `started with 4 waves` + `wave 0 started`，无场景解析 ERROR（验证复制的场景可加载）。

- [ ] **Step 7: Commit**

```bash
git add Scripts/Scenes/LevelProgressionData.cs Data/Levels/Progression.tres Data/Levels/Lvl2Waves.tres Data/Levels/Lvl3Waves.tres Scenes/Lvl2.tscn Scenes/Lvl3.tscn Scripts/Test/LevelFlowTest.cs Scenes/LevelFlowTest.tscn
git commit -m "feat(levels): progression data and lvl2 lvl3 skeletons"
```

---

### Task 2: ExitDoor 出口门 + WaveSpawner.Stop

**Files:**
- Create: `Scripts/Scenes/ExitDoor.cs`、`Scenes/ExitDoor.tscn`
- Modify: `Scripts/Scenes/WaveSpawner.cs`（新增 Stop()）
- Modify: `Scripts/Test/LevelFlowTest.cs`（L2 小节）

- [ ] **Step 1: 创建 ExitDoor.cs**

```csharp
using System;
using Godot;
using Entities;

namespace Scenes
{
    /// <summary>关卡出口:清波后 Unlock,玩家阵营实体进入触发 PlayerEntered(仅一次)</summary>
    public partial class ExitDoor : Area2D
    {
        /// <summary>玩家进入已解锁的出口(由 LevelManager 挂接)</summary>
        public event Action PlayerEntered;

        public bool IsUnlocked { get; private set; }

        private Sprite2D _sprite;
        private bool _entered;

        public override void _Ready()
        {
            Monitoring = false;
            CollisionLayer = 1u;       // bit0 环境
            CollisionMask = 1u << 1;  // bit1 玩家
            _sprite = GetNodeOrNull<Sprite2D>("Sprite2D");
            if (_sprite != null)
                _sprite.Modulate = new Color(0.35f, 0.35f, 0.4f, 0.5f);
            BodyEntered += OnBodyEntered;
        }

        /// <summary>解锁出口(清波后由 LevelManager 调用)</summary>
        public void Unlock()
        {
            if (IsUnlocked) return;
            IsUnlocked = true;
            Monitoring = true;
            if (_sprite != null)
                _sprite.Modulate = new Color(0.4f, 1f, 0.6f, 0.9f);
        }

        private void OnBodyEntered(Node2D body)
        {
            if (!IsUnlocked || _entered) return;
            if (body is CharacterEntity ce && ce.Faction == FactionType.Player)
            {
                _entered = true;
                PlayerEntered?.Invoke();
            }
        }
    }
}
```

- [ ] **Step 2: 创建 ExitDoor.tscn**

```
[gd_scene load_steps=4 format=3]

[ext_resource type="Script" path="res://Scripts/Scenes/ExitDoor.cs" id="1_door"]
[ext_resource type="Texture2D" path="res://icon.svg" id="2_icon"]

[sub_resource type="RectangleShape2D" id="shape_door"]
size = Vector2(40, 64)

[node name="ExitDoor" type="Area2D"]
script = ExtResource("1_door")

[node name="CollisionShape2D" type="CollisionShape2D" parent="."]
shape = SubResource("shape_door")

[node name="Sprite2D" type="Sprite2D" parent="."]
texture = ExtResource("2_icon")
scale = Vector2(0.5, 0.8)
```

- [ ] **Step 3: WaveSpawner 新增 Stop()**（`Reset()` 方法之前）

```csharp
        /// <summary>停止后续生成(已生成敌人不受影响;死亡结算时调用防继续刷怪)</summary>
        public void Stop()
        {
            _running = false;
        }
```

- [ ] **Step 4: LevelFlowTest 追加 L2 小节**（`RunAll` 中 `await L0_ConfigParsing();` 之后加 `await L2_ExitDoor();`）

```csharp
        private async Task L2_ExitDoor()
        {
            Logger2.Info("LevelFlowTest: -- section L2 出口门 --");
            var doorScene = GD.Load<PackedScene>("res://Scenes/ExitDoor.tscn");
            var door = doorScene?.Instantiate<ExitDoor>();
            Check("L2 出口门实例化", door != null);
            if (door == null) return;
            AddChild(door);
            door.Position = new Vector2(-300, 0);
            await PhysicsFrames(2);

            Check("L2 初始锁定", !door.IsUnlocked && !door.Monitoring);

            // 锁定时玩家进入不触发
            var player = PlayerFactory.CreatePlayer(new PlayerConfig
            {
                Id = "L2Player", Name = "L2Player", CollisionRadius = 16,
                Stats = new Dictionary<string, float> { { "max_health", 100f }, { "move_speed", 100f } }
            });
            Check("L2 玩家生成", player != null);
            if (player == null) return;
            AddChild(player);
            player.Position = door.Position;
            await PhysicsFrames(6);
            bool lockedFired = false;
            door.PlayerEntered += () => lockedFired = true;
            await PhysicsFrames(6);
            Check("L2 锁定时进入不触发", !lockedFired);

            door.Unlock();
            await PhysicsFrames(6);
            Check("L2 解锁状态", door.IsUnlocked && door.Monitoring);
            Check("L2 解锁后进入触发", lockedFired);

            player.QueueFree();
            door.QueueFree();
            await PhysicsFrames(2);
        }
```

注：`PlayerFactory.CreatePlayer` 签名与 `PlayerConfig`/`Stats` 字典用法同 `EnemyAITest.cs` 现有用法（A5 小节），如不完全一致以 EnemyAITest 为准适配。玩家站在门口期间 Unlock 后 BodyEntered 需要物理 tick 重新重叠检测——Area2D 对已重叠 body 的 BodyEntered 在 Monitoring 从 false→true 后会重新上报（Godot 4 行为：启用监测时会为当前重叠体补发 entered）。若 6 帧内未触发，加 `door.Position += new Vector2(0.1f, 0)` 触发重新检测，或让玩家小幅移动。以实测为准调整。

- [ ] **Step 5: 运行验证**

先 `dotnet build`，Run: `RUN Scenes/LevelFlowTest.tscn 9000`
预期：L0 + L2 全 PASS，结尾 `LevelFlowTest: PASS`。

- [ ] **Step 6: Commit**

```bash
git add Scripts/Scenes/ExitDoor.cs Scenes/ExitDoor.tscn Scripts/Scenes/WaveSpawner.cs Scripts/Test/LevelFlowTest.cs
git commit -m "feat(levels): exit door with wave-gated unlock and spawner stop"
```

---

### Task 3: LevelManager 状态机与关卡钩子

**Files:**
- Create: `Scripts/Scenes/LevelManager.cs`
- Modify: `Scripts/AutoLoadStart.cs`（SceneManager 块后创建 LevelManager）
- Modify: `Scripts/Test/LevelFlowTest.cs`（恢复 Teardown + L1 小节）

- [ ] **Step 1: 创建 LevelManager.cs**

```csharp
using System;
using System.Threading.Tasks;
using Godot;
using Logs;
using Core;
using Combat;
using Entities;

namespace Scenes
{
    /// <summary>
    /// 关卡推进状态机:StartRun → 逐关(清波→出口解锁→进门)→ 末关胜利 / 玩家死亡 → 结算 → 重开循环。
    /// 常驻根节点(随场景切换存活);关卡内容只经事件钩子挂接,不持有关卡内部逻辑。
    /// 生产侧禁用 GameRoot.Reset(仅测试用);场景切换依赖实体 _ExitTree 自注销。
    /// </summary>
    public partial class LevelManager : Node
    {
        /// <summary>开始菜单场景路径(流程基础设施,非关卡内容)</summary>
        private const string StartMenuPath = "res://Scenes/StartMenu.tscn";

        public static LevelManager Instance { get; private set; }

        [Export] public string ProgressionPath { get; set; } = "res://Data/Levels/Progression.tres";

        /// <summary>切场景淡出时长(测试置 0 加速)</summary>
        [Export] public float TransitionDuration { get; set; } = 0.3f;

        public enum LevelFlowState { Idle, Running, LevelCleared, Victory, Defeat }

        /// <summary>关卡开始(0-based 下标)</summary>
        public event Action<int> LevelStarted;

        /// <summary>本关波次清空(出口解锁)</summary>
        public event Action<int> LevelCleared;

        /// <summary>末关通关(全流程胜利)</summary>
        public event Action RunVictory;

        /// <summary>玩家阵亡</summary>
        public event Action PlayerDefeated;

        public LevelFlowState State { get; private set; } = LevelFlowState.Idle;
        public int CurrentLevelIndex { get; private set; } = -1;
        public int KillCount { get; private set; }
        public double RunStartTime { get; private set; }
        public double RunEndTime { get; private set; }
        public double RunElapsed => RunEndTime - RunStartTime;

        private LevelProgressionData _progression;
        private WaveSpawner _activeSpawner;
        private ExitDoor _activeDoor;
        private string _playerEntityId;
        private readonly Action<DeathEvent> _onDeath;
        private readonly Action<string> _onSceneChanged;

        public LevelManager()
        {
            _onDeath = HandleDeath;
            _onSceneChanged = HandleSceneChanged;
        }

        public override void _Ready()
        {
            if (Instance != null && GodotObject.IsInstanceValid(Instance) && Instance != this)
            {
                QueueFree();
                return;
            }
            Instance = this;
            DamageService.DeathEvents.Subscribe(_onDeath);
            if (SceneManager.Instance != null)
                SceneManager.SceneChanged += _onSceneChanged;
            else
                Logger2.Error("LevelManager: SceneManager missing at startup, scene hooks disabled");
        }

        public override void _ExitTree()
        {
            DamageService.DeathEvents.Unsubscribe(_onDeath);
            if (SceneManager.Instance != null)
                SceneManager.SceneChanged -= _onSceneChanged;
            DetachLevelHooks();
            if (Instance == this) Instance = null;
            base._ExitTree();
        }

        /// <summary>开始新一轮(从 Progression.StartLevelIndex 起)</summary>
        public async Task StartRun()
        {
            LoadProgression();
            if (_progression == null) return;
            CurrentLevelIndex = Mathf.Clamp(_progression.StartLevelIndex, 0, _progression.LevelPaths.Count - 1);
            KillCount = 0;
            RunStartTime = TimeService.Instance.Now;
            RunEndTime = RunStartTime;
            State = LevelFlowState.Running;
            await LoadCurrentLevel();
        }

        /// <summary>重试当前关(死亡重开/结算重试共用)</summary>
        public async Task RestartLevel()
        {
            if (CurrentLevelIndex < 0) return;
            State = LevelFlowState.Running;
            await LoadCurrentLevel();
        }

        /// <summary>返回主菜单并复位流程</summary>
        public async Task BackToMenu()
        {
            DetachLevelHooks();
            State = LevelFlowState.Idle;
            CurrentLevelIndex = -1;
            if (SceneManager.Instance != null)
                await SceneManager.Instance.ChangeSceneAsync(StartMenuPath, TransitionDuration);
        }

        private void LoadProgression()
        {
            if (_progression != null && GodotObject.IsInstanceValid(_progression)) return;
            var res = ResourceLoader.Exists(ProgressionPath)
                ? GD.Load<LevelProgressionData>(ProgressionPath) : null;
            if (res == null || res.LevelPaths.Count == 0)
            {
                Logger2.Error("LevelManager: progression missing or empty - {0}", ProgressionPath);
                return;
            }
            _progression = res;
        }

        private async Task LoadCurrentLevel()
        {
            DetachLevelHooks();
            if (_progression == null || CurrentLevelIndex < 0
                || CurrentLevelIndex >= _progression.LevelPaths.Count) return;
            var path = _progression.LevelPaths[CurrentLevelIndex];
            if (!SceneManager.Instance.SceneExists(path))
            {
                Logger2.Error("LevelManager: level scene missing - {0}", path);
                State = LevelFlowState.Idle;
                return;
            }
            await SceneManager.Instance.ChangeSceneAsync(path, TransitionDuration);
        }

        private void HandleSceneChanged(string path)
        {
            if (State != LevelFlowState.Running) return;
            if (_progression == null || CurrentLevelIndex < 0
                || CurrentLevelIndex >= _progression.LevelPaths.Count) return;
            if (path != _progression.LevelPaths[CurrentLevelIndex]) return;
            // 延迟一帧:等新场景节点 _Ready/实体注册完成
            CallDeferred(nameof(AttachLevelHooks));
        }

        private void AttachLevelHooks()
        {
            if (State != LevelFlowState.Running) return;
            var root = GetTree().CurrentScene;
            if (root == null) return;
            _activeSpawner = FindNodeRecursive<WaveSpawner>(root);
            _activeDoor = FindNodeRecursive<ExitDoor>(root);
            if (_activeSpawner != null)
                _activeSpawner.AllWavesCleared += HandleWavesCleared;
            else
                Logger2.Warn("LevelManager: level {0} has no WaveSpawner", CurrentLevelIndex);
            if (_activeDoor != null)
                _activeDoor.PlayerEntered += HandlePlayerEnteredExit;
            else
                Logger2.Warn("LevelManager: level {0} has no ExitDoor", CurrentLevelIndex);
            ResolvePlayer();
            LevelStarted?.Invoke(CurrentLevelIndex);
        }

        private void DetachLevelHooks()
        {
            if (_activeSpawner != null && GodotObject.IsInstanceValid(_activeSpawner))
                _activeSpawner.AllWavesCleared -= HandleWavesCleared;
            _activeSpawner = null;
            if (_activeDoor != null && GodotObject.IsInstanceValid(_activeDoor))
                _activeDoor.PlayerEntered -= HandlePlayerEnteredExit;
            _activeDoor = null;
            _playerEntityId = null;
        }

        private static T FindNodeRecursive<T>(Node root) where T : Node
        {
            if (root is T match) return match;
            foreach (Node child in root.GetChildren())
            {
                var found = FindNodeRecursive<T>(child);
                if (found != null) return found;
            }
            return null;
        }

        private void ResolvePlayer()
        {
            _playerEntityId = null;
            var players = EntityService.Instance.AllInRange(FactionType.Player, Vector2.Zero, float.MaxValue);
            if (players.Count > 0)
                _playerEntityId = players[0].EntityId;
            else
                Logger2.Warn("LevelManager: no player entity in level {0}", CurrentLevelIndex);
        }

        private void HandleWavesCleared()
        {
            if (State != LevelFlowState.Running) return;
            State = LevelFlowState.LevelCleared;
            if (_activeDoor != null && GodotObject.IsInstanceValid(_activeDoor))
                _activeDoor.Unlock();
            LevelCleared?.Invoke(CurrentLevelIndex);
        }

        private void HandlePlayerEnteredExit()
        {
            if (State != LevelFlowState.LevelCleared) return;
            if (_progression == null || CurrentLevelIndex + 1 >= _progression.LevelPaths.Count)
            {
                RunEndTime = TimeService.Instance.Now;
                State = LevelFlowState.Victory;
                RunVictory?.Invoke();
            }
            else
            {
                CurrentLevelIndex++;
                State = LevelFlowState.Running;
                _ = LoadCurrentLevel();
            }
        }

        private void HandleDeath(DeathEvent e)
        {
            if (State != LevelFlowState.Running && State != LevelFlowState.LevelCleared) return;
            var victim = EntityService.Instance.FindById(e.VictimEntityId);
            if (victim == null) return;
            if (victim.Faction == FactionType.Player)
            {
                RunEndTime = TimeService.Instance.Now;
                State = LevelFlowState.Defeat;
                if (_activeSpawner != null && GodotObject.IsInstanceValid(_activeSpawner))
                    _activeSpawner.Stop();
                PlayerDefeated?.Invoke();
            }
            else if (victim.Faction == FactionType.Enemy)
            {
                KillCount++;
            }
        }
    }
}
```

注：Task 5 会在 `RunVictory?.Invoke()` 与 `PlayerDefeated?.Invoke()` 之后各追加一行 `ShowSettlement(...)`，本任务不加。

- [ ] **Step 2: AutoLoadStart 创建 LevelManager**（SceneManager 创建块之后追加）

```csharp
		// 初始化 LevelManager（关卡推进状态机,常驻根节点）
		if (Scenes.LevelManager.Instance == null)
		{
			var lm = new Scenes.LevelManager();
			lm.Name = "LevelManager";
			GetTree().Root.CallDeferred("add_child", lm);
		}
```

注意缩进用 Tab（该文件现有风格）。

- [ ] **Step 3: LevelFlowTest 恢复 Teardown 并追加 L1 小节**

恢复 Task 1 注释掉的 Teardown 两行：

```csharp
            if (LevelManager.Instance != null)
                await LevelManager.Instance.BackToMenu();
```

`RunAll` 中 `await L2_ExitDoor();` 之后加 `await L1_StartRun();`：

```csharp
        private async Task L1_StartRun()
        {
            Logger2.Info("LevelFlowTest: -- section L1 开局 --");
            var lm = LevelManager.Instance;
            Check("L1 LevelManager 就绪", lm != null);
            if (lm == null) return;
            lm.TransitionDuration = 0f;

            int startedIndex = -1;
            lm.LevelStarted += i => startedIndex = i;
            await lm.StartRun();
            await PhysicsFrames(4);

            Check("L1 开局状态", lm.State == LevelManager.LevelFlowState.Running);
            Check("L1 关卡下标", lm.CurrentLevelIndex == 0);
            Check("L1 场景切换到 Lvl1",
                SceneManager.Instance.GetCurrentScenePath() == "res://Scenes/Lvl1.tscn");
            Check("L1 关卡开始事件", startedIndex == 0);
        }
```

- [ ] **Step 4: 运行验证**

先 `dotnet build`，Run: `RUN Scenes/LevelFlowTest.tscn 9000`
预期：L0/L2/L1 全 PASS。同时回归 `RUN Scenes/EnemyAITest.tscn 3000`（AutoLoadStart 新增 LevelManager 不得破坏既有测试——LevelManager 在 Idle 态对 DeathEvents 应零副作用）。

- [ ] **Step 5: Commit**

```bash
git add Scripts/Scenes/LevelManager.cs Scripts/AutoLoadStart.cs Scripts/Test/LevelFlowTest.cs
git commit -m "feat(levels): level manager state machine with scene hooks"
```

---

### Task 4: ExitDoor 接入三关 + 清波推进链路

**Files:**
- Modify: `Scenes/Lvl1.tscn`、`Scenes/Lvl2.tscn`、`Scenes/Lvl3.tscn`（各加 ExitDoor）
- Modify: `Scripts/Test/LevelFlowTest.cs`（L3 小节）

- [ ] **Step 1: 三个关卡场景追加 ExitDoor**

每个关卡 .tscn 做两处改动：

1. ext_resource 块（`id="21_wavedata"` 行之后）追加：
```
[ext_resource type="PackedScene" path="res://Scenes/ExitDoor.tscn" id="22_exitdoor"]
```
（三个文件 ext_resource id 目前一致，`22_exitdoor` 不与既有任何 id 冲突。）

2. 文件末尾（最后一个 `[node ...]` 之后）追加：
```
[node name="ExitDoor" parent="." instance=ExtResource("22_exitdoor")]
position = Vector2(1760, 540)
```

- [ ] **Step 2: LevelFlowTest 追加 L3 小节**（`await L1_StartRun();` 之后加 `await L3_AdvanceChain();`）

```csharp
        private async Task L3_AdvanceChain()
        {
            Logger2.Info("LevelFlowTest: -- section L3 清波推进 --");
            var lm = LevelManager.Instance;
            var root = GetTree().CurrentScene;
            var spawner = FindRecursive<WaveSpawner>(root);
            Check("L3 找到 WaveSpawner", spawner != null);
            if (spawner == null) return;

            int clearedIndex = -1;
            lm.LevelCleared += i => clearedIndex = i;

            // 清空全部波次:循环杀敌直到 AllWavesCleared
            int safety = 0;
            while (!spawner.IsFinished && safety++ < 600)
            {
                foreach (var e in EntityService.Instance.AllInRange(
                    FactionType.Enemy, Vector2.Zero, float.MaxValue))
                {
                    if (!DamageService.Instance.IsDead(e))
                        DamageService.Instance.ApplyDamage(e, new DamageInfo(99999f, "Physical"));
                }
                await PhysicsFrames(10);
            }
            Check("L3 全波次清空", spawner.IsFinished);
            await PhysicsFrames(6);
            Check("L3 清波事件", clearedIndex == 0);
            Check("L3 出口解锁", lm.State == LevelManager.LevelFlowState.LevelCleared
                && FindRecursive<ExitDoor>(GetTree().CurrentScene)?.IsUnlocked == true);

            // 玩家走进出口 → 推进到 Lvl2
            var players = EntityService.Instance.AllInRange(FactionType.Player, Vector2.Zero, float.MaxValue);
            Check("L3 玩家存在", players.Count > 0);
            if (players.Count == 0) return;
            var door = FindRecursive<ExitDoor>(GetTree().CurrentScene);
            players[0].GlobalPosition = door.GlobalPosition;
            await PhysicsFrames(12);

            Check("L3 推进到 Lvl2", lm.CurrentLevelIndex == 1
                && lm.State == LevelManager.LevelFlowState.Running
                && SceneManager.Instance.GetCurrentScenePath() == "res://Scenes/Lvl2.tscn");
        }

        private static T FindRecursive<T>(Node root) where T : Node
        {
            if (root is T match) return match;
            foreach (Node child in root.GetChildren())
            {
                var found = FindRecursive<T>(child);
                if (found != null) return found;
            }
            return null;
        }
```

注：Lvl1 门前还有最后一波敌人尸体（yamabushi 死亡动画 ~1.5s 延迟销毁，但实体在死亡时即从 `_alive` 移除——WaveSpawner 按 DeathEvent 移除，不依赖节点释放）。若 `L3 出口解锁` 因事件时序失败，在 Unlock 断言前追加 `await PhysicsFrames(6)`。玩家瞬移到门口后 BodyEntered 触发推进 → 场景切换会释放玩家（关卡实体），`players[0]` 引用即刻失效——之后不得再访问该引用。

- [ ] **Step 3: 运行验证**

先 `dotnet build`，Run: `RUN Scenes/LevelFlowTest.tscn 9000`
预期：L0/L2/L1/L3 全 PASS。若超时（9000 帧不够四波+切换），先检查卡点日志再考虑把波次等待循环上限/帧步长调小（如 `await PhysicsFrames(10)` → `6`），不允许改 WaveData 数值来让测试通过。

- [ ] **Step 4: Commit**

```bash
git add Scenes/Lvl1.tscn Scenes/Lvl2.tscn Scenes/Lvl3.tscn Scripts/Test/LevelFlowTest.cs
git commit -m "feat(levels): exit door wired into levels with advance chain test"
```

---

### Task 5: SettlementScreen 结算界面 + 死亡重开

**Files:**
- Create: `Scripts/UI/SettlementScreen.cs`、`Scenes/SettlementScreen.tscn`
- Modify: `Scripts/Scenes/LevelManager.cs`（ShowSettlement/HideSettlement + SettlementActive）
- Modify: `Scripts/Test/LevelFlowTest.cs`（L4/L5 小节）

- [ ] **Step 1: 创建 SettlementScreen.cs**

```csharp
using Godot;
using Logs;
using Scenes;

namespace UI
{
    /// <summary>
    /// 结算界面(死亡/胜利双模式):显示到达关卡/击杀/用时,按钮转发意图给 LevelManager。
    /// 不持有流程逻辑;经 SceneManager.LoadAdditive 挂到根,由 LevelManager 负责卸载。
    /// </summary>
    public partial class SettlementScreen : CanvasLayer
    {
        private Label _titleLabel;
        private Label _statsLabel;
        private Button _primaryButton;
        private Button _menuButton;
        private bool _victory;

        public override void _Ready()
        {
            Layer = 64;
            BuildUi();
        }

        private void BuildUi()
        {
            var overlay = new Control();
            overlay.SetAnchorsPreset((int)Control.LayoutPreset.FullRect);

            var dim = new ColorRect
            {
                Color = new Color(0, 0, 0, 0.65f)
            };
            dim.SetAnchorsPreset((int)Control.LayoutPreset.FullRect);

            var center = new CenterContainer();
            center.SetAnchorsPreset((int)Control.LayoutPreset.FullRect);

            var box = new VBoxContainer
            {
                ThemeOverrideConstantsSeperation = 24
            };

            _titleLabel = new Label
            {
                Text = "阵亡",
                HorizontalAlignment = HorizontalAlignment.Center
            };
            _titleLabel.AddThemeFontSizeOverride("font_size", 48);

            _statsLabel = new Label
            {
                Text = "",
                HorizontalAlignment = HorizontalAlignment.Center
            };
            _statsLabel.AddThemeFontSizeOverride("font_size", 22);

            var buttons = new HBoxContainer
            {
                Alignment = BoxContainer.AlignmentMode.Center,
                ThemeOverrideConstantsSeperation = 16
            };
            _primaryButton = new Button { Text = "重试本关", CustomMinimumSize = new Vector2(160, 48) };
            _menuButton = new Button { Text = "返回主菜单", CustomMinimumSize = new Vector2(160, 48) };
            _primaryButton.Pressed += OnPrimaryPressed;
            _menuButton.Pressed += OnMenuPressed;

            buttons.AddChild(_primaryButton);
            buttons.AddChild(_menuButton);
            box.AddChild(_titleLabel);
            box.AddChild(_statsLabel);
            box.AddChild(buttons);
            center.AddChild(box);
            overlay.AddChild(dim);
            overlay.AddChild(center);
            AddChild(overlay);
        }

        /// <summary>设置结算模式并刷新统计(数据全部读 LevelManager)</summary>
        public void SetMode(bool victory)
        {
            _victory = victory;
            _titleLabel.Text = victory ? "通关" : "阵亡";
            _primaryButton.Text = victory ? "再来一轮" : "重试本关";

            var lm = LevelManager.Instance;
            int levelReached = lm != null ? lm.CurrentLevelIndex + 1 : 0;
            int kills = lm?.KillCount ?? 0;
            var elapsed = System.TimeSpan.FromSeconds(lm?.RunElapsed ?? 0);
            _statsLabel.Text = $"到达关卡 {levelReached}    击杀 {kills}    用时 {elapsed.Minutes:00}:{elapsed.Seconds:00}";
        }

        private void OnPrimaryPressed()
        {
            var lm = LevelManager.Instance;
            if (lm == null)
            {
                Logger2.Error("SettlementScreen: LevelManager missing, primary button ignored");
                return;
            }
            if (_victory)
                _ = lm.StartRun();
            else
                _ = lm.RestartLevel();
        }

        private void OnMenuPressed()
        {
            var lm = LevelManager.Instance;
            if (lm == null) return;
            _ = lm.BackToMenu();
        }
    }
}
```

注：`ThemeOverrideConstantsSeperation` 是 Godot 4 的历史拼写（非 Separation），按此拼写写；若编译报错改用 `box.AddThemeConstantOverride("separation", 24)` 等价写法。

- [ ] **Step 2: 创建 SettlementScreen.tscn**

```
[gd_scene load_steps=2 format=3]

[ext_resource type="Script" path="res://Scripts/UI/SettlementScreen.cs" id="1_settle"]

[node name="SettlementScreen" type="CanvasLayer"]
script = ExtResource("1_settle")
```

- [ ] **Step 3: LevelManager 追加结算显示**

字段区（`_playerEntityId` 之后）追加：

```csharp
        private Node _settlementScreen;
```

属性区（`RunElapsed` 之后）追加：

```csharp
        /// <summary>结算界面当前是否显示(测试观测点)</summary>
        public bool SettlementActive =>
            _settlementScreen != null && GodotObject.IsInstanceValid(_settlementScreen);
```

方法区追加（`BackToMenu` 之前）：

```csharp
        private void ShowSettlement(bool victory)
        {
            if (SettlementActive) return;
            var sm = SceneManager.Instance;
            if (sm == null) return;
            _settlementScreen = sm.LoadAdditive("res://Scenes/SettlementScreen.tscn");
            if (_settlementScreen is UI.SettlementScreen screen)
                screen.SetMode(victory);
            else
            {
                Logger2.Error("LevelManager: settlement scene failed to load");
                _settlementScreen = null;
            }
        }

        private void HideSettlement()
        {
            if (_settlementScreen == null) return;
            if (GodotObject.IsInstanceValid(_settlementScreen))
                SceneManager.Instance?.UnloadAdditive(_settlementScreen);
            _settlementScreen = null;
        }
```

调用点（各一行）：
- `HandlePlayerEnteredExit` 中 `RunVictory?.Invoke();` 之后：`ShowSettlement(true);`
- `HandleDeath` 中 `PlayerDefeated?.Invoke();` 之后：`ShowSettlement(false);`
- `StartRun()` 开头（`LoadProgression()` 之前）：`HideSettlement();`
- `RestartLevel()` 开头：`HideSettlement();`
- `BackToMenu()` 开头：`HideSettlement();`

注意：`UnloadAdditive` 若内部立即 `Free()`（而非 `QueueFree()`）会在按钮回调执行中释放自身——读 `Scripts/Scenes/SceneManager.cs` 的 `UnloadAdditive` 实现，若是立即释放改为 `QueueFree`（或确认其已延迟）。按钮回调触发 `RestartLevel → HideSettlement → UnloadAdditive` 链路必须安全。

- [ ] **Step 4: LevelFlowTest 追加 L4/L5 小节**（`await L3_AdvanceChain();` 之后加 `await L4_DeathRestart();` 与 `await L5_Stats();`）

```csharp
        private async Task L4_DeathRestart()
        {
            Logger2.Info("LevelFlowTest: -- section L4 死亡重开 --");
            var lm = LevelManager.Instance;
            Check("L4 前置在 Lvl2", SceneManager.Instance.GetCurrentScenePath() == "res://Scenes/Lvl2.tscn");

            bool defeated = false;
            lm.PlayerDefeated += () => defeated = true;

            var players = EntityService.Instance.AllInRange(FactionType.Player, Vector2.Zero, float.MaxValue);
            Check("L4 玩家存在", players.Count > 0);
            if (players.Count == 0) return;
            DamageService.Instance.ApplyDamage(players[0], new DamageInfo(99999f, "Physical"));
            await PhysicsFrames(6);

            Check("L4 死亡事件", defeated);
            Check("L4 失败态", lm.State == LevelManager.LevelFlowState.Defeat);
            Check("L4 结算显示", lm.SettlementActive);

            await lm.RestartLevel();
            await PhysicsFrames(4);
            Check("L4 重试回到 Lvl2", lm.State == LevelManager.LevelFlowState.Running
                && SceneManager.Instance.GetCurrentScenePath() == "res://Scenes/Lvl2.tscn");
            Check("L4 结算关闭", !lm.SettlementActive);
        }

        private Task L5_Stats()
        {
            Logger2.Info("LevelFlowTest: -- section L5 结算统计 --");
            var lm = LevelManager.Instance;
            Check("L5 击杀数累计", lm.KillCount > 0);
            Check("L5 用时累计", lm.RunElapsed > 0);
            Check("L5 关卡下标", lm.CurrentLevelIndex == 1);
            return Task.CompletedTask;
        }
```

注：L4 击杀玩家后 Lvl2 的敌人仍存活，RestartLevel 场景切换会回收它们；Teardown 的 BackToMenu 兜底。

- [ ] **Step 5: 运行验证**

先 `dotnet build`，Run: `RUN Scenes/LevelFlowTest.tscn 9000`
预期：L0/L2/L1/L3/L4/L5 全 PASS。

- [ ] **Step 6: Commit**

```bash
git add Scripts/UI/SettlementScreen.cs Scenes/SettlementScreen.tscn Scripts/Scenes/LevelManager.cs Scripts/Test/LevelFlowTest.cs
git commit -m "feat(levels): settlement screen with death victory modes"
```

---

### Task 6: StartMenu 接入 StartRun + 生产冒烟

**Files:**
- Modify: `Scripts/UI/StartMenu.cs`（开始按钮改调 LevelManager）
- Modify: `Scripts/Test/LevelFlowTest.cs`（可选冒烟小节，见 Step 2）

- [ ] **Step 1: 改写 StartMenu.OnStartButtonPressed**（Scripts/UI/StartMenu.cs:117-139，整体替换方法体）

```csharp
        /// <summary>开始游戏:交给 LevelManager 从进度数据第 0 关开始</summary>
        private async void OnStartButtonPressed()
        {
            try
            {
                if (Scenes.LevelManager.Instance == null)
                {
                    Logger2.Error("StartMenu: LevelManager missing, cannot start run");
                    return;
                }
                await Scenes.LevelManager.Instance.StartRun();
            }
            catch (Exception ex)
            {
                Logger2.Error($"StartMenu: start run exception - {ex.Message}");
            }
        }
```

同时删除类顶部不再使用的 `LEVEL1_SCENE` 常量（若仍有其他引用则保留）。

- [ ] **Step 2: 生产冒烟**（不新增测试小节，直接跑）

1. 先 `dotnet build`。
2. Run: `RUN Scenes/StartMenuTest.tscn 3000` —— 既有测试必须仍 PASS（按钮 handler 改动不得破坏其接线断言；若 StartMenuTest 断言了旧的 PushSceneAsync 行为，按测试意图改为断言 LevelManager 被调用/状态变化，并在报告中说明）。
3. Lvl1 直跑冒烟：`"...console.exe" --headless --path . res://Scenes/Lvl1.tscn --quit-after 3000 2>&1 | grep -E "WaveSpawner|LevelManager|ERROR" | tail -15`。预期：`WaveSpawner: started with 4 waves` + `wave 0 started`；`LevelManager: no ExitDoor` 之类 Warn 不应出现（ExitDoor 已在 Task 4 接入）。LevelManager 处于 Idle（无 StartRun）不产生流程日志，正常。

- [ ] **Step 3: Commit**

```bash
git add Scripts/UI/StartMenu.cs Scripts/Test/StartMenuTest.cs
git commit -m "feat(menu): start button drives level manager run"
```

（StartMenuTest.cs 仅在实际改动时加入。）

---

### Task 7: 遗留噪音修复 + 规则文档 + 全量回归

**Files:**
- Modify: `project.godot`（[input] 段补 jump）
- Modify: `Scripts/Scenes/SceneManager.cs`（CleanupResources 时序）
- Modify: `.lingma/rules/godot_dev.md`（关卡流约定）
- Modify: `docs/superpowers/specs/2026-10-23-beta-vertical-slice-roadmap.md`（P2 → 已完成）

- [ ] **Step 1: project.godot 补 jump 动作**（`[input]` 段内、`move_down` 条目之后追加，空绑定消除每帧报错；实际按键绑定属 P4）

```
jump={
"deadzone": 0.2,
"events": []
}
```

先 grep 报错来源确认动作名：`grep -rn "\"jump\"\|IsActionPressed(\"jump\")\|IsActionJustPressed(\"jump\")" Scripts/`——若实际缺失的是 `run`/`dash` 等其他动作，一并补空条目（roadmap 已登记这些噪音）。

- [ ] **Step 2: 修 SceneManager remove_child 时序警告**（`_ExitTree` → `CleanupResources`，约 123-147 行）

先读该段代码。当前为 `GetParent().RemoveChild(_transitionNode)` 后 `QueueFree()`。改为延迟释放，消除退出期移除子节点的时序警告：

```csharp
            if (_transitionNode != null && GodotObject.IsInstanceValid(_transitionNode))
            {
                _transitionNode.QueueFree(); // QueueFree 帧末释放并自动脱离父节点,避免 _ExitTree 中同步 RemoveChild
                _transitionNode = null;
            }
```

以实际代码结构适配（保留该方法内其他清理逻辑）。验证：跑 `RUN Scenes/StartMenuTest.tscn 3000`，日志不再出现 remove_child 相关 ERROR/WARNING；场景切换功能回归靠 LevelFlowTest 全链路保证。

- [ ] **Step 3: 规则文档追加关卡流约定**（`.lingma/rules/godot_dev.md` 碰撞层约定章节之后）

```markdown
## 关卡流约定（P2 关卡线起）
- 关卡推进走 LevelManager（手动单例,AutoLoadStart 常驻根节点）：Idle/Running/LevelCleared/Victory/Defeat 状态机。
- 关卡序列数据驱动：Data/Levels/Progression.tres（LevelPaths 有序 + StartLevelIndex），代码零关卡硬编码。
- 关卡内容只经事件钩子挂接：WaveSpawner.AllWavesCleared → ExitDoor.Unlock → 玩家进入 → 推进/胜利。
- 结算界面走 SceneManager.LoadAdditive 挂根 CanvasLayer,由 LevelManager 负责显示/卸载,UI 不持有流程逻辑。
- 生产侧禁止调用 GameRoot.Reset（仅测试用）；场景切换依赖实体 _ExitTree 自注销,LevelManager 切关前先 DetachLevelHooks。
- 玩家死亡即整局失败（Defeat）：WaveSpawner.Stop 止刷,结算后 RestartLevel 重载当前关。
```

- [ ] **Step 4: 全量回归**（先 `dotnet build`）

依次 RUN（全部预期结尾 PASS、退出码 0）：
`Scenes/FoundationTest.tscn 3000`、`Scenes/SkillCoreTest.tscn 3000`、`Scenes/ConfigLoaderTest.tscn 3000`、`Scenes/StartMenuTest.tscn 3000`、`Scenes/CombatLoopTest.tscn 3000`、`Scenes/EnemyAITest.tscn 3000`、`Scenes/LevelFlowTest.tscn 9000`。

同时确认两笔噪音已消失：上述运行输出中不再有 `jump` 动作报错与 remove_child 时序警告（用完整输出而非 grep 过滤输出各看一次）。

- [ ] **Step 5: 更新路线图**（`docs/superpowers/specs/2026-10-23-beta-vertical-slice-roadmap.md`）

进度表 P2 行改：`| P2 关卡线 | 已完成 | spec: 2026-10-23-p2-level-line-design.md；LevelManager/ExitDoor/结算/3 关骨架,LevelFlowTest 全绿 |`（P2-P8 行相应拆分）。

- [ ] **Step 6: Commit**

```bash
git add project.godot Scripts/Scenes/SceneManager.cs .lingma/rules/godot_dev.md docs/superpowers/specs/2026-10-23-beta-vertical-slice-roadmap.md
git commit -m "fix(scenes): silence input map and teardown noise with level flow conventions"
```

---

## 完成标准（对照 spec 验收）

1. `LevelFlowTest` L0-L5 全绿；既有 6 个测试场景全绿。
2. 两笔遗留噪音消失（jump 报错、remove_child 警告）。
3. 关卡序列/波次/结算统计全数据驱动或服务时钟，代码零关卡内容硬编码。
4. 编辑器手动验收（用户执行）：菜单开始 → 3 关连打 → 胜利结算；中途死亡 → 死亡结算 → 重试/返回菜单。记录异常回修。
5. 路线图进度表 P2 → 已完成。
