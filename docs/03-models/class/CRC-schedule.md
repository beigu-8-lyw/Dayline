# 个人日程与共享项目日程模块 CRC 卡

| 文档属性 | 内容 |
|---|---|
| 所属模块 | 个人日程与共享项目日程模块 |
| 关联用例 | UC20–UC24（查看/创建/编辑/删除/完成个人日程）、UC34–UC39（查看/全体发布/修改/取消/完成/定向发布共享项目日程） |
| 关联规则 | BR01–BR04、BR07、BR10–BR14、NFR01（AT-NFR01-01..03）、NFR02（AT-NFR02-04） |
| 关联类图 | [class-03-schedule.puml](class-03-schedule.puml) / [PNG](class-03-schedule.png) |

---

## 1. CRC 卡清单

### CRC-S01：PersonalSchedule（个人日程）

| 类名（Class） | PersonalSchedule |
|---|---|
| **职责（Responsibilities）** | **协作者（Collaborators）** |
| - 维护所属用户（BR01、BR02）、非空标题（BR04）、可选说明、明确起止时间（`endTime > startTime`，BR07）及完成状态（初始未完成） | `User` |
| - 支持按用户时区判定日程是否与指定自然日相交，保证跨午夜日程在其相交的两个自然日均可查到（BR13、UC20） | |
| - 支持修改原记录时段或说明、确认后删除，以及通过手动操作标记完成（重复标记保留原记录与时间，BR07、UC21–UC24、AT-NFR02-04） | |

---

### CRC-S02：SharedSchedule（共享项目日程）

| 类名（Class） | SharedSchedule |
|---|---|
| **职责（Responsibilities）** | **协作者（Collaborators）** |
| - 维护所属共享项目（BR01）、发布者账号、非空标题（BR04）、起止时间（`endTime > startTime`，BR07）、发布范围（`ALL_MEMBERS` / `TARGETED_MEMBERS`）与生命周期状态（`PUBLISHED` / `COMPLETED` / `CANCELLED`） | `SharedProject`、`User` |
| - 在列表、详情及所有维护操作中一致校验操作者当前有效项目成员资格与发布范围：`ALL_MEMBERS` 对项目全体有效成员开放，`TARGETED_MEMBERS` 仅对有效发布者及有效接收人开放（BR03、BR10、AT-NFR01-02/03） | `ScheduleRecipient` |
| - 修改已发布日程时作用于原记录，保留原标识、所属共享项目与发布范围不变（BR07、BR10、UC36） | `ScheduleScope`、`SharedScheduleStatus` |
| - 确认取消后将状态置为 `CANCELLED` 并退出有效日程列表，拒绝后续完成请求；对未取消日程支持标记完成并保持幂等，权限范围内成员读取同一状态（BR07、BR11、UC37–UC38、AT-NFR02-04） | |

---

### CRC-S03：ScheduleRecipient（定向日程接收人）

| 类名（Class） | ScheduleRecipient |
|---|---|
| **职责（Responsibilities）** | **协作者（Collaborators）** |
| - 记录定向共享项目日程（`scope = TARGETED_MEMBERS`）的指定接收成员清单与加入时间（UC39） | `SharedSchedule`、`User` |
| - 强制校验所有接收人均为所属共享项目的有效成员，名单非空且按用户去重（BR03） | `SharedProject` |
| - 协同 `SharedSchedule.canAccess(user)` 阻断未入选项目成员（包括非发布者且未入选的项目发起者）的读取与维护请求（AT-NFR01-03） | |

---

## 2. 关键业务规则与类职责映射

| 业务规则 / NFR | 落实类与设计要点 |
|---|---|
| **BR01 / BR02**（归属边界清晰） | `PersonalSchedule` 强归属 `User`；`SharedSchedule` 强归属 `SharedProject`，两者实体独立，权限模型互不混淆 |
| **BR03 / BR10**（成员资格与发布范围一致校验） | `SharedSchedule.canAccess(user)` 先校验 `SharedProject.isActiveMember(user)`，再按 `ScheduleScope` 与 `ScheduleRecipient` 判定访问权（AT-NFR01-02/03） |
| **BR07**（时间合法、手动完成与取消约束） | `validateTimeRange()` 强制 `endTime > startTime`；个人日程与共享日程均手动完成且幂等；`SharedSchedule.status == CANCELLED` 时拒绝 `markCompleted()` |
| **BR11**（删除/取消确认） | 个人日程删除与共享日程取消均需先明确目标并取得用户确认 |
| **BR13**（跨午夜日程查询） | `PersonalSchedule.intersectsDate(date, tz)` 按用户时区计算日程区间与目标自然日区间的交集（AT-UC20） |
| **AT-NFR02-04**（完成状态跨视图一致） | 个人日程与定向共享日程的 `markCompleted()` 直接更新原记录，列表与详情读取同一状态且定向范围保持不变 |
