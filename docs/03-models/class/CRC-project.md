# 账号、领域、项目与共享成员模块 CRC 卡

| 文档属性 | 内容 |
|---|---|
| 所属模块 | 账号、领域、个人项目与共享项目成员模块 |
| 关联用例 | UC01–UC09（账号认证、个人领域与项目、分组标题）、UC31–UC33（创建共享项目、邀请成员、接受邀请并加入） |
| 关联规则 | BR01、BR02、BR04、BR08、BR09、BR10、BR11、BR17、NFR01（AT-NFR01-01/02） |
| 关联类图 | [class-01-project.puml](class-01-project.puml) / [PNG](class-01-project.png) |

---

## 1. CRC 卡清单

### CRC-P01：User（用户）

| 类名（Class） | User |
|---|---|
| **职责（Responsibilities）** | **协作者（Collaborators）** |
| - 维护账号标识、显示名称、邮箱、用户时区与创建时间，作为全部个人资源的归属主体（BR01、BR02） | `AuthIdentity`、`UserSession` |
| - 拥有并管理本人的领域分区、个人项目、任务、标签及个人日程（UC03–UC09、UC20–UC24） | `Area`、`PersonalProject` |
| - 创建共享项目并自动成为发起者，或接受发给本人的邀请成为共享项目参与者（UC31、UC33） | `SharedProject`、`ProjectMembership`、`Invitation` |

---

### CRC-P02：AuthIdentity（第三方认证身份）

| 类名（Class） | AuthIdentity |
|---|---|
| **职责（Responsibilities）** | **协作者（Collaborators）** |
| - 维护第三方认证提供方标识、外部用户唯一 ID 及绑定时间（UC01） | `User` |
| - 校验第三方认证结果有效性及其与本次登录请求的关联，重复登录同一已绑定外部身份时解析为同一账号（UC01） | `UserSession` |

---

### CRC-P03：UserSession（用户会话）

| 类名（Class） | UserSession |
|---|---|
| **职责（Responsibilities）** | **协作者（Collaborators）** |
| - 维护会话标识、过期时间与有效状态，为所有受保护视图与写操作提供实时鉴权前提（BR02、BR10、AT-NFR01-01） | `User` |
| - 支持主动退出登录使当前会话失效，同时保留账号及个人业务数据供再次登录访问（UC02） | |

---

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

---

### CRC-P07：SharedProject（共享项目）

| 类名（Class） | SharedProject |
|---|---|
| **职责（Responsibilities）** | **协作者（Collaborators）** |
| - 维护独立于个人项目的共享项目标识与非空标题（BR04），为成员提供共享日程协作入口（UC31） | `User` |
| - 创建时与创建者的发起者成员关系一并持久化保存（BR08） | `ProjectMembership` |
| - 校验操作者当前有效成员资格，提供成员邀请入口与有效成员名单查询（BR03、BR08、BR10） | `Invitation`、`SharedSchedule` |

---

### CRC-P08：ProjectMembership（共享项目成员关系）

| 类名（Class） | ProjectMembership |
|---|---|
| **职责（Responsibilities）** | **协作者（Collaborators）** |
| - 按项目维度记录账号在指定共享项目中的成员身份（`INITIATOR` 或 `PARTICIPANT`）与加入时间（UC31、UC33） | `SharedProject`、`User` |
| - 保证发起者与参与者具有一致的成员操作权限：均可邀请成员、发布全体或定向日程并维护自身有权限的日程（BR08、AT-NFR01-02） | `ProjectMemberRole` |

---

### CRC-P09：Invitation（共享项目邀请）

| 类名（Class） | Invitation |
|---|---|
| **职责（Responsibilities）** | **协作者（Collaborators）** |
| - 独立承载项目有效成员向指定账号发出的待加入请求，维护邀请状态（`PENDING` / `ACCEPTED` / `DECLINED` / `REVOKED` / `EXPIRED`）与有效期（UC32） | `SharedProject`、`User` |
| - 发起前校验目标账号是否已是项目有效成员或已存在待接受邀请并提示当前状态（BR09） | `ProjectMembership` |
| - 仅允许对应受邀账号执行接受操作，接受前不赋予查看项目日程的权限；接受成功后创建参与者成员关系，重复接受已成功邀请时复用既有成员关系（BR09、UC33） | `InvitationStatus` |

---

## 2. 关键业务规则与类职责映射

| 业务规则 / NFR | 落实类与设计要点 |
|---|---|
| **BR01 / BR02**（账号归属与个人数据隔离） | `Area`、`PersonalProject` 通过组合关系强归属 `User`；每次访问先由 `UserSession.isValid()` 校验会话与归属（AT-NFR01-01） |
| **BR04**（标题非空） | `Area`、`PersonalProject`、`ProjectHeading`、`SharedProject` 创建及编辑前去除首尾空白校验非空 |
| **BR08**（共享项目创建与同等权限） | `User.createSharedProject()` 原子创建 `SharedProject` 与 `INITIATOR` 角色的 `ProjectMembership`；`INITIATOR` 与 `PARTICIPANT` 权限一致（AT-NFR01-02） |
| **BR09**（受邀账号校验与幂等接受） | `Invitation` 独立于 `ProjectMembership` 建模，接受前受邀人不在有效成员集合内；重复调用 `accept()` 幂等复用既有 `ProjectMembership` |
| **BR11**（删除确认与影响范围） | `Area.deleteAndDetachProjects()` 保留下属项目；`ProjectHeading.delete(keepTasks)` 按用户确认保留或联动删除任务 |
| **BR17**（项目进度与完成归档） | `PersonalProject.calcProgress()` 统计所属任务完成率，`markCompleted()` / `archive()` 变更状态退出活跃列表但保留日志簿入口 |
