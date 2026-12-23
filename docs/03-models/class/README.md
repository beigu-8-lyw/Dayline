# Dayline 领域模型与 CRC 卡

[全系统领域类图](class-00-overview.png) · [PlantUML](class-00-overview.puml) · [需求与验收](../../02-requirements/验收追溯.md)

每个实体按所属子系统计一次。外部引用、领域服务、只读快照、枚举和数据库关联表不计入 18 个实体。

| 子系统 | 用例 | 领域实体 | 数量 | 模型 |
|---|---|---|---:|---|
| 用户与账号管理 | UC01–UC02、UC40–UC42 | User、AuthIdentity、UserSession | 3 | [图源](class-01-account.puml) · [PNG](class-01-account.png) · [CRC](CRC-account.md) |
| 个人项目管理 | UC03–UC09 | Area、PersonalProject、ProjectHeading | 3 | [图源](class-02-project.puml) · [PNG](class-02-project.png) · [CRC](CRC-project.md) |
| 任务与智能规划 | UC10–UC19、UC25–UC30 | Task、ChecklistItem、Tag、RecurrenceRule | 4 | [图源](class-03-task-planning.puml) · [PNG](class-03-task-planning.png) · [CRC](CRC-task-planning.md) |
| 个人日程管理 | UC20–UC24、UC43–UC46 | PersonalSchedule、ScheduleCategory、ScheduleReminder | 3 | [图源](class-04-schedule.puml) · [PNG](class-04-schedule.png) · [CRC](CRC-schedule.md) |
| 共享协作管理 | UC31–UC39 | SharedProject、ProjectMembership、Invitation、SharedSchedule、ScheduleRecipient | 5 | [图源](class-05-collaboration.puml) · [PNG](class-05-collaboration.png) · [CRC](CRC-collaboration.md) |

## 核心建模原则与业务规则追溯（BR01–BR22）

1. **个人与共享边界清晰（BR01、BR02、BR08）**：个人规划域以 `User` 为归属根，包含 `Area`、`PersonalProject`、`ProjectHeading`、`Task`、`Tag` 与 `PersonalSchedule`（允许收件箱保存无项目归属的 `Task`，但选择分组时该分组须属所选项目）；共享协作域以独立实体 `SharedProject` 为根，通过 `ProjectMembership`（`INITIATOR` / `PARTICIPANT` 同等成员操作权限）承载成员关系，不与个人项目混用。
2. **任务与日程职责分离（BR05–BR07、BR16、BR17、BR19）**：`Task` 驱动个人项目进度圆环与日志簿，支持可选计划/截止日期（`plannedDate <= dueDate`）、独立勾选的 `ChecklistItem`（BR16）与按周期去重的 `RecurrenceRule`（BR19）；`PersonalSchedule` 与 `SharedSchedule` 均强制 `endTime > startTime` 并支持手动标记完成（幂等），共享日程取消后退出有效列表并拒绝完成请求。
3. **共享邀请独立与定向访问控制（BR03、BR09、BR10、NFR01）**：未接受邀请由独立实体 `Invitation` 承载，受邀账号接受前无权查看日程，重复接受幂等复用成员关系；`SharedSchedule` 通过 `ScheduleScope`（`ALL_MEMBERS` / `TARGETED_MEMBERS`）与去重非空的 `ScheduleRecipient` 名单，在列表、详情及维护操作中一致校验有效成员资格与发布范围。
4. **聚合视图不复制原记录（BR13–BR15、BR18、NFR02）**：智能视图（今天、即将到来、截止、收件箱、随时、某天、日志簿）、自然语言日期解析与全局快速搜索（含「明天 / 截止日期 / 重复」快捷查询）均建模为无数据所有权的 `<<DomainService>>` 与只读 `<<ValueObject>>`，写操作直达原实体，日期须经用户明确确认后保存。

5. **账号与日程扩展（BR20–BR22）**　会话按本人撤销，分类删除保留日程，在线领取提醒时校验归属并原子防重，桌面端弹出 Windows 系统通知。
