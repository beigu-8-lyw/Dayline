# 智能视图、日期解析与全局快速搜索模块 CRC 卡

| 文档属性 | 内容 |
|---|---|
| 所属模块 | 智能时间视图、自然语言日期解析与全局快速搜索模块 |
| 关联用例 | UC25（查看今天）、UC26（查看即将到来与截止视图）、UC27（全局快速搜索）、UC28（设置任务或日程日期）、UC29（收件箱快速收集与整理）、UC30（浏览随时、某天与日志簿） |
| 关联规则 | BR02、BR10、BR12–BR15、BR17、BR18、NFR01（AT-NFR01-01）、NFR02（AT-NFR02-01/02） |
| 关联类图 | [class-04-planning.puml](class-04-planning.puml) / [PNG](class-04-planning.png) |

---

## 1. CRC 卡清单

### CRC-V01：SmartViewQueryService（智能时间视图服务 `<<DomainService>>`）

| 类名（Class） | SmartViewQueryService |
|---|---|
| **职责（Responsibilities）** | **协作者（Collaborators）** |
| - 以当前用户会话与归属为边界，按用户时区自然日聚合「今天」看板：当天计划或当天截止的未完成任务、与当天相交的个人日程及临期/逾期角标（BR02、BR13、UC25） | `Task`、`PersonalSchedule` |
| - 聚合「即将到来」时间线（未来已排期任务、重复任务计划与未来个人日程）及「截止视图」（临期与逾期任务，UC26） | `PersonalProject` |
| - 聚合「收件箱」（无项目待办及待整理计数，UC29）、「随时」（活跃未搁置待办）、「某天」（暂缓待办）及「日志簿」（已完成任务及已完成/已归档项目，UC30） | `TodayBoardSnapshot`、`UpcomingSnapshot`、`DeadlineSnapshot`、`InboxSnapshot`、`LogbookSnapshot` |
| - 严格遵守 BR14：不复制或缓存独立业务副本，视图中的完成、改期与移动操作直接作用于原记录，重新查询时反映一致结果（AT-NFR02-01） | |

---

### CRC-V02：TodayBoardSnapshot / UpcomingSnapshot / DeadlineSnapshot / InboxSnapshot / LogbookSnapshot（视图只读快照 `<<ValueObject>>`）

| 类名（Class） | 各类智能视图只读快照（ValueObject） |
|---|---|
| **职责（Responsibilities）** | **协作者（Collaborators）** |
| - 封装单次智能视图查询的结构化展示数据（如今日角标数、任务列表、日程列表、收件箱待整理数、日志簿历史项目与任务），本身不持有持久化所有权（BR14） | `SmartViewQueryService` |
| - 携带原实体引用以便用户从视图直接进入原任务/日程详情或执行快捷完成、改期与移动 | `Task`、`PersonalSchedule`、`PersonalProject` |

---

### CRC-V03：NaturalDateParser（自然语言日期解析服务 `<<DomainService>>`）

| 类名（Class） | NaturalDateParser |
|---|---|
| **职责（Responsibilities）** | **协作者（Collaborators）** |
| - 在创建或编辑本人任务与个人日程时，结合明确参考日期（`refDate`）和用户时区（`tz`），将中英文自然语言或日历输入解析为可确认的具体日期（UC28、BR15） | `ParsedDateResult` |
| - 对无法识别或存在歧义的输入返回 `AMBIGUOUS` / `UNRECOGNIZED` 状态并提示用户重输或改用日历选择，绝不静默写入错误日期，原日期保持不变（BR12、BR15、AT-NFR02-02） | `DateParseStatus` |

---

### CRC-V04：ParsedDateResult（日期解析结果 `<<ValueObject>>`）

| 类名（Class） | ParsedDateResult |
|---|---|
| **职责（Responsibilities）** | **协作者（Collaborators）** |
| - 封装原始输入文本、解析状态（`RESOLVED` / `AMBIGUOUS` / `UNRECOGNIZED`）、目标具体日期及面向用户的可读确认说明（UC28、BR15） | `NaturalDateParser`、`DateParseStatus` |
| - 仅在用户明确确认具体日期后，由调用方交由 `Task.setDates()` 或 `PersonalSchedule.update()` 执行目标对象的日期合法性校验并保存 | |

---

### CRC-V05：QuickSearchService（全局快速搜索与快捷查询服务 `<<DomainService>>`）

| 类名（Class） | QuickSearchService |
|---|---|
| **职责（Responsibilities）** | **协作者（Collaborators）** |
| - 仅在当前登录用户本人资源范围内检索个人项目、项目分组标题、任务与标签（BR02、BR18、AT-NFR01-01），不越权暴露他人数据 | `PersonalProject`、`ProjectHeading`、`Task`、`Tag` |
| - 识别「明天」「截止日期」「重复」等快捷查询指令并路由至对应视图或筛选结果，同时不干扰普通输入框文本编辑（BR18、UC27） | `QuickQueryKeyword`、`SearchResultBundle` |
| - 保持与原记录一致：任务删除、改期或停用重复规则后，再次检索即时反映变更结果（BR14、AT-UC14） | |

---

## 2. 关键业务规则与类职责映射

| 业务规则 / NFR | 落实类与设计要点 |
|---|---|
| **BR02 / AT-NFR01-01**（个人视图与搜索隔离） | `SmartViewQueryService` 与 `QuickSearchService` 所有查询入口均以已鉴权 `user` 为强制过滤条件，未登录或跨账号请求直接拒绝 |
| **BR13**（今日看板与跨午夜日程） | `SmartViewQueryService.queryToday(user, refDate, tz)` 按用户时区自然日聚合当天计划/截止任务、相交个人日程及临期/逾期角标 |
| **BR14 / AT-NFR02-01**（视图不复制原记录） | 智能视图与搜索结果全部建模为无状态 `<<DomainService>>` + 只读 `<<ValueObject>>`，任何状态变更直写原实体 |
| **BR15 / AT-NFR02-02**（自然语言确认后写入） | `NaturalDateParser.parse()` 输出 `ParsedDateResult` 供用户确认；歧义或无法识别时不修改原日期 |
| **BR18**（搜索范围与快捷查询） | `QuickSearchService` 限定检索本人的 `PersonalProject`、`ProjectHeading`、`Task`、`Tag`，并通过 `QuickQueryKeyword` 识别「明天 / 截止日期 / 重复」 |
