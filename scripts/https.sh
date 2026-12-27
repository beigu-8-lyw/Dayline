#!/usr/bin/env bash
# Invoked by deploy.sh with its lock held and validated literal settings exported.
set -Eeuo pipefail
umask 022
fail() { echo "$*" >&2; exit 1; }
[[ $EUID == 0 ]] || fail "请使用 sudo bash scripts/deploy.sh nginx 或 cert"
unset MSSQL_SA_PASSWORD DAYLINE_DB_PASSWORD
host=${DAYLINE_DOMAIN:-}
site=/etc/nginx/conf.d/dayline.conf
web=/var/www/dayline-acme
live=/etc/letsencrypt/live/$host
profile=()
identifier=(-d "$host")
if [[ $host =~ ^[0-9]+\.[0-9]+\.[0-9]+\.[0-9]+$ ]]; then
    IFS=. read -ra octets <<< "$host"
    for part in "${octets[@]}"; do
        [[ $part =~ ^(0|[1-9][0-9]{0,2})$ && $part -le 255 ]] || fail "IPv4 地址无效"
    done
    profile=(--preferred-profile shortlived)
    identifier=(--ip-address "$host")
elif [[ ! $host =~ ^([a-z0-9]([a-z0-9-]{0,61}[a-z0-9])?\.)+[a-z]{2,63}$ || ${#host} -gt 253 ]]; then
    fail "DAYLINE_DOMAIN 请填写公网 IPv4 或小写域名，不带协议和端口"
fi

configure_nginx() {
    [[ $APP_PORT =~ ^[1-9][0-9]{3,4}$ && $APP_PORT -le 65535 ]] || fail "APP_PORT 无效"
    [[ ! -L $site ]] || fail "请先人工检查站点软链接 $site"
    local templates=(deploy/nginx/http.conf) backup=""
    if [[ -s $live/fullchain.pem && -s $live/privkey.pem ]]; then
        templates+=(deploy/nginx/https.conf)
    elif [[ -e $site ]]; then
        fail "未找到 $host 的完整证书，保留已有站点。请先检查地址和证书路径"
    fi
    install -d -m 755 "$web"
    tmp=$(mktemp "$site.tmp.XXXXXX")
    trap 'rm -f "$tmp"' EXIT
    sed -e "s/@DOMAIN@/$host/g" -e "s/@PORT@/$APP_PORT/g" "${templates[@]}" > "$tmp"
    chmod 644 "$tmp"
    if [[ -e $site ]]; then
        backup=$(mktemp "$site.bak.XXXXXX")
        cp -p "$site" "$backup"
        echo "旧配置已备份到 $backup"
    fi
    mv -f "$tmp" "$site"
    trap - EXIT
    if ! nginx -t || ! systemctl enable --now nginx || ! systemctl reload nginx ||
       { (( ${#templates[@]} == 2 )) && ! curl -fsS --retry 3 --retry-all-errors --max-time 10 --noproxy '*' \
            --connect-to "$host:443:127.0.0.1:443" "https://$host/health"; }; then
        if [[ -n $backup ]]; then cp -p "$backup" "$site"; else rm -f "$site"; fi
        nginx -t && systemctl reload nginx || true
        fail "Nginx 加载失败，已回退站点文件"
    fi
    if (( ${#templates[@]} == 1 )); then
        echo "已启用 HTTP 验证入口。请依次执行 cert、nginx。"
    else
        echo "HTTPS 已加载 https://$host"
    fi
}

configure_cert() {
    local version major minor timer
    version=$(certbot --version 2>&1)
    if (( ${#profile[@]} )); then
        [[ $version =~ ([0-9]+)\.([0-9]+) ]] || fail "无法确认 Certbot 版本"
        major=${BASH_REMATCH[1]}
        minor=${BASH_REMATCH[2]}
        (( major > 5 || (major == 5 && minor >= 4) )) || fail "IP 的 webroot 验证需要 Certbot 5.4+"
    fi
    install -d -m 755 "$web/.well-known/acme-challenge"
    probe=$(mktemp "$web/.well-known/acme-challenge/dayline-XXXXXXXX")
    trap 'rm -f "$probe"' EXIT
    printf '%s' "${probe##*/}" > "$probe"
    chmod 644 "$probe"
    [[ $(curl -fsS --max-time 8 --noproxy '*' -H "Host: $host" \
        "http://127.0.0.1/.well-known/acme-challenge/${probe##*/}") == "${probe##*/}" ]] ||
        fail "HTTP 验证目录不可访问，请先检查 Nginx 的 80 端口和 webroot"
    rm -f "$probe"
    trap - EXIT
    if [[ -e /etc/letsencrypt/renewal/$host.conf ]]; then
        # Certbot tests the new settings against staging before saving them.
        certbot reconfigure --non-interactive --cert-name "$host" --webroot -w "$web" "${profile[@]}"
        certbot renew --non-interactive --cert-name "$host"
    else
        [[ ! -e $live ]] || fail "证书目录已存在但缺少续期配置，请检查 certbot certificates"
        [[ ${ACME_EMAIL:-} == ?*@?*.?* ]] || fail "请填写 ACME_EMAIL"
        certbot certonly --non-interactive --agree-tos --email "$ACME_EMAIL" --webroot -w "$web" \
            --cert-name "$host" "${identifier[@]}" "${profile[@]}"
    fi
    [[ -s $live/fullchain.pem && -s $live/privkey.pem ]] || fail "未找到签发的证书"
    install -d -m 755 /etc/letsencrypt/renewal-hooks/deploy
    install -m 755 deploy/nginx/renew-hook.sh /etc/letsencrypt/renewal-hooks/deploy/dayline
    nginx -t && systemctl reload nginx || fail "无法加载证书，请检查 Nginx"
    for timer in snap.certbot.renew.timer certbot.timer; do
        if systemctl is-active --quiet "$timer" ||
            { systemctl cat "$timer" >/dev/null 2>&1 && systemctl enable --now "$timer" && systemctl is-active --quiet "$timer"; }; then
            echo "已启用自动续期 $timer。首次签发后请执行 nginx 加载 HTTPS。"
            return
        fi
    done
    fail "未检测到可用的 Certbot 定时器，请检查安装方式并启用自动续期"
}

case "${1:-}" in
    nginx) configure_nginx ;;
    cert) configure_cert ;;
    *) fail "请通过 scripts/deploy.sh nginx 或 cert 调用" ;;
esac
