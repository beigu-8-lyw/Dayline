# Dayline 日程模块（C · 个人日程与共享日程）

本目录是分工文件中 **C** 负责范围的实现：个人日程管理（UC20–UC24、UC43–UC45）与共享协作管理中的「共享日程与发布范围」（UC34–UC39）。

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
  Dayline.Client/          WPF / MVVM 视图模型（日程卡片、编辑表单、API 客户端）
tests/
  Dayline.Tests/           xUnit：51 个测试，覆盖 AT-UC20~24、34~39、43~45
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

## 开发期认证说明

身份与会话属 A 的账号构件。本模块的接口目前以请求头 `X-Actor-Id`（GUID）与 `X-Actor-TimeZone`（IANA）提供 `ActorContext`，
接入真实会话中间件后由同一 `ActorContext` 结构填充。**生产环境必须移除该开发期头并改为 Bearer 会话。**

## 尚未完成（依赖其他成员或后续迭代）

- A 的账号/会话/成员管理构件（`Membership` 目前仅为只读投影）
- B 的智能视图、日期解析与搜索（其查询会调用本模块的日程查询接口）
- SQL Server 迁移脚本（当前用 EF Core 模型 + InMemory 测试；迁移由团队统一生成）
- WPF 视图（XAML）与应用程序壳，仅提供了 ViewModel 与 API 客户端
