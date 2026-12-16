# 个人项目管理子系统 CRC 卡

UC03–UC09 · [图源](class-02-project.puml) · [PNG](class-02-project.png)

## 实体与协作职责

### CRC-P04：Area（领域分区）

| 类名（Class） | Area |
|---|---|
| **职责（Responsibilities）** | **协作者（Collaborators）** |
| - 维护所属用户、非空领域名称（BR04）与排序序号，按生活或工作主题归类个人项目（UC03、UC08） | `User` |
| - 支持重命名、调整排序与确认后删除；删除领域时解除归类关系，将原归属项目保留在无分区列表（BR11、UC08） | `PersonalProject` |

---

### CRC-P05：PersonalProject（个人项目）

| 类名（Class） | PersonalProject |
|---|---|
| **职责（Responsibilities）** | **协作者（Collaborators）** |
| - 维护标题（非空，BR04）、可选目标说明、可选领域归属及项目生命周期状态（`ACTIVE` / `COMPLETED` / `ARCHIVED`，UC04–UC07） | `User`、`Area` |
| - 管理项目内的分组标题集合（UC09），调整所属领域时保持原有分组与任务归属不变（UC06） | `ProjectHeading`、`Task` |
| - 根据所属任务完成情况实时计算项目进度圆环；无任务时返回空进度（BR17） | `ProjectStatus` |
| - 标记完成或归档后退出活跃项目列表，并在日志簿中保留历史及关联任务只读查阅入口（UC07、BR17） | |

---

### CRC-P06：ProjectHeading（项目内分组标题）

| 类名（Class） | ProjectHeading |
|---|---|
| **职责（Responsibilities）** | **协作者（Collaborators）** |
| - 维护所属个人项目、非空分组标题（BR04）、排序序号及归档状态（UC09） | `PersonalProject` |
| - 按阶段或主题组织项目内任务，并约束分配至本分组的任务必须属于同一项目（BR01） | `Task` |
| - 支持重命名、排序、归档与确认后删除；删除含任务的分组时，按用户确认结果保留任务在原项目未分组区域或一并删除（BR11、UC09） | |

## 业务规则追溯

| 规则 | 职责 |
|---|---|
| **BR01 / BR02**（账号归属与个人数据隔离） | `Area`、`PersonalProject` 通过组合关系强归属 `User`；每次访问先由 `UserSession.isValid()` 校验会话与归属（AT-NFR01-01） |
| **BR04**（标题非空） | `Area`、`PersonalProject`、`ProjectHeading`、`SharedProject` 创建及编辑前去除首尾空白校验非空 |
| **BR11**（删除确认与影响范围） | `Area.deleteAndDetachProjects()` 保留下属项目；`ProjectHeading.delete(keepTasks)` 按用户确认保留或联动删除任务 |
| **BR17**（项目进度与完成归档） | `PersonalProject.calcProgress()` 统计所属任务完成率，`markCompleted()` / `archive()` 变更状态退出活跃列表但保留日志簿入口 |
