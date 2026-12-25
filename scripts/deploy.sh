#!/usr/bin/env bash
set -Eeuo pipefail
cd "$(dirname "$0")/.."
umask 077
fail() { echo "$*" >&2; exit 1; }
[[ $EUID == 0 ]] || fail "请使用 sudo bash scripts/deploy.sh"
exec 9>/run/lock/dayline-deploy.lock
flock -n 9 || fail "另一个部署任务正在运行"
action=${1:-deploy}
if [[ $action == init ]]; then
    set -C
    sed -e "s/^MSSQL_SA_PASSWORD=.*/MSSQL_SA_PASSWORD=Aa1!$(openssl rand -hex 24)/" \
        -e "s/^DAYLINE_DB_PASSWORD=.*/DAYLINE_DB_PASSWORD=Bb2!$(openssl rand -hex 24)/" \
        deploy/server.env.example > .env.server
    echo "请编辑 .env.server，填写域名、邮箱并确认 SQL Server 许可"
    exit 0
fi
[[ -f .env.server ]] || fail "请先执行 init"
chmod 600 .env.server
# Only accept literal settings. Never execute the env file as shell code.
while IFS='=' read -r key value || [[ -n $key ]]; do
    case "$key" in
        ''|\#*) continue ;;
        DAYLINE_DOMAIN|ACME_EMAIL|APP_PORT|MSSQL_PID|ACCEPT_EULA|MSSQL_SA_PASSWORD|DAYLINE_DB_PASSWORD)
            export "$key=$value" ;;
        *) fail "未知配置项，请对照 deploy/server.env.example" ;;
    esac
done < .env.server
[[ $ACCEPT_EULA == Y && $MSSQL_PID == Developer ]] || fail "请确认课程测试版许可设置"
[[ $DAYLINE_DB_PASSWORD =~ ^[a-zA-Z0-9!]{24,100}$ && $MSSQL_SA_PASSWORD =~ ^[a-zA-Z0-9!]{24,100}$ && $DAYLINE_DB_PASSWORD != "$MSSQL_SA_PASSWORD" ]] || fail "请使用 init 生成的两份独立密码"
dc() { docker compose --env-file .env.server -p dayline -f docker-compose.server.yml "$@"; }
sql() {
    dc exec -T db sh -ec 'SQLCMDPASSWORD="$MSSQL_SA_PASSWORD" /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -C -b'
}
backup() {
    local name="Dayline-$(date -u +%Y%m%dT%H%M%SZ).bak"
    local dir=/var/backups/dayline
    install -d -m 700 "$dir"
    sql <<SQL
BACKUP DATABASE [Dayline] TO DISK = N'/var/opt/mssql/$name' WITH COPY_ONLY, CHECKSUM;
RESTORE VERIFYONLY FROM DISK = N'/var/opt/mssql/$name' WITH CHECKSUM;
GO
SQL
    dc cp "db:/var/opt/mssql/$name" "$dir/$name.partial"
    chmod 600 "$dir/$name.partial"
    mv "$dir/$name.partial" "$dir/$name"
    dc exec -T db rm -f "/var/opt/mssql/$name"
    echo "备份完成 $dir/$name"
}
case "$action" in
    backup) backup; exit 0 ;;
    status) dc ps -a; exit 0 ;;
    logs) dc logs --tail 100 api db; exit 0 ;;
    deploy) ;;
    *) fail "用法: init | deploy | status | logs | backup" ;;
esac
domain=$DAYLINE_DOMAIN
[[ $domain =~ ^([a-z0-9][a-z0-9-]*\.)+[a-z]{2,}$ && $ACME_EMAIL == ?*@?*.?* ]] || fail "请填写小写域名和证书邮箱"
[[ $APP_PORT =~ ^[1-9][0-9]{3,4}$ && $APP_PORT -le 65535 ]] || fail "端口范围 1000-65535"
[[ $(uname -m) == x86_64 ]] || fail "需要 x86_64 服务器"
for tool in docker nginx certbot curl systemctl; do command -v "$tool" >/dev/null || fail "缺少 $tool"; done
dc config -q
dc build api
dc up -d --wait --wait-timeout 180 db
db_state=$(sql <<'SQL'
IF DB_ID(N'Dayline') IS NOT NULL PRINT 'DAYLINE_EXISTS';
GO
SQL
)
if [[ $db_state == *DAYLINE_EXISTS* ]]; then
    backup
fi
dc stop api
dc run --rm --no-deps migrate
sql <<SQL
IF SUSER_ID(N'dayline_app') IS NULL
    CREATE LOGIN [dayline_app] WITH PASSWORD = '$DAYLINE_DB_PASSWORD';
GO
USE [Dayline];
IF USER_ID(N'dayline_app') IS NULL CREATE USER [dayline_app] FOR LOGIN [dayline_app];
IF IS_ROLEMEMBER('db_datareader','dayline_app') = 0 ALTER ROLE db_datareader ADD MEMBER [dayline_app];
IF IS_ROLEMEMBER('db_datawriter','dayline_app') = 0 ALTER ROLE db_datawriter ADD MEMBER [dayline_app];
GO
SQL
dc up -d --wait --wait-timeout 150 api
curl -fsS --max-time 10 "http://127.0.0.1:$APP_PORT/health"

umask 022
site=/etc/nginx/conf.d/dayline.conf
web=/var/www/dayline-acme
install -d -m 755 "$web" /etc/letsencrypt/renewal-hooks/deploy
apply_site() {
    local tmp
    tmp=$(mktemp -d)
    if [[ -f $site ]]; then cp "$site" "$tmp/old"; fi
    sed -e "s/@DOMAIN@/$domain/g" -e "s/@PORT@/$APP_PORT/g" "$@" > "$tmp/new"
    install -m 644 "$tmp/new" "$site"
    if ! nginx -t || ! systemctl reload nginx; then
        if [[ -f $tmp/old ]]; then cp "$tmp/old" "$site"; else rm -f "$site"; fi
        fail "Nginx 配置失败，已恢复原配置文件"
    fi
    rm -f "$tmp/new" "$tmp/old"
    rmdir "$tmp"
}
systemctl enable --now nginx
if [[ ! -f $site ]] || ! grep -Fq "server_name $domain;" "$site"; then
    apply_site deploy/nginx/http.conf
fi
certbot certonly --webroot -w "$web" --non-interactive --agree-tos \
    --email "$ACME_EMAIL" --cert-name "$domain" -d "$domain" --keep-until-expiring
printf '%s\n' '#!/bin/sh' 'nginx -t && systemctl reload nginx' > /etc/letsencrypt/renewal-hooks/deploy/dayline
chmod 755 /etc/letsencrypt/renewal-hooks/deploy/dayline
systemctl enable --now certbot.timer
apply_site deploy/nginx/http.conf deploy/nginx/https.conf
curl -fsS --retry 4 --retry-all-errors --max-time 10 --resolve "$domain:443:127.0.0.1" "https://$domain/health"
echo "部署完成 https://$domain"
