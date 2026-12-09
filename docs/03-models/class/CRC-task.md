# 任务、核对清单、标签与重复规则模块 CRC 卡

| 文档属性 | 内容 |
|---|---|
| 所属模块 | 任务、核对清单、标签与重复规则模块 |
| 关联用例 | UC10–UC19（查看/创建/编辑/完成/删除任务、标签管理、核对清单、重复任务、顶部标签筛选、移动任务） |
| 关联规则 | BR01、BR02、BR04–BR06、BR11、BR12、BR14、BR16、BR17、BR19、NFR02（AT-NFR02-01/03） |
| 关联类图 | [class-02-task.puml](class-02-task.puml) / [PNG](class-02-task.png) |

---

## 1. CRC 卡清单

### CRC-T01：Task（任务）

| 类名（Class） | Task |
|---|---|
| **职责（Responsibilities）** | **协作者（Collaborators）** |
| - 维护所属用户（BR01、BR02）、非空标题（BR04）、可选备注、完成状态与完成时间（初始未完成，BR05） | `User` |
| - 维护可选的个人项目与分组归属：收件箱任务可无项目归属；指定分组时强制校验分组归属同一项目（BR01、UC19、UC29） | `PersonalProject`、`ProjectHeading` |
| - 维护可选计划日期、截止日期与「某天」暂缓标记，强制校验 `plannedDate ≤ dueDate`（BR06、UC11–UC12、UC30） | `ChecklistItem` |
| - 执行标记完成或撤销完成（重复提交同一目标状态保留既有结果，BR05），并通知所属项目刷新进度圆环（BR17） | `Tag` |
| - 维护所属核对清单、标签关联与可选重复规则；完成重复任务时按规则判定下一周期实例生成（UC13、UC15–UC17） | `RecurrenceRule` |

---

### CRC-T02：ChecklistItem（核对清单项）

| 类名（Class） | ChecklistItem |
|---|---|
| **职责（Responsibilities）** | **协作者（Collaborators）** |
| - 维护所属任务、非空检查项内容（BR04）、勾选状态与排序序号（UC16） | `Task` |
| - 支持新增、编辑、切换勾选状态与单独删除，删除检查项不影响任务本身 | |
| - 严格遵守 BR16：勾选全部检查项时，所属 `Task` 的完成状态保持原值，不自动完成 | |

---

### CRC-T03：Tag（标签）

| 类名（Class） | Tag |
|---|---|
| **职责（Responsibilities）** | **协作者（Collaborators）** |
| - 维护所属用户与非空标签名称（BR04），用于标识、归类和筛选本人任务或个人项目（UC15、UC18） | `User` |
| - 支持新增、重命名、绑定、解绑及确认后删除；删除标签时保留已关联的任务与项目（BR11、UC15） | `Task`、`PersonalProject` |
| - 配合项目顶部标签筛选入口（UC18）及全局搜索（BR18），仅在本人资源范围内返回匹配结果 | |

---

### CRC-T04：RecurrenceRule（重复规则）

| 类名（Class） | RecurrenceRule |
|---|---|
| **职责（Responsibilities）** | **协作者（Collaborators）** |
| - 封装重复频率（`DAILY` / `WEEKLY` / `MONTHLY` / `YEARLY`）、正整数间隔、起始日期、可选结束日期（不得早于起始日期）与启用状态（BR19、UC17） | `Task` |
| - 在到达下一周期或当前期任务完成时计算下一次计划日期并触发生成新任务实例（继承项目、分组、标题、备注、标签和核对清单模板，且初始未完成） | `RecurrenceFrequency` |
| - 通过周期键去重校验保证同一周期内至多生成一条等价实例（BR19、AT-NFR02-03）；停用或超过结束日期后停止生成并保留已生成实例 | |

---

## 2. 关键业务规则与类职责映射

| 业务规则 / NFR | 落实类与设计要点 |
|---|---|
| **BR01**（账号归属与分组约束） | `User 1 *── 0..* Task` 强制归属账号；`PersonalProject 0..1 o── 0..* Task` 允许收件箱无项目待办；`Task.moveTo(project, heading)` 校验分组归属所选项目 |
| **BR04 / BR05**（非空与状态幂等） | `Task` 新建默认 `isCompleted = false`；`toggleComplete()` 记录/清除 `completedAt`，重复提交同一状态保留既有结果 |
| **BR06**（日期约束） | `Task.setDates(plannedDate, dueDate)` 校验两者同存时 `plannedDate <= dueDate`，失败按 BR12 保留原值 |
| **BR14 / BR17**（原记录同步与项目进度） | `Task` 作为单一数据源，编辑/完成/移动/删除后触发 `PersonalProject.calcProgress()` 与收件箱计数刷新（AT-NFR02-01） |
| **BR16**（核对清单独立） | `ChecklistItem.toggleCheck()` 仅变更自身 `isChecked`，绝不联动修改 `Task.isCompleted` |
| **BR19**（重复防重） | `RecurrenceRule.validate()` 校验间隔 > 0 与 `endDate >= startDate`；`triggerNextIfNeeded(cycleKey)` 结合 `hasInstanceForCycle()` 保证同周期幂等（AT-NFR02-03） |
