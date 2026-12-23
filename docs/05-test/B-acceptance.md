# B 模块验收与联调

按三人增量分工划定 13 个主责用例，接口参考 SRS v0.4 和构件设计、数据库字典 v1.1。UC36–UC38 基于仓库已有共享服务、权限谓词和状态机继续开发。

## 在 Windows 上演示

安装 .NET 8 SDK 后，在仓库根目录执行以下命令。演示会在随机回环端口启动 API，仅使用内存数据。退出后重置，不能用作真实账号服务。

```powershell
dotnet run --project demo
```

仅安装 .NET 10 SDK 和桌面运行时的机器可在当前 PowerShell 会话先执行 `$env:DOTNET_ROLL_FORWARD = 'Major'`。仍需还原 .NET 8 目标包。

| 用例 | 演示步骤 | 应观察到的结果 |
| --- | --- | --- |
| UC10、11、12、19、29 | 顶部输入“准备答辩”并回车。选“软件工程 / 验收准备”，填写备注和计划日期、选“课程”，保存任务。在“全部”中将其移至“读书计划”。 | 收件箱数量随归类减少，原任务只保留一条，切换项目清空旧分组。计划晚于截止时拒绝保存。 |
| UC15、16 | 在标签页新建、改名并绑定项目，回到详情绑定任务并保存。清单页从空白行新增两项，勾选、调序、保存。删除标签。 | 标签解绑后任务和项目仍存在。勾完清单不会完成任务。各页修改后先点该页保存，再切换记录。 |
| UC13、14、17 | 将首期设为今天，勾选启用、每周一次，保存重复计划。完成原任务，撤销再完成。删除下一期后重复操作。 | 只产生一个下周实例，标签和清单内容保留，检查项重置。删除的周期不会复活。取消启用并保存后保留历史。 |
| UC36、37、38 | 参与者修改共享日程。发布者不刷新直接完成，观察版本冲突，再刷新并完成。参与者刷新后取消，发布者再次刷新。 | 两人看到同一标题和完成状态，旧版本写入失败。取消后详情显示已取消，不能再完成，项目有效列表排除该项。 |

## 联调约定

- 所有路径以 `/api/v1` 开头。当前临时中间件读取 `X-Actor-Id` 和可选 `X-Actor-TimeZone`。A 接入真实会话后向控件传入已经配置身份、BaseAddress 的 HttpClient。禁止直接公开开发期接口。
- A 可调用 `TaskWorkspace.ConnectAsync(http, projectId, tagId)`，由 `Changed` 通知主窗口刷新进度、收件箱和相关视图。项目移动按目标项目确定领域。当前项目、分组是最小投影，领域导航、项目创建和账号生命周期由 A 补齐。
- C 可调用 `SharedScheduleEditor.ConnectAsync(http, scheduleId)`，写入后监听 `Changed` 重新查询列表。其他设备刷新后读取最新状态。演示中手动刷新方便复现版本冲突。
- C 的搜索、今天与日志簿按当前账号过滤 `db.Tasks`，默认排除逻辑删除。不得在普通查询绕过全局过滤器。联调 AT-UC14 时先搜到任务，再删除并重新查询，验证搜索、进度和日期视图均不再出现该任务。搜索、智能视图、真实邀请流程需待对应模块合入后联合验收。

| 接口 | 用法 |
| --- | --- |
| GET /tasks | 可选 projectId、headingId、tagId、inbox=true。返回 items，含清单统计、标签 ID、版本和完成时间。 |
| GET /tasks/targets、GET /projects/{id}/progress | 本人活跃项目和未归档分组。进度返回 total、completed，零任务时显示空进度。 |
| POST /tasks、GET/PATCH/DELETE /tasks/{id} | 最少提交 title。PATCH 省略字段保留原值，显式 null 清空可选字段。编辑和删除携带 If-Match。 |
| PUT /tasks/{id}/completion | 提交 `{"completed":true}` 或 false。首次触发可返回 nextInstanceId。 |
| PUT /tasks/{id}/checklist | 提交有序 items，含 content、isChecked，已有项携 id。缺席项删除。 |
| GET/POST /tags、PATCH/DELETE /tags/{id} | 名称字段 name。写已有资源携 If-Match。 |
| PUT /tasks/{id}/tags、GET/PUT /projects/{id}/tags | 整组替换 tagIds，携主对象版本，空数组解绑。 |
| GET/PUT /tasks/{id}/recurrence | 首次配置返回 201，之后携规则版本。输入 frequency、intervalCount、startDate、可选 endDate 和 active。 |
| PATCH /shared-schedules/{id}、PUT .../completion 或 .../cancellation | 编辑标题和时间，或无正文提交状态操作。使用详情 ETag。过期版本返回 412，已取消后完成返回 409。 |

## 持久化与重复计划

在空的开发库上执行初始迁移。默认使用 MSSQLLocalDB，可通过环境变量 `ConnectionStrings__Dayline` 指向独立开发库。已有同名表的库需要先核对基线。新模块合并后追加迁移，勿重建其他人的数据。

```powershell
dotnet tool restore
dotnet ef migrations has-pending-model-changes -p src/Dayline.Infrastructure -s src/Dayline.Api
dotnet ef database update -p src/Dayline.Infrastructure -s src/Dayline.Api
dotnet run --project src/Dayline.Api
```

完成触发按实例的不可变 cycleDate 计算下一期，后台每分钟按规则保存的时区扫描，每轮每条规则最多补 100 期。月末与闰日以首期为锚点，短月回落至最后一天。重新启用从启用当天起计算。账号时区变更后需同步规则时区，现阶段重新保存规则即可。

SQL Server 写入使用事务级 sp_getapplock，按账号串行化任务写入，较设计中的单规则锁范围更大。同账号不同任务也可能等待，换取整理、清单和模板复制的一致性。唯一索引覆盖已删周期，冲突或死锁最多尝试三次。内存演示不模拟 SQL 锁。

## 测试记录（2026-12-23）

```powershell
dotnet build Dayline.sln -c Release
dotnet test tests/Dayline.Tests -c Release --no-build
dotnet demo/bin/Release/net8.0-windows/Dayline.Demo.dll --smoke
python scripts/check_repo.py
```

本机 .NET 10 兼容模式下 Release 构建零警告、零错误，62 项通过，1 项跳过。WPF 无窗口加载自检通过。HTTP 测试使用真实回环请求和内存数据库。自检只验证加载，表格中的鼠标交互仍需人工验收。

- TaskTests 覆盖归属、日期、移动、进度、完成与撤销、版本冲突、清单、标签和逻辑删除。
- RecurrenceTests 和 WorkerTests 覆盖周期锚点、双触发、时区补跑、截止偏移、停用和恢复。
- DemoTests 覆盖桌面端请求、服务端绑定、跨账号隔离、重复复制和共享状态。SharedScheduleServiceTests 覆盖共享维护权限及重复完成。
- 本机没有 LocalDB 实例，未执行 SqlCycleTests。Windows CI 设置 DAYLINE_TEST_LOCALDB=1，创建随机测试库、应用迁移，并发触发完成与扫描后验证任务数和游标，最后清理该测试库。远端 CI 结果待实际运行确认。
