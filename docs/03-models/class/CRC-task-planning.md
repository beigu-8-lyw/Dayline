# 待办事项与个人规划：事项及视图 CRC 卡

UC10–UC19、UC25–UC27、UC29–UC30 · [图源](class-03-task-planning.puml) · [PNG](class-03-task-planning.png)

## 实体与协作职责

完整时段与提醒的协作见 [日历与提醒 CRC](CRC-schedule.md)。列表和日历使用同一标识。

### CRC-T01：TaskItem（待办事项，旧图名 Task）

| 类名（Class） | TaskItem |
|---|---|
| **职责（Responsibilities）** | **协作者（Collaborators）** |
| - 维护所属用户（BR01、BR02）、非空标题（BR04）、可选备注、完成状态与完成时间（初始未完成，BR05） | `User` |
| - 维护可选的个人项目与分组归属：收件箱待办事项可无项目归属；指定分组时强制校验分组归属同一项目（BR01、UC19、UC29） | `PersonalProject`、`ProjectHeading` |
| - 维护可选计划日期、截止日期与「待定」暂缓标记，强制校验 `plannedDate ≤ dueDate`（BR06、UC11–UC12、UC30） | `ChecklistItem` |
| - 执行标记完成或撤销完成（重复提交同一目标状态保留既有结果，BR05），并通知所属项目刷新进度圆环（BR17） | `Tag` |
| - 维护所属核对清单、标签关联与可选重复规则；完成重复待办事项时按规则判定下一周期实例生成（UC13、UC15–UC17） | `RecurrenceRule` |

---

### CRC-T02：ChecklistItem（核对清单项）

| 类名（Class） | ChecklistItem |
|---|---|
| **职责（Responsibilities）** | **协作者（Collaborators）** |
| - 维护所属待办事项、非空检查项内容（BR04）、勾选状态与排序序号（UC16） | `Task` |
| - 支持新增、编辑、切换勾选状态与单独删除，删除检查项不影响待办事项本身 | |
| - 严格遵守 BR16：勾选全部检查项时，所属 `Task` 的完成状态保持原值，不自动完成 | |

---

### CRC-T03：Tag（标签）

| 类名（Class） | Tag |
|---|---|
| **职责（Responsibilities）** | **协作者（Collaborators）** |
| - 维护所属用户与非空标签名称（BR04），用于标识、归类和筛选本人待办事项或个人项目（UC15、UC18） | `User` |
| - 支持新增、重命名、绑定、解绑及确认后删除；删除标签时保留已关联的待办事项与项目（BR11、UC15） | `Task`、`PersonalProject` |
| - 配合项目顶部标签筛选入口（UC18）及全局搜索（BR18），仅在本人资源范围内返回匹配结果 | |

---

### CRC-T04：RecurrenceRule（重复规则）

| 类名（Class） | RecurrenceRule |
|---|---|
| **职责（Responsibilities）** | **协作者（Collaborators）** |
| - 封装重复频率（`DAILY` / `WEEKLY` / `MONTHLY` / `YEARLY`）、正整数间隔、起始日期、可选结束日期（不得早于起始日期）与启用状态（BR19、UC17） | `Task` |
| - 在到达下一周期或当前期待办事项完成时计算下一次计划日期并触发生成新待办事项实例（继承项目、分组、标题、备注、标签和核对清单模板，且初始未完成） | `RecurrenceFrequency` |
| - 通过周期键去重校验保证同一周期内至多生成一条等价实例（BR19、AT-NFR02-03）；停用或超过结束日期后停止生成并保留已生成实例 | |

---

## 智能规划服务与值对象（不计入实体）

### CRC-V01：SmartViewQueryService（智能时间视图服务 `<<DomainService>>`）

| 类名（Class） | SmartViewQueryService |
|---|---|
| **职责（Responsibilities）** | **协作者（Collaborators）** |
| - 以当前个人工作区为边界，按用户时区自然日聚合「今天」看板：当天计划或当天截止的未完成待办事项及临期/逾期角标（BR02、BR13、UC25） | `Task`、`PersonalSchedule` |
| - 聚合「即将到来」时间线（未来已排期待办事项、重复计划，客户端不重复展示同 ID 定时记录）及「截止视图」（临期与逾期待办事项，UC26） | `PersonalProject` |
| - 聚合「收件箱」（无项目待办及待整理计数，UC29）、「随时」（活跃未搁置待办）、「待定」（暂缓待办）及「日志簿」（已完成待办事项及已完成/已归档项目，UC30） | `TodayBoardSnapshot`、`UpcomingSnapshot`、`DeadlineSnapshot`、`InboxSnapshot`、`LogbookSnapshot` |
| - 严格遵守 BR14：不复制或缓存独立业务副本，视图中的完成、改期与移动操作直接作用于原记录，重新查询时反映一致结果（AT-NFR02-01） | |

---

### CRC-V02：TodayBoardSnapshot / UpcomingSnapshot / DeadlineSnapshot / InboxSnapshot / LogbookSnapshot（视图只读快照 `<<ValueObject>>`）

| 类名（Class） | 各类智能视图只读快照（ValueObject） |
|---|---|
| **职责（Responsibilities）** | **协作者（Collaborators）** |
| - 封装单次智能视图查询的结构化展示数据（如今日角标数、待办事项列表、日程列表、收件箱待整理数、日志簿历史项目与待办事项），本身不持有持久化所有权（BR14） | `SmartViewQueryService` |
| - 携带原实体引用以便用户从视图直接进入原待办事项/日程详情或执行快捷完成、改期与移动 | `Task`、`PersonalSchedule`、`PersonalProject` |

---

### CRC-V03：NaturalDateParser（自然语言日期解析服务 `<<DomainService>>`）

| 类名（Class） | NaturalDateParser |
|---|---|
| **职责（Responsibilities）** | **协作者（Collaborators）** |
| - 在创建或编辑本人待办事项时，结合明确参考日期（`refDate`）和用户时区（`tz`），将中英文自然语言或日历输入解析为可确认的具体日期（UC25、BR15） | `ParsedDateResult` |
| - 对无法识别或存在歧义的输入返回 `AMBIGUOUS` / `UNRECOGNIZED` 状态并提示用户重输或改用日历选择，绝不静默写入错误日期，原日期保持不变（BR12、BR15、AT-NFR02-02） | `DateParseStatus` |

---

### CRC-V04：ParsedDateResult（日期解析结果 `<<ValueObject>>`）

| 类名（Class） | ParsedDateResult |
|---|---|
| **职责（Responsibilities）** | **协作者（Collaborators）** |
| - 封装原始输入文本、解析状态（`RESOLVED` / `AMBIGUOUS` / `UNRECOGNIZED`）、目标具体日期及面向用户的可读确认说明（UC25、BR15） | `NaturalDateParser`、`DateParseStatus` |
| - 仅在用户明确确认具体日期后，由调用方交由 `Task.setDates()` 或 `PersonalSchedule.update()` 执行目标对象的日期合法性校验并保存 | |

---

### CRC-V05：QuickSearchService（全局快速搜索与快捷查询服务 `<<DomainService>>`）

| 类名（Class） | QuickSearchService |
|---|---|
| **职责（Responsibilities）** | **协作者（Collaborators）** |
| - 仅在当前登录用户本人资源范围内检索个人项目、项目分组标题、待办事项与标签（BR02、BR18、AT-NFR01-01），不越权暴露他人数据 | `PersonalProject`、`ProjectHeading`、`Task`、`Tag` |
| - 识别「明天」「截止日期」「重复」等快捷查询指令并路由至对应视图或筛选结果，同时不干扰普通输入框文本编辑（BR18、UC27） | `QuickQueryKeyword`、`SearchResultBundle` |
| - 保持与原记录一致：待办事项删除、改期或停用重复规则后，再次检索即时反映变更结果（BR14、AT-UC14） | |

## 业务规则追溯

| 规则 | 职责 |
|---|---|
| **BR01**（账号归属与分组约束） | `User 1 *── 0..* Task` 强制归属账号；`PersonalProject 0..1 o── 0..* Task` 允许收件箱无项目待办；`Task.moveTo(project, heading)` 校验分组归属所选项目 |
| **BR04 / BR05**（非空与状态幂等） | `Task` 新建默认 `isCompleted = false`；`toggleComplete()` 记录/清除 `completedAt`，重复提交同一状态保留既有结果 |
| **BR06**（日期约束） | `Task.setDates(plannedDate, dueDate)` 校验两者同存时 `plannedDate <= dueDate`，失败按 BR12 保留原值 |
| **BR14 / BR17**（原记录同步与项目进度） | `Task` 作为单一数据源，编辑/完成/移动/删除后触发 `PersonalProject.calcProgress()` 与收件箱计数刷新（AT-NFR02-01） |
| **BR16**（核对清单独立） | `ChecklistItem.toggleCheck()` 仅变更自身 `isChecked`，绝不联动修改 `Task.isCompleted` |
| **BR19**（重复防重） | `RecurrenceRule.validate()` 校验间隔 > 0 与 `endDate >= startDate`；`triggerNextIfNeeded(cycleKey)` 结合 `hasInstanceForCycle()` 保证同周期幂等（AT-NFR02-03） |
| **BR02 / AT-NFR01-01**（个人视图与搜索隔离） | `SmartViewQueryService` 与 `QuickSearchService` 所有查询入口均以已鉴权 `user` 为强制过滤条件，未登录或跨账号请求直接拒绝 |
| **BR13**（今日看板与跨午夜日程） | `SmartViewQueryService.queryToday(user, refDate, tz)` 按用户时区自然日聚合当天计划/截止待办事项、相交定时记录及临期/逾期角标 |
| **BR14 / AT-NFR02-01**（视图不复制原记录） | 智能视图与搜索结果全部建模为无状态 `<<DomainService>>` + 只读 `<<ValueObject>>`，任何状态变更直写原实体 |
| **BR15 / AT-NFR02-02**（自然语言确认后写入） | `NaturalDateParser.parse()` 输出 `ParsedDateResult` 供用户确认；歧义或无法识别时不修改原日期 |
| **BR18**（搜索范围与快捷查询） | `QuickSearchService` 限定检索本人的 `PersonalProject`、`ProjectHeading`、`Task`、`Tag`，并通过 `QuickQueryKeyword` 识别「明天 / 截止日期 / 重复」 |
