# 工作区系统领域类模型

本目录存放工作区日程与任务管理系统（Workspace）的**需求分析类模型**（对应课程交付物③「需求建模」），与[用例模型](../uc/README.md)及[需求规约（SRS）](../../02-requirements/需求规约.md)保持一致追溯。模型聚焦业务领域概念、职责分工（CRC 卡）、属性与关系约束，不绑定特定数据库或代码框架实现。

---

## 类图与 CRC 卡索引

| 序号 | 模块 | 覆盖用例 | CRC 卡文档 | PlantUML 源码 | 预览图 |
|---|---|---|---|---|---|
| 00 | **全系统核心领域总览** | UC01–UC35 全景 | — | [class-00-overview.puml](class-00-overview.puml) | [PNG](class-00-overview.png) |
| 01 | **工作区管理模块**（账号、工作区、成员与邀请） | UC01–UC08、UC24–UC28 | [CRC-workspace.md](CRC-workspace.md) | [class-01-workspace.puml](class-01-workspace.puml) | [PNG](class-01-workspace.png) |
| 02 | **工作区任务管理模块**（任务、核对清单、标签、重复） | UC09–UC14、UC32、UC33、UC35 | [CRC-task.md](CRC-task.md) | [class-02-task.puml](class-02-task.puml) | [PNG](class-02-task.png) |
| 03 | **工作区资料与日程管理模块**（资料、分类、固定日程、并发冲突） | UC15–UC23 | [CRC-resource-schedule.md](CRC-resource-schedule.md) | [class-03-resource-schedule.puml](class-03-resource-schedule.puml) | [PNG](class-03-resource-schedule.png) |
| 04 | **今日看板与快速规划模块**（聚合视图、日期规划、快速搜索、日期解析） | UC29–UC31、UC34 | [CRC-planning.md](CRC-planning.md) | [class-04-planning.puml](class-04-planning.puml) | [PNG](class-04-planning.png) |

---

## 核心建模原则与业务规则追溯

1. **资源强归属（BR01）**：`Task`、`Resource`、`ScheduleEvent` 均继承抽象边界类 `WorkspaceResource`，通过组合关系 `Workspace 1 ●── 0..* WorkspaceResource` 强制归属唯一工作区。
2. **任务与日程分离（BR05–BR07、BR17）**：`Task` 拥有完成状态与可选日期并驱动工作区进度圆环；`ScheduleEvent` 强制 `endTime > startTime`、无完成状态，且通过 `version` 实现共享并发乐观锁（NFR02）。
3. **协作隔离与邀请独立（BR02–BR03、BR08–BR10、NFR01）**：用 `WorkspaceMember` 承载用户在不同共享工作区中的角色，用独立实体 `Invitation` 承载未接受邀请，接受后才创建成员关系。
4. **聚合视图不复制数据（BR13–BR15、BR18）**：今日看板、指定日期计划、截止任务与全局快速搜索均建模为无数据所有权的领域服务与只读视图对象，通过权限过滤读取并直接回写原工作区记录。
