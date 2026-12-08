# 任务管理模块 CRC 卡

| 文档属性 | 内容 |
|---|---|
| 所属模块 | 工作区任务管理模块（任务、核对清单、标签、重复规则与分派） |
| 关联用例 | UC09–UC14（任务管理）、UC32（管理任务标签）、UC33（管理任务核对清单）、UC35（设置重复任务） |
| 关联规则 | BR01–BR06、BR11、BR16–BR19、NFR01 |
| 关联类图 | [class-02-task.puml](class-02-task.puml) / [PNG](class-02-task.png) |

---

## 1. CRC 卡清单

### CRC-T01：Task（任务）

| 类名（Class） | Task（继承 `WorkspaceResource`） |
|---|---|
| **职责（Responsibilities）** | **协作者（Collaborators）** |
| - 维护任务标题（非空，BR04）、可选备注、完成状态（初始未完成，BR05）及可选计划日期、截止日期 | `Workspace` |
| - 校验并更新计划日期与截止日期约束（`plannedDate ≤ dueDate`，BR06，UC10–UC11） | `ChecklistItem` |
| - 切换完成或撤销完成状态，并触发所属工作区刷新完成进度统计（UC12、BR05、BR17） | `Tag` |
| - 维护所属核对清单项（UC33），保持任务完成状态独立于清单勾选状态（BR16） | `RecurrenceRule` |
| - 维护标签关联（UC32）、可选重复规则（UC35）及共享场景下的可选负责人分派（UC14，待确认） | `User` |

---

### CRC-T02：ChecklistItem（核对清单项）

| 类名（Class） | ChecklistItem |
|---|---|
| **职责（Responsibilities）** | **协作者（Collaborators）** |
| - 维护单项细分检查文字（非空）、勾选状态与排序序号（UC33） | `Task` |
| - 支持编辑内容、切换勾选状态与单独删除（删除检查项不影响所属任务） | |
| - 严格遵守 BR16：全部检查项勾选不自动触发 `Task` 完成 | |

---

### CRC-T03：Tag（标签）

| 类名（Class） | Tag |
|---|---|
| **职责（Responsibilities）** | **协作者（Collaborators）** |
| - 维护标签名称（非空）用于跨任务标识、归类和快速检索（UC32） | `Task` |
| - 关联并索引同一标签下的任务集合，移除标签关联时不删除任务本身 | `User` / `Workspace` |
| - 支持权限受控的标签查询，不暴露用户无权访问的任务（BR18） | |

---

### CRC-T04：RecurrenceRule（重复规则）

| 类名（Class） | RecurrenceRule |
|---|---|
| **职责（Responsibilities）** | **协作者（Collaborators）** |
| - 封装任务的重复频率、间隔、起始日期及可选停止条件（UC35） | `Task` |
| - 根据规则计算下一次计划日期，避免同一周期重复生成等价任务实例（BR19） | `RecurrenceFrequency` |
| - 校验规则有效性，供「重复」快捷查询识别有效重复任务（UC31、UC35） | |

---

## 2. 关键业务规则与类职责映射

| 业务规则 / NFR | 落实类与设计要点 |
|---|---|
| **BR01**（强归属工作区） | `Task` 继承 `WorkspaceResource`，与 `Workspace` 为 `1 ●── 0..*` 组合关系 |
| **BR04 / BR05**（标题非空、初始未完成） | `Task` 构造与 `updateDetails()` 校验标题；新建默认 `isCompleted = false` |
| **BR06**（计划日期 ≤ 截止日期） | `Task.setDates(plannedDate, dueDate)` 在保存前强制校验日期先后关系 |
| **BR16**（核对清单与任务状态独立） | `ChecklistItem.toggleCheck()` 仅修改自身 `isChecked`，不自动修改 `Task.isCompleted` |
| **BR17**（工作区进度圆环） | `Task.toggleComplete()` 与删除任务后通知 `Workspace.calcProgress()` 重新统计 |
| **BR19**（防同周期重复生成） | `RecurrenceRule.computeNextOccurrence()` 负责周期边界与幂等生成校验 |
| **UC09–UC10**（简洁按需展开） | 备注、核对清单、标签、重复规则均为可选关联（`0..*` 或 `0..1`），创建任务仅必填标题 |
