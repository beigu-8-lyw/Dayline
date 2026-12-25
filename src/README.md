# Dayline 账户、项目、任务与日程模块

## 启动账户窗口

Windows 需要 .NET 8 SDK 和 SQL Server，默认连接本机的 MSSQLLocalDB。其他实例通过环境变量 `ConnectionStrings__Dayline` 配置。初始化命令会为新库或已有 EF Core 迁移记录的主分支数据库应用待执行的迁移。升级前请备份。旧版 EnsureCreated 创建的库没有迁移历史，需先核对表结构并建立迁移基线，或使用新库迁入数据。[旧版账号脚本](../scripts/account.sql) 仅补充凭据字段，不能建立迁移基线。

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

## 任务与日程

B 负责 UC10–UC17、UC19、UC29 和 UC36–UC38。任务接口位于 `Dayline.Api/TaskRoutes.cs`，日程维护沿用已有共享服务。参见 [验收与联调](../docs/05-test/B-acceptance.md)。

## 日程模块原始范围

本目录是分工文件中 **C** 负责范围的实现：个人日程管理（UC20–UC24、UC43–UC46）与共享协作管理中的「共享日程与发布范围」（UC34–UC39）。

## 目录结构

```
src/
  Dayline.Domain/          领域模型与纯规则（无框架依赖）
    Entities/              PersonalSchedule、ScheduleCategory、ScheduleReminder、
                           SharedSchedule、ScheduleRecipient（+ Membership 等只读投影）
    Enums/                 ReminderStatus、ScheduleScope、SharedScheduleStatus
    Services/              LocalDateRangeResolver、ScheduleAccessPolicy、
                           SharedScheduleTransitions、ScheduleRules、PayloadHash
  Dayline.Infrastructure/  EF Core DbContext 与映射与迁移
  Dayline.Api/             ASP.NET Core 最小 API（账户、项目、任务与日程端点）
    Services/              PersonalScheduleService、ScheduleCategoryService、
                           ReminderService、SharedScheduleService、SharedProjectService
  Dayline.Notifications/   UC46 通知派发（不依赖 WPF，可单元测试）
                           ReminderToastDispatcher、InAppBannerQueue、ReminderPollingService、
                           IReminderNotificationStore（内存/文件）、HttpReminderClaimSource
  Dayline.Client/          WPF / MVVM（日程卡片、编辑表单、API 客户端）
                           WindowsToastNotificationService、ReminderCenterControl、ScheduleDetailWindow
tests/
  Dayline.Tests/           xUnit：覆盖账户、项目、任务、日程与通知
```

## 构建与测试

```bash
dotnet restore tests/Dayline.Tests/Dayline.Tests.csproj
dotnet test tests/Dayline.Tests/Dayline.Tests.csproj
```

- 需要 **.NET 8 SDK**。
- 默认测试使用 EF Core InMemory。设置 `DAYLINE_TEST_LOCALDB=1` 可启用 SQL Server LocalDB 集成测试。
- `Dayline.Client` 与 `demo` 为 `net8.0-windows10.0.19041.0`（WPF + Windows Toast 所需），在 Linux 上不会被测试项目引用。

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
| UC46 Windows 通知 | `Dayline.Notifications.ReminderToastDispatcher`（领取 → 按 reminderId 去重 → 调 presenter → 留痕）；`WindowsToastNotificationService` 调 Windows Toast；不可用时降级 `InAppBannerQueue` |
| §7.4 UC27 全局搜索 | `SearchService`：`GET /api/v1/search?q=` — 快捷词（明天 / 截止日期 / 重复）+ 本人项目/分组/任务/标签子串匹配（跨账号零泄露、已删除任务不出现） |
| §7.3 UC28 日期解析 | `NaturalDateParser`（`Dayline.Domain.Services`）：中英文相对日/周/月偏移、序数星期、显式日期；歧义 AMBIGUOUS、无法识别 UNRECOGNIZED；`POST /api/v1/dates/parse`（只读） |
| §7.2 UC25/26/30 智能视图 | `SmartViewService`：`GET /api/v1/views/{view}` — today / upcoming / deadlines / inbox / anytime / someday / logbook；today 含 overdueCount、dueSoonCount（K=3）、inboxCount；upcoming 默认 14 天分桶 |

## UC46 说明

- `ReminderToastDispatcher.PollOnceAsync()`：调用 `POST /api/v1/reminders/claim` → 按 reminderId 本地去重 → 调 `IReminderNotificationPresenter.ShowAsync` → 记 `NotificationRecord`（Shown / DegradedToInApp）。
- 同一提醒至多弹一次（`IReminderNotificationStore` 持久化到 `%LOCALAPPDATA%\Dayline\notifications.json`）。
- 点击通知 → `NotificationActivated(scheduleId)` → UI 激活主窗口并打开 `ScheduleDetailWindow`（`GET /api/v1/personal-schedules/{id}`）。
- 不调用任何完成接口，日程保持原完成状态。
- Demo「日程提醒」页签可手动触发；`--smoke` 使用 `InAppOnlyPresenter`，不会在 CI 弹 Toast。

## 尚未完成（依赖其他成员或后续迭代）

- 真人访谈纪要（`docs/02-requirements/访谈纪要.md` 仍为空模板）
- 设计评审单签署（`docs/04-design/评审单.md` 待评审）
- 贡献度互评表（`docs/06-iteration/贡献度互评表.md` 模板待填写）
- 07-ai 缺 A 的使用记录（`docs/07-ai/B-development.md`、`C-development.md` 已有）

## 已完成（客户端整合）

- 共享项目 / 成员邀请 / 共享日程编辑：`MainWindow.Teams.cs` 使用 `SharedScheduleEditor`
- 任务工作区：`MainWindow.Tasks.cs` 使用 `TaskWorkspace`
- 日程提醒：`MainWindow.xaml.cs` 使用 `ReminderCenterControl` / `ScheduleDetailWindow`
- 个人日程编辑、分类与提醒：`MainWindow.Calendar.cs`

## 客户端接入（已完成）

- 智能视图：客户端已接入 `GET /api/v1/views/{view}`（今天/即将到来/截止/收件箱/随时/某天/日志簿；新增「截止」导航项）
- 搜索：已接入 `GET /api/v1/search`（含「明天」「截止日期」「重复」快捷词）
- 自然语言日期：任务编辑器「自然语言日期」已接入 `POST /api/v1/dates/parse`（RESOLVED 回填计划日期、AMBIGUOUS 列候选）

## 个人项目管理（UC03–UC09，#123）

Windows 上运行 `dotnet run --project demo`，从“个人任务 → 个人项目”进入。演示数据仅保留到本次运行结束。使用 SQL Server 时先按部署环境配置连接，再运行以下命令应用迁移。

```sh
dotnet tool restore
dotnet ef database update --project src/Dayline.Infrastructure --startup-project src/Dayline.Api
```

- 在领域下拉框选择全部、无分区或指定领域。领域和分组按序号升序排列，同序号按名称排列。
- 新建项目后选择“管理任务”即可为当前项目创建任务。重新进入项目详情可查看进度，空项目无进度，已删除任务不计入分母。
- 完成或归档项目会停止以项目内任务为源的重复规则。勾选“日志簿”可只读查看项目及任务。
- 删除领域会保留项目。删除分组可选择仅删分组或连同任务删除。确认后若影响范围已变化，需刷新并重新确认。

接口前缀为 `/api/v1`。GET `projects` 返回领域与项目索引，GET `projects/{id}` 返回项目、分组、任务和进度。对 `areas`、`projects`、`projects/{id}/headings` 使用 POST 创建，使用 PUT 加资源 ID 全量编辑。更新及删除需提供对应资源版本的 If-Match。POST `projects/{id}/complete` 或 `projects/{id}/archive` 可结束项目。领域和分组的 POST 删除接口在资源路径后追加 `/delete`，提交 `affectedIds` 和 `action`，领域仅接受 keep，分组接受 keep 或 delete。
