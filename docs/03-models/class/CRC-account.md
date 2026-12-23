# 用户与账号管理子系统 CRC 卡

UC01–UC02、UC40–UC42 · [图源](class-01-account.puml) · [PNG](class-01-account.png)

## 实体与协作职责

### CRC-P01：User（用户）

| 类名（Class） | User |
|---|---|
| **职责（Responsibilities）** | **协作者（Collaborators）** |
| - 维护账号标识、本地登录用户名与密码哈希、显示名称、邮箱、用户时区与创建时间，作为全部个人资源的归属主体（UC01、BR01、BR02） | `AuthIdentity`、`UserSession` |
| - 拥有并管理本人的领域分区、个人项目、任务、标签及个人日程（UC03–UC09、UC20–UC24） | `Area`、`PersonalProject` |
| - 创建共享项目并自动成为发起者，或接受发给本人的邀请成为共享项目参与者（UC31、UC33） | `SharedProject`、`ProjectMembership`、`Invitation` |
| UC40–41 读取本人资料，校验显示名与时区。时区改变后刷新日期视图，不改外部身份 | UserSession、SmartViewQueryService |

---

### CRC-P02：AuthIdentity（预留第三方认证身份）

| 类名（Class） | AuthIdentity |
|---|---|
| **职责（Responsibilities）** | **协作者（Collaborators）** |
| - 作为预留第三方登录扩展实体，维护外部身份提供方标识、外部用户稳定主体 ID 及绑定时间 | `User` |
| - 配合 `IExternalAuthProvider` 扩展接口，在接入外部身份提供方时将同一外部身份唯一解析至已绑定账号并复用会话签发 | `UserSession` |

---

### CRC-P03：UserSession（用户会话）

| 类名（Class） | UserSession |
|---|---|
| **职责（Responsibilities）** | **协作者（Collaborators）** |
| - 维护会话标识、过期时间与有效状态，为所有受保护视图与写操作提供实时鉴权前提（BR02、BR10、AT-NFR01-01） | `User` |
| - 支持主动退出登录使当前会话失效，同时保留账号及个人业务数据供再次登录访问（UC02） | |
| UC42 按账号列出登录设备，确认后幂等撤销其他会话，当前设备退出走 UC02 | User |

## 业务规则追溯

| 规则 | 职责 |
|---|---|
| **BR01 / BR02**（账号归属与个人数据隔离） | `Area`、`PersonalProject` 通过组合关系强归属 `User`；每次访问先由 `UserSession.isValid()` 校验会话与归属（AT-NFR01-01） |
| BR20 | 仅本人可读取资料、修改显示名与时区或撤销其他设备会话。撤销后下一次鉴权立即失效。 |
