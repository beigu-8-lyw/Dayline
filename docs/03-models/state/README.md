# Dayline 状态图

沿用已有文件名，表中图号对应规约第 2.3.3 节。

| 图号 | 对象 | 用例 | 文件 |
|---|---|---|---|
| 图 11 | 登录会话 | UC01、UC40 | [源码](state-05-session.puml) · [PNG](state-05-session.png) |
| 图 12 | 个人项目 | UC04、UC07 | [源码](state-03-personal-project.puml) · [PNG](state-03-personal-project.png) |
| 图 13 | 待办完成与删除 | UC11、UC13、UC14 | [源码](state-02-task.puml) · [PNG](state-02-task.png) |
| 图 14 | 待办与定时记录 | UC11、UC12、UC14、UC25 | [源码](state-06-todo-calendar.puml) · [PNG](state-06-todo-calendar.png) |
| 图 15 | 提醒领取 | UC44、UC45 | [源码](state-07-reminder.puml) · [PNG](state-07-reminder.png) |
| 图 16 | 邀请 | UC32、UC33 | [源码](state-01-invitation.puml) · [PNG](state-01-invitation.png) |
| 图 17 | 共享日程 | UC35–UC39 | [源码](state-04-shared-schedule.puml) · [PNG](state-04-shared-schedule.png) |
| 图 18 | 重复规则 | UC13、UC17 | [源码](state-08-recurrence.puml) · [PNG](state-08-recurrence.png) |

收件箱、今天和日志簿属于查询视图。切换视图不会改变待办的完成状态。图 14 描述完整时段对应的同标识定时记录。图 15 的已领取表示客户端领取成功，系统通知的展示与回退见 [UC45 时序图](../sequence/sequence-UC45-notification.png)。

成员访问共享日程时须同时满足成员资格和发布范围。已完成的日程仍可取消，已取消的日程不能再完成。
