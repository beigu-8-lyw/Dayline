# A 模块验收记录（账号 / 个人项目）

按三人分工，A（beigu-8-lyw）负责 **用户与账号管理**（UC01–UC02、UC40–UC42）与 **个人项目管理**（UC03–UC09）。依据：SRS v0.4、构件设计 v1.1、数据库字典 v1.1。

| 项目 | 内容 |
|---|---|
| 主责用例 | UC01–UC02、UC40–UC42（账号与会话）；UC03–UC09（个人项目） |
| 实现 PR | #127（账号注册、登录、会话管理、桌面客户端与容器部署）；#125（个人项目、领域分区、任务进度、分组归档） |
| 测试类 | `AccountApiTests`、`AccountProjectEntityTests`、`ProjectTests` |
| 最近记录 | 2026-12-24（main @ `145bbcd`） |

## 1. 账号与会话（UC01–UC02、UC40–UC42）

| 用例 | 验收要点（SRS） | 测试 | 结果 |
|---|---|---|---|
| UC01 本地账号注册与登录 | 用户名 3–32 位字母数字下划线、大小写不敏感；密码 8–128 位；密码以哈希存储；用户名已占用 409；登录失败统一提示；限流 | `Registration_ValidatesAndNormalizes_StoresOnlyHashes`、`Login_ReturnsSameErrorAndLimitsAttempts`、`ExternalAuth_ReservedEndpointReturns501_AndBindsAuthIdentityWhenProviderRegistered` | 通过 |
| UC02 退出登录 | 退出后旧会话立即失效（401）；重新登录后数据仍在 | `Projects_UseSessionOwnerAndRejectRevokedSessions`、`Profile_RequiresBearerAndVersion_IsolatedAndPersistsAfterLogout` | 通过 |
| UC40 查看个人资料 | 仅本人可见；Bearer 认证（不接受 X-Actor-Id） | `Profile_RequiresBearerAndVersion_IsolatedAndPersistsAfterLogout` | 通过 |
| UC41 修改个人资料 | If-Match 版本校验（412）；空名 400；时区生效；跨账号隔离 | `Profile_RequiresBearerAndVersion_IsolatedAndPersistsAfterLogout` | 通过 |
| UC42 查看并管理登录设备 | 只列出本人会话、不返回 tokenHash；只能撤销本人其他会话（他人 404）；撤销后该令牌 401；7 天后过期 401 | `Devices_OwnerOnly_RevocationAndExpiry` | 通过 |

其他实现要点：
- 密码用 ASP.NET Core Identity `PasswordHasher<AppUser>` 加盐哈希；数据库只存 SHA-256 的 token 摘要（`TokenHash`）。
- 注册/登录限流：同一来源地址每分钟 30 次，同一用户名每分钟 10 次（超出 429）。
- 第三方登录保留 `IExternalAuthProvider` / `AuthIdentity` 扩展接口；未配置时 `POST /sessions/external` 返回 501。
- 任务、项目、日程统一使用 `Authorization: Bearer <sessionToken>`；开发期 `X-Actor-Id` 不再被接受。

## 2. 个人项目管理（UC03–UC09）

| 用例 | 验收要点（SRS） | 测试 | 结果 |
|---|---|---|---|
| UC03 浏览领域与项目列表 | 只返回本人项目；按 sortOrder 排序；归档/完成项目状态可见 | `OrderedAreasAndArchivedHeadingsRespectTaskOwnership`、`ProjectLifecycle` | 通过 |
| UC04 创建个人项目 | 标题非空；可指定领域（须为本人领域）；跨账号 422/404 | `ProjectLifecycle` | 通过 |
| UC05 查看项目详情 | 非所有者 404；无任务时进度为 null（空进度）；有任务时进度 = 已完成/总数 | `ProjectLifecycle` | 通过 |
| UC06 编辑项目信息 | If-Match 版本校验 412；可移动领域；标题/目标更新 | `ProjectLifecycle` | 通过 |
| UC07 完成或归档项目 | 完成后退出活跃项目列表、进入日志簿只读；归档后不可再改任务/建分组 | `ProjectLifecycle`（complete / archive） | 通过 |
| UC08 管理领域分区 | 名称非空；排序；删除领域须确认（keep/delete），否则 409 | `OrderedAreasAndArchivedHeadingsRespectTaskOwnership`、`ProjectLifecycle` | 通过 |
| UC09 管理项目内分组标题 | 增改排序；归档分组不出现在可选目标；删除分组可选「保留任务 / 同时删除」 | `DeleteOnlyConfirmedTasks`（keep / delete）、`OrderedAreasAndArchivedHeadingsRespectTaskOwnership` | 通过 |

## 3. 实体与数据库约束（AccountProjectEntityTests）

| 测试 | 内容 | 结果 |
|---|---|---|
| `AccountAndProject_RoundTripWithRelationships` | AppUser / AuthIdentity（大小写精确）/ UserSession / Area / PersonalProject / ProjectHeading 往返与关系；默认状态 ACTIVE；版本并发 | 通过 |
| `SqlServer_GeneratesAccountAndProjectConstraints` | SQL Server 生成的账号与项目约束（过滤唯一索引、外键等） | 通过 |

## 4. 执行方式与结果

```powershell
dotnet build Dayline.sln -c Release
dotnet test tests/Dayline.Tests -c Release --no-build
```

- CI（windows-2022 + SQL Server LocalDB）：`guard` ✅、`test` ✅（main @ `145bbcd`，2m35s）。
- 测试总数 106，1 个需 LocalDB 的测试在无 LocalDB 时跳过。
- 本机没有 LocalDB 时，`AccountApiTests` 需要 `WebApplicationFactory` 的 content root（xunit console runner 下不可用）；由 CI 的 `dotnet test` 覆盖。

## 5. 尚未覆盖（如实登记）

| 项目 | 说明 |
|---|---|
| 桌面端 UI 自动化 | `AccountWindow`、`ProjectWindow` 只有冒烟/ViewModel，无 UI 自动化 |
| 生产安全 | 当前 API 用 sa 连接数据库；上线前应拆分权限 |
| 真人访谈 | 访谈纪要仍为空模板 |
