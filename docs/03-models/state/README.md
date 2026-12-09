# 工作区系统行为模型（状态图）

本目录存放工作区日程与任务管理系统（Workspace）的**行为分析模型（状态图）**（对应课程交付物③「需求分析模型包」之「行为建模：至少 2 个关键类的状态图」），与[用例模型](../uc/README.md)、[领域类模型](../class/README.md)及[需求规约（SRS）](../../02-requirements/需求规约.md)保持严格一致追溯。

---

## 状态图索引

| 序号 | 关键领域类 | 对应枚举 / 核心属性 | 覆盖用例与规则 | PlantUML 源码 | 预览图 |
|---|---|---|---|---|---|
| 01 | **`Invitation`**（成员邀请） | `InvitationStatus`（`PENDING` / `ACCEPTED` / `DECLINED` / `REVOKED` / `EXPIRED`） | UC24–UC25、BR09、BR12、NFR01 | [state-01-invitation.puml](state-01-invitation.puml) | [PNG](state-01-invitation.png) |
| 02 | **`Task`**（待办任务） | `isCompleted`、`plannedDate`、`dueDate`、`RecurrenceRule` | UC09–UC13、UC32–UC35、BR04–BR06、BR11、BR16–BR17、BR19 | [state-02-task.puml](state-02-task.puml) | [PNG](state-02-task.png) |
| 03 | **`Workspace`**（工作区） | `WorkspaceStatus`（`ACTIVE` / `ARCHIVED`）、`WorkspaceType` | UC03–UC08、UC24–UC27、BR01–BR04、BR08、BR10、BR17、NFR01 | [state-03-workspace.puml](state-03-workspace.puml) | [PNG](state-03-workspace.png) |

---

## 选型说明与关键状态约束

1. **为什么选这 3 个关键类**：
   - `Invitation` 承载共享工作区从“发出邀请”到“获得访问资格”的安全边界，包含 5 个显式状态与幂等/超时/撤回约束（BR09）。
   - `Task` 是跨工作区与「今天」看板的核心实体，具有未完成内部子状态（未排期 / 已排期 / 已逾期）、双向完成切换、核对清单独立性（BR16）及重复任务联动（BR19）。
   - `Workspace` 是全局资源归属与权限隔离的根边界（BR01–BR03、BR08），同时区分个人私有与多人协作两种运行模式及归档终态（UC08）。
2. **关于 `ScheduleEvent`**：依据 BR07，固定日程**不具备**任务式的“已完成”状态，其核心动态行为为共享编辑时的乐观锁并发冲突处理，已在场景建模的活动图 [activity-UC22-schedule-edit.puml](../uc/activity-UC22-schedule-edit.puml) 中完整刻画。
