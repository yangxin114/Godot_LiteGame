---
name: tianxi-assets
description: 为 Godot_LiteGame《天隙》用 ChatGPT 内置工具创作和验收低分辨率像素角色、帧动画、地形、场景、建筑、道具、图标、界面、特效及原创音频和文本。适用于单件试制、批次生成和接入 Godot。仅讨论背景或玩法时不自动出图。
---

# 天隙资产制作

以含 project.godot 的仓库根目录为基准。先读 Game_Art_Bible/02_Design_Rules/像素资产规范_v05.md。涉及人物或地点再查 Game_Design/天隙_世界观核心设定.md 对应章节。讨论稿中的临时名和机制只用于明确要求的试制。

## 视觉任务必经步骤

- 生成或修改前从项目根运行 `python Game_Art_Bible/QA/art_guard.py baseline` 和 `python Game_Art_Bible/QA/art_guard.py brief 类别`。查阅 Game_Art_Bible/RefugeNight/基准图册.md，核对原图。基准失配先查明版本，禁止自动改摘要。不能运行脚本时手工查 style.json 并记录待检项。
- 按 Game_Art_Bible/QA/交付卡.md 记录章节变量与身份约束。将类型匹配的风格图作为图像参考，旧文件只约束已注明的布局或身份。先做样件，按最终显示大小与基准同屏复核后扩批。跨轮次沿用原始基准，禁止只传上一批衍生图。
- 成品运行 `python Game_Art_Bible/QA/art_guard.py check 类别 文件.png`。新规格先核对真实用途。逐项验收身份、灰度、空间、动作、交互与本地化，在报告中区分结构检查和实机验收。

1. 从请求和实际使用位置提取用途、资产 ID、视角、逻辑尺寸、状态、背景、帧数或时长、输出范围。已有资源先查场景和数据契约。默认交付可检查的候选文件，明确要求接入时再修改游戏引用。
2. 视觉任务查 [分类型制作方法](references/visual.md)。直接调用 ChatGPT 内置 image_gen 生成原创图或参考编辑。透明资产请求 transparent_background=true，整屏或满铺地表用 false。把已确认的同系列像素锚图传给工具，先检查本地图片。没有锚图就从一个最能验证轮廓或拼缝的样本开始。用户只要提示词或设计时按所求交付。
3. 音频和文字查 [声音与文字](references/media.md)。混合任务按同一事件 ID 分别生产，核对预警、命中和消退时间。不要下载素材包、要求用户转去别的平台出图、用旧图冒充新产物，或把程序画的占位图当作 AI 原画。所需工具不可用时说明具体缺项，继续其余类别。
4. 保存生成原件与实际提示词。可用本地工具对生成结果做无创的切帧、格式和尺寸适配、对齐、检测。保持原件，内容修订交回生成工具。不能只凭提示词里写了尺寸就宣称达到目标。非保留空格的自定义 PNG 可额外运行 `python .agents/skills/tianxi-assets/scripts/check_png.py 文件.png 64 64 --alpha`，宽高为单格，加 `--grid 4 1` 查四列一行。满铺地面改用 `--opaque`。需 Python 和 Pillow。
5. 按规范记录实测结果、未通过项和文件路径。接入时沿用 asset-pipeline 的导入与引用检查。分别报告「已生成」「已验收」「已接入」的真实状态，未经引擎检查要注明。
