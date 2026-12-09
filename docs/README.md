# 文档目录

按课程 8 个知识单元与 10 项交付物组织，编号与《项目实践要求》对应。

| 目录 | 内容 | 对应交付物 |
|---|---|---|
| [01-charter](01-charter/) | 项目章程、过程模型选型论证 | ① 项目章程 |
| [02-requirements](02-requirements/) | SRS、用例规约、访谈纪要、变更记录、追溯矩阵 | ② 需求规约与变更记录 |
| [03-models](03-models/) | 用例图与活动图、领域类图（CRC）、关键类状态图 | ③ 需求分析模型包 |
| [04-design](04-design/) | 概要设计、详细设计、评审单 | ④ 设计规约与评审单 |
| [05-test](05-test/) | 测试计划、用例、报告 | ⑥ 测试计划与报告 |
| [06-iteration](06-iteration/) | 迭代计划、回顾报告 | ⑦ 迭代计划与回顾 |
| [07-ai](07-ai/) | AI 使用报告、关卡记录 | ⑨ AI 使用报告 |
| [08-deploy](08-deploy/) | 部署说明、演示脚本 | ⑧ 部署系统与演示脚本 |

## 已有文档

- [过程模型选型论证](01-charter/过程模型选型论证.md) —— 结论：用例驱动的增量迭代（Scrum 剪裁 + 用例驱动 + 规格先行）
- [需求规约（SRS v0.2）](02-requirements/需求规约.md) —— 工作区日程与任务管理系统（Workspace）：35 个功能用例、2 个非功能需求、19 条业务规则，覆盖 v0.1–v0.3
- [用例规约](02-requirements/用例规约.md) —— 37 个用例（35 功能 + 2 非功能），含 UC01 / UC22 / UC24 重点细化规约与验收标准
- [访谈纪要](02-requirements/访谈纪要.md) —— 访谈提纲与记录模板（待真人访谈填写）
- [变更记录](02-requirements/变更记录.md) —— 变更流程、基线台账
- [追溯矩阵](02-requirements/追溯矩阵.md) —— 用例 ↔ 活动图 / 类模型 ↔ 业务规则 ↔ 增量 ↔ 验收项
- [场景建模（用例图与活动图）](03-models/uc/README.md) —— 5 张用例图 + 3 张重点细化用例泳道活动图（UC01 / UC22 / UC24）
- [类建模（领域类图与 CRC 卡）](03-models/class/README.md) —— 5 张领域类图（总览 + 4 模块）+ 4 份 CRC 卡
- [行为建模（关键类状态图）](03-models/state/README.md) —— 3 张关键类状态图（`Invitation` / `Task` / `Workspace`）
- [GitHub 上传与提交规范](GitHub上传与提交规范.md) —— 分支、PR、Issue、大文件、密钥处理

## 图的存放约定

```
03-models/uc/      用例图（UC-*.puml/.png）与细化用例活动图（activity-*.puml/.png）
03-models/class/   领域类图（class-*.puml/.png）与 CRC 卡（CRC-*.md）
03-models/state/   关键类状态图（state-*.puml/.png）
```

每张图一个 PR；源文件与导出图同一次提交；文件名与 SRS 中的编号一致。
