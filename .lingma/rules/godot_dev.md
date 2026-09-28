---
trigger: always_on
---

# 项目上下文与 AI 代码生成 / 审查 指南（简明）

目的：为 AI（包括自动代码生成、回答编码问题与代码审查）提供本项目的上下文约束与编码指导，确保产出与现有代码库风格、性能与可维护性一致。

## 项目上下文（必读）
- 引擎：Godot 4（.NET / C#）。API 以 **4.6 为准**：仓库已提交的 `Test.csproj` 使用 Godot.NET.Sdk/4.6.0；未提交的 4.7 SDK 升级只有进入基线并通过验证后才允许改为 4.7，在此之前生成代码必须保持 4.6 API 兼容。本机运行引擎版本可能与 SDK 不同，不得据此假定 4.7 API 可用。
- 目录约定（实际目录，PascalCase；不进行全仓重命名）：
  - res://Scripts/ — C# 源码（.cs），子目录按领域：Core（纯 C# 服务）、Entities、Skills、Numerical、Components、Characters、Audio、Logs、Test 等
  - res://Scenes/ — 场景文件（.tscn）与场景专用脚本
  - res://Asserts/ — 美术资源（图片、SpriteFrames、贴图等）
  - res://UI/ — UI 场景/控件
  - res://Data/ — 数据定义
  - res://plugins/ — 内置/外部插件数据（如 workshop 配置）
- 主场景与输入映射：保持 Project Settings 中 Main Scene 与 Input Map 不变，除非用户明确要求修改。当前 InputMap 缺少 run/dash/jump 动作属已知状态，不得因日志报错擅自补动作。
- 会话必须使用中文回复
- 可参考游戏内容：肉鸽游戏，流放之路，土豆兄弟，吸血鬼幸存者等类游戏。
- 游戏类型：俯视角，2D游戏

## 运行时服务与数值约定（项目基建，必读）
- 时间权威：玩法计时统一读 `Core.TimeService.Instance.Now`（缩放后游戏秒）；逐帧推进由 `Core.GameRoot._Process` 泵入，禁止玩法代码自行驱动时间。随机统一走 `Core.RandomService.Instance`，禁止直接 new System.Random 或 GD.Rand 做玩法随机。
- 服务分层：Core 中除 GameRoot 外均为纯 C# 服务（TimeService/RandomService/EventBus），由 GameRoot 持有实例并执行局重置；GameRoot 是 Core 中唯一允许引用引擎的类。EntityService/CooldownService 同为实例化服务，Reset 只清数据、不替换引用。
- 局重置前置条件：`GameRoot.Reset()` 要求所有实体已释放（EntityService.Count==0），否则抛 InvalidOperationException 且不部分清空。顺序：事件订阅 → 冷却 → 实体索引 → 时间 → 随机。
- 事件：`EventBus<T>`（T 为 readonly struct）。持有者清理时必须 Unsubscribe，或依赖局重置 ResetAll；分发为同步快照语义，异常向上抛并中止剩余分发。
- 定义只读：StatDef/ModifierDef/SkillDef 等运行时共享定义一律只读，不得就地修改排序/上下文字段；工具侧确需修改后必须调用 `StatContainer.InvalidateModifiers(def)` 使缓存失效。
- GameRoot 目前由 AutoLoadStart 创建。迁到独立 autoload 属可选后续迁移，不是依赖 SDK 升级才能正确运行的必需动作。

## 代码风格与约定
- 语言：使用 C#，不使用 GDScript。
- 命名：PascalCase 用于类型/文件/场景/资源名；camelCase 用于私有字段；沿用现有约定，不进行全仓重命名。
- 类型注解：尽量添加 .NET 类型注解（如 int, float, string, bool, List<T> 等）。
- 注释：注释必须使用中文。所有类都需要有注释。函数顶端写简短描述与参数说明；复杂逻辑需内联注释。
- 优先使用项目 res://Scripts/ 目录下已有的工具类与方法，避免重复造轮子。
- 日志：统一使用 Logger2，日志内容用英文。禁止逐帧日志（_process/_physics_process 内不得记 Info/Debug），高频事件走计数或降级采样。
- 测试：headless 自检场景放 res://Scenes/*Test.tscn + res://Scripts/Test/，运行 `godot --headless --path <工作区> res://Scenes/XTest.tscn --quit-after 240`，以明确 PASS/FAIL 与退出码为准；不得使用 --import 模式（会重写 csproj SDK 版本）。

## 设计与实现原则
- 最小侵入：修改应局限于指定文件，避免不必要的大规模重构；重大改动先提出方案并征求确认。
- 向后兼容：在可能的情况下保持现有行为（功能/输入/输出）不变，除非用户要求破坏性更改。
- 性能与内存：避免在 _process(delta) 中做昂贵操作；使用对象池与预加载（preload）管理资源。
- 资源管理：使用 res:// 路径引用资源，避免绝对路径；大量纹理/音频需注明压缩建议。

## 回答与审查行为
- 不确定时先提问：当需求不明确或影响边界不清，先列出可选方案并询问用户偏好。
- 安全与许可：不引入受限/不兼容许可的第三方库，注明任何新依赖与安装步骤。

## 提交与审查清单（每次变更）
- [ ] 保持或更新主场景运行行为
- [ ] 类型注解与注释齐全
- [ ] 无明显性能问题（长循环/每帧分配）
- [ ] 使用 res:// 路径引用资源
- [ ] 涉及 C# 的变更 `dotnet build` 0 错误
