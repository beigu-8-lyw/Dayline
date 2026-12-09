# Dayline日程管理行为模型（状态图）

本目录存放 **Dayline日程管理**（SRS v0.3）的**行为分析模型（状态图）**（对应课程交付物③「需求建模—行为建模：至少 2 个关键类的状态图」），与[用例模型](../uc/README.md)、[领域类模型](../class/README.md)及[需求规格说明书（Dayline-SRS-v0.3.docx）](../../02-requirements/Dayline-SRS-v0.3.docx)保持严格一致追溯。

---

## 状态图索引

| 序号 | 关键领域类 | 对应枚举 / 核心属性 | 覆盖用例与规则 | PlantUML 源码 | 预览图 |
|---|---|---|---|---|---|
| 01 | **`Invitation`**（共享项目成员邀请） | `InvitationStatus`（`PENDING` / `ACCEPTED` / `DECLINED` / `REVOKED` / `EXPIRED`） | UC32–UC33、BR08、BR09、BR12、NFR01 | [state-01-invitation.puml](state-01-invitation.puml) | [PNG](state-01-invitation.png) |
| 02 | **`Task`**（个人待办任务） | `isCompleted`、`project`、`plannedDate`、`dueDate`、`isSomeday`、`RecurrenceRule` | UC11–UC17、UC19、UC25–UC30、BR01–BR02、BR04–BR06、BR11、BR13–BR17、BR19、NFR02 | [state-02-task.puml](state-02-task.puml) | [PNG](state-02-task.png) |
| 03 | **`PersonalProject`**（个人项目） | `ProjectStatus`（`ACTIVE` / `COMPLETED` / `ARCHIVED`）、`area` | UC03–UC09、UC30、BR01–BR02、BR04、BR11、BR12、BR17 | [state-03-personal-project.puml](state-03-personal-project.puml) | [PNG](state-03-personal-project.png) |
| 04 | **`SharedSchedule`**（共享项目日程） | `SharedScheduleStatus`（`PUBLISHED` / `COMPLETED` / `CANCELLED`）、`ScheduleScope` | UC34–UC39、BR03、BR04、BR07、BR08、BR10–BR12、NFR01、NFR02 | [state-04-shared-schedule.puml](state-04-shared-schedule.puml) | [PNG](state-04-shared-schedule.png) |

---

## 选型说明与关键状态约束

1. **为什么选这 4 个关键类**：
   - `Invitation` 守卫共享项目从“有效成员发出邀请”到“受邀账号加入成为参与者”的安全边界，体现发起者与参与者同等邀请权（BR08）、接受前零访问权与重复接受幂等复用成员关系（BR09）。
   - `Task` 是贯穿收件箱、个人项目与「今天 / 即将到来 / 随时 / 某天 / 日志簿」智能视图的核心业务实体，具备丰富的未完成子状态流转、双向完成幂等切换（BR05）、核对清单独立性（BR16）、项目进度联动（BR17）与同周期防重重复触发（BR19）。
   - `PersonalProject` 承载个人任务组织与领域归类边界，刻画无分区与归属领域的动态切换（含删除领域保留项目至无分区，BR11）以及完成/归档后转入日志簿的生命周期（BR17）。
   - `SharedSchedule` 是 SRS v0.3 新增的共享协作核心实体，完整刻画全体成员与定向成员两种发布范围（BR03）、修改保留原标识与范围（BR10）、手动完成幂等（AT-NFR02-04）以及取消后退出有效列表并拒绝完成请求的状态约束（BR07）。
2. **关于 `PersonalSchedule`（个人日程）**：其生命周期较为直观（未完成 → 手动标记完成且幂等，或确认删除，BR07），跨午夜自然日归属规则与多视图一致性已在领域类模型 [CRC-schedule.md](../class/CRC-schedule.md) 中完整定义。
