# Dayline Windows 客户端

使用 Windows 10 2004 及以上版本或 Windows 11（x64）。解压整个发布包，双击 Dayline.Client.exe 即可。自包含包已附带 .NET 运行时，依赖框架的版本需另装 .NET 8 Desktop Runtime（x64）。

## 连接服务器

默认连接 https://42.192.204.142，无需配置。已有的 DAYLINE_API_URL 会优先于默认值。仅在需要切换服务器时，才在 PowerShell 中将示例域名换成实际地址并执行下面的命令。不要加 /api/v1，也不要关闭证书校验。

```powershell
$env:DAYLINE_API_URL = 'https://api.example.org'
[Environment]::SetEnvironmentVariable('DAYLINE_API_URL', $env:DAYLINE_API_URL, 'User')
Invoke-RestMethod "$env:DAYLINE_API_URL/health"
.\Dayline.Client.exe
```

1. 注册或登录后进入「今天」。个人电脑可勾选「保持登录」，会话使用当前 Windows 用户的 DPAPI 加密保存，并按服务地址区分。下次启动会先访问 /me 校验会话。公用设备请退出登录，关闭窗口不会撤销服务器会话。
2. 从左下角管理项目与领域分区。选择项目后点击底部「新建任务」，默认归入该项目。先保存任务，再设置清单和重复计划。勾选任务后可在日志簿撤销完成。右下角可搜索标题和备注。
3. 「今天」显示当天日程、已到计划日或截止日的未完成任务。「即将到来」显示未来计划或截止的任务。「随时」显示未完成且未放入「某天」的任务。项目页支持按标签过滤。
4. 在日历中选择日期，创建分类和日程。按账户时区输入起止时间，跨日时修改结束日期。通过日程旁的「提醒」设置提前分钟数或取消。客户端登录运行期间每 30 秒检查提醒，退出应用后不再轮询。
5. 共享项目支持创建项目、查看成员、按登录名邀请、接受或拒绝邀请。发布日程时可选定接收人，未选时发送给所有成员。点击已发布日程可打开编辑器。多设备修改冲突时先刷新再提交。
6. 左下角齿轮可进入个人资料和设备管理。每个账号的提醒历史保存在当前 Windows 用户的本地应用数据目录 Dayline 下。

## 开发与验证

从仓库根目录运行以下命令。Windows 测试需要 .NET 8 SDK，最后一项并发测试需要 SQL Server LocalDB。

```powershell
dotnet build Dayline.sln -c Release
dotnet demo/bin/Release/net8.0-windows/Dayline.Demo.dll --smoke
sqllocaldb start MSSQLLocalDB
$env:DAYLINE_TEST_LOCALDB = '1'
dotnet test tests/Dayline.Tests -c Release --no-build
dotnet publish src/Dayline.Client -c Release -o src/Dayline.Client/bin/publish
```

冒烟测试使用本机回环地址、临时内存数据和应用内通知，执行账户注册、重开窗口恢复登录、退出、再次登录、导航、任务编辑与完成、分类和日程保存、共享项目创建与发布。成功退出码为 0。真实 HTTPS 和 Windows 通知请在目标机器上另行核验。

本版本使用新增接口 GET /api/v1/personal-schedules/{id}/reminders、PUT /api/v1/invitations/{id}/decline，以及 PATCH 个人日程的 clearCategory 字段。没有新增数据库迁移。
