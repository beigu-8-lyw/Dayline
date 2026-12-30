# Dayline 领域类图与 CRC 卡

按规约第 2.3.2 节列出主要字段和关联。各图可重复引用同一实体。

| 图号 | 模型 | 类图 | 职责 |
|---|---|---|---|
| 图 6 | 身份与会话 | [源码](class-01-account.puml) · [PNG](class-01-account.png) | [CRC](CRC-account.md) |
| 图 7 | 领域、项目与分组 | [源码](class-02-project.puml) · [PNG](class-02-project.png) | [CRC](CRC-project.md) |
| 图 8 | 待办、清单、标签与周期 | [源码](class-03-task-planning.puml) · [PNG](class-03-task-planning.png) | [CRC](CRC-task-planning.md) |
| 图 9 | 日历、定时记录与提醒 | [源码](class-04-schedule.puml) · [PNG](class-04-schedule.png) | [CRC](CRC-schedule.md) |
| 图 10 | 共享项目、成员与日程 | [源码](class-05-collaboration.puml) · [PNG](class-05-collaboration.png) | [CRC](CRC-collaboration.md) |

图 8 和图 9 的 TaskItem 指向同一待办。完整非全天时段生成同 ID 的 PersonalSchedule，供日历与提醒使用。SharedSchedule 属于共享项目，访问范围由 Membership 和 ScheduleRecipient 共同约束。

[原全系统概览](class-00-overview.png)及其[源码](class-00-overview.puml)保留作历史参考，未计入本版五张类图。旧名 User、Task、ProjectMembership 对应当前 AppUser、TaskItem、Membership。用例与实体的具体对应见[实体核对](../uc/实体核对.md)。
