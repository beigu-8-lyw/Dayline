# Dayline 需求分析模型

[需求分析规约](../../Dayline-需求（分析）规约（说明书）.docx) 第 2 章的图按文档编号索引。每张 PNG 和同名 PlantUML 文件配对。原验收编号见[验收追溯](../02-requirements/验收追溯.md)。

| 图号 | 模型 | 数量 |
|---|---|---:|
| 图 1、UCxx-A | [总体流程与用例活动图](uc/README.md#活动图) | 38 |
| 图 2–5 | [用例图](uc/README.md) | 4 |
| 图 6–10 | [领域类图](class/README.md) | 5 |
| 图 11–18 | [状态图](state/README.md) | 8 |
| UCxx-B | [用例时序图](sequence/README.md) | 37 |

## 按用例查图

| 用例 | 业务目标 | 活动图 | 时序图 |
|---|---|---|---|
| UC01 | 账号注册与登录 | [源码](uc/activity-UC01-login.puml) · [PNG](uc/activity-UC01-login.png) | [源码](sequence/sequence-UC01-login.puml) · [PNG](sequence/sequence-UC01-login.png) |
| UC03 | 浏览领域与项目列表 | [源码](uc/activity-UC03-areas.puml) · [PNG](uc/activity-UC03-areas.png) | [源码](sequence/sequence-UC03-areas.puml) · [PNG](sequence/sequence-UC03-areas.png) |
| UC04 | 创建个人项目 | [源码](uc/activity-UC04-project-create.puml) · [PNG](uc/activity-UC04-project-create.png) | [源码](sequence/sequence-UC04-project-create.puml) · [PNG](sequence/sequence-UC04-project-create.png) |
| UC05 | 查看项目详情 | [源码](uc/activity-UC05-project-detail.puml) · [PNG](uc/activity-UC05-project-detail.png) | [源码](sequence/sequence-UC05-project-detail.puml) · [PNG](sequence/sequence-UC05-project-detail.png) |
| UC06 | 编辑项目信息 | [源码](uc/activity-UC06-project-edit.puml) · [PNG](uc/activity-UC06-project-edit.png) | [源码](sequence/sequence-UC06-project-edit.puml) · [PNG](sequence/sequence-UC06-project-edit.png) |
| UC07 | 完成或归档项目 | [源码](uc/activity-UC07-project-close.puml) · [PNG](uc/activity-UC07-project-close.png) | [源码](sequence/sequence-UC07-project-close.puml) · [PNG](sequence/sequence-UC07-project-close.png) |
| UC08 | 管理领域分区 | [源码](uc/activity-UC08-area-edit.puml) · [PNG](uc/activity-UC08-area-edit.png) | [源码](sequence/sequence-UC08-area-edit.puml) · [PNG](sequence/sequence-UC08-area-edit.png) |
| UC09 | 管理项目内分组标题 | [源码](uc/activity-UC09-heading.puml) · [PNG](uc/activity-UC09-heading.png) | [源码](sequence/sequence-UC09-heading.puml) · [PNG](sequence/sequence-UC09-heading.png) |
| UC10 | 查看待办事项列表 | [源码](uc/activity-UC10-todo-list.puml) · [PNG](uc/activity-UC10-todo-list.png) | [源码](sequence/sequence-UC10-todo-list.puml) · [PNG](sequence/sequence-UC10-todo-list.png) |
| UC11 | 新建待办事项 | [源码](uc/activity-UC11-todo-create.puml) · [PNG](uc/activity-UC11-todo-create.png) | [源码](sequence/sequence-UC11-todo-create.puml) · [PNG](sequence/sequence-UC11-todo-create.png) |
| UC12 | 编辑待办事项 | [源码](uc/activity-UC12-todo-edit.puml) · [PNG](uc/activity-UC12-todo-edit.png) | [源码](sequence/sequence-UC12-todo-edit.puml) · [PNG](sequence/sequence-UC12-todo-edit.png) |
| UC13 | 完成或撤销完成 | [源码](uc/activity-UC13-todo-complete.puml) · [PNG](uc/activity-UC13-todo-complete.png) | [源码](sequence/sequence-UC13-todo-complete.puml) · [PNG](sequence/sequence-UC13-todo-complete.png) |
| UC14 | 删除待办事项 | [源码](uc/activity-UC14-todo-delete.puml) · [PNG](uc/activity-UC14-todo-delete.png) | [源码](sequence/sequence-UC14-todo-delete.puml) · [PNG](sequence/sequence-UC14-todo-delete.png) |
| UC15 | 管理标签与关联 | [源码](uc/activity-UC15-tags.puml) · [PNG](uc/activity-UC15-tags.png) | [源码](sequence/sequence-UC15-tags.puml) · [PNG](sequence/sequence-UC15-tags.png) |
| UC16 | 维护核对清单 | [源码](uc/activity-UC16-checklist.puml) · [PNG](uc/activity-UC16-checklist.png) | [源码](sequence/sequence-UC16-checklist.puml) · [PNG](sequence/sequence-UC16-checklist.png) |
| UC17 | 设置重复规则与生成下一期 | [源码](uc/activity-UC17-recurrence.puml) · [PNG](uc/activity-UC17-recurrence.png) | [源码](sequence/sequence-UC17-recurrence.puml) · [PNG](sequence/sequence-UC17-recurrence.png) |
| UC18 | 按项目标签筛选 | [源码](uc/activity-UC18-filter.puml) · [PNG](uc/activity-UC18-filter.png) | [源码](sequence/sequence-UC18-filter.puml) · [PNG](sequence/sequence-UC18-filter.png) |
| UC19 | 移动至项目或分组 | [源码](uc/activity-UC19-move.puml) · [PNG](uc/activity-UC19-move.png) | [源码](sequence/sequence-UC19-move.puml) · [PNG](sequence/sequence-UC19-move.png) |
| UC20 | 按日历查看与操作待办事项 | [源码](uc/activity-UC20-calendar.puml) · [PNG](uc/activity-UC20-calendar.png) | [源码](sequence/sequence-UC20-calendar.puml) · [PNG](sequence/sequence-UC20-calendar.png) |
| UC25 | 查看今天与安排日期时间 | [源码](uc/activity-UC25-today.puml) · [PNG](uc/activity-UC25-today.png) | [源码](sequence/sequence-UC25-today.puml) · [PNG](sequence/sequence-UC25-today.png) |
| UC26 | 查看即将到来与截止事项 | [源码](uc/activity-UC26-upcoming.puml) · [PNG](uc/activity-UC26-upcoming.png) | [源码](sequence/sequence-UC26-upcoming.puml) · [PNG](sequence/sequence-UC26-upcoming.png) |
| UC27 | 搜索待办事项、项目与标签 | [源码](uc/activity-UC27-search.puml) · [PNG](uc/activity-UC27-search.png) | [源码](sequence/sequence-UC27-search.puml) · [PNG](sequence/sequence-UC27-search.png) |
| UC29 | 收集并整理收件箱事项 | [源码](uc/activity-UC29-inbox.puml) · [PNG](uc/activity-UC29-inbox.png) | [源码](sequence/sequence-UC29-inbox.puml) · [PNG](sequence/sequence-UC29-inbox.png) |
| UC30 | 浏览随时、待定与日志簿 | [源码](uc/activity-UC30-history.puml) · [PNG](uc/activity-UC30-history.png) | [源码](sequence/sequence-UC30-history.puml) · [PNG](sequence/sequence-UC30-history.png) |
| UC31 | 创建共享项目 | [源码](uc/activity-UC31-shared-project.puml) · [PNG](uc/activity-UC31-shared-project.png) | [源码](sequence/sequence-UC31-shared-project.puml) · [PNG](sequence/sequence-UC31-shared-project.png) |
| UC32 | 邀请成员 | [源码](uc/activity-UC32-invite.puml) · [PNG](uc/activity-UC32-invite.png) | [源码](sequence/sequence-UC32-invite.puml) · [PNG](sequence/sequence-UC32-invite.png) |
| UC33 | 接受邀请并加入项目 | [源码](uc/activity-UC33-accept.puml) · [PNG](uc/activity-UC33-accept.png) | [源码](sequence/sequence-UC33-accept.puml) · [PNG](sequence/sequence-UC33-accept.png) |
| UC34 | 查看项目日程 | [源码](uc/activity-UC34-shared-list.puml) · [PNG](uc/activity-UC34-shared-list.png) | [源码](sequence/sequence-UC34-shared-list.puml) · [PNG](sequence/sequence-UC34-shared-list.png) |
| UC35 | 向全体成员发布共享日程 | [源码](uc/activity-UC35-publish.puml) · [PNG](uc/activity-UC35-publish.png) | [源码](sequence/sequence-UC35-publish.puml) · [PNG](sequence/sequence-UC35-publish.png) |
| UC36 | 修改已发布日程 | [源码](uc/activity-UC36-shared-edit.puml) · [PNG](uc/activity-UC36-shared-edit.png) | [源码](sequence/sequence-UC36-shared-edit.puml) · [PNG](sequence/sequence-UC36-shared-edit.png) |
| UC37 | 取消已发布日程 | [源码](uc/activity-UC37-cancel.puml) · [PNG](uc/activity-UC37-cancel.png) | [源码](sequence/sequence-UC37-cancel.puml) · [PNG](sequence/sequence-UC37-cancel.png) |
| UC38 | 标记项目日程完成 | [源码](uc/activity-UC38-shared-complete.puml) · [PNG](uc/activity-UC38-shared-complete.png) | [源码](sequence/sequence-UC38-shared-complete.puml) · [PNG](sequence/sequence-UC38-shared-complete.png) |
| UC39 | 向指定成员发布日程 | [源码](uc/activity-UC39-shared-schedule.puml) · [PNG](uc/activity-UC39-shared-schedule.png) | [源码](sequence/sequence-UC39-shared-schedule.puml) · [PNG](sequence/sequence-UC39-shared-schedule.png) |
| UC40 | 管理账号资料与登录会话 | [源码](uc/activity-UC40-profile.puml) · [PNG](uc/activity-UC40-profile.png) | [源码](sequence/sequence-UC40-profile.puml) · [PNG](sequence/sequence-UC40-profile.png) |
| UC43 | 管理待办事项分类 | [源码](uc/activity-UC43-category.puml) · [PNG](uc/activity-UC43-category.png) | [源码](sequence/sequence-UC43-category.puml) · [PNG](sequence/sequence-UC43-category.png) |
| UC44 | 设置或取消提醒 | [源码](uc/activity-UC44-reminder.puml) · [PNG](uc/activity-UC44-reminder.png) | [源码](sequence/sequence-UC44-reminder.puml) · [PNG](sequence/sequence-UC44-reminder.png) |
| UC45 | 接收提醒与桌面通知 | [源码](uc/activity-UC45-notification.puml) · [PNG](uc/activity-UC45-notification.png) | [源码](sequence/sequence-UC45-notification.puml) · [PNG](sequence/sequence-UC45-notification.png) |

## 渲染说明

本次同步的 88 张活动图、类图、状态图和时序图采用规约中嵌入的黑白 PNG。源码使用 UTF-8，渲染环境为 PlantUML 1.2025.4、Graphviz 2.44.1 和华文楷体（STKaiti）。默认渲染带灰阶抗锯齿，规约将白底灰度值大于 185 的像素设为白色，其余设为黑色。

在仓库根目录运行以下命令可将单张图渲染到独立的 preview 目录。请将 plantuml.jar 替换为本机文件路径。

```shell
java -jar plantuml.jar -charset UTF-8 -tpng -o preview docs/03-models/uc/activity-UC20-calendar.puml
```
