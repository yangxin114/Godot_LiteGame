# StartMenu 完善实施计划

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.
> 注:按用户既定要求,本计划只含契约、步骤与验证命令,不含完整实现代码。

**Goal:** 将主场景 StartMenu 完善为「开始游戏/设置/退出」三项菜单 + 可持久化设置面板,视觉为「暗夜玻璃 · 月青荧光」。

**Architecture:** tscn 静态结构 + StyleBoxFlat 内嵌样式(方案 A);新增静态设置服务 GameSettings(ConfigFile,user://settings.cfg);重写 StartMenu.cs 接线交互;新增 headless 测试场景验证。

**Tech Stack:** Godot 4.6 API 兼容(C#/.NET 8),DotGothic16 字体,Logger2 日志,SceneManager 场景切换,AudioServer/DisplayServer。

**环境约束(重要):**
- 工作目录 = 主仓库 `C:\Users\Lewis\Desktop\GameDev\GamePrjs\Godot_LiteGame`(dev 分支,**不创建 worktree**,直接工作;工作区含用户未提交文件:Test.csproj 4.7.2、project.godot、Test.csproj.old、.qoder/、.superpowers/ — **一律不碰、不提交**)
- 本计划**不做任何 git 提交**;完成后给出建议提交文件清单,由用户决定
- 不修改 project.godot、Input Map;不动 GameLoad/SceneManager/AudioManager
- Godot 可执行:`C:/Users/Lewis/Desktop/GameDev/GameTools/Godot_v4.7.2-stable_mono_win64/Godot_v4.7.2-stable_mono_win64_console.exe`
- 只能 scene-run headless(`--headless --path . res://Scenes/X.tscn --quit-after N`),禁止 `--import`
- 测试约定:Logger2 打 `[PASS]/[FAIL]` 标签,成功 `Quit(0)` 失败 `Quit(1)`,退出码 0 且无 FAIL 才算通过;`--quit-after` 只是超时兜底
- 中文注释、英文日志;类型注解齐全;`_ExitTree` 解除订阅

## 文件清单

| 文件 | 动作 | 职责 |
|---|---|---|
| `Scripts/UI/GameSettings.cs` | 新建 | 静态设置服务:默认值、Load/Save(路径可注入)、损坏回退 |
| `Scripts/UI/StartMenu.cs` | 重写 | 菜单/设置面板交互、焦点管理、ESC、设置应用与保存 |
| `Scenes/StartMenu.tscn` | 重构 | 月青风格场景树:标题、三按钮、设置面板,StyleBoxFlat 内嵌 |
| `Scripts/Test/StartMenuTest.cs` | 新建 | headless 测试:设置往返、面板交互、音量应用、清理 |
| `Scenes/StartMenuTest.tscn` | 新建 | 测试场景包装(仿 FoundationTest.tscn 结构) |

## 关键契约(各任务共用,保持一致)

### GameSettings 接口

```
public static class GameSettings
  常量: DefaultConfigPath = "user://settings.cfg"
  Resolutions: (int Width, int Height)[] = [(1920,1080), (1600,900), (1280,720)]
  属性: float MasterVolume(默认 1.0f)、bool Fullscreen(默认 true)、int ResolutionIndex(默认 0)
  方法: void ApplyDefaults()               // 三属性回默认
        void Load(string path = DefaultConfigPath)
        void Save(string path = DefaultConfigPath)
  ConfigFile 键: "audio/master_volume"(float)、"display/fullscreen"(bool)、"display/resolution_index"(int)
```

- Load:文件不存在/`Load` 返回 Error → ApplyDefaults + Warn;单键类型不符 → 该键默认 + Warn,不影响其他键;异常捕获同上。
- Save:先 `ApplyDefaults` 写入再逐键覆盖?——否:直接写当前三属性;写失败 Warn。
- 类型校验:按节.键取值后检查 Variant 类型,不符回退默认。

### StartMenu.cs 职责(重写后)

- `_Ready`:取全部节点(任一缺失 → Logger2.Error + return,沿用现有模式);`GameSettings.Load()`;应用音量与窗口设置(见下);接线信号;设置面板初始隐藏;`StartBtn.GrabFocus()`。
- 信号:Start/Settings/Exit 按钮 `Pressed`;滑块 `ValueChanged`;全屏 `Toggled`;分辨率 `ItemSelected`;返回按钮 `Pressed`。
- 音量映射:`v <= 0.001f → -60dB`,否则 `Mathf.LinearToDb(v)` 并 `Mathf.Clamp(-60, 0)`,经 `AudioServer.GetBusIndex("Master")` + `SetBusVolumeDb` 应用;Label 显示 `(int)(v*100) + "%"`。
- 全屏:`DisplayServer.WindowSetMode(Fullscreen/Windowed)`;窗口模式下按 `Resolutions[ResolutionIndex]` 调 `WindowSetSize`。
- headless 防护:`DisplayServer.GetName() == "headless"` 时跳过一切窗口 API 调用,只改 GameSettings 值。
- 面板开:`SettingsPanel.Visible=true`、菜单三按钮 `Disabled=true`、`BackBtn.GrabFocus()`;面板关:反向操作、焦点回 `SettingsBtn`。
- `_UnhandledInput`:ui_cancel 按下且面板可见 → 关面板并 `SetInputAsHandled()`;面板不可见时不消费(防误退)。
- 任一设置变更:改属性 → 应用 → `GameSettings.Save()`。
- `_ExitTree`:解除全部订阅,Error 日志。
- Start/Exit 行为沿用:Start → `SceneManager.PushSceneAsync("res://Scenes/Lvl1.tscn", 0.5f)`;Exit → `GetTree().Quit()`。

### StartMenu.tscn 目标结构与样式(方向 C)

```
Control(根,全屏,挂 StartMenu.cs)
├─ TextureRect  main_bg.png(保持现有:anchors 全屏、expand_mode=1)
├─ TitleLabel(Label)  顶部居中;"女 巫 传 承"
│   LabelSettings: DotGothic16, size≈140, color #a8f0ff,
│   outline_size≈8, outline_color≈#0e2230, shadow_size≈20, shadow_color≈rgba(80,184,216,0.55)
├─ MenuButtons(VBoxContainer)  锚右下、垂直排列、separation≈16
│  ├─ StartBtn    "开始游戏"
│  ├─ SettingsBtn "设置"
│  └─ ExitBtn     "退出游戏"
│   各按钮: custom_minimum_size(220,56)、focus_mode=All、字体 DotGothic16 size≈32
└─ SettingsPanel(PanelContainer)  锚居中,Visible=false,min_size≈(440,0)
   StyleBoxFlat: bg rgba(10,18,32,0.92), border #3f7f92, corner≈12, 内边距≈24
   └─ VBoxContainer(separation≈14)
      ├─ Label "设 置"(月青,size≈40,居中)
      ├─ HBox: Label "主音量" + HSlider(min=0,max=1,step=0.01,min_size(240,0)) + Label "100%"
      ├─ CheckButton "全屏"
      ├─ HBox: Label "分辨率" + OptionButton(三项:1920×1080/1600×900/1280×720)
      └─ BackBtn "返回"
```

按钮 StyleBoxFlat 状态(三按钮与 BackBtn 共用同一组子资源引用):
- normal: bg rgba(18,28,44,0.85), border #3f7f92(2px), corner≈8, 文字 #cfeef7
- hover/focus: bg rgba(26,40,60,0.9), border #7fd4e8, 文字 #eafcff
- pressed: bg rgba(38,56,80,0.95), border #7fd4e8
- 焦点可见样式与 hover 一致(保证键盘导航可见)

### StartMenuTest 契约(新建)

场景:`Node2D` 根挂脚本(仿 FoundationTest.tscn:无手写 UID 的 ext_resource)。脚本 `async void _Ready`,沿用 `Check(label, cond)` + 失败计数 + 最后 `Quit(failed?1:0)` + PASS/FAIL 汇总;`finally` 清理。

小节:
1. **GameSettings 往返**:临时路径 `user://tests/start-menu/<GUID>.cfg`;ApplyDefaults → 写非默认值 → Load → 断言三值一致;再写损坏文本文件 → Load → 断言回默认且不抛异常;删除临时文件与目录。
2. **场景结构**:加载 `res://Scenes/StartMenu.tscn` 实例化加入树 → 断言三按钮/标题/面板存在、面板初始隐藏、StartBtn 持有焦点;测试前记录 Master 总线当前音量,结束时恢复。
3. **面板交互**:EmitSignal SettingsBtn.Pressed → 面板可见、菜单按钮 Disabled、焦点在 BackBtn;EmitSignal BackBtn.Pressed → 面板隐藏、菜单恢复、焦点回 SettingsBtn。
4. **音量应用**:滑块 Value 置 0.5(触发 ValueChanged)→ 断言 Master 总线分贝 ≈ `LinearToDb(0.5)`(容差 0.1);置 0 → 断言 -60dB;GameSettings.MasterVolume 已持久化(Load 临时路径验证)。
5. **清理**:QueueFree 菜单实例、恢复 Master 音量、恢复 GameSettings 默认、删除临时文件;期间不触发 Start/Exit 按钮。

---

## 任务分解

### Task 1: GameSettings 服务

**Files:**
- Create: `Scripts/UI/GameSettings.cs`

- [ ] **Step 1.1** 按上文「GameSettings 接口」契约新建文件:静态类、三个属性+默认值、Resolutions 表、ApplyDefaults、Load(path)/Save(path)(含损坏回退与 Warn 日志,中文注释)。

- [ ] **Step 1.2** 构建验证
Run: `dotnet build Test.csproj`
Expected: 0 错误(允许既有基线警告)

- [ ] **Step 1.3** 检查点:确认未触碰 project.godot/Input Map/任何现有文件。

### Task 2: StartMenu.tscn 重构(视觉与结构)

**Files:**
- Modify: `Scenes/StartMenu.tscn`

- [ ] **Step 2.1** 按上文结构表重构:保留 bg TextureRect 与 ext_resource 引用(uid 已存在,保留原 uid 属性,不新增手写 uid);TitleLabel 换新 LabelSettings;SaveBtn 删除,改为 SettingsBtn;三按钮统一尺寸/字体/焦点;新建 SettingsPanel 全套节点;按钮样式 StyleBoxFlat 子资源按状态表;面板隐藏。

- [ ] **Step 2.2** 结构自检:在编辑器中打开无解析错误(或 headless 冒烟:`godot --headless --path . res://Scenes/StartMenu.tscn --quit-after 15`,Exit=0 且无 "Parse Error"/"Failed to load")

- [ ] **Step 2.3** 检查点:不修改 project.godot;输入映射不动。

### Task 3: StartMenu.cs 重写

**Files:**
- Modify: `Scripts/UI/StartMenu.cs`(全量重写)

- [ ] **Step 3.1** 按「StartMenu.cs 职责」契约重写:节点获取与降级、设置加载与应用、音量/全屏/分辨率处理、面板开合与焦点、ESC、headless 防护、保存、_ExitTree 清理;删除空 `_Process`。

- [ ] **Step 3.2** 构建验证
Run: `dotnet build Test.csproj`
Expected: 0 错误

- [ ] **Step 3.3** 冒烟:headless 运行主场景 15 秒,Exit=0,日志无新增错误(既有基线错误除外:SceneManager._ExitTree remove_child、无 InputMap 报错——主菜单不创建实体)

### Task 4: StartMenuTest 测试场景

**Files:**
- Create: `Scripts/Test/StartMenuTest.cs`
- Create: `Scenes/StartMenuTest.tscn`

- [ ] **Step 4.1** 按「StartMenuTest 契约」实现测试场景(5 小节)。

- [ ] **Step 4.2** 构建验证
Run: `dotnet build Test.csproj`
Expected: 0 错误

- [ ] **Step 4.3** 运行测试
Run: `"C:/Users/Lewis/Desktop/GameDev/GameTools/Godot_v4.7.2-stable_mono_win64/Godot_v4.7.2-stable_mono_win64_console.exe" --headless --path . res://Scenes/StartMenuTest.tscn --quit-after 120`
Expected: 汇总 `[PASS]`、0 个 `[FAIL]`、EXIT=0(超时退出不计通过)

### Task 5: 终验与收尾

- [ ] **Step 5.1** 全量构建 + 复跑 StartMenuTest(第二遍,确认稳定)

- [ ] **Step 5.2** 主场景 headless 冒烟 + 测试场景,记录退出码与日志摘要

- [ ] **Step 5.3** 记录人工验收未运行项(悬停光效、键盘手感、全屏切换、分辨率效果——需编辑器/真机确认)

- [ ] **Step 5.4** 输出建议提交文件清单(精确 `git add` 列表,不含用户未提交文件),**不执行提交**,等待用户指令。

## 自审

- 规格覆盖:菜单结构(Task 2/3)、视觉方向 C(Task 2 状态表)、设置面板四项(Task 2 结构 + Task 3 应用/保存)、持久化(Task 1 + Task 4.1)、键盘/ESC/焦点(Task 3)、headless 测试(Task 4)、验收(Task 5)——全覆盖。
- 类型一致性:GameSettings 三属性与键名、Resolutions 表、音量映射(-60..0dB)在各任务中一致;StartMenuTest 小节引用同一契约。
- 无占位符:所有步骤含具体内容与命令。
