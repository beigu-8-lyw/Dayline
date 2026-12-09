# Dayline日程管理领域类模型

本目录存放 **Dayline日程管理**（SRS v0.3）的**需求分析类模型**（对应课程交付物③「需求建模—类建模」），与[用例模型](../uc/README.md)及[需求规格说明书（Dayline-SRS-v0.3.docx）](../../02-requirements/Dayline-SRS-v0.3.docx)保持一致追溯。模型聚焦业务领域概念、职责分工（CRC 卡）、属性与关系约束，不绑定特定数据库或代码框架实现。

---

## 类图与 CRC 卡索引

| 序号 | 模块 | 覆盖用例 | CRC 卡文档 | PlantUML 源码 | 预览图 |
|---|---|---|---|---|---|
| 00 | **全系统核心领域总览** | UC01–UC39 全景 | — | [class-00-overview.puml](class-00-overview.puml) | [PNG](class-00-overview.png) |
| 01 | **账号、领域、项目与共享成员模块** | UC01–UC09、UC31–UC33 | [CRC-project.md](CRC-project.md) | [class-01-project.puml](class-01-project.puml) | [PNG](class-01-project.png) |
| 02 | **任务、核对清单、标签与重复规则模块** | UC10–UC19 | [CRC-task.md](CRC-task.md) | [class-02-task.puml](class-02-task.puml) | [PNG](class-02-task.png) |
| 03 | **个人日程与共享项目日程模块** | UC20–UC24、UC34–UC39 | [CRC-schedule.md](CRC-schedule.md) | [class-03-schedule.puml](class-03-schedule.puml) | [PNG](class-03-schedule.png) |
| 04 | **智能视图、日期解析与全局快速搜索模块** | UC25–UC30 | [CRC-planning.md](CRC-planning.md) | [class-04-planning.puml](class-04-planning.puml) | [PNG](class-04-planning.png) |

---

## 核心建模原则与业务规则追溯（BR01–BR19）

1. **个人与共享边界清晰（BR01、BR02、BR08）**：个人规划域以 `User` 为归属根，包含 `Area`、`PersonalProject`、`ProjectHeading`、`Task`、`Tag` 与 `PersonalSchedule`（允许收件箱保存无项目归属的 `Task`，但选择分组时该分组须属所选项目）；共享协作域以独立实体 `SharedProject` 为根，通过 `ProjectMembership`（`INITIATOR` / `PARTICIPANT` 同等成员操作权限）承载成员关系，不与个人项目混用。
2. **任务与日程职责分离（BR05–BR07、BR16、BR17、BR19）**：`Task` 驱动个人项目进度圆环与日志簿，支持可选计划/截止日期（`plannedDate <= dueDate`）、独立勾选的 `ChecklistItem`（BR16）与按周期去重的 `RecurrenceRule`（BR19）；`PersonalSchedule` 与 `SharedSchedule` 均强制 `endTime > startTime` 并支持手动标记完成（幂等），共享日程取消后退出有效列表并拒绝完成请求。
3. **共享邀请独立与定向访问控制（BR03、BR09、BR10、NFR01）**：未接受邀请由独立实体 `Invitation` 承载，受邀账号接受前无权查看日程，重复接受幂等复用成员关系；`SharedSchedule` 通过 `ScheduleScope`（`ALL_MEMBERS` / `TARGETED_MEMBERS`）与去重非空的 `ScheduleRecipient` 名单，在列表、详情及维护操作中一致校验有效成员资格与发布范围。
4. **聚合视图不复制原记录（BR13–BR15、BR18、NFR02）**：智能视图（今天、即将到来、截止、收件箱、随时、某天、日志簿）、自然语言日期解析与全局快速搜索（含「明天 / 截止日期 / 重复」快捷查询）均建模为无数据所有权的 `<<DomainService>>` 与只读 `<<ValueObject>>`，写操作直达原实体，日期须经用户明确确认后保存。
