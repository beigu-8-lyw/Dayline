# 工作区管理模块 CRC 卡

| 文档属性 | 内容 |
|---|---|
| 所属模块 | 工作区管理模块（账号认证、个人/共享工作区、成员与邀请） |
| 关联用例 | UC01–UC08（账号与工作区管理）、UC24–UC28（共享工作区成员管理） |
| 关联规则 | BR01–BR04、BR08–BR10、BR17、NFR01 |
| 关联类图 | [class-01-workspace.puml](class-01-workspace.puml) / [PNG](class-01-workspace.png) |

---

## 1. CRC 卡清单

### CRC-01：User（用户）

| 类名（Class） | User |
|---|---|
| **职责（Responsibilities）** | **协作者（Collaborators）** |
| - 维护系统用户基本身份信息（昵称、邮箱、创建时间） | `AuthIdentity` |
| - 查询本人有权限访问的个人工作区与共享工作区列表（UC03） | `UserSession` |
| - 创建个人工作区（UC04）与共享工作区（UC05） | `Workspace` |
| - 持有在不同共享工作区中的成员资格 | `WorkspaceMember` |
| - 发起或接收共享工作区邀请（UC24、UC25） | `Invitation` |

---

### CRC-02：AuthIdentity（第三方认证身份）

| 类名（Class） | AuthIdentity |
|---|---|
| **职责（Responsibilities）** | **协作者（Collaborators）** |
| - 记录第三方认证提供商标识与外部用户唯一 ID | `User` |
| - 验证外部认证结果并映射到唯一的系统 `User`；首次登录时创建并绑定账号，再次登录识别为同一账号（UC01） | `UserSession` |

---

### CRC-03：UserSession（登录会话）

| 类名（Class） | UserSession |
|---|---|
| **职责（Responsibilities）** | **协作者（Collaborators）** |
| - 维护用户当前登录会话的有效性、创建时间与过期时间（UC01） | `User` |
| - 校验受保护请求的会话是否有效，拦截未认证访问 | `AuthIdentity` |
| - 支持主动退出登录并使当前会话立即失效（UC02） | |

---

### CRC-04：Workspace（工作区）

| 类名（Class） | Workspace |
|---|---|
| **职责（Responsibilities）** | **协作者（Collaborators）** |
| - 维护工作区标题（非空，BR04）、说明、类型（个人/共享）及状态（活跃/归档） | `User` |
| - 作为任务、资料和日程的唯一归属容器（BR01） | `WorkspaceMember` |
| - 编辑工作区基本信息（UC07）与归档工作区（UC08） | `Invitation` |
| - 根据所属任务完成情况计算完成进度圆环比例（BR17） | `WorkspaceResource`（边界） |
| - 依据归属关系与成员角色执行访问控制与权限校验（BR02、BR03、NFR01） | `WorkspaceType`、`WorkspaceStatus` |
| - 保障共享工作区始终存在至少一名所有者（BR08） | |

---

### CRC-05：WorkspaceMember（工作区成员）

| 类名（Class） | WorkspaceMember |
|---|---|
| **职责（Responsibilities）** | **协作者（Collaborators）** |
| - 关联特定 `User` 与特定共享 `Workspace`，记录加入时间与角色（所有者/编辑者/查看者） | `User` |
| - 判定当前成员在该工作区内的读、写与成员管理权限（权限矩阵、NFR01） | `Workspace` |
| - 响应所有者的角色变更操作（查看者 ↔ 编辑者，UC26）并即时生效（BR10） | `MemberRole` |
| - 支持成员列表查询（UC28）与成员移除（UC27，遵守 BR08） | |

---

### CRC-06：Invitation（工作区邀请）

| 类名（Class） | Invitation |
|---|---|
| **职责（Responsibilities）** | **协作者（Collaborators）** |
| - 记录共享工作区所有者发出的邀请信息（目标工作区、邀请人、受邀用户、初始角色、状态与有效期，UC24） | `Workspace` |
| - 保证未接受前不赋予受邀用户任何工作区访问权限（BR09） | `User` |
| - 处理受邀用户接受邀请（UC25），校验归属、有效性与防重复成员关系（BR09），成功后生成 `WorkspaceMember` | `WorkspaceMember` |
| - 支持拒绝、撤销或过期状态流转 | `MemberRole`、`InvitationStatus` |

---

### CRC-07：WorkspaceResource（工作区资源 · 模块边界抽象）

| 类名（Class） | WorkspaceResource（抽象边界类） |
|---|---|
| **职责（Responsibilities）** | **协作者（Collaborators）** |
| - 表达任务（`Task`）、资料（`Resource`）、日程（`ScheduleEvent`）对所属工作区的强制归属约束（BR01） | `Workspace` |
| - 向下游模块暴露资源归属校验接口，确保修改内容不改变资源所属工作区 | （子类由任务、资料、日程模块细化） |

---

## 2. 关键业务规则与类职责映射

| 业务规则 / NFR | 落实类与设计要点 |
|---|---|
| **BR01**（资源必须归属确定工作区） | `Workspace 1 ●── 0..* WorkspaceResource`，通过组合关系约束强归属 |
| **BR02 / BR03 / NFR01**（隔离与角色权限） | `Workspace.hasPermission()` 结合个人所有者或 `WorkspaceMember.role` 校验 |
| **BR04**（标题非空） | `Workspace.updateInfo()` 与构造阶段校验 `title` 非空且非纯空白 |
| **BR08**（共享工作区不可失去所有者） | `Workspace` 在 `WorkspaceMember.changeRole()` 与移除成员前校验所有者存在性 |
| **BR09**（邀请未接受无权、防重复加入） | `Invitation` 独立于 `WorkspaceMember`；`Invitation.accept()` 校验状态与去重后再创建成员 |
| **BR10**（移除/降权即时生效） | 权限每次实时基于当前有效 `WorkspaceMember` 记录判定 |
| **BR17**（工作区完成进度圆环） | `Workspace.calcProgress()` 动态汇总所属任务完成比例，无任务返回 0 |
