# 待办事项与个人规划：日历及提醒 CRC 卡

UC20、UC43–UC45 · [图源](class-04-schedule.puml) · [PNG](class-04-schedule.png)

## 实体与协作职责

### CRC-S01：PersonalSchedule（待办的定时记录）

| 类名（Class） | PersonalSchedule |
|---|---|
| **职责（Responsibilities）** | **协作者（Collaborators）** |
| UC20 由日历读取同 ID 的定时记录，使用待办标题、完成状态、分类及本地时区转换后的起止时间。 | TaskItem、ScheduleCategory |
| UC11–UC14、UC25 保存完整非全天时段时创建或更新记录，删除待办或移除完整时段时移除定时记录。 | TaskItem |
| UC44、UC45 提供提醒校验所需的开始时刻、归属及完成状态。 | ScheduleReminder |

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
| UC45 核对本机日程及提醒，领取时原子更新状态，客户端针对新领取提醒调用 Windows 系统通知弹窗展示日程标题与开始时间并支持点击定位，过期取消，失败留痕 | PersonalSchedule |

## 业务规则追溯

| 规则 | 职责 |
|---|---|
| BR01、BR02 | 个人待办按本机工作区隔离，SharedSchedule 仍按共享项目和发布范围授权。 |
| BR07 | 同日填写起止时刻时截止须晚于开始。全天不填时刻，待定不填日期和时刻。 |
| BR11 | 确认删除待办。移除完整时段且存在待发提醒时，保存前确认取消提醒。 |
| BR13 | 日历按 TaskItem 开始日、截止日及二者之间的日期显示同一条待办（AT-UC20）。 |
| AT-NFR02-04 | 日历和列表复用待办完成操作，关联的定时记录同步完成状态。共享日程单独校验可见范围。 |
| BR21 | 一条待办至多一个分类。删除分类只解除关联，保留待办。 |
| BR22 | 提醒依赖完整时段，同一定时记录、时刻和渠道唯一。领取时复核归属、状态及有效时段。 |
