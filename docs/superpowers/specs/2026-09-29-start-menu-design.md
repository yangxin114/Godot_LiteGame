# 开始菜单(StartMenu)完善设计

> 状态:已与用户确认需求(菜单结构、设置范围、视觉方向 C「暗夜玻璃 · 月青荧光」)。
> 本文档为设计契约,不含完整实现代码。

## 目标

将 `Scenes/StartMenu.tscn`(已是项目主场景)完善为可用的游戏开始页面:
开始游戏 / 设置 / 退出游戏 三项菜单 + 可持久化的设置面板,统一为「暗夜玻璃 · 月青荧光」视觉风格。

## 范围

### 包含

- 重构 StartMenu 场景结构与脚本接线:三项菜单、设置面板、键盘/鼠标交互
- 视觉方向 C:近黑深蓝底、深色玻璃质感按钮、月青(#a8f0ff 系)荧光标题与描边,悬停/焦点泛青光
- 设置面板:主音量、全屏开关、窗口分辨率选项、返回按钮
- 设置持久化:user:// 配置文件,启动加载、变更即存
- headless 测试场景验证

### 明确排除

- **不修改** `project.godot`(StartMenu 已是主场景;features 4.7 是用户未提交修改,保持不动)
- **不修改** Input Map(键盘导航使用引擎内置 ui_* 动作,无需新增映射)
- **不引入** 音频文件、不播 BGM(项目暂无音频资源;音量滑块控制 Master 总线,为后续预留)
- **不做** 存档系统(「保存游戏」按钮按用户选择移除)
- **不动** `GameLoad.tscn/GameLoad.cs`、SceneManager、AudioManager 内部实现

## 现状(已核实)

- StartMenu.tscn:全屏 Control + main_bg.png 背景 + 标题「女 巫 传 承」+ 三按钮;
  「保存游戏」无任何逻辑;按钮默认灰样式、尺寸/字体不一致;无键盘导航。
- StartMenu.cs:仅接开始(SceneManager.PushSceneAsync → Lvl1)与退出(Quit)。
- AudioManager.SetBusVolume(busName, db):按名称找总线,"Master" 默认存在,BGM/SFX 不存在。
- 字体:Fonts/DotGothic16-Regular.ttf(像素风,已引用)。窗口 1920×1080,默认全屏(mode=3)。

## 方案选择

| 方案 | 说明 | 取舍 |
|---|---|---|
| A. tscn 静态结构 + 代码接线(选定) | 场景内用 StyleBoxFlat 子资源定义按钮/面板各状态样式,脚本负责交互与设置应用 | 与现有场景惯例一致,编辑器可直观调整;样式内嵌场景,单一菜单无复用负担 |
| B. 全代码构建 UI | 所有节点与样式在 C# 中生成 | 无 .tscn 手写错误风险,但后续视觉调整必须改代码,不可视化 |
| C. 共享 Theme .tres 资源 | 提取统一主题资源供全游戏复用 | 为单一菜单引入主题层偏重,等 UI 规模扩大再提取 |

选 A。若后续 UI 增多再考虑抽 Theme(记录为后续可选项)。

## 场景结构(目标树)

```
Control (StartMenu.cs,全屏)
├─ TextureRect                    # main_bg.png 背景(保持现有)
├─ TitleLabel (Label)             # 「女 巫 传 承」,顶部居中
├─ MenuButtons (VBoxContainer)    # 右下区域,纵向排列
│  ├─ StartBtn   「开始游戏」
│  ├─ SettingsBtn「设置」
│  └─ ExitBtn    「退出游戏」
└─ SettingsPanel (PanelContainer) # 居中浮层,初始隐藏
   └─ VBoxContainer
      ├─ 标题 Label「设置」
      ├─ 主音量 HSlider + 数值 Label
      ├─ 全屏 CheckButton
      ├─ 分辨率 OptionButton(1920×1080 / 1600×900 / 1280×720)
      └─ BackBtn「返回」
```

## 视觉规范(方向 C)

- 标题:月青 #a8f0ff,深色描边 + 青色半透明阴影,字距加宽,沿用 DotGothic16;顶部居中,不遮挡背景主体。
- 按钮(常规):底 rgba(18,28,44,0.85),边框 #3f7f92,文字 #cfeef7;圆角;统一尺寸(约 220×56)、统一字号。
- 按钮(悬停):边框 #7fd4e8、文字 #eafcff、底略亮,呈现"荧光点亮"效果。
- 按钮(按下):底更亮 + 边框保持青色。
- 按钮(焦点,键盘高亮):与悬停一致,保证键盘导航可见。
- 设置面板:底 rgba(10,18,32,0.92) 深色玻璃 + #3f7f92 描边;内部控件同色系;面板外区域可加半透明遮罩(可选,默认不加)。
- 所有样式以 StyleBoxFlat 子资源内嵌于 .tscn,状态覆盖 normal/hover/pressed/focus。

## 交互规范

- 开始游戏 → 沿用 `SceneManager.PushSceneAsync("res://Scenes/Lvl1.tscn", 0.5f)`,失败记 Error 日志。
- 退出游戏 → `GetTree().Quit()`(沿用)。
- 设置 → 显示 SettingsPanel,焦点移至 BackBtn;主菜单按钮在面板打开期间不可交互(面板为模态)。
- 返回/ESC → 关闭面板,焦点回到 SettingsBtn。
- ESC(面板关闭时)→ 不响应(防止误退)。
- 键盘导航:按钮 focus_mode=All;VBox 顺序 = ui_up/ui_down 顺序;ui_accept 激活;场景 Ready 时 StartBtn.GrabFocus()。鼠标悬停与焦点状态样式一致。
- 滑块实时生效:master 音量线性值 0..1 映射为 -60..0 dB(0=静音,1=0dB 原音量),写 Master 总线;数值 Label 实时显示百分比。
- 全屏切换:`DisplayServer.WindowSetMode`(Fullscreen ↔ Windowed);窗口模式下按所选分辨率 `WindowSetSize`。
- 分辨率选项:窗口模式生效;全屏时不改窗口尺寸(仅记录选择)。

## 设置服务(GameSettings)

- 新文件 `Scripts/UI/GameSettings.cs`:静态类,不继承 Node,不依赖场景。
- 存储:`ConfigFile` 写 `user://settings.cfg`;提供 `Load(string path)` / `Save(string path)` 重载供测试注入临时路径,默认路径封装为常量。
- 键(节.键,类型,默认值):
  - `audio.master_volume` float,0.0..1.0 线性,默认 1.0(应用时转分贝)
  - `display.fullscreen` bool,默认 true(与项目 mode=3 一致)
  - `display.resolution_index` int,0=1920×1080、1=1600×900、2=1280×720,默认 0
- 行为:加载时文件不存在 → 全部默认值;单键缺失/类型不符 → 该键回退默认并 Warn,不中断其他键;IO 异常 → Warn + 默认值,不崩溃。
- 应用窗口相关设置时需兼容 headless(无窗口环境跳过实际窗口调用,仅记录设置值)。

## 数据流

1. `StartMenu._Ready`:加载设置 → 应用到音量与窗口 → 接线按钮与滑块信号 → StartBtn 焦点。
2. 用户变更设置 → 立即应用 + `GameSettings.Save()`。
3. 打开/关闭设置面板不读写文件(仅交互态切换)。
4. `_ExitTree`:解除全部 C# 事件订阅(沿用现有清理模式)。

## 错误处理

- 必需节点缺失 → `Logger2.Error` + 对应功能降级(沿用现有模式),不抛异常。
- SceneManager 调用返回非 Ok → Error 日志。
- 设置文件读写失败/损坏 → Warn + 默认值(见上)。
- 日志一律英文,注释一律中文(项目规范)。

## 测试策略

新增 `Scripts/Test/StartMenuTest.cs` + `Scenes/StartMenuTest.tscn`(headless,沿用 FoundationTest 的 PASS/FAIL/Quit 约定):

- 场景就绪:三按钮与标题存在、SettingsPanel 初始隐藏、StartBtn 初始持有焦点。
- 设置往返:注入临时 cfg 路径 → 写入非默认值 → 重新 Load → 值一致;写入损坏内容 → Load 回退默认且不崩溃;清理临时文件。
- 面板交互:模拟 SettingsBtn.Pressed → 面板可见;模拟 BackBtn.Pressed → 面板隐藏;焦点位置符合预期。
- 音量应用:滑块改值 → AudioServer 的 Master 总线分贝随之变化。
- 不模拟开始/退出按钮(会触发真实场景切换/进程退出);其接线正确性以节点存在 + 信号连接数验证。

## 验收标准

- `dotnet build` 0 错误(允许既有 6~7 个基线警告)
- StartMenuTest headless:PASS、0 FAIL、EXIT=0
- 主场景 StartMenu.tscn headless 冒烟:无新增错误(仅既有基线错误)
- 视觉/手感项(悬停光效、键盘导航手感、全屏切换):headless 无法验证,记录为编辑器人工确认项

## 后续可选项(不在本次范围)

- BGM/SFX 音频总线与资源接入后,设置面板扩展音乐/音效分滑块
- UI 增多后抽取共享 Theme 资源
- 版本号角标、开场动画
