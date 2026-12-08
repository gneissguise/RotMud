#!/usr/bin/env bash
# Carries a release to a server over ssh: package it, copy it, install or update it, and check it.
#
#   tools/release/deploy.sh --host vps.example.com
#   tools/release/deploy.sh --host vps --user deploy --sudo --action update
#   tools/release/deploy.sh --host vps --verify
#   tools/release/deploy.sh --host vps --action uninstall --purge --yes
#
# The remote work is the same install.sh, update.sh, and uninstall.sh a hand-run deployment uses, so
# there is one implementation of each. This script adds the parts a hand-run misses: the archive is
# verified on the far side before it is extracted, the action is chosen from what is already there,
# and the result is asserted rather than assumed.
#
# Host keys are accepted on first use and verified afterwards (StrictHostKeyChecking=accept-new).
# Verification is never disabled. BatchMode means a password cannot be typed, so use an ssh agent or
# --identity.
set -euo pipefail

root=$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")/../.." && pwd)

host=
user=root
service_user=rotmud
ssh_port=22
identity=
archive=
action=auto
use_sudo=0
dry_run=0
keep=0
purge=0
remove_user=0
assume_yes=0
do_verify=1
timeout=90
http_port=5000
prefix=/opt/rotmud

usage() {
    cat >&2 <<'EOF'
usage: tools/release/deploy.sh --host HOST [options]

Packages a release, copies it to HOST, installs or updates it, and verifies the result.

  --host HOST        server to deploy to (required)
  --user NAME        ssh account (default root)
  --port N           ssh port (default 22)
  --service-user N   system account the server runs as (default rotmud)
  --identity FILE    private key for ssh
  --sudo             run the remote install through sudo -n
  --archive FILE     deploy this tarball instead of packaging a new one
  --no-package       fail instead of packaging when --archive is absent
  --action NAME      auto (default), install, update, uninstall, or verify
  --verify           only run the checks against the host; change nothing
  --no-verify        skip the checks after an install or an update
  --purge            pass --purge to uninstall.sh
  --remove-user      pass --remove-user to uninstall.sh
  --http-port N      port the server listens on, for the health check (default 5000)
  --prefix DIR       remote install root (default /opt/rotmud)
  --timeout N        seconds to wait for /healthz (default 90)
  --keep             leave the copied tarball on the host
  --yes              do not ask before a destructive action
  --dry-run          print the remote commands and change nothing
  -h, --help         this text
EOF
}

say() {
    echo "deploy: $*"
}

die() {
    echo "deploy: $*" >&2
    exit 1
}

while (($#)); do
    case $1 in
        --host)
            host=${2:?--host needs a value}
            shift 2
            ;;
        --user)
            user=${2:?--user needs a value}
            shift 2
            ;;
        --port)
            ssh_port=${2:?--port needs a value}
            shift 2
            ;;
        --service-user)
            service_user=${2:?--service-user needs a value}
            shift 2
            ;;
        --identity)
            identity=${2:?--identity needs a value}
            shift 2
            ;;
        --sudo)
            use_sudo=1
            shift
            ;;
        --archive)
            archive=${2:?--archive needs a value}
            shift 2
            ;;
        --no-package)
            archive=${archive:?--no-package needs --archive}
            shift
            ;;
        --action)
            action=${2:?--action needs a value}
            shift 2
            ;;
        --verify)
            action=verify
            do_verify=1
            shift
            ;;
        --no-verify)
            do_verify=0
            shift
            ;;
        --purge)
            purge=1
            shift
            ;;
        --remove-user)
            remove_user=1
            shift
            ;;
        --http-port)
            http_port=${2:?--http-port needs a value}
            shift 2
            ;;
        --prefix)
            prefix=${2:?--prefix needs a value}
            shift 2
            ;;
        --timeout)
            timeout=${2:?--timeout needs a value}
            shift 2
            ;;
        --keep)
            keep=1
            shift
            ;;
        --yes)
            assume_yes=1
            shift
            ;;
        --dry-run)
            dry_run=1
            shift
            ;;
        --help | -h)
            usage
            exit 0
            ;;
        *)
            echo "deploy: unknown argument '$1'" >&2
            usage
            exit 2
            ;;
    esac
done

[[ -n $host ]] || {
    usage
    die "--host is required."
}
[[ $host != -* ]] || die "refusing a host that starts with '-': $host"
[[ $host =~ ^[A-Za-z0-9._:@-]+$ ]] || die "host '$host' does not look like a host name or address."
[[ $action =~ ^(auto|install|update|uninstall|verify)$ ]] || die "unknown action '$action'."
[[ $user =~ ^[A-Za-z0-9._-]+$ ]] || die "user '$user' does not look like an account name."
[[ $service_user =~ ^[A-Za-z0-9._-]+$ ]] || die "service user '$service_user' does not look like an account name."
[[ $prefix == /* ]] || die "--prefix must be an absolute path."
[[ $http_port =~ ^[0-9]+$ ]] || die "--http-port must be a number."
[[ $timeout =~ ^[0-9]+$ ]] || die "--timeout must be a number."

command -v ssh >/dev/null 2>&1 || die "ssh is not on PATH."
command -v scp >/dev/null 2>&1 || die "scp is not on PATH."

ssh_options=(
    -o BatchMode=yes
    -o StrictHostKeyChecking=accept-new
    -o ConnectTimeout=15
    -o ServerAliveInterval=15
    -p "$ssh_port"
)

scp_options=(
    -o BatchMode=yes
    -o StrictHostKeyChecking=accept-new
    -o ConnectTimeout=15
    -P "$ssh_port"
)

if [[ -n $identity ]]; then
    ssh_options+=(-i "$identity")
    scp_options+=(-i "$identity")
fi

# Runs a script on the far side, as the ssh user. The script arrives on stdin so nothing has to be
# quoted twice; every argument that varies is already validated above.
remote() {
    if ((dry_run)); then
        echo "would run over ssh ($user@$host:$ssh_port): ${1//$'\n'/; }" >&2
        return 0
    fi

    ssh "${ssh_options[@]}" "$user@$host" bash -s -- <<<"$1"
}

# The one script that needs root: install.sh, update.sh, and uninstall.sh all do.
remote_root() {
    local script=$1

    if ((use_sudo)); then
        if ((dry_run)); then
            echo "would run over ssh ($user@$host) with sudo: ${script//$'\n'/; }" >&2
            return 0
        fi

        ssh "${ssh_options[@]}" "$user@$host" sudo -n bash -s -- <<<"$script"
    else
        remote "$script"
    fi
}

copy() {
    if ((dry_run)); then
        echo "would copy $1 to $user@$host:$2" >&2
        return 0
    fi

    scp "${scp_options[@]}" -q "$1" "$user@$host:$2"
}

# 2. Ask the host what is there, so `auto` means the right thing.
say "connecting to $user@$host:$ssh_port"
remote "printf 'remote=%s\n' \"\$(uname -srm 2>/dev/null || echo unknown)\"; printf 'installed=%s\n' \"\$( [ -e '$prefix/RotMud.Server' ] && echo yes || echo no )\"" >/dev/null 2>&1 ||
    die "cannot reach $user@$host:$ssh_port. Check the host, the account, and the key."

if [[ $action == auto ]]; then
    if ((dry_run)); then
        action=install
        say "dry run: would choose install or update from $prefix/RotMud.Server"
    else
        if [[ $(ssh "${ssh_options[@]}" "$user@$host" "[ -e '$prefix/RotMud.Server' ] && echo yes || echo no") == yes ]]; then
            action=update
        else
            action=install
        fi
    fi
fi

say "action: $action"

if [[ $action == uninstall ]] && ((!assume_yes)) && ((!dry_run)); then
    read -r -p "deploy: uninstall from $host:$prefix? [y/N] " reply

    if [[ $reply != [yY] ]]; then
        say "cancelled."
        exit 0
    fi
fi

# 3. Verify the result, on the host that has to live with it.
verify_script=$(cat <<EOF
set -u
prefix=$prefix
service_user=$service_user
http_port=$http_port
failed=0

check() {
    local label=\$1
    shift

    if "\$@" >/dev/null 2>&1; then
        echo "deploy: PASS \$label"
    else
        echo "deploy: FAIL \$label" >&2
        failed=1
    fi
}

check "unit active" systemctl is-active --quiet rotmud
check "server writable by its account" runuser -u "\$service_user" -- test -w "\$prefix/content/data/rotmud.db"
check "content/data owned by \$service_user" test "\$(stat -c %U:%G "\$prefix/content/data")" = "\$service_user:\$service_user"
check "content/logs owned by \$service_user" test "\$(stat -c %U:%G "\$prefix/content/logs")" = "\$service_user:\$service_user"

body=\$(curl -fsS --max-time 5 "http://127.0.0.1:\$http_port/healthz" 2>/dev/null || true)
areas=\$(printf '%s' "\$body" | grep -o '"areas":[0-9]*' | cut -d: -f2)
rooms=\$(printf '%s' "\$body" | grep -o '"rooms":[0-9]*' | cut -d: -f2)
[ -n "\$areas" ] && [ "\$areas" -gt 0 ] && [ -n "\$rooms" ] && [ "\$rooms" -gt 0 ] &&
    echo "deploy: PASS /healthz areas=\$areas rooms=\$rooms" ||
    { echo "deploy: FAIL /healthz (no area count)" >&2; failed=1; }

[ "\$failed" -eq 0 ] || exit 1
EOF
)

if [[ $action == verify ]]; then
    say "verifying $prefix on $host"
    remote_root "$verify_script"
    exit 0
fi

# 4. Pick the archive. Verification above needs none, which is why this comes after it.
if [[ -z $archive ]]; then
    say "packaging a release"
    "$root/tools/release/package.sh" >/dev/null
    archive=$(ls -1t "$root"/artifacts/release/rotmud-*-linux-*.tar.gz | head -1)
fi

[[ -f $archive ]] || die "$archive does not exist."
archive=$(cd -- "$(dirname -- "$archive")" && pwd)/$(basename -- "$archive")
[[ -f $archive.sha256 ]] || die "$archive.sha256 is missing; package.sh writes it beside the archive."

name=$(basename -- "$archive" .tar.gz)
checksum=$(basename -- "$archive.sha256")

# Verify locally first: a mismatched name or a truncated file is a copy error, and finding it here
# costs nothing, while finding it after the transfer costs a round trip and a confusing message.
(
    cd -- "$(dirname -- "$archive")"
    sha256sum -c --status "$checksum"
) || die "$archive does not match $checksum."

say "archive: $archive"

# 5. Copy, verify the checksum, and extract under /tmp as the ssh user.
stamp=$(date +%Y%m%d%H%M%S)
remote_dir=/tmp/rotmud-deploy-$stamp

say "copying $name to $host:$remote_dir"
remote "mkdir -p '$remote_dir'"
copy "$archive" "$remote_dir/$name.tar.gz"
copy "$archive.sha256" "$remote_dir/$checksum"

remote "set -e
cd '$remote_dir'
sha256sum -c '$checksum'
tar -xzf '$name.tar.gz'
echo \"deploy: extracted to $remote_dir/$name\""

# 6. Run the matching script.
case $action in
    install)
        remote_root "set -e
cd '$remote_dir/$name'
./install.sh --port $http_port --prefix $prefix --user $service_user"
        ;;
    update)
        remote_root "set -e
cd '$remote_dir/$name'
./update.sh --prefix $prefix --user $service_user"
        ;;
    uninstall)
        extra=

        if ((purge)); then
            extra="$extra --purge"
        fi

        if ((remove_user)); then
            extra="$extra --remove-user"
        fi
        remote_root "set -e
cd '$remote_dir/$name'
./uninstall.sh --prefix $prefix --user $service_user $extra"
        ;;
esac

# 7. Wait for the server, then assert the state rather than the exit code.
if [[ $action != uninstall ]]; then
    say "waiting for /healthz on port $http_port"
    remote "set -e
for attempt in \$(seq 1 $timeout); do
    if curl -fsS --max-time 2 'http://127.0.0.1:$http_port/healthz' >/dev/null 2>&1; then
        echo 'deploy: /healthz is answering'
        exit 0
    fi
    sleep 1
done
echo 'deploy: /healthz did not answer' >&2
exit 1"

    if ((do_verify)); then
        say "verifying the result"
        remote_root "$verify_script"
    fi
fi

# 8. Clean up, unless the operator wants the tarball left for a later update.
if ((keep)); then
    say "left $remote_dir on the host"
else
    remote "rm -rf '$remote_dir'"
fi

say "$action complete on $host"
