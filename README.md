# Dayline日程管理

2026 年秋季《软件工程课程设计》项目仓库。

## 从源码编译并运行 Windows 客户端

客户端使用 WPF 和 .NET 8。只编译客户端需要 Windows 10 2004（内部版本 19041）或更高版本、.NET 8 SDK 和可访问 NuGet 的网络。连接已有服务器时，客户端电脑无需安装 Docker 或 SQL Server。

### 1. 获取源码并编译

在 Windows PowerShell 中运行以下命令。已有源码时，直接在包含 `Dayline.sln` 的仓库根目录打开 PowerShell，跳过前两行。

```powershell
git clone https://github.com/beigu-8-lyw/Dayline.git
cd Dayline
dotnet --list-sdks
dotnet restore .\src\Dayline.Client\Dayline.Client.csproj
dotnet build .\src\Dayline.Client\Dayline.Client.csproj -c Debug --no-restore
```

看到“已成功生成”后，客户端程序位于 `src\Dayline.Client\bin\Debug\net8.0-windows10.0.19041.0\Dayline.Client.exe`。如果 `dotnet --list-sdks` 没有输出，请安装 .NET 8 SDK 并重新打开 PowerShell。

### 2. 选择后端

**已有 HTTPS 服务器**时，把下面的示例域名替换为实际地址。只填写服务根地址，不加 `/api/v1`。设置后直接进入第 3 步。

```powershell
$env:DAYLINE_API_URL = 'https://api.example.org'
```

**在本机运行后端**时，另开一个 PowerShell，在仓库根目录执行以下命令。此方式需要 SQL Server Express LocalDB。首次运行时确认信任本机开发证书。示例使用独立开发库 `DaylineDev`，初始化命令会创建数据库或应用待执行的迁移。

```powershell
sqllocaldb start MSSQLLocalDB
dotnet dev-certs https --trust
$env:ConnectionStrings__Dayline = 'Server=(localdb)\MSSQLLocalDB;Database=DaylineDev;Trusted_Connection=True;TrustServerCertificate=True'
dotnet run --project .\src\Dayline.Api -- --initialize-database
dotnet run --project .\src\Dayline.Api --no-build -- --urls https://localhost:7043
```

保持后端窗口运行。回到编译客户端的 PowerShell，设置本机地址。

```powershell
$env:DAYLINE_API_URL = 'https://localhost:7043'
```

### 3. 验证连接并启动

在设置了 `DAYLINE_API_URL` 的同一窗口执行。健康检查应返回 `status` 为 `ok`。客户端启动后可注册新账号或登录已有账号，登录成功后进入「今天」。

```powershell
Invoke-RestMethod "$env:DAYLINE_API_URL/health"
dotnet run --project .\src\Dayline.Client\Dayline.Client.csproj -c Debug --no-build
```

也可以从该窗口直接运行编译生成的 EXE。修改源码后，先关闭旧客户端，再重新执行第 1 步的构建命令，或去掉 `dotnet run` 的 `--no-build` 参数。

```powershell
.\src\Dayline.Client\bin\Debug\net8.0-windows10.0.19041.0\Dayline.Client.exe
```

如需以后双击 EXE 也能使用同一服务地址，在已设置地址的窗口执行下方命令，随后重新启动客户端和开发工具。未配置时默认连接 `https://localhost:7043`。

```powershell
[Environment]::SetEnvironmentVariable('DAYLINE_API_URL', $env:DAYLINE_API_URL, 'User')
```

### 常见问题

- **构建提示 MSB3021 或 MSB3027**。先关闭正在使用该输出目录的 Dayline 客户端，再重新编译。
- **连接失败或证书错误**。先确认上述健康检查能通过。下方 Docker Compose 默认提供的 `http://127.0.0.1:8000` 只用于本机接口测试，正式客户端要求可信的 HTTPS 地址。
- **只想体验示例数据**。在仓库根目录运行 `dotnet run --project .\demo`。演示程序使用临时内存数据，关闭后清空。

更多功能说明、发布命令和测试步骤见 [Windows 客户端使用与验证指南](docs/08-deploy/windows-client.md)。

## 用 Docker Compose 启动服务器

部署到 Ubuntu 云服务器时，请使用[课程演示服务器部署指南](docs/08-deploy/README.md)。服务器脚本使用独立的 `.env.server` 和 `docker-compose.server.yml`，负责数据库备份、迁移、应用账户、Nginx 和 HTTPS。下方命令用于本地开发测试，请勿在同一 Compose 项目中混用。

在仓库根目录运行。默认使用 SQL Server 2022 Developer 进行开发测试，数据库容器指定为 linux/amd64，ARM 主机需要能运行 amd64 镜像。WPF 客户端单独在 Windows 上运行。

1. 首次配置执行 `cp -n .env.example .env`，已有文件请对照模板补充变量。
2. 阅读并同意 SQL Server 许可条款后，在 `.env` 设置 `ACCEPT_EULA=Y`。将 `openssl rand -hex 24` 的输出加上前缀 `Aa1!` 作为 `MSSQL_SA_PASSWORD`，保管好该文件。
3. 执行 `docker compose up -d --build`。通过 `docker compose ps` 和 `docker compose logs -f api` 查看启动状态。
4. 执行 `curl -i http://127.0.0.1:8000/api/v1/me`，未登录时应返回 401。修改 `APP_PORT` 后请替换端口。

API 等待数据库健康检查通过后应用 EF Core 迁移。升级前请备份，旧版无迁移历史的数据库请先参照[升级说明](src/README.md)。执行 `docker compose down` 会保留数据卷。更改环境变量不会重置已有数据库的 sa 密码。

SQL Server 不映射宿主机端口。API 仅绑定回环地址，对外提供服务时请在宿主机配置 HTTPS 反向代理，并将客户端的 `DAYLINE_API_URL` 设为可信 HTTPS 地址。当前 API 使用 sa 初始化和访问数据库，生产部署前应拆分初始化权限和应用权限，并选择适用的 SQL Server 版本。

## 项目章程

### 背景与目标

用户在工作、学习、家庭生活和兴趣活动中会同时面对零散待办、长期项目和已安排的日程。**Dayline日程管理**以「今天」日程看板为核心，帮助用户集中处理当天事项，并通过收件箱、领域分区、个人项目、项目分组、日期视图和日志簿衔接收集、规划、执行与回顾；同时支持成员在共享项目中邀请成员，并向全体成员或指定成员发布与维护项目日程。

项目面向具有日常规划与个人/轻协作日程管理需求的普适用户，相关假设将持续结合访谈纪要与试用反馈进行验证。

### 功能范围与角色

系统共界定 **5 个子系统、46 个功能用例（`UC01–UC46`）** 及 **22 条跨用例业务规则（`BR01–BR22`）**，详见 [Dayline-SRS-v0.4.docx](docs/02-requirements/Dayline-SRS-v0.4.docx)：

| 子系统 | 核心范围 | 用例编号 | 实体类数 |
|---|---|---|---:|
| 用户与账号管理 | 账号注册与登录、退出、个人资料维护、查看及撤销本人设备会话 | UC01–UC02、UC40–UC42 | 3 |
| 个人项目管理 | 领域分区、个人项目、项目进度与分组标题 | UC03–UC09 | 3 |
| 任务与智能规划 | 任务、清单、标签、重复规则、智能视图、日期解析、收件箱与全局搜索 | UC10–UC19、UC25–UC30 | 4 |
| 个人日程管理 | 跨日查询、创建、编辑、删除、完成日程，分类、在线提醒与 Windows 通知弹窗 | UC20–UC24、UC43–UC46 | 3 |
| 共享协作管理 | 共享项目、成员邀请与加入、全体及定向日程发布和维护 | UC31–UC39 | 5 |

合计 18 个独立实体。详见[验收追溯矩阵](docs/02-requirements/验收追溯.md)。

**角色与权限边界**：
- **未登录访客**：仅可进入登录与注册引导并通过本地账号密码完成注册或登录（`UC01`），不可访问受保护视图。
- **已登录用户 / 个人任务所有者**：完整管理本人的领域分区、个人项目、任务、标签、个人日程与智能视图；可创建共享项目、接受发给本人的邀请。
- **共享项目发起者 / 共享项目参与者**：共享项目身份按项目独立记录，发起者与参与者享有同等成员权限（邀请成员、发布全体或定向日程）；全体成员日程由有效成员共同维护，**定向日程仅对发布者和指定接收人可见及可维护**。
- **外部集成**：客户端集成 Windows 系统通知服务（Toast 通知弹窗）展示到期日程提醒并支持点击唤起日程详情（`UC46`）；代码与数据层同时保留通用第三方身份绑定扩展接口（`AuthIdentity`）。

### 交付与验收

计划以四轮迭代交付四个可独立演示、可验收的增量，每轮包含计划、构造、测试、评审和回顾，后续迭代持续回归前一轮验收内容：

| 增量 | 首次交付的功能用例 | 核心验收场景 |
|---|---|---|
| **v0.1 个人今日规划** | `UC01–UC16`、`UC19–UC26`、`UC28–UC30` | 登录后从收件箱收集任务并归入个人项目与「今天」；个人日程可维护和标记完成，项目进度圆环与日志簿实时同步；验证 `AT-NFR01-01`、`AT-NFR02-01`、`AT-NFR02-02` 及 `AT-NFR02-04` 个人日程场景。 |
| **v0.2 重复计划与快速检索** | `UC17`、`UC18`、`UC27` | 支持项目顶部标签筛选、全局快速搜索与快捷查询（「明天」「截止日期」「重复」）；验证 `AT-UC14` 删除后搜索清理、`UC13`/`UC26` 纳入重复任务，并以 `AT-NFR02-03` 验证同周期防重。 |
| **v0.3 共享项目日程** | `UC31–UC39` | 完成共享项目创建、邀请、接受与日程发布流程；验证发起者与参与者成员权限、全体与定向日程访问隔离及完成状态同步；验证 `AT-NFR01-02`、`AT-NFR01-03` 及 `AT-NFR02-04` 定向项目日程场景。 |
| **v0.4 账号与日程扩展** | `UC40–UC46` | 验证个人资料隔离、其他设备会话撤销、分类删除保留日程、到期提醒防重与 Windows 日程通知弹窗 |

### 风险与项目治理

- **质量与风险控制**：设立两项核心非功能验收用例——**`UC-NF-01` 个人数据隔离与项目访问控制**（覆盖会话、个人资源归属、共享成员资格与定向日程发布范围）及 **`UC-NF-02` 视图聚合、日期解析与重复任务一致性**（聚合视图与原记录一致、歧义日期不静默写入、重复任务同周期至多生成一条等价实例）。
- **需求与变更治理**：需求变更通过 GitHub Issue 走「提出 → 评审 → 批准 → 登记变更记录 → 同步模型/设计/测试」闭环，详见 [变更记录.md](docs/02-requirements/变更记录.md)。

## 过程模型选型论证

采用**用例驱动的增量迭代**。增量决定每版交付什么，迭代评审决定怎样根据反馈调整，关键用例贯通需求、建模、设计和测试。

| 候选模型或方法 | 适用场景 | 本项目的取舍 |
|---|---|---|
| **增量模型** | 业务可以分成逐步扩展且独立可验收的版本 | 作为主模型。首版交付个人今日规划与个人日程，第二版补齐重复任务、标签筛选与快速检索，第三版扩展共享项目与全体/定向日程协作，第四版支持资料与设备管理、分类和在线提醒。 |
| **螺旋模型** | 关键技术或外部依赖的不确定性较高，试验结果会决定下一轮工作 | 借鉴风险驱动。账号资源隔离、会话鉴权与自然语言日期解析优先在首轮验证，共享项目成员与定向发布范围在第三轮集中验证，多端提醒防重与 Windows 系统通知弹窗在第四轮验证。 |
| **UP（统一过程）** | 用例之间存在依赖，需要早期验证架构，并在需求、设计和测试之间建立追溯关系 | 借鉴用例驱动和架构先行。以统一用例编号（`UC01–UC46`）和业务规则（`BR01–BR22`）贯通 SRS、模型、设计、Issue 和测试。 |
| **敏捷（借鉴 Scrum）** | 项目有持续反馈来源，功能优先级需要随着试用调整 | 采用短迭代、评审和回顾。根据访谈与试用反馈调整视图细节与优先级，已确认需求的变更纳入 Issue 评审留痕。 |

延伸讨论见[过程模型选型论证](docs/01-charter/过程模型选型论证.md)，完整规格以 [Dayline-SRS-v0.4.docx](docs/02-requirements/Dayline-SRS-v0.4.docx) 为准。

## 仓库结构

```
docs/          课程交付物，按 8 个知识单元编号组织（见 docs/README.md）
src/           应用源码
tests/         单元测试与集成测试
scripts/       仓库卫生检查等工具
.github/       CI、PR/Issue 模板
.githooks/     本地提交前检查
```

## 快速开始

### B 模块本地演示

在 Windows 和 .NET 8 SDK 环境中，从仓库根目录运行 `dotnet run --project demo`。演示使用临时内存库和回环地址，关闭窗口后清空数据。可直接操作收件箱、任务与清单、标签、重复计划，以及两位成员的共享日程。

详见 [B 模块验收与联调](docs/05-test/B-acceptance.md)。SQL Server 模式使用 `ConnectionStrings__Dayline`，现有 `.env.example` 中的 PostgreSQL 示例不适用于该 API。

### 仓库初始化

```bash
git clone https://github.com/beigu-8-lyw/Dayline.git
cd Dayline
cp .env.example .env          # 填入本地配置，.env 不会入库
git config core.hooksPath .githooks && chmod +x .githooks/pre-commit
python3 scripts/check_repo.py  # 仓库卫生自检
```

## 交付物索引

| # | 交付物 | 位置 |
|---|---|---|
| ① | 项目章程（含选型论证） | [README](#项目章程) · [选型论证资料](docs/01-charter/) |
| ② | 需求规约与变更记录 | [docs/02-requirements/](docs/02-requirements/)（SRS `Dayline-SRS-v0.4.docx`、变更记录、访谈纪要） |
| ③ | 需求分析模型包 | [docs/03-models/](docs/03-models/)（用例图与活动图 · 领域类图与 CRC · 关键类状态图） |
| ④ | 设计规约与评审单 | [docs/04-design/](docs/04-design/) |
| ⑤ | 代码仓库（含 CI 与评审记录） | 本仓库 |
| ⑥ | 测试计划与报告 | [docs/05-test/](docs/05-test/) |
| ⑦ | 迭代计划与回顾 | [docs/06-iteration/](docs/06-iteration/) |
| ⑧ | 部署系统与演示脚本 | [docs/08-deploy/](docs/08-deploy/) |
| ⑨ | AI 使用报告 | [docs/07-ai/](docs/07-ai/) |
| ⑩ | 组内贡献度互评表 | [docs/06-iteration/](docs/06-iteration/) |
