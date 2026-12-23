# Dayline 账户与日程模块

## 启动账户窗口

Windows 需要 .NET 8 SDK 和 SQL Server，默认连接本机的 MSSQLLocalDB。其他实例通过环境变量 `ConnectionStrings__Dayline` 配置。已有旧版 AppUser 表的数据库先备份，再用 SSMS 执行一次 [增量脚本](../scripts/account.sql)。新库只需执行下方初始化命令。

```powershell
dotnet dev-certs https --trust
dotnet run --project src/Dayline.Api -- --initialize-database
dotnet run --project src/Dayline.Api -- --urls https://localhost:7043
```

在另一终端执行 `dotnet run --project src/Dayline.Client`。如需更改服务地址，设置客户端环境变量 `DAYLINE_API_URL` 为可信 HTTPS 地址。部署时仅开放 HTTPS。客户端仅在内存中保留令牌，关闭窗口后需重新登录。点击退出登录会立即撤销当前会话。

## 本地账号接口

路径前缀为 `/api/v1`。用户名为 3–32 位英文字母、数字或下划线，忽略大小写，密码为 8–128 位。注册时以用户名初始化显示名，默认时区为 Asia/Shanghai。

| 请求 | 行为 |
|---|---|
| POST /accounts | 提交 loginName、password，可选 timeZone、deviceName。返回 201 和 sessionToken、expiresAt、user |
| POST /sessions/password | 提交 loginName、password，可选 deviceName。成功响应同注册 |
| POST /sessions/external | 预留第三方登录扩展入口（`IExternalAuthProvider` + `AuthIdentity`），默认未启用外部平台时返回 501 |
| GET /me | 获取本人资料和 ETag |
| PATCH /me | 用 If-Match 携带原 ETag，修改 displayName 或 timeZone，412 时重新加载 |
| GET /sessions | 查看本人的有效设备会话 |
| DELETE /sessions/{id} | 撤销本人的其他会话 |
| DELETE /sessions/current | 退出当前会话 |

本人资料、会话管理及日程请求均需 `Authorization: Bearer <sessionToken>`，不接受 X-Actor-Id。会话固定有效期 7 天。每分钟同一来源地址最多发起 30 次注册或登录，同一用户名最多登录 10 次。第三方登录已在服务端与客户端预留扩展接口（`IExternalAuthProvider`、`AuthIdentity` 与 `POST /sessions/external`）。

## 目录结构

```
src/
  Dayline.Domain/          领域模型与纯规则（无框架依赖）
    Entities/              PersonalSchedule、ScheduleCategory、ScheduleReminder、
                           SharedSchedule、ScheduleRecipient（+ Membership 等只读投影）
    Enums/                 ReminderStatus、ScheduleScope、SharedScheduleStatus
    Services/              LocalDateRangeResolver、ScheduleAccessPolicy、
                           SharedScheduleTransitions、ScheduleRules、PayloadHash
  Dayline.Infrastructure/  EF Core DbContext 与映射（表 13/17/18/20/21）
  Dayline.Api/             ASP.NET Core 最小 API（账户与日程端点）
    Services/              PersonalScheduleService、ScheduleCategoryService、
                           ReminderService、SharedScheduleService
  Dayline.Client/          WPF / MVVM 视图模型（日程卡片、编辑表单、API 客户端）
tests/
  Dayline.Tests/           xUnit：覆盖账户和 AT-UC20~24、34~39、43~45
```

## 构建与测试

```bash
dotnet restore tests/Dayline.Tests/Dayline.Tests.csproj
dotnet test tests/Dayline.Tests/Dayline.Tests.csproj
```

- 需要 **.NET 8 SDK**。
- 测试用 **EF Core InMemory** 数据库，不需要 SQL Server。
- `Dayline.Client` 为 `net8.0-windows`（WPF），在 Linux 上不会被测试项目引用。

## 实现要点（对应设计规约 v1.1）

| 设计条目 | 实现位置 |
|---|---|
| §6.3 跨午夜相交判定 | `LocalDateRangeResolver`：`startAt < nextDayStartUtc && endAt > dayStartUtc`，左闭右开 |
| §9.3 统一可见性谓词 | `ScheduleAccessPolicy.VisibleTo`：有效成员 ∧（ALL_MEMBERS ∨ 发布者 ∨ 在接收人名单） |
| §9.4 幂等发布 | `SharedScheduleService.PublishAsync`：Idempotency-Key + PayloadHash + RequestReceipt，同键异摘要 409 |
| §9.4 状态转换 | `SharedScheduleTransitions`：PUBLISHED → COMPLETED / CANCELLED；已取消不可完成（409） |
| 乐观锁 | `If-Match` 比对 `Version`，不匹配返回 412 |
| 提醒 | `ReminderService`：时间校验、同刻去重、原子领取（领取后 SENT）、取消/完成/开始后不领取 |
| 分类删除 | `ScheduleCategoryService.DeleteAsync`：解除关联，保留日程 |

## 尚未完成（依赖其他成员或后续迭代）

- 成员管理构件（`Membership` 目前仅为只读投影）
- B 的智能视图、日期解析与搜索（其查询会调用本模块的日程查询接口）
- SQL Server 迁移脚本（当前用 EF Core 模型 + InMemory 测试；迁移由团队统一生成）
- 日程模块的 WPF 视图与导航，目前窗口仅提供账户相关操作
