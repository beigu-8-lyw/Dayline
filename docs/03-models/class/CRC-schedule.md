# 个人日程管理子系统 CRC 卡

UC20–UC24、UC43–UC46 · [图源](class-04-schedule.puml) · [PNG](class-04-schedule.png)

## 实体与协作职责

### CRC-S01：PersonalSchedule（个人日程）

| 类名（Class） | PersonalSchedule |
|---|---|
| **职责（Responsibilities）** | **协作者（Collaborators）** |
| - 维护所属用户（BR01、BR02）、非空标题（BR04）、可选说明、明确起止时间（`endTime > startTime`，BR07）及完成状态（初始未完成） | `User` |
| - 支持按用户时区判定日程是否与指定自然日相交，保证跨午夜日程在其相交的两个自然日均可查到（BR13、UC20） | |
| - 支持修改原记录时段或说明、确认后删除，以及通过手动操作标记完成（重复标记保留原记录与时间，BR07、UC21–UC24、AT-NFR02-04） | |
| 校验分类归属，改期取消越界提醒，完成时取消待发项，删除时清理提醒 | ScheduleCategory、ScheduleReminder |

---

### CRC-S04：ScheduleCategory（日程分类）

| 职责 | 协作者 |
|---|---|
| UC43 维护本人分类名、颜色与顺序，校验名称非空且账号内唯一 | User |
| 仅关联本人日程。删除分类前解除所有关联，保留日程及提醒 | PersonalSchedule |

### CRC-S05：ScheduleReminder（日程提醒）

| 职责 | 协作者 |
|---|---|
| UC44 校验提醒时间与日程状态，按日程、时刻和渠道去重，允许取消 | PersonalSchedule |
| UC45–UC46 校验本人会话，领取时原子更新状态，客户端针对新领取提醒调用 Windows 系统通知弹窗展示日程标题与开始时间并支持点击定位，过期取消，失败留痕 | UserSession、PersonalSchedule |

## 业务规则追溯

| 规则 | 职责 |
|---|---|
| **BR01 / BR02**（归属边界清晰） | `PersonalSchedule` 强归属 `User`；`SharedSchedule` 强归属 `SharedProject`，两者实体独立，权限模型互不混淆 |
| **BR07**（时间合法、手动完成与取消约束） | `validateTimeRange()` 强制 `endTime > startTime`；个人日程与共享日程均手动完成且幂等；`SharedSchedule.status == CANCELLED` 时拒绝 `markCompleted()` |
| **BR11**（删除/取消确认） | 个人日程删除与共享日程取消均需先明确目标并取得用户确认 |
| **BR13**（跨午夜日程查询） | `PersonalSchedule.intersectsDate(date, tz)` 按用户时区计算日程区间与目标自然日区间的交集（AT-UC20） |
| **AT-NFR02-04**（完成状态跨视图一致） | 个人日程与定向共享日程的 `markCompleted()` 直接更新原记录，列表与详情读取同一状态且定向范围保持不变 |
| BR21 | 分类归属本人，每条日程至多一个分类。删除分类只解除关联，保留日程和提醒。 |
| BR22 | 仅本人未完成日程可设应用内提醒。同一日程、时刻与渠道唯一，领取时复核归属、状态和有效时段，原子防重。 |
