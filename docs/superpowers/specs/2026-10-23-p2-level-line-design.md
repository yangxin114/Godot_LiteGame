# P2 关卡线 · 设计文档

> 历史实现说明：下文的死亡重试本关及相应测试记录旧版行为。后续设计采用[归魂回营、整局重开与局外解锁](../../../Game_Design/04_元系统/营地与局外成长.md)。退出续玩仅适用于尚未结束的远征。

日期：2026-10-23
上游：`2026-10-23-beta-vertical-slice-roadmap.md`（P2 条目）
状态：按用户常设授权，按推荐方案执行

## 1. 目标

打通「开始菜单 → Lvl1 → Lvl2 → Lvl3（清波推图）→ 死亡/胜利结算 → 重开循环」的完整关卡流程，编辑器内全程无需手动干预（Debug 节点/Godot 手工操作除外）。

## 2. 范围与非目标

**范围**：LevelManager（关卡推进状态机）、出口门 ExitDoor（波次清空解锁）、3 关骨架（Lvl1 复用现有 + Lvl2/Lvl3 骨架与波次数据）、死亡结算界面、胜利结算界面、重开循环（重试本关/返回主菜单）、进度数据资源（关卡序列）、两笔遗留噪音修复（InputMap `jump`、SceneManager remove_child 时序）。

**非目标**：Boss 实体与阶段（P5）、成长/经验（P3）、HUD（P4）、存档（P6，本阶段重开不跨会话）、美术打磨（P7）、数值调参（P8）。Lvl3 波次为占位（精英为主），P5/P8 再换成 Boss 战。

## 3. 现状基线（已确认）

- 主场景 StartMenu → `SceneManager.Instance.PushSceneAsync("res://Scenes/Lvl1.tscn")`（StartMenu.cs:129）。
- SceneManager 为手动单例 Node，由 AutoLoadStart 创建（非 autoload）；切场景走 `GetTree().ChangeSceneToFile`。
- GameRoot 由 AutoLoadStart 代码创建，`Reset()` 仅测试调用；场景切换依赖实体 `_ExitTree` 自注销。
- Player.OnDeath 只 `SetState("Dead")`，无游戏结束处理；DeadState 留有 TODO。
- WaveSpawner 暴露 `WaveStarted/WaveCleared/AllWavesCleared` 事件与 `IsFinished`；生产侧零订阅。
- 无任何 LevelManager/出口/传送门/结算 UI；Lvl2/Lvl3 不存在。
- 遗留噪音：InputMap 缺 `jump` 每帧报错；SceneManager `_ExitTree` remove_child 时序警告。

## 4. 架构：LevelManager 推进状态机

### 4.1 形态

`Scripts/Scenes/LevelManager.cs : Node`，手动单例（`Instance`），由 AutoLoadStart 在 SceneManager 之后创建（挂在根下，随场景切换存活）。与 SceneManager 同构，不引入新范式。

### 4.2 状态机

```
Idle → Running → (LevelCleared → Advance → Running | PlayerDead → Settling)
Running 末关 LevelCleared → Settling(胜利)
Settling → RestartLevel(回到 Running 同关) | BackToMenu(→ Idle)
```

- `StartRun()`：从进度数据第 0 关开始（StartMenu 开始游戏改调此方法）。
- `RestartLevel()`：重载当前关（死亡重开、结算重试共用）。
- `BackToMenu()`：回到 StartMenu 并清空推进状态。

### 4.3 关卡生命周期钩子

LevelManager 不直接参与关卡内部，仅通过事件接线（每次关卡场景加载完成后）：

1. 订阅 `SceneManager.SceneChanged` → 新场景若含 WaveSpawner，挂接其 `AllWavesCleared`。
2. `AllWavesCleared` → 解锁本关 ExitDoor（Area2D 激活 + 视觉提示）。
3. 玩家触碰解锁的 ExitDoor → `AdvanceLevel()`：非末关切下一关；末关进胜利结算。
4. 订阅 `DamageService.DeathEvents`：受害者为玩家（Player 阵营实体）→ 死亡结算。

玩家引用解析：关卡加载后经 `EntityService` 按 `FactionType.Player` 查询（既有 API），缓存 EntityId 供死亡判定；查询不到视为异常关（无玩家）记日志。

### 4.4 关卡序列数据

`Data/Levels/Progression.tres`（`LevelProgressionData : Resource`，[GlobalClass]）：

- `Godot.Collections.Array<string> LevelPaths` — 有序关卡场景路径（Lvl1/Lvl2/Lvl3）。
- `int StartLevelIndex`（默认 0，测试可跳关）。

代码零关卡硬编码：LevelManager 只认数据。

## 5. ExitDoor 出口门

`Scripts/Scenes/ExitDoor.cs : Area2D` + `Scenes/ExitDoor.tscn`（占位视觉：色块 Sprite/颜色调制）。

- 初始锁定（monitoring 关、暗色）；`Unlock()` 后亮起并启用监测。
- `body_entered`（或 area）判定玩家阵营实体进入 → 发 `PlayerEntered` 事件（`event Action`）由 LevelManager 挂接。
- 每关场景摆一个（各关卡 .tscn 内静态放置，位置数据在场景里）。
- 碰撞层：环境位（bit0）+ 监测玩家位（mask bit1）。

## 6. 关卡骨架与波次数据

- `Data/Levels/Lvl2Waves.tres`：knight×4 → karasu×4 → knight+karasu 混合两波（条目逐敌种）→ yamabushi×1。占位难度曲线。
- `Data/Levels/Lvl3Waves.tres`：karasu×5 → knight×6 → yamabushi×2（占位末关，P5 换 Boss）。
- `Scenes/Lvl2.tscn`、`Scenes/Lvl3.tscn`：复制 Lvl1 结构（同地图占位、DefaultPlayer、Camera2D、WaveSpawner 换 Data、ExitDoor）。用文本复制 + 改 WaveSpawner Data 路径与 ExitDoor 引用，不新建地图。

## 7. 结算界面

`Scripts/UI/SettlementScreen.cs : CanvasLayer` + `Scenes/SettlementScreen.tscn`（Control 全屏半透明遮罩 + 标题 + 统计行 + 两按钮）。

- 一个场景双模式：死亡（「阵亡」/重试本关、返回主菜单）/ 胜利（「通关」/再来一轮(=StartRun 从第 1 关)、返回主菜单）。
- 统计行（本期三项，全部来自服务时钟/事件计数）：到达关卡序号、本局击杀数、本局用时（TimeService.Now - 局开始时刻）。
- 击杀数：LevelManager 订阅 DeathEvents 累计敌方阵营受害者。
- 按钮 → LevelManager.RestartLevel / StartRun / BackToMenu。UI 不持有流程逻辑，只转发意图。
- 场景内不存在 CanvasLayer 先例；SettlementScreen 自带 CanvasLayer 挂在关卡场景之上（`LoadAdditive` 或 ChangeScene 前注入根下——采用 SceneManager 现有 additive API，避免另起炉灶）。

## 8. 遗留噪音修复（本期两笔）

1. **InputMap `jump`**：project.godot `[input]` 补 `jump` 动作（空绑定即可消除每帧报错；按键绑定属 P4 按键绑定范围）。
2. **SceneManager remove_child 时序**：`_ExitTree → CleanupResources` 的 `RemoveChild(_transitionNode)` 改为 `CallDeferred` 或先 `RemoveChild` 后延迟 `QueueFree`，消除卸载警告。改动最小化，不动切场景主链路。

## 9. 关键风险与对策

| 风险 | 对策 |
|---|---|
| 场景切换时实体/订阅残留 | 不调用 GameRoot.Reset（仅测试用）；依赖既有 `_ExitTree` 自注销链；LevelManager 自身订阅用 (场景级钩子 + DeathEvents 全局) 成对反订阅，RestartLevel 前先解绑旧关钩子 |
| 玩家死亡后敌人继续刷/结算被冲掉 | 死亡结算时通知 WaveSpawner 停波（新增 `Stop()`：_running=false，已生成敌人由场景切换回收） |
| headless 测试切场景不稳定 | 淡出时长参数化（SceneManager 已支持），测试传 0；结算与推进的纯逻辑先单测，再做全链路冒烟 |
| ExitDoor 在无波次关卡（未来 Boss 关）误锁 | 解锁由 AllWavesCleared 事件驱动，无 WaveSpawner 的关卡设计为直接解锁（P5 再定） |

## 10. 测试计划（headless 自检，沿用 RUN 命令模式）

`Scripts/Test/LevelFlowTest.cs` + `Scenes/LevelFlowTest.tscn`：

- L0：Progression.tres 解析（3 关路径有效、StartLevelIndex）。
- L1：LevelManager 状态机纯逻辑（StartRun→Running→Advance→末关→胜利态；Restart/BackToMenu 复位）——不切真场景，用注入的假关卡路径表驱动。
- L2：ExitDoor 锁定/解锁/玩家进入事件（Area2D 手动构造触发）。
- L3：真实 Lvl1 全链路：加载→全灭波次（DamageService 直杀）→ExitDoor 解锁→模拟玩家进入→推进到 Lvl2 场景加载成功。
- L4：玩家死亡→死亡结算触发；重试→当前关重载。
- L5：结算统计（击杀数/用时/关卡序号）数值正确。
- 全量回归：既有 6 场景 + EnemyAITest + LevelFlowTest 全绿。

## 11. 验收标准

1. 编辑器运行主场景：菜单开始 → 连通 3 关（波清→门亮→进门）→ 末关清空出胜利结算；中途死亡出死亡结算；重试/返回菜单均可达且状态正确。
2. LevelFlowTest L0-L5 全绿；既有 7 个测试场景全绿。
3. 两笔遗留噪音消除（jump 报错、remove_child 警告不再出现在日志）。
4. 关卡序列/波次全数据驱动，代码零关卡硬编码。
5. 完成后更新路线图进度表（P2 → 已完成）。
