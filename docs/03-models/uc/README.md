# Dayline 用例模型（实体核对版）

4 个用例分区、37 个功能用例，对应原 46 个验收场景。2 项非功能验收不参与实体计数。参见[实体核对与合并记录](实体核对.md)和[验收追溯](../../02-requirements/验收追溯.md)。在项目根目录运行 `python scripts/check_uc_entities.py` 可复核。

## 参与者与权限

| 参与者 | 行为与权限 |
|---|---|
| **未登录访客** | 可直接打开免登录工作区，或进入登录与注册引导，通过本地账号密码完成注册或登录（`UC01`） |
| **已登录用户** | 使用个人功能、创建共享项目、接受发给本人的邀请和退出登录 |
| **个人用户** | 管理本人的领域分区、个人项目、分组、待办事项、标签及提醒，使用智能视图并接收提醒通知 |
| **共享项目发起者** | 创建共享项目后取得该项目身份，具备邀请成员、发布全体/定向日程及维护可访问日程的权限 |
| **共享项目参与者** | 接受邀请后取得该项目身份，加入后可执行与发起者相同的成员操作 |
| **Windows 系统通知服务** | 接收桌面客户端分发的到期提醒请求，弹出系统级日程通知弹窗并支持点击唤起详情（`UC45`） |

---

## 用例图索引（共 4 张，覆盖 37 个功能用例）

| 图号 | 子系统 | 覆盖用例 | PlantUML 源码 | 预览图 |
|---|---|---|---|---|
| 图 1-1 | 用户与账号管理 | UC01、UC40 | [UC-01-account.puml](UC-01-account.puml) | [PNG](UC-01-account.png) |
| 图 1-2 | 个人项目管理 | UC03–UC09 | [UC-02-project.puml](UC-02-project.puml) | [PNG](UC-02-project.png) |
| 图 1-3 | 待办事项与个人规划 | UC10–UC20、UC25–UC27、UC29–UC30、UC43–UC45 | [PlantUML](UC-03-task-planning.puml) | [PNG](UC-03-task-planning.png) |
| 图 1-4 | 共享协作管理 | UC31–UC39 | [UC-05-collaboration.puml](UC-05-collaboration.puml) | [PNG](UC-05-collaboration.png) |

---

## 个人规划的业务边界

[可缩放 SVG](UC-03-task-planning.svg)

![待办事项与个人规划](UC-03-task-planning.png)

- 左侧管理待办事项，右侧通过收件箱、日期视图和日历组织同一批记录。两个框是同一工作区的功能分组。共享项目日程仍由协作服务处理。
- [日历](../../../src/Dayline.Client/MainWindow.Calendar.cs)按开始日、截止日及两者之间的日期查找待办，全天优先。列表和日历共用 [TaskLine 与 EditTask](../../../src/Dayline.Client/MainWindow.Tasks.cs)。原日程的创建、编辑、删除、完成分别复用 UC11、UC12、UC14、UC13。UC20 负责选日、查看和进入这些操作。
- [编辑器](../../../src/Dayline.Client/TaskWorkspace.xaml.cs)允许只填日期；填写时刻必须有对应日期。全天保留日期、清空时刻，待定清空日期和时刻。完整的非全天时段由 [TodoCalendar](../../../src/Dayline.Local/TodoCalendar.cs) 维护同 ID 的 PersonalSchedule，供提醒使用。移除时段前若有待发提醒，须确认取消。启动时旧个人日程按原 ID 导入待办。
- UC18 在选择项目标签时扩展 UC10。UC44 在日历行具有定时记录时扩展 UC20。领取有效提醒后，UC45 调用 Windows 通知，未把通知服务当作实体。

## 活动图

图 1　系统总体流程　[源码](activity-00-overview.puml) · [PNG](activity-00-overview.png)

每个用例的交互顺序见[时序图](../sequence/README.md)。

| 用例 | 名称 | 图号 | 文件 |
|---|---|---|---|
| UC01 | 账号注册与登录 | UC01-A | [源码](activity-UC01-login.puml) · [PNG](activity-UC01-login.png) |
| UC03 | 浏览领域与项目列表 | UC03-A | [源码](activity-UC03-areas.puml) · [PNG](activity-UC03-areas.png) |
| UC04 | 创建个人项目 | UC04-A | [源码](activity-UC04-project-create.puml) · [PNG](activity-UC04-project-create.png) |
| UC05 | 查看项目详情 | UC05-A | [源码](activity-UC05-project-detail.puml) · [PNG](activity-UC05-project-detail.png) |
| UC06 | 编辑项目信息 | UC06-A | [源码](activity-UC06-project-edit.puml) · [PNG](activity-UC06-project-edit.png) |
| UC07 | 完成或归档项目 | UC07-A | [源码](activity-UC07-project-close.puml) · [PNG](activity-UC07-project-close.png) |
| UC08 | 管理领域分区 | UC08-A | [源码](activity-UC08-area-edit.puml) · [PNG](activity-UC08-area-edit.png) |
| UC09 | 管理项目内分组标题 | UC09-A | [源码](activity-UC09-heading.puml) · [PNG](activity-UC09-heading.png) |
| UC10 | 查看待办事项列表 | UC10-A | [源码](activity-UC10-todo-list.puml) · [PNG](activity-UC10-todo-list.png) |
| UC11 | 新建待办事项 | UC11-A | [源码](activity-UC11-todo-create.puml) · [PNG](activity-UC11-todo-create.png) |
| UC12 | 编辑待办事项 | UC12-A | [源码](activity-UC12-todo-edit.puml) · [PNG](activity-UC12-todo-edit.png) |
| UC13 | 完成或撤销完成 | UC13-A | [源码](activity-UC13-todo-complete.puml) · [PNG](activity-UC13-todo-complete.png) |
| UC14 | 删除待办事项 | UC14-A | [源码](activity-UC14-todo-delete.puml) · [PNG](activity-UC14-todo-delete.png) |
| UC15 | 管理标签与关联 | UC15-A | [源码](activity-UC15-tags.puml) · [PNG](activity-UC15-tags.png) |
| UC16 | 维护核对清单 | UC16-A | [源码](activity-UC16-checklist.puml) · [PNG](activity-UC16-checklist.png) |
| UC17 | 设置重复规则与生成下一期 | UC17-A | [源码](activity-UC17-recurrence.puml) · [PNG](activity-UC17-recurrence.png) |
| UC18 | 按项目标签筛选 | UC18-A | [源码](activity-UC18-filter.puml) · [PNG](activity-UC18-filter.png) |
| UC19 | 移动至项目或分组 | UC19-A | [源码](activity-UC19-move.puml) · [PNG](activity-UC19-move.png) |
| UC20 | 按日历查看与操作待办事项 | UC20-A | [源码](activity-UC20-calendar.puml) · [PNG](activity-UC20-calendar.png) |
| UC25 | 查看今天与安排日期时间 | UC25-A | [源码](activity-UC25-today.puml) · [PNG](activity-UC25-today.png) |
| UC26 | 查看即将到来与截止事项 | UC26-A | [源码](activity-UC26-upcoming.puml) · [PNG](activity-UC26-upcoming.png) |
| UC27 | 搜索待办事项、项目与标签 | UC27-A | [源码](activity-UC27-search.puml) · [PNG](activity-UC27-search.png) |
| UC29 | 收集并整理收件箱事项 | UC29-A | [源码](activity-UC29-inbox.puml) · [PNG](activity-UC29-inbox.png) |
| UC30 | 浏览随时、待定与日志簿 | UC30-A | [源码](activity-UC30-history.puml) · [PNG](activity-UC30-history.png) |
| UC31 | 创建共享项目 | UC31-A | [源码](activity-UC31-shared-project.puml) · [PNG](activity-UC31-shared-project.png) |
| UC32 | 邀请成员 | UC32-A | [源码](activity-UC32-invite.puml) · [PNG](activity-UC32-invite.png) |
| UC33 | 接受邀请并加入项目 | UC33-A | [源码](activity-UC33-accept.puml) · [PNG](activity-UC33-accept.png) |
| UC34 | 查看项目日程 | UC34-A | [源码](activity-UC34-shared-list.puml) · [PNG](activity-UC34-shared-list.png) |
| UC35 | 向全体成员发布共享日程 | UC35-A | [源码](activity-UC35-publish.puml) · [PNG](activity-UC35-publish.png) |
| UC36 | 修改已发布日程 | UC36-A | [源码](activity-UC36-shared-edit.puml) · [PNG](activity-UC36-shared-edit.png) |
| UC37 | 取消已发布日程 | UC37-A | [源码](activity-UC37-cancel.puml) · [PNG](activity-UC37-cancel.png) |
| UC38 | 标记项目日程完成 | UC38-A | [源码](activity-UC38-shared-complete.puml) · [PNG](activity-UC38-shared-complete.png) |
| UC39 | 向指定成员发布日程 | UC39-A | [源码](activity-UC39-shared-schedule.puml) · [PNG](activity-UC39-shared-schedule.png) |
| UC40 | 管理账号资料与登录会话 | UC40-A | [源码](activity-UC40-profile.puml) · [PNG](activity-UC40-profile.png) |
| UC43 | 管理待办事项分类 | UC43-A | [源码](activity-UC43-category.puml) · [PNG](activity-UC43-category.png) |
| UC44 | 设置或取消提醒 | UC44-A | [源码](activity-UC44-reminder.puml) · [PNG](activity-UC44-reminder.png) |
| UC45 | 接收提醒与桌面通知 | UC45-A | [源码](activity-UC45-notification.puml) · [PNG](activity-UC45-notification.png) |

## 既有增量（保留原始交付编号）

| 增量 | 首次交付的功能用例 | 验收重点 |
|---|---|---|
| **v0.1 个人今日规划** | `UC01–UC16`、`UC19–UC26`、`UC28–UC30` | 收件箱收集归类、个人项目进度与日志簿、个人日程维护与完成、`AT-NFR01-01`、`AT-NFR02-01/02/04` |
| **v0.2 重复计划与快速检索** | `UC17`、`UC18`、`UC27` | 顶部标签筛选、全局搜索与快捷查询、重复任务同周期防重（`AT-NFR02-03`） |
| **v0.3 共享项目日程** | `UC31–UC39` | 共享项目创建/邀请/接受、全体与定向日程发布隔离与完成同步（`AT-NFR01-02/03`、`AT-NFR02-04`） |
| **v0.4 账号与日程扩展** | `UC40–UC46` | 验证个人资料隔离、其他设备会话撤销、分类删除保留日程、到期提醒防重与 Windows 日程通知弹窗 |
