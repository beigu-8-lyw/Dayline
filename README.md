# Dayline Windows 客户端启动指南

支持 Windows 10（版本 2004 及以上）和 Windows 11。启动后点「仅在本机使用（免登录）」即可管理个人数据，无需联网、安装数据库或启动服务器。需要共享项目时，通过设置返回登录页。

## 数据保存与协作

| 功能 | 执行位置 | 数据位置 |
| --- | --- | --- |
| 任务、清单、重复规则、标签、区域、个人项目、分组 | WPF 客户端的 Dayline.Local | 本机 SQLite |
| 个人日程、分类、日历、提醒、搜索、智能视图、日期解析 | WPF 客户端的 Dayline.Local | 本机 SQLite 或即时计算 |
| 账号、登录会话、成员与邀请、共享项目、共享日程及其完成状态 | Dayline.Api | 服务器 SQL Server |

个人数据保存在 项目根目录的 `data\<用户 ID>\personal.db`（从客户端程序目录向上查找 `Dayline.sln`，独立发布时使用程序目录下的 `data`，请解压至可写目录）。首次打开时若目标库不存在，会从 `%LOCALAPPDATA%\Dayline\<用户 ID>\personal.db` 复制旧库，保留原文件。免登录使用 32 个零作为目录名。免登录和各账号的数据相互独立。登录不会上传本机数据，同一账号在不同设备上也不会同步个人数据。已勾选保持登录且本机会话仍有效时，启动遇到网络连接失败或超时会打开该账号的本机数据。服务器明确拒绝会话时需重新登录。

重复任务在客户端运行时每分钟检查，启动时补算。提醒仅在客户端运行期间轮询。备份前先关闭客户端，再复制整个用户目录。

客户端沿用原有请求格式，在进程内处理个人操作，不监听端口。工作区只有共享项目、共享日程和邀请请求会发往协作服务器。账号窗口单独处理登录和会话。开发演示程序使用独立的临时数据。

**旧版升级**  服务器不再提供个人接口，需配套更新客户端。保留原 SQL Server 迁移和历史数据，旧版个人记录不会自动导入 SQLite。升级前请备份旧库。首次使用新版会创建空的个人数据库。

## 已有客户端压缩包

1. 安装 [.NET 8 桌面运行时和 ASP.NET Core 8 运行时（Windows x64）](https://dotnet.microsoft.com/zh-cn/download/dotnet/8)。
2. 解压整个客户端压缩包，在 `Dayline.Client.exe` 所在文件夹打开 PowerShell。
3. 执行以下命令启动客户端。

```powershell
$env:DAYLINE_API_URL = 'https://42.192.204.142'
.\Dayline.Client.exe
```

## 从源码启动

安装 [.NET 8 SDK（Windows x64）](https://dotnet.microsoft.com/zh-cn/download/dotnet/8)，在包含 `Dayline.sln` 的仓库根目录打开 PowerShell，执行以下命令。首次运行会自动还原依赖并编译客户端。

```powershell
$env:DAYLINE_API_URL = 'https://42.192.204.142'
dotnet run --project .\src\Dayline.Client\Dayline.Client.csproj
```

如需使用共享项目，请使用已有账号登录，或点击「还没有账户？注册」。登录成功后进入「今天」页面。
