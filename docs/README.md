# 文档目录

按课程 8 个知识单元与 10 项交付物组织，编号与《项目实践要求》对应。

| 目录 | 内容 | 对应交付物 |
|---|---|---|
| [01-charter](01-charter/) | 项目章程、过程模型选型论证 | ① 项目章程 |
| [02-requirements](02-requirements/) | Dayline日程管理 SRS（v0.4）、变更记录、访谈纪要 | ② 需求规约与变更记录 |
| [03-models](03-models/) | 用例图与活动图、领域类图（CRC）、关键类状态图 | ③ 需求分析模型包 |
| [04-design](04-design/) | 概要设计、详细设计、评审单 | ④ 设计规约与评审单 |
| [05-test](05-test/) | 测试计划、用例、报告 | ⑥ 测试计划与报告 |
| [06-iteration](06-iteration/) | 迭代计划、回顾报告 | ⑦ 迭代计划与回顾 |
| [07-ai](07-ai/) | AI 使用报告、关卡记录 | ⑨ AI 使用报告 |
| [08-deploy](08-deploy/) | 部署说明、演示脚本 | ⑧ 部署系统与演示脚本 |

## 核心文档

- [过程模型选型论证](01-charter/过程模型选型论证.md) —— 结论：用例驱动的增量迭代（Scrum 剪裁 + 用例驱动 + 规格先行）
- [Dayline日程管理软件需求规格说明书（SRS v0.4）](02-requirements/Dayline-SRS-v0.4.docx) —— 45 个功能用例（`UC01–UC45`）、2 项非功能验收用例（`UC-NF-01/02`）、22 条业务规则（`BR01–BR22`），覆盖 `v0.1–v0.4`
- [变更记录](02-requirements/变更记录.md) —— 变更流程、基线台账（`BL-0.4`）与变更日志（`CHG-001`、`CHG-002`、`CHG-003`）
- [访谈纪要](02-requirements/访谈纪要.md) —— 干系人访谈提纲与记录模板
- [需求分析模型包](03-models/) —— [用例图与活动图](03-models/uc/README.md) · [领域类图与 CRC](03-models/class/README.md) · [关键类状态图](03-models/state/README.md)
- [GitHub 上传与提交规范](GitHub上传与提交规范.md) —— 分支、PR、Issue、大文件、密钥处理

## 图的存放约定

```
03-models/uc/      用例图（UC-*.puml/.png）与细化用例活动图（activity-*.puml/.png）
03-models/class/   领域类图（class-*.puml/.png）与 CRC 卡（CRC-*.md）
03-models/state/   关键类状态图（state-*.puml/.png）
```

每张图一个 PR；源文件与导出图同一次提交；文件名与 SRS 中的编号一致。


[验收追溯矩阵](02-requirements/验收追溯.md)覆盖五个子系统、18 个实体和 45 个用例。
