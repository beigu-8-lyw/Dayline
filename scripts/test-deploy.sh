#!/usr/bin/env bash
# Isolated regression test. No Docker daemon, root privileges or network required.
set -euo pipefail
cd "$(dirname "$0")/.."
sandbox=$(mktemp -d /tmp/dayline-test.XXXXXXXXXX)
[[ $sandbox == /tmp/dayline-test.?????????? && -d $sandbox && ! -L $sandbox ]] || exit 1
trap 'rm -rf -- "$sandbox"' EXIT
mkdir -p "$sandbox"/{scripts,etc/nginx/conf.d,etc/letsencrypt/renewal,run/lock}
cp -R deploy "$sandbox/"
for script in deploy https; do
    sed -e 's/$EUID/0/g' -e "s|/etc/|$sandbox/etc/|g;s|/var/|$sandbox/var/|g;s|/run/|$sandbox/run/|g" \
        "scripts/$script.sh" > "$sandbox/scripts/$script.sh"
done
cd "$sandbox"
export sandbox
flock() { :; }
docker() { echo "docker $*" >>trace; if [[ $* == *'exec -T'* ]]; then cat >/dev/null; fi; }
systemctl() { echo "systemctl $*" >>trace; [[ $* != *snap* ]]; }
nginx() { echo nginx >>trace; [[ ! -f bad ]]; }
curl() {
    local url=${!#}
    if [[ $url == *acme-challenge* ]]; then cat "$sandbox/var/www/dayline-acme/.well-known/acme-challenge/${url##*/}"; fi
}
certbot() {
    echo "certbot $*" >>trace
    if [[ $1 == --version ]]; then echo "certbot ${VERSION:-5.4.0}"; return; fi
    [[ ! -f reject ]] || return 1
    local dir="$sandbox/etc/letsencrypt/live/$DAYLINE_DOMAIN"
    mkdir -p "$dir"
    echo test > "$dir/fullchain.pem"
    echo test > "$dir/privkey.pem"
    touch "$sandbox/etc/letsencrypt/renewal/$DAYLINE_DOMAIN.conf"
}
install() {
    if [[ $1 == -d ]]; then shift 3; mkdir -p "$@"; else command install "$@"; fi
}
export -f flock docker nginx curl certbot systemctl install
run() { bash scripts/deploy.sh "$@"; }
run init
sed -i 's/^ACCEPT_EULA=.*/ACCEPT_EULA=Y/;s/^ACME_EMAIL=.*/ACME_EMAIL=test@example.org/' .env.server
site=etc/nginx/conf.d/dayline.conf
echo original > "$site"
run
run deploy
test "$(cat "$site")" = original
if grep -Eq '^(nginx|systemctl|certbot)' trace; then exit 1; fi
sed -i 's/^DAYLINE_DOMAIN=.*/DAYLINE_DOMAIN=203.0.113.8/' .env.server
if run nginx; then exit 1; fi
test "$(cat "$site")" = original
rm "$site"
run nginx
grep -q 'listen 80' "$site"
if VERSION=5.3.0 run cert; then exit 1; fi
run cert
grep -q -- '--ip-address 203.0.113.8 --preferred-profile shortlived' trace
run nginx
grep -q 'listen 443 ssl' "$site"
cp "$site" expected
run deploy
cmp "$site" expected
touch reject
if run cert; then exit 1; fi
cmp "$site" expected
rm reject
run cert
grep -q 'certbot renew .*203.0.113.8' trace
grep -q 'is-active --quiet certbot.timer' trace
test -f etc/letsencrypt/renewal-hooks/deploy/dayline
echo custom >> "$site"
touch bad
if run nginx; then exit 1; fi
grep -q custom "$site"
rm bad
sed -i 's/203.0.113.8/api.example.org/' .env.server
run cert
grep -q -- '-d api.example.org' trace
echo PASS
