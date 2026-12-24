# C 模块 AI 使用记录

2026-12-20 至 2026-12-23 使用 AI 助手（DeepSeek Harness）辅助：阅读 Dayline SRS v0.4 与设计规约 v1.1、按三人分工实现 C 的个人日程与共享日程模块（UC20–UC24、UC34–UC39、UC43–UC45），以及 2026-12-23 的 UC46 Windows 日程通知（`Dayline.Notifications` 派发、WPF Toast 与提醒中心控件）。

提交按功能拆分；Git 作者信息不等同于人工独立完成比例。已执行：`dotnet build Dayline.sln`（0 warning / 0 error）、`dotnet test`（73 个测试，0 失败，1 个需 SQL Server LocalDB 的测试在无 LocalDB 时跳过）、`demo --smoke`、`python scripts/check_repo.py`。

具体验收与测试映射见 [日程模块测试报告](../05-test/日程模块测试报告.md)。人工评审、组内贡献度、实际耗时与远端 CI 结果尚未登记。
