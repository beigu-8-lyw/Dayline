# Dayline 课程演示服务器部署指南

适用于一台全新的 Ubuntu 24.04 LTS x86_64 云服务器。建议 2 核、4 GB 内存、40 GB SSD 起步，构建内存不足时优先升级到 8 GB。WPF 客户端留在 Windows。此方案使用 SQL Server 2022 Developer，仅用于开发、测试和课程演示。

## 1. 先确认部署边界

```text
Windows 客户端 ── HTTPS 443 ──► 宿主机 Nginx
                                  │ 127.0.0.1:8000
                                  ▼
                             api 容器 :8080 ──► db:1433 ──► dayline_sql-data
迁移任务 migrate ────────────────────────────────┘
```

- 支持直接使用公网 IPv4，无需域名。也可使用独立域名，如 `api.example.org`。全文示例请替换成自己的域名。在 DNS 添加 A 记录指向服务器公网 IPv4，先关闭 CDN 代理。模板只监听 IPv4，不要给该域名挂错误的 AAAA 记录。
- 云安全组和主机防火墙允许公网 TCP 80、443，SSH 仅允许管理地址。保留现有 SSH 会话，确认新连接正常后再收紧规则。无需开放 8000、8080、1433。
- 预留 Nginx 站点文件 `/etc/nginx/conf.d/dayline.conf`、证书名（与 IP 或域名相同）和续期钩子 `/etc/letsencrypt/renewal-hooks/deploy/dayline`。脚本管理这些路径，避免与已有站点混用。默认端口 8000 可改。
- 服务器使用固定 Compose 项目名 `dayline`。如果已有同名容器、卷、网络或旧版数据库，先备份并查阅[旧库升级说明](../../src/README.md)，不要直接在旧环境执行首次部署。不要混用根目录的本地启动命令。
- 检查 `ip route` 和已有 Docker 网络，确保 `172.29.184.0/24` 空闲。如冲突，在 [服务器 Compose](../../docker-compose.server.yml) 中同步替换 subnet、gateway 和 TrustedProxy。默认信任宿主机网桥网关，Nginx 覆盖客户端传入的转发头，API 只读取一跳，用于登录限流。
- 此方案假设宿主机和容器网络可信，数据库连接使用自签名证书。演示请用测试数据。若只供组员使用，可限制 443 的来源地址，保留 80 用于证书验证。

## 2. 准备服务器

以有 sudo 权限的普通用户登录。以下命令针对 Ubuntu 24.04 软件源。已安装 Docker Engine 和 Compose v2 插件时保留已有安装，跳过对应软件包。

```bash
uname -m
free -h
df -h /var
sudo apt update
sudo apt install -y git curl openssl util-linux docker.io docker-compose-v2 nginx certbot
sudo systemctl enable --now docker nginx
sudo docker info
sudo docker compose version
sudo docker compose up --help | grep -- --wait-timeout
sudo docker ps -a
sudo docker volume ls
sudo ss -lntp
```

确认架构为 x86_64，Compose 支持 `--wait-timeout`，Nginx 占用 80 且没有其他服务争用 443。服务器需要能访问 Git、Microsoft 容器镜像仓库、NuGet 和 Let's Encrypt。

```bash
sudo install -d -o "$USER" -g "$(id -gn)" /opt/dayline
cd /opt/dayline
git clone <替换为包含本次部署文件的仓库地址> .
git rev-parse --short HEAD
sudo bash scripts/deploy.sh init
sudoedit .env.server
```

使用可信代码版本，限制仓库写权限。脚本会以 root 身份执行。若已将完整项目上传到该目录，跳过 clone。执行 init 会创建权限为 600 的配置文件，已有文件时拒绝覆盖。

## 3. 首次配置与一键部署

按 [环境模板](../../deploy/server.env.example) 编辑，保留 init 生成的两行密码。每行使用 `键=值`，不加引号、空格或行尾注释，保存为 LF 换行。

| 键 | 如何填写 |
| --- | --- |
| DAYLINE_DOMAIN | 公网 IPv4 或小写域名，如 42.192.204.142 或 api.example.org，省略协议、路径和端口 |
| ACME_EMAIL | 可接收证书通知的邮箱 |
| APP_PORT | 默认 8000，只绑定 127.0.0.1 |
| MSSQL_PID | 保留 Developer |
| ACCEPT_EULA | 阅读并同意 SQL Server 许可后填 Y |
| MSSQL_SA_PASSWORD | 保留生成值，用于数据库管理和迁移 |
| DAYLINE_DB_PASSWORD | 保留另一个生成值，用于 API 日常读写 |

妥善加密备份 `.env.server`，不要提交、截图或分享完整 Compose 展开结果。更改文件不会重置已有 SQL 登录密码。脚本会代表你接受 Let's Encrypt 服务条款并向其提交域名和邮箱，请在同意后执行。

```bash
cd /opt/dayline
sudo bash scripts/deploy.sh deploy
```

脚本会先构建镜像、等待数据库就绪。发现已有 Dayline 库时，会先备份并执行 RESTORE VERIFYONLY。随后停止旧 API，用一次性 migrate 容器执行 EF Core 迁移，创建 dayline_app 登录和库用户，授予 db_datareader、db_datawriter。常驻 API 不使用 sa。最后检查本机 API。无参数和 deploy 均只更新后端，不读取证书、不改 Nginx、不运行 Certbot。更改 APP_PORT 后需单独同步代理。

部署中有短暂停机。迁移或新 API 启动失败时不会自动回退数据库。脚本不自动拉取 Git 代码。

### 3.1 首次配置 HTTPS 或恢复已有 IP 证书

执行 `sudoedit .env.server`，设置 `DAYLINE_DOMAIN=42.192.204.142`（换为实际公网 IPv4）和 ACME_EMAIL。请先检查 `certbot --version`。IP 的 webroot 验证要求 [Certbot 5.4 或更高版本](https://letsencrypt.org/2026/03/11/shorter-certs-certbot)，Ubuntu 自带版本可能过旧，按 [Certbot 安装说明](https://certbot.eff.org/instructions) 选择一种安装方式，避免混用 apt 和 snap。只恢复有效证书时 nginx 命令无需 Certbot。

```bash
sudo bash scripts/deploy.sh nginx
sudo bash scripts/deploy.sh cert
# 仅首次签发后需要再执行一次
sudo bash scripts/deploy.sh nginx
```

- nginx 是唯一写站点配置的命令。已有完整证书时直接启用 HTTPS，修改前备份，配置或加载检查失败回退。无证书且无站点时仅安装 HTTP 验证入口。已有站点但目标证书缺失时拒绝覆盖，先确认现有站点为目标地址提供验证目录。
- cert 只管理证书、续期钩子和定时器。公网 80 必须可访问 /var/www/dayline-acme 下的验证文件。已有同名证书使用 reconfigure 测试并保存 webroot 续期参数，再按需续期。新 IP 证书使用 shortlived。失败时保留现有 Nginx 文件，不必重建 Docker。
- 支持 certbot.timer 或 snap.certbot.renew.timer，续期成功后钩子先检查 Nginx 再重载。若定时器不存在或未激活，脚本会报错。IP 证书有效期短，请检查下一次执行时间并定期检查证书到期时间。

## 4. 验收

在服务器执行以下命令。预期 db 和 api 均为 healthy，健康接口返回 HTTP 200 和 `{"status":"ok"}`，未登录访问 me 返回 401。数据库不可连接时健康检查会失败，通常返回 503。

```bash
sudo bash scripts/deploy.sh status
curl -i http://127.0.0.1:8000/health
curl -i http://127.0.0.1:8000/api/v1/me
sudo nginx -t
systemctl list-timers --all '*certbot*'
sudo certbot renew --cert-name 42.192.204.142 --dry-run
sudo certbot certificates
```

在另一台电脑的 PowerShell 中验证公网 DNS、防火墙和证书。nginx 命令的本机 HTTPS 检查绕过公网 DNS，因此还需要这一步。

```powershell
curl.exe -I http://api.example.org/health
curl.exe -i https://api.example.org/health
curl.exe -i https://api.example.org/api/v1/me
[Environment]::SetEnvironmentVariable("DAYLINE_API_URL", "https://api.example.org", "User")
```

预期依次为 308、200、401。重启 Visual Studio 和 WPF 客户端，使用测试账号注册、登录、创建日程，再从第二台电脑登录同一账号检查数据。环境变量只填 HTTPS 根地址，不追加 /api/v1。不要关闭客户端证书验证。

## 5. 更新、日志与手动备份

```bash
cd /opt/dayline
sudo bash scripts/deploy.sh status
sudo bash scripts/deploy.sh logs
sudo bash scripts/deploy.sh backup
sudo ls -lh /var/backups/dayline/
git rev-parse HEAD
git pull --ff-only
sudo bash scripts/deploy.sh
```

记录更新前的提交号。更新前手动备份可保留一个明确的还原点，脚本检测到旧库时还会再备份一次。备份为带校验和的 SQL Server COPY_ONLY 完整备份，文件名使用 UTC。备份期间仍可能有新写入，重要升级前先暂停用户操作。请将备份加密复制到另一台机器，定期做恢复演练，按磁盘容量清理已异地保存的旧文件。阶段一没有自动定时备份和清理。

容器日志每个服务最多保留 3 个 10 MB 文件。Nginx 错误可用 `sudo tail -n 80 /var/log/nginx/error.log` 查看。Docker 的 unhealthy 状态仅用于检测，进程退出时才会按重启策略重启。不要运行 `down -v` 或清理数据库卷。

## 6. 恢复演练与回滚

优先在独立测试服务器上验证备份。下例在当前数据库容器内恢复到新库 DaylineCheck，需要额外磁盘空间。它不会覆盖正在使用的 Dayline。先用 FILELISTONLY 查出实际逻辑文件名。

```bash
cd /opt/dayline
dc() { sudo docker compose --env-file .env.server -p dayline -f docker-compose.server.yml "$@"; }
sql() { dc exec -T db sh -ec 'SQLCMDPASSWORD="$MSSQL_SA_PASSWORD" /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -C -b'; }
dc cp /var/backups/dayline/替换为备份文件名.bak db:/var/opt/mssql/check.bak
dc exec -T -u 0 db chown mssql /var/opt/mssql/check.bak
sql <<'SQL'
RESTORE FILELISTONLY FROM DISK=N'/var/opt/mssql/check.bak';
GO
SQL
```

将下方的 Dayline、Dayline_log 替换为上一步 LogicalName 列的实际值。若有额外数据文件，为每个文件增加独立 MOVE。确保目标库名和文件均未使用。

```bash
sql <<'SQL'
RESTORE DATABASE [DaylineCheck] FROM DISK=N'/var/opt/mssql/check.bak'
WITH MOVE N'Dayline' TO N'/var/opt/mssql/data/DaylineCheck.mdf',
     MOVE N'Dayline_log' TO N'/var/opt/mssql/data/DaylineCheck_log.ldf',
     CHECKSUM, RECOVERY;
GO
DBCC CHECKDB ([DaylineCheck]) WITH NO_INFOMSGS;
GO
SQL
```

核对演练库表、迁移历史和抽样数据。演练库和 check.bak 仍占空间，确认无用后由管理员清理。跨实例恢复时需在目标库执行 `ALTER USER [dayline_app] WITH LOGIN = [dayline_app]` 重新关联已有登录。

如需回滚，数据库结构兼容时可切回已记录的可信提交后重新部署。若迁移不兼容，先停止 API、保留故障库和日志，在隔离环境按上述步骤还原升级前备份并验证旧版本，再安排切换。恢复备份会丢失备份后的写入，脚本不会自动覆盖原库。

## 7. 常见问题

| 现象 | 排查顺序 |
| --- | --- |
| db 不健康 | 查 logs、可用内存、磁盘、许可和原始 sa 密码。旧卷不会随密码文件更新 |
| 网络地址冲突 | 查 ip route、docker network ls 和已有 dayline_default，核对网段与 TrustedProxy |
| API 健康检查超时 | 查迁移输出、dayline_app 密码和库权限。先确认本机 8000，再检查 Nginx |
| Certbot 验证失败 | 检查公网 A、AAAA、80 端口、CDN、同名站点和 /var/log/letsencrypt/letsencrypt.log |
| 公网 502 | 检查容器状态、本机健康地址、APP_PORT 和 Nginx 错误日志 |
| 多人共用限流额度 | 核对实际网关、TrustedProxy 和 Nginx 转发头，避免信任任意来源 |
| 备份失败 | 检查数据库卷和 /var/backups 所在磁盘空间，保留旧备份，排查残留的 .partial 文件 |

部署入口见 [scripts/deploy.sh](../../scripts/deploy.sh)，反向代理模板见 [HTTP](../../deploy/nginx/http.conf) 和 [HTTPS](../../deploy/nginx/https.conf)。
