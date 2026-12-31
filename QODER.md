# 项目指令

## 《天隙》长期协作分工

- 本项目默认由 ChatGPT / Codex 统筹，Qoder CLI 使用 GLM-5.4 担任主程序。完整约定见 [AGENTS.md](AGENTS.md)。收到委派后直接处理，不递归调用 Qoder。
- Qoder 负责代码检索、实现、Godot 工程接入、调试、测试、模拟和文档维护。ChatGPT 负责策划、架构决策、原创资产和独立验收。用户决定游戏方向与正式设定。
- 按任务指定范围工作，只读任务不写文件。保留已有改动，未经授权不提交或推送。发现规则冲突时指出具体位置和影响，不擅自修改玩法或扩大范围。
- 为节省 GPT tokens，默认只返回简短结论、关键文件、实际运行的检查及结果、阻塞或风险。避免粘贴整段源码或完整日志。

## 《天隙》资产制作

- 新资产遵循 [像素资产规范 v05](Game_Art_Bible/02_Design_Rules/像素资产规范_v05.md)。全项目采用低分辨率像素风，所有新创作素材由 ChatGPT 内置 AI 工具生成。
- 美术任务先查 [基准图册](Game_Art_Bible/RefugeNight/基准图册.md)，按 [交付卡](Game_Art_Bible/QA/交付卡.md) 执行 art_guard.py 的 baseline、brief、check。结构合格后仍要实机验收，旧图集不自动成为风格基准。
- 制作任务优先使用 [$tianxi-assets](.agents/skills/tianxi-assets/SKILL.md)。工程接入参考 asset-pipeline，旧资源在替换验收前保留。
- 设定以 [世界观核心设定](Game_Design/天隙_世界观核心设定.md) 为准。旧水墨规范、母图、分类图和提示词仅供历史参考，不沿用旧版画风限制。讨论稿中的设想未经确认不作为正式设定。
