# Dayline 任务与日程模块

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
  Dayline.Infrastructure/  EF Core DbContext 与映射（表 13/17/18/20/21）
  Dayline.Api/             ASP.NET Core 最小 API（C 的全部端点）
    Services/              PersonalScheduleService、ScheduleCategoryService、
                           ReminderService、SharedScheduleService
  Dayline.Notifications/   UC46 通知派发（不依赖 WPF，可单元测试）
                           ReminderToastDispatcher、InAppBannerQueue、ReminderPollingService、
                           IReminderNotificationStore（内存/文件）、HttpReminderClaimSource
  Dayline.Client/          WPF / MVVM（日程卡片、编辑表单、API 客户端）
                           WindowsToastNotificationService、ReminderCenterControl、ScheduleDetailWindow
tests/
  Dayline.Tests/           xUnit：73 个测试，覆盖 AT-UC20~24、34~39、43~46
```

## 构建与测试

```bash
dotnet restore tests/Dayline.Tests/Dayline.Tests.csproj
dotnet test tests/Dayline.Tests/Dayline.Tests.csproj
```

- 需要 **.NET 8 SDK**。
- 测试用 **EF Core InMemory** 数据库，不需要 SQL Server。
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

## UC46 说明

- `ReminderToastDispatcher.PollOnceAsync()`：调用 `POST /api/v1/reminders/claim` → 按 reminderId 本地去重 → 调 `IReminderNotificationPresenter.ShowAsync` → 记 `NotificationRecord`（Shown / DegradedToInApp）。
- 同一提醒至多弹一次（`IReminderNotificationStore` 持久化到 `%LOCALAPPDATA%\Dayline\notifications.json`）。
- 点击通知 → `NotificationActivated(scheduleId)` → UI 激活主窗口并打开 `ScheduleDetailWindow`（`GET /api/v1/personal-schedules/{id}`）。
- 不调用任何完成接口，日程保持原完成状态。
- Demo「日程提醒」页签可手动触发；`--smoke` 使用 `InAppOnlyPresenter`，不会在 CI 弹 Toast。

## 开发期认证说明

身份与会话属 A 的账号构件。本模块的接口目前以请求头 `X-Actor-Id`（GUID）与 `X-Actor-TimeZone`（IANA）提供 `ActorContext`，
接入真实会话中间件后由同一 `ActorContext` 结构填充。**生产环境必须移除该开发期头并改为 Bearer 会话。**

## 尚未完成（依赖其他成员或后续迭代）

- A 的账号/会话/成员管理构件（`Membership` 目前仅为只读投影）
- C 的智能视图、日期解析与搜索需要接入任务及日程查询
- SQL Server 初始迁移已提供，其他模块合并后需增量迁移
- B 已提供任务和共享维护控件及独立演示，正式主窗口和个人日程 XAML 尚待集成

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
