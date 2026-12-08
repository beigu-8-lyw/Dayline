# 今日看板与快速规划模块 CRC 卡

| 文档属性 | 内容 |
|---|---|
| 所属模块 | 今日看板、日期规划、自然语言日期解析与全局快速搜索模块 |
| 关联用例 | UC29（查看今日看板）、UC30（查看指定日期计划与截止任务）、UC31（全局快速搜索）、UC34（设置任务或日程日期） |
| 关联规则 | BR13、BR14、BR15、BR18、NFR01 |
| 关联类图 | [class-04-planning.puml](class-04-planning.puml) / [PNG](class-04-planning.png) |

---

## 1. CRC 卡清单

### CRC-P01：TodayBoardAggregator（今日看板聚合器）

| 类名（Class） | TodayBoardAggregator（领域服务 / 视图聚合器） |
|---|---|
| **职责（Responsibilities）** | **协作者（Collaborators）** |
| - 按当前用户时区与自然日，跨有权访问的工作区聚合当日计划或当日截止的未完成任务，以及与当日相交的固定日程（UC29、BR13） | `User` |
| - 排除无关的未来任务，保证今日看板专注简洁（BR13） | `Workspace` |
| - 不复制任务或日程记录；用户在看板中完成任务或调整日期时，校验原工作区权限并直接更新原记录（BR14、NFR01） | `Task`、`ScheduleEvent` |
| - 产出 `DailyPlanSnapshot` 供界面渲染 | `DailyPlanSnapshot` |

---

### CRC-P02：DatePlanQueryService（日期计划与截止查询服务）

| 类名（Class） | DatePlanQueryService（领域服务） |
|---|---|
| **职责（Responsibilities）** | **协作者（Collaborators）** |
| - 按指定目标日期（如「明天」或日历所选日期）跨工作区查询对应待办任务与固定日程（UC30、BR14） | `User` |
| - 集中查询临期未完成任务（默认未来 7 天，阈值可配置）并明确区分已逾期任务，不误列无截止日期任务（UC30、BR13） | `Workspace` |
| - 查询已配置有效重复规则的有权访问任务（支持「重复」快捷查询，UC31、UC35） | `Task`、`ScheduleEvent` |
| - 严格执行权限过滤，不返回用户无权访问的资源，且查询不修改原数据（BR18） | `DailyPlanSnapshot`、`DeadlineOverview` |

---

### CRC-P03：QuickSearchService（全局快速搜索服务）

| 类名（Class） | QuickSearchService（领域服务） |
|---|---|
| **职责（Responsibilities）** | **协作者（Collaborators）** |
| - 在非文本编辑状态下响应打开搜索或直接输入，非阻塞实时匹配用户有权访问的任务与标签（UC31） | `User` |
| - 识别预定义快捷查询词（「明天」「截止日期」「重复」），路由至对应计划/截止/重复查询结果（UC31） | `DatePlanQueryService` |
| - 在搜索结果中标明来源工作区，且搜索及导航不修改原始数据（BR18） | `Task`、`Tag`、`Workspace` |
| - 成员资格或角色失效后立即停止呈现无权资源（BR18、NFR01） | `SearchResultItem`、`ShortcutKeyword` |

---

### CRC-P04：NaturalDateParser（自然语言日期解析器）

| 类名（Class） | NaturalDateParser（领域服务） |
|---|---|
| **职责（Responsibilities）** | **协作者（Collaborators）** |
| - 基于当前参考日期与用户时区，将自然语言（如「明天」「两周后」「in two weeks」「本月最后一个周三」）或日历点选解析为明确日期（UC34） | `ParsedDateResult` |
| - 生成可核对的日期解释供用户确认；无法识别或存在歧义时返回失败/歧义状态，禁止静默保存错误日期（BR15） | `Task`、`ScheduleEvent` |

---

### CRC-P05：DailyPlanSnapshot / DeadlineOverview / SearchResultItem / ParsedDateResult（只读视图与值对象）

| 类名（Class） | 规划与搜索视图值对象族 |
|---|---|
| **职责（Responsibilities）** | **协作者（Collaborators）** |
| - `DailyPlanSnapshot`：承载指定自然日的引用型任务列表与按时间排序的固定日程列表（只读聚合结果，不持有数据所有权，BR14） | `TodayBoardAggregator`、`DatePlanQueryService` |
| - `DeadlineOverview`：区分呈现临期任务列表与已逾期任务列表（UC30） | `DatePlanQueryService` |
| - `SearchResultItem`：承载命中对象类型（任务/标签/快捷视图）、标题及来源工作区摘要（UC31） | `QuickSearchService` |
| - `ParsedDateResult`：承载原始文本、解析后的具体 `Date`、解释说明及歧义标记（BR15） | `NaturalDateParser` |

---

## 2. 关键业务规则与类职责映射

| 业务规则 / NFR | 落实类与设计要点 |
|---|---|
| **BR13**（自然日与时区计算、隐藏无关未来任务） | `TodayBoardAggregator.buildTodayBoard(user, tz)` 按用户时区自然日筛选 |
| **BR14**（权限聚合不复制记录、操作直写原记录） | 聚合服务与 `Task`/`ScheduleEvent` 仅为**依赖/引用关系**（非组合），写操作委托原对象执行 |
| **BR15**（自然语言解析需可核对确认、歧义不静默保存） | `NaturalDateParser.parse()` 返回 `ParsedDateResult(isAmbiguous, explanation, resolvedDate)` |
| **BR18 / NFR01**（查询隔离与只读保障） | `QuickSearchService` 与 `DatePlanQueryService` 强制先按 `Workspace.hasPermission()` 过滤 |
| **UC31**（快速搜索与快捷查询词） | `QuickSearchService` 结合 `ShortcutKeyword` 支撑非阻塞搜索与快捷查询 |
