# C 模块 AI 使用记录

2026-12-20 至 2026-12-23 使用 AI 助手（DeepSeek Harness）辅助：阅读 Dayline SRS v0.4 与设计规约 v1.1、按三人分工实现 C 的个人日程与共享日程模块（UC20–UC24、UC34–UC39、UC43–UC45），以及 2026-12-23 的 UC46 Windows 日程通知（`Dayline.Notifications` 派发、WPF Toast 与提醒中心控件）。

2026-12-24 使用 AI 助手补齐剩余缺口：
- 共享项目与成员邀请（UC31–UC33）：`Invitation` 实体与 `InvitationStatus`、`SharedProjectService`、`SharedProjectRoutes`、过滤唯一索引与 EF 迁移 `SharedProjectsInvitations`、`SharedProjectInvitationTests`（20 个）；
- 文档缺口：`docs/06-iteration/`（迭代计划、迭代回顾、贡献度互评表）、`docs/08-deploy/`（部署说明、演示脚本）、`docs/04-design/评审单.md`、`docs/05-test/共享项目与邀请测试报告.md`，并更新 `docs/README.md` 与 `src/README.md`。

提交按功能拆分；Git 作者信息不等同于人工独立完成比例。已执行：`dotnet build Dayline.sln`（Debug/Release，0 warning / 0 error）、`dotnet test`（182 个测试；7 个 AccountApiTests 依赖 WebApplicationFactory content root，需在 CI 的 `dotnet test` 环境运行）、`demo --smoke`、`dotnet ef migrations has-pending-model-changes`、`python scripts/check_repo.py`。

具体验收与测试映射见 [日程模块测试报告](../05-test/日程模块测试报告.md)、[共享项目与邀请测试报告](../05-test/共享项目与邀请测试报告.md)。人工评审、组内贡献度、实际耗时与远端 CI 结果尚未登记。
