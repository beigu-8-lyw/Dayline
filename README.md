# Dayline Windows 客户端启动指南

支持 Windows 10（版本 2004 及以上）和 Windows 11。客户端连接云服务器 `https://42.192.204.142`，无需在本机安装 Docker 或数据库。

## 已有客户端压缩包

1. 安装 [.NET 8 桌面运行时（Windows x64）](https://dotnet.microsoft.com/zh-cn/download/dotnet/8)。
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

窗口打开后，使用已有账号登录，或点击「还没有账户？注册」。登录成功后进入「今天」页面。
