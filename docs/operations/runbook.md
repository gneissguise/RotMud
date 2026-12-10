# Operations Runbook

**Status:** Operator guide. Covers the server as shipped: WebSocket endpoint,
game loop, SQLite persistence, OLC, the REPL, the browser client, and the
migration ledger. Checked against the port on 2026-12-08.

## 1. Build, publish, and run

### Build

`dotnet build` compiles the managed assemblies. It never runs the Native AOT compiler. By
default the output is a framework-dependent DLL that needs the .NET 11 runtime; `--self-contained`
copies that runtime beside the DLL, but the output is still managed:

| What | Command | Output |
| --- | --- | --- |
| Debug, whole solution | `dotnet build RotMud.slnx` | `src/RotMud.Server/bin/Debug/net11.0/RotMud.Server.dll` |
| Release, whole solution | `dotnet build RotMud.slnx -c Release` | `src/RotMud.Server/bin/Release/net11.0/RotMud.Server.dll` |
| One project | `dotnet build src/RotMud.Server/RotMud.Server.csproj` | that project's `bin/<configuration>/net11.0` |
| RID-specific managed build | `dotnet build src/RotMud.Server/RotMud.Server.csproj -c Release -r linux-x64` | `src/RotMud.Server/bin/Release/net11.0/linux-x64/RotMud.Server.dll` |
| Self-contained managed build | the RID command plus `--self-contained true` | the same DLL and apphost plus the .NET runtime; no AOT |

The SDK refuses to build a solution with a RuntimeIdentifier (`NETSDK1134`), so a RID-specific
build names the project. Each server build also writes the platform apphost beside the DLL in
the same output directory, so a RID build puts it under `bin/<configuration>/net11.0/<rid>/`.

### Publish

`dotnet publish` produces the deployable output. The project sets `PublishAot`, so the default
is a self-contained native executable with no `RotMud.Server.dll` in the directory:

| Shape | Command | Output and target |
| --- | --- | --- |
| Native AOT, self-contained (default) | `dotnet publish src/RotMud.Server/RotMud.Server.csproj -c Release -r linux-x64 -o ./publish` | `publish/RotMud.Server`; the target needs no runtime |
| Native AOT for the build host | the same command without `-r` | a native executable for the host RID |
| Framework-dependent DLL | `dotnet publish src/RotMud.Server/RotMud.Server.csproj -c Release -p:PublishAot=false -p:EnableRequestDelegateGenerator=true -o ./publish-fd` | `publish-fd/RotMud.Server.dll`; the target needs the .NET 11 runtime |
| Self-contained runtime bundle, not AOT | the DLL command plus `-r linux-x64 -p:SelfContained=true -o ./publish-sc` | an apphost plus the .NET runtime; no install needed on the target |
| Self-contained single file, not AOT | the bundle command plus `-p:PublishSingleFile=true -o ./publish-single` | one `RotMud.Server` executable beside the native SQLite library and `content/` |

The non-AOT shapes set `EnableRequestDelegateGenerator=true`, because the generator that makes
the endpoint mappings AOT-safe runs by default only for an AOT publish. With `PublishAot=false`
and the trim and AOT analyzers still on, the direct `MapGet` and `MapPost` delegates report
`IL2026` and `IL3050`, which the repository treats as errors.

Build on the platform you deploy to and name its RID (`linux-arm64`, or `win-x64` on Windows),
because Native AOT does not cross compile between operating systems, and build on the oldest
glibc you must support. The AOT publish takes about 90 seconds, needs `clang` and a linker on
the build host, and must report zero `IL2xxx` and `IL3xxx` warnings. `RotMud.Server.dbg` and
the `.pdb` files are debug information, `libe_sqlite3.so` is loaded beside the executable, and
the browser client is read from `content/wwwroot`. The pipeline target is `net11.0` and `global.json` pins
SDK 11.0.100.

A publish written outside this repository has no `RotMud.slnx` above it, so every relative setting
resolves inside that directory. It ships the complete shipped tree under `content/`: the corpus, the
help files, the schema scripts, and the browser client. It does not ship `content/data/` or
`content/logs/`, because both are runtime state, created beside the executable when the process
needs them. Start the executable from the publish directory, or set `RotMud:AreasDirectory`,
`RotMud:AreasListPath`, `RotMud:LicensingHelpPath`, `RotMud:ExtraHelpPath`,
`RotMud:MigrationsDirectory`, and `RotMud:DatabasePath` to absolute paths. Only `content/data/`,
where the database lives, is written.

### Verify the bundle

A bundle booted from inside this repository proves nothing. The host resolves every relative path
against the directory holding `RotMud.slnx`, so a publish beside the checkout reads the checkout's
own `content/` and hides a file the release forgot. Only a bundle that boots where no `RotMud.slnx`
and no `rot14-src/` sit above it shows what the archive carries.

```bash
tools/verify-deploy.sh                  # package in the Debian image, then verify the archive
tools/verify-deploy.sh --native         # the same with a host build, on a machine without docker
tools/verify-deploy.sh --archive artifacts/release/rotmud-0.1.0-linux-x64.tar.gz
tools/verify-deploy.sh --bundle /tmp/rotmud-0.1.0-linux-x64 --keep
```

The script packages with `tools/release/package.sh`, so the shape it checks is the shape a release
has. It verifies the checksum, unpacks the archive into a temporary directory, and refuses a
directory inside the repository or one carrying `rot14-src/`. It then asserts:

- the bundle holds every file below, and no `content/data`, `content/logs`,
  `appsettings.Development.json`, `.dbg`, or `.pdb`;
- `/healthz` answers `status: ok` with the whole corpus, 62 areas and 4,072 rooms by default, and
  the area count equals the entries `area.lst` lists (`--areas` and `--rooms` for a deliberate
  corpus change);
- the database appears at `content/data/rotmud.db` inside the bundle, and the boot log names the
  bundle as its content root, so nothing was read from a checkout;
- `/` serves the browser client;
- SIGTERM exits zero and leaves no `rotmud.db-wal` or `rotmud.db-shm`.

A graceful stop is the point of the last assertion: the drain folds the WAL, and a force kill
leaves both partners behind. `--keep` leaves the unpacked bundle and its `server.log` so a failure
can be read, and `--port`, `--timeout`, and `--stop-timeout` cover a busy host. `--bundle` expects a
fresh extraction, because a bundle that has booted holds `content/data` and the script refuses that
state.

The bundle needs exactly this, and `tools/verify-deploy.sh` is the authority:

| Path | Why |
| --- | --- |
| `RotMud.Server` | the native executable |
| `libe_sqlite3.so` | the SQLite library, loaded beside the executable |
| `appsettings.json` | every relative setting resolves from it |
| `content/area/area.lst` and the 62 files it lists, `olc.hlp` included | the corpus |
| `content/licensing.are`, `content/game-help.are` | the licence help and the extra topics |
| `content/migrations/*/up.sql` | the schema the boot applies before it reads the world |
| `content/wwwroot/index.html`, `style.css`, `terminal.js`, `vendor/xterm/` | the browser client |
| `install.sh`, `update.sh`, `uninstall.sh`, `rotmud-db.sh` | install, update, remove, and backup |
| `LICENSE`, `THIRD-PARTY-NOTICES.md` | the licences the distribution must carry |

A run exits zero on a clean tree, and it fails when a shipped file is missing. `content/area/olc.hlp`
is the easiest export mistake because it sits last in `area.lst` and C code never names it.

### Run

| Route | Command | Binds |
| --- | --- | --- |
| From source, `http` profile | `dotnet run --project src/RotMud.Server/RotMud.Server.csproj` | `http://localhost:5286`, Development |
| From source, `https` profile | `dotnet run --project src/RotMud.Server/RotMud.Server.csproj --launch-profile https` | `https://localhost:7029` and `http://localhost:5286` |
| From source, no profile | `dotnet run --project src/RotMud.Server/RotMud.Server.csproj --no-launch-profile` | `http://localhost:5000` |
| From source, Release | `dotnet run -c Release --project src/RotMud.Server/RotMud.Server.csproj` | the same profile rules |
| From source, chosen address | `ASPNETCORE_URLS=http://0.0.0.0:5000 dotnet run --project src/RotMud.Server/RotMud.Server.csproj --no-launch-profile` | the variable's address or interface |
| Built DLL | `cd src/RotMud.Server` then `dotnet bin/Release/net11.0/RotMud.Server.dll` | `http://localhost:5000` unless configured |
| Built apphost | `cd src/RotMud.Server` then `./bin/Release/net11.0/RotMud.Server` | the same as the DLL |
| Published executable | `cd publish` then `./RotMud.Server` | `http://localhost:5000` unless configured |
| Host argument | `./RotMud.Server --urls http://127.0.0.1:5000` | the argument, which wins over the environment |
| Tool verb | `./RotMud.Server --headless` or `./RotMud.Server --migrate status` | no listener; the verb runs and exits |
| VS Code task | `rotmud: run` | Development on `http://localhost:5000` |
| VS Code debugger | F5, `RotMud: Server (open browser)` | the Debug build, opening the URL from the boot line |

`dotnet run` uses the `http` launch profile from
`src/RotMud.Server/Properties/launchSettings.json`: Development, and
`http://localhost:5286`. The `https` profile adds `https://localhost:7029`;
`--no-launch-profile` falls back to Kestrel's `http://localhost:5000`, and
`ASPNETCORE_URLS` overrides either. The built and published forms ignore the profile file and
read `ASPNETCORE_URLS` or `--urls` only. Every form forwards the tool verbs that run before
Kestrel starts, for example `dotnet run --project src/RotMud.Server/RotMud.Server.csproj --
--migrate status` or `-- --headless`.

A built binary runs from the project directory, which is the content root:

```bash
dotnet build RotMud.slnx -c Release
cd src/RotMud.Server
ASPNETCORE_URLS=http://0.0.0.0:5000 dotnet bin/Release/net11.0/RotMud.Server.dll
```

Release build for deployment:

```bash
tools/release/package.sh                 # builds in the pinned Debian container, writes a tarball
tools/release/deploy.sh --host vps       # copies, installs or updates, and verifies over ssh
```

`tools/release/package.sh` is the release path, not `dotnet publish` directly: the publish runs inside
`tools/release/build.Dockerfile`, so the executable links a fixed glibc (the archive needs
`GLIBC_2.34`) instead of whichever libc the build host happens to ship. `--native` keeps the plain
host publish for a quick check, and then the floor is the host's and only a host that new can run the
archive. A host with docker and no systemd runs the same archive through `tools/rotmud-stack.sh up`.

To run a build by hand:

```bash
dotnet publish src/RotMud.Server/RotMud.Server.csproj -c Release -r linux-x64 -o ./publish
cd publish
ASPNETCORE_URLS=http://0.0.0.0:5000 ./RotMud.Server
```

In VS Code, `rotmud: run` starts Development on `http://localhost:5000` without a
launch profile, and `RotMud: Server (open browser)` (F5) runs the Debug build and
opens the URL from the boot line.

### Start and stop a local run

`tools/rotmud.sh` is the checkout convenience: no unit and no container. Production uses the
systemd unit `install.sh` writes (section 1) or `tools/rotmud-stack.sh`.

```bash
tools/rotmud.sh up                     # start the built or published binary, wait for /healthz
tools/rotmud.sh up --port 5988 --db /tmp/scratch.db
tools/rotmud.sh status                 # pid, /healthz, and the log path
tools/rotmud.sh logs                   # follow the console log; add --no-follow for a tail
tools/rotmud.sh down                   # SIGTERM, wait, report the WAL
tools/rotmud.sh restart
```

`up` takes the first executable it finds: `./RotMud.Server` in the tree root, `./publish/RotMud.Server`,
the Release build, the Debug build, then `/opt/rotmud/RotMud.Server`; `--binary` overrides all of
them. It writes `content/data/rotmud.pid`, appends the console to `content/logs/rotmud.out` with a
dated run marker, and refuses while the pid file names a live server or a live process that is not
this server, so a recycled pid cannot make it start a second copy over a running one. The settings
come from the tree, `--db` adds `RotMud__DatabasePath`, and `ASPNETCORE_URLS` is
`http://127.0.0.1:<port>`. A pid file whose process is gone is removed and reported.

`down` sends SIGTERM and waits 35 seconds, which is the host shutdown window plus a margin. If the
process is still there it prints that it is escalating and then sends SIGKILL, and either way it
reports any `-wal` or `-shm` partner that survived. Only the graceful path drains the save queue and
folds the WAL, so a SIGKILL in the output is a fault, not a normal stop, and `down` then exits
nonzero. The database path for that report is read from the running process's own environment when
`--db` is not repeated. `--stop-timeout` changes the wait. `down` on a stopped server reports that
and exits zero; `status` exits 3 when nothing is running so a script can branch on it.

## 2. Ports and endpoints

| Port | Endpoint | Status |
| --- | --- | --- |
| 5000 by default, 5286 on the launch profiles | Kestrel HTTP root `/` | Serves the browser client from `content/wwwroot` |
| The same port as the root | WebSocket `/ws` | Live |
| The same port as the root | Prometheus `/metrics` | Enabled by default; counters and gauges only |
| The same port as the root | `/test/state`, `/test/reset`, `/test/seed/rng` | Development, loopback, and bearer token only; disabled by default |
| 4040 by default | Admin REPL, loopback only | Optional in-process listener over the live world; off unless enabled with a token |

The launch profile changes the port, not the endpoints. Kestrel uses the default
URL when `ASPNETCORE_URLS` is unset and no profile applies. Set it explicitly in
containers:

```bash
ASPNETCORE_URLS=http://0.0.0.0:5000
```

Never expose the REPL port. The listener binds `127.0.0.1`, requires a shared token, and admits
only an immortal who is in play, but a reachable evaluator is still operator control of the
world, so keep it local. The listener does not start unless `RotMud__Repl__Enabled=true` and a
non-empty `RotMud__Repl__Token` are both set.

### Ways to connect

| Client | Command | Notes |
| --- | --- | --- |
| Browser | `http://localhost:5286/` | The xterm.js client, which opens `/ws` on the page's own origin |
| `websocat` | `websocat --text --no-line ws://127.0.0.1:5286/ws` | Text frames are player input. `--no-line` keeps the server's `\r\n` breaks; without it websocat's line mode turns them into spaces |
| `websocat` with control frames | `websocat --text --no-line --binary-prefix='@BIN@' ws://127.0.0.1:5286/ws` | The prefix marks incoming binary frames, and a line beginning with it leaves as one |
| Any WebSocket client | Open `/ws` and send text frames | `client.hello` is optional; the server sends `server.hello` on upgrade |
| Admin REPL | `printf 'HELLO <token>\nEVAL <base64-name> <base64-code>\nQUIT\n' \| nc 127.0.0.1 4040` | Enabled by `RotMud__Repl__Enabled=true` and a token; evaluates the live world |
| Health | `curl http://localhost:5286/healthz` | JSON with `status`, `areas`, `rooms`, `characters`, and `connections` |
| Original C engine | `telnet 127.0.0.1 4001` | The comparison stack, not the port |

### Behind a reverse proxy (nginx)

The server speaks plain HTTP on `127.0.0.1:5000`; the proxy terminates TLS, upgrades `/ws`, and
forwards the health and metrics routes. nginx is the tested front end, and any proxy that forwards
the WebSocket upgrade works the same way.

Two rules decide whether the server can see the player:

- The proxy must connect from loopback. `X-Forwarded-For` and `X-Forwarded-Proto` are read only when
  the TCP peer is `127.0.0.1` or `::1`, so a header sent straight to a public listener cannot move
  the address a ban is matched against.
- The proxy must forward one address, not a chain. The server reads one hop, so `$remote_addr` after
  the real IP rewrite is the value to send.

#### Local nginx (same host, recommended)

```nginx
map $http_upgrade $connection_upgrade {
    default upgrade;
    ''      close;
}

server {
    listen 80;
    listen [::]:80;
    server_name mud.example.com;
    return 301 https://$host$request_uri;
}

server {
    listen 443 ssl;
    listen [::]:443 ssl;
    http2 on;                 # nginx < 1.25.4: use `listen 443 ssl http2;` and drop this line
    server_name mud.example.com;

    ssl_certificate     /etc/ssl/example/fullchain.pem;
    ssl_certificate_key /etc/ssl/example/key.pem;
    ssl_protocols       TLSv1.2 TLSv1.3;

    # Keep the scrape off the public internet.
    location = /metrics {
        allow 127.0.0.1;
        deny all;
        proxy_pass http://127.0.0.1:5000;
        proxy_http_version 1.1;
        proxy_set_header Host $host;
        proxy_set_header X-Real-IP $remote_addr;
        proxy_set_header X-Forwarded-For $remote_addr;
        proxy_set_header X-Forwarded-Proto $scheme;
    }

    location / {
        proxy_pass http://127.0.0.1:5000;
        proxy_http_version 1.1;

        proxy_set_header Upgrade $http_upgrade;
        proxy_set_header Connection $connection_upgrade;

        proxy_set_header Host $host;
        proxy_set_header X-Real-IP $remote_addr;
        proxy_set_header X-Forwarded-For $remote_addr;
        proxy_set_header X-Forwarded-Proto $scheme;

        proxy_read_timeout 3600s;
        proxy_send_timeout 3600s;
    }
}
```

`proxy_read_timeout` matters for a client that idles at the name prompt; the server pings every 30
seconds, so a shorter timeout also works. The second `listen` pair is optional on a host without
IPv6. The `map` block belongs in the `http` context, which a file in `sites-enabled` already is.
Without a CDN this block is complete. Behind Cloudflare, add the real IP include below first,
otherwise `$remote_addr` is the edge address and that is what the server records.

#### Allowed origins

The upgrade checks the browser's `Origin` header. With an empty allowlist only the page's own origin
is accepted; a non-browser client that sends no `Origin` header is always accepted, so probes and
`websocat` still connect. A non-empty list replaces that fallback, so every origin a browser uses has
to be named, including a local development port.

Set them in the service environment (`/etc/rotmud/rotmud.env`), a local `.env`, or a container's
environment:

```bash
# the public origin, then each local origin a browser run uses
RotMud__Web__AllowedOrigins__0=https://mud.example.com
RotMud__Web__AllowedOrigins__1=http://localhost:5286
RotMud__Web__AllowedOrigins__2=https://localhost:7029
```

The same list in `appsettings.json`:

```json
{
  "RotMud": {
    "Web": {
      "AllowedOrigins": [ "https://mud.example.com" ]
    }
  }
}
```

The comparison is exact and case-insensitive: include the scheme, include the port when it is not
the default, and add no trailing slash. A rejection closes the socket with code `4003`, so a browser
console that reports `4003` means the page's origin is missing from the list.

Behind a trusted local proxy the forwarded scheme is `https`, so the page's own origin also passes
the fallback rule. The allowlist stays the explicit boundary, and it is the only control when the
proxy does not forward the scheme.

#### Real client IP

Two rewrites are needed when a CDN sits in front: the CDN address becomes the player's address at
nginx, and nginx forwards that one address to the server.

**Cloudflare in front of nginx.** A proxied request reaches nginx from a Cloudflare edge, so
`$remote_addr` is the edge until nginx is told to trust the edge and read `CF-Connecting-IP`:

```bash
{
  curl -fsS https://www.cloudflare.com/ips-v4
  curl -fsS https://www.cloudflare.com/ips-v6
} | sed '/^[[:space:]]*$/d; s/^/set_real_ip_from /; s/$/;/' \
  | sudo tee /etc/nginx/conf.d/cloudflare-real-ip.conf
echo 'real_ip_header CF-Connecting-IP;' | sudo tee -a /etc/nginx/conf.d/cloudflare-real-ip.conf
sudo nginx -t && sudo systemctl reload nginx
```

Re-run the same commands when Cloudflare changes its ranges. `set_real_ip_from` trusts only those
peers, so a client that reaches the origin directly cannot spoof `CF-Connecting-IP`. The access log
then shows the player in `$remote_addr`, and `$realip_remote_addr` keeps the edge address.

**nginx as the only proxy.** Without a CDN, `$remote_addr` is already the player, so no real IP
configuration is needed, and the `X-Forwarded-For $remote_addr` line above carries it to the server.

**Verify.** The nginx log and the server log should name the same address:

```bash
curl -sS -o /dev/null -w '%{http_code}\n' https://mud.example.com/healthz
sudo tail -n 3 /var/log/nginx/access.log
sudo journalctl -u rotmud -n 20 | grep 'opened from'
```

In game, an immortal of level 102 or higher sees each live connection as `name@address` with
`sockets`, and the wiznet arrival line carries the same address.

#### Remote nginx (separate host)

A proxy on another machine reaches the server from that machine's address, not loopback, so the
server ignores its forwarded headers and records the proxy's own address. Keep the last hop on
loopback with a tunnel:

```bash
# on the proxy host, as the account that owns the key
ssh -N -L 127.0.0.1:5000:127.0.0.1:5000 root@origin.example.com
```

Point the site at `proxy_pass http://127.0.0.1:5000;` and keep the same headers. The origin's sshd
opens the upstream connection from `127.0.0.1`, so the server trusts the headers, and the tunnel
carries them unchanged. Run the tunnel as a systemd unit so it survives a reboot.

A private network without that loopback hop is not supported for client addresses today: the
session records the proxy address. The container stack has the same limitation, because the process
is reached from the Docker bridge rather than loopback. A deployment that needs per-player addresses
runs the systemd install with nginx on the same host.

#### Restrict the origin to Cloudflare

Cloudflare protects the host only while the origin is not reachable around it. Scan the host's own
address and the same ports answer, so a client that knows the address can skip the proxy entirely.
An nftables table that accepts ports 80 and 443 only from Cloudflare's ranges closes that path and
leaves SSH, the loopback listener, and everything else alone.

Debian 13 ships `nft` and no `ufw` or `iptables`. The host may also run fail2ban, which owns its own
`inet f2b-table`. The rules below add a second table with a policy of `accept` instead of flushing
the ruleset, so the sshd jail and any other rule keep working. Never begin with `nft flush ruleset`
on a host you are logged into over SSH.

```bash
sudo tee /usr/local/sbin/cloudflare-firewall >/dev/null <<'SCRIPT'
#!/usr/bin/env bash
set -euo pipefail

tmp=$(mktemp)
trap 'rm -f "$tmp"' EXIT

python3 - "$tmp" <<'PY'
import ipaddress
import sys
import urllib.request

v4 = []
v6 = []
for url, bucket in (
    ("https://www.cloudflare.com/ips-v4", v4),
    ("https://www.cloudflare.com/ips-v6", v6),
):
    request = urllib.request.Request(
        url, headers={"User-Agent": "Mozilla/5.0 (compatible; rotmud-firewall/1)"})
    for token in urllib.request.urlopen(request, timeout=20).read().decode().split():
        bucket.append(str(ipaddress.ip_network(token, strict=False)))

def emit(name, kind, values):
    print(f"    set {name} {{")
    print(f"        type {kind}")
    print("        flags interval")
    print("        elements = { " + ", ".join(values) + " }")
    print("    }")

print("table inet origin_filter {")
emit("cloudflare_v4", "ipv4_addr", v4)
emit("cloudflare_v6", "ipv6_addr", v6)
print("""    chain input {
        type filter hook input priority filter; policy accept;
        iif lo accept
        tcp dport { 80, 443 } ip saddr @cloudflare_v4 accept
        tcp dport { 80, 443 } ip6 saddr @cloudflare_v6 accept
        tcp dport { 80, 443 } drop
    }
}""")
PY

nft -c -f "$tmp"

if nft list table inet origin_filter >/dev/null 2>&1; then
    nft delete table inet origin_filter
fi

nft -f "$tmp"
SCRIPT
sudo chmod 0755 /usr/local/sbin/cloudflare-firewall
sudo /usr/local/sbin/cloudflare-firewall
```

The script fetches the same two lists the proxy uses, checks the ruleset with `nft -c` before touching
anything, replaces only its own table, and leaves `f2b-table` alone. Confirm the result:

```bash
sudo nft list table inet origin_filter
sudo nft list table inet f2b-table            # the sshd jail is still there
curl -sS -o /dev/null -w '%{http_code}\n' https://mud.example.com/healthz        # 200
curl -sS --max-time 5 -o /dev/null -w '%{http_code}\n' https://203.0.113.10/healthz  # no answer
```

The direct request hangs or refuses, which is the point: only Cloudflare reaches 80 and 443. SSH keeps
working because the table's policy is `accept`. The table lives in the running kernel until it is
removed or the host reboots, so load it at boot as well:

```bash
sudo tee /etc/systemd/system/cloudflare-firewall.service >/dev/null <<'UNIT'
[Unit]
Description=Restrict ports 80 and 443 to Cloudflare
After=network-online.target
Wants=network-online.target
Before=nginx.service

[Service]
Type=oneshot
RemainAfterExit=yes
ExecStart=/usr/local/sbin/cloudflare-firewall

[Install]
WantedBy=multi-user.target
UNIT
sudo systemctl daemon-reload
sudo systemctl enable cloudflare-firewall.service
```

To undo it, delete the table and disable the unit:

```bash
sudo nft delete table inet origin_filter
sudo systemctl disable --now cloudflare-firewall.service
```

The firewall is the coarse control. It stops traffic that did not arrive through a Cloudflare
address; it does not prove the request came from the edge, because the address is all it checks.
Authenticated Origin Pulls adds that proof.

#### Authenticated Origin Pulls (optional)

Cloudflare can present a client certificate on every request to the origin, and nginx can refuse any
connection without one. A request from inside a Cloudflare range then has to hold a certificate
Cloudflare issued for origin pulls as well. This complements the firewall; neither replaces the
other.

1. In the Cloudflare dashboard, open **SSL/TLS -> Origin Server** and turn **Authenticated Origin
   Pulls** on. Do this **before** the nginx step, so the edge starts presenting the certificate while
   nginx still ignores it. The reverse order leaves a window where every request is refused.
2. Download the CA that nginx verifies against, and read it back:

```bash
sudo install -d -m 0755 /etc/nginx/ssl
sudo curl -fsS -o /etc/nginx/ssl/cloudflare-origin-pull-ca.pem \
  https://developers.cloudflare.com/ssl/static/authenticated_origin_pull_ca.pem
sudo chmod 0644 /etc/nginx/ssl/cloudflare-origin-pull-ca.pem
openssl x509 -in /etc/nginx/ssl/cloudflare-origin-pull-ca.pem -noout -subject
# subject=C=US, O=CloudFlare, Inc., OU=Origin Pull, ... CN=origin-pull.cloudflare.net
```

3. Require the certificate in the `443` server block, beside the other `ssl_*` lines:

```nginx
ssl_client_certificate /etc/nginx/ssl/cloudflare-origin-pull-ca.pem;
ssl_verify_client on;
```

```bash
sudo nginx -t && sudo systemctl reload nginx
```

Verify both directions:

```bash
curl -sS -o /dev/null -w '%{http_code}\n' https://mud.example.com/healthz   # 200
curl -sk -o /dev/null -w '%{http_code}\n' https://203.0.113.10/healthz      # 400, no client certificate
```

The direct request is refused at the TLS layer even from an allowed address. A probe that needs the
public name keeps working through Cloudflare; a local check should use
`http://127.0.0.1:5000/healthz`, which does not pass through nginx.

To undo, remove the two `ssl_client_*` lines and reload nginx, then turn the dashboard setting off.
The per-hostname variant, where Cloudflare presents a certificate you upload instead of the shared
Origin Pull CA, has the same nginx shape with your own CA file, and the order stays dashboard first,
nginx second.

#### Refresh the trusted ranges

Cloudflare changes its ranges occasionally. The include that makes `CF-Connecting-IP` trustworthy and
the firewall sets that admit the edge are correct only while they match the published lists, so
refresh them on a schedule rather than by memory.

`/usr/local/sbin/cloudflare-real-ip` from the real client IP section rewrites
`/etc/nginx/conf.d/cloudflare-real-ip.conf`, validates the configuration, and reloads nginx. Run it
weekly from a timer:

```bash
sudo tee /etc/systemd/system/cloudflare-real-ip.service >/dev/null <<'UNIT'
[Unit]
Description=Refresh the Cloudflare trusted proxy ranges
Documentation=https://www.cloudflare.com/ips/
After=network-online.target nginx.service
Wants=network-online.target

[Service]
Type=oneshot
ExecStart=/usr/local/sbin/cloudflare-real-ip
UNIT

sudo tee /etc/systemd/system/cloudflare-real-ip.timer >/dev/null <<'UNIT'
[Unit]
Description=Weekly refresh of the Cloudflare trusted proxy ranges

[Timer]
OnCalendar=weekly
Persistent=true
RandomizedDelaySec=1h

[Install]
WantedBy=timers.target
UNIT

sudo systemctl daemon-reload
sudo systemctl enable --now cloudflare-real-ip.timer
```

`Persistent=true` runs a missed pass after a reboot, and the random delay avoids a fixed minute. Run
it once by hand and confirm the schedule:

```bash
sudo systemctl start cloudflare-real-ip.service
sudo systemctl show -p Result -p ExecMainStatus --value cloudflare-real-ip.service   # success, 0
sudo systemctl list-timers cloudflare-real-ip.timer --no-pager
sudo journalctl -u cloudflare-real-ip -n 20 --no-pager
```

If the firewall is in use, refresh it the same way from a second timer, or add a second
`ExecStart=/usr/local/sbin/cloudflare-firewall` to the service. Cron is an alternative:

```bash
echo '17 3 * * 1 root /usr/local/sbin/cloudflare-real-ip' | sudo tee /etc/cron.d/cloudflare-real-ip
```

The script exits nonzero when the fetch or `nginx -t` fails, so a bad run appears in
`systemctl show` and the journal rather than passing silently.

## 3. Configuration

Settings come from `ASPNETCORE_*` environment variables, command-line
arguments, and `appsettings.json`, in that precedence order. The application
settings are:

| Key | Default | Purpose |
| --- | --- | --- |
| `RotMud:AreasEnabled` | `true` | Load the area corpus at boot |
| `RotMud:AreasListPath` | `content/area/area.lst` | Area load order |
| `RotMud:AreasDirectory` | `content/area` | Area file directory the loader reads |
| `RotMud:StartRoomVnum` | `3001` | Room a transient character joins in for `AllowAnyLogin` |
| `RotMud:AllowAnyLogin` | `false` | Accept any login with a transient character; when off, logins use Argon2id and the character store |
| `RotMud:DefaultPassword` | empty | Bootstrap password accepted only by a character whose stored hash is empty; the login is told to set its own, and a boot warning fires while it is set |
| `RotMud:ReuseDevelopmentCharacters` | `false` | With `AllowAnyLogin` in Development, take the existing-character login path so k6 skips creation and Argon2id; never enable in a deployment |
| `RotMud:MetricsEnabled` | `true` | Map `GET /metrics`; the endpoint exposes counters and gauges only |
| `RotMud:TestControl:Enabled` | `false` | Map the `/test` control routes; also requires Development, loopback, and the token |
| `RotMud:TestControl:Token` | empty | Bearer token the `/test` routes require; an empty token refuses every request |
| `RotMud:DatabasePath` | `content/data/rotmud.db` | SQLite file holding character documents; the only path the process writes |
| `RotMud:MigrationsDirectory` | `content/migrations` | Ordered schema scripts, read once at boot and never written |
| `RotMud:BoardsDirectory` | `content/data/boards` | Legacy board and roster files, read once as an import when the tables are empty and never written |
| `RotMud:Scripting:Mode` | `Disabled` | `Disabled` or `InProcess` (live world, pulse loop) for the in-game `eval` |
| `RotMud:Repl:Enabled` | `false` | Start the loopback admin REPL |
| `RotMud:Repl:Port` | `4040` | Loopback port for the admin REPL; zero asks the OS for an ephemeral port |
| `RotMud:Repl:Token` | empty | Shared token the REPL requires; enabling the REPL without one leaves it unbound |
| `RotMud:Repl:Timeout` | `00:00:05` | How long one submission may wait for the pulse loop |
| `RotMud:Repl:MaxRequestChars` | `65536` | Largest request line the REPL accepts |
| `RotMud:Web:AllowedOrigins` | empty | WebSocket origin allowlist; empty means same-origin only |
| `Logging:File:Enabled` | `false` | Write the log to a file as well as the console; off so a default deployment writes only its database |
| `Logging:File:Path` | `content/logs/rotmud.log` | Log file, relative to the repository root (the application directory in a bundle) unless it is rooted |
| `Logging:File:Level` | `Information` | Floor for the file sink; category rules under `Logging:LogLevel` still apply |

`RotMud:AreasEnabled` loads the corpus. The shipped corpus is `content/area`, a committed copy of
the files `rot14-src/area/area.lst` names plus `music.txt`. `tools/export-content.sh` produced it
and restores it; `tools/export-content.sh --check` reports drift against the reference tree without
writing. Editing `content/area` is how an operator adds or changes areas, and a running server
never reads `rot14-src/`.

`RotMud:AllowAnyLogin` is off in every environment, Development included, so a local login
reads the same character store a deployment does. Set it explicitly (`RotMud__AllowAnyLogin=true`)
for a transport session that should not need credentials; the character it builds is transient and
is never written.

`RotMud:DefaultPassword` (`RotMud__DefaultPassword` in `.env`) is the bootstrap for an account
whose row has no hash, which is how the seeded characters start. It is hashed once at startup,
checked only when the stored hash is empty, and never logged. The session that uses it is told to
run `password` immediately, and the boot logs a warning for as long as the key is set. Clear it
once the accounts have owners: it is not a shared deployment login.

Autosave is fixed to `PULSE_TICK` (240 pulses, 60 s): `AutosaveHandler` snapshots
every live player on the tick and the save worker writes them. `save` and `quit`
remain the immediate triggers; there is no configurable interval yet.

The evaluator is part of the one native binary and has two surfaces. The in-game `eval`
command uses `RotMud__Scripting__Mode=InProcess` and evaluates against the live world on the
pulse loop. The loopback admin REPL is a second surface over the same world:

```bash
RotMud__Repl__Enabled=true \
RotMud__Repl__Token=change-me \
RotMud__Repl__Port=4040 \
RotMud.Server --urls http://127.0.0.1:5000
```

The REPL binds `127.0.0.1` only, compares the token in constant time, and refuses a submission
that names a missing or mortal operator. Each `EVAL` frame carries the operator name and the code
as base64; the operator must be an immortal who is in play, and becomes `Self`. Every submission
is queued on the pulse loop, so the listener never mutates the world from its connection thread.
There is no separate scripting process, no command-line verb, and no local console login.

The name `admin` remains reserved in the game so a stored character cannot take
it. The main app does not read `ADMIN_PASS` and does not host a loopback login
listener.

Relative area paths are resolved against the repository root, found by walking up
from the content root until `RotMud.slnx` is present.

Store secrets in environment variables or a secret store. The database path and
area root are not secrets; the password pepper, if one is ever added, is.

## 4. Startup sequence

1. Read configuration and validate paths.
2. Open SQLite and apply `PRAGMA journal_mode = WAL`.
3. Replay `RotMud:MigrationsDirectory` in order, recording each version in `schema_migrations`. A
   script that fails stops the boot; nothing else has read a store yet. The pass logs
   `Migrations: {Applied} applied, {Pending} pending, at version {Version}.`, so the ledger's
   movement is one line in the log ahead of the two phase lines.
4. Read the corpus in `area.lst` order. A missing corpus or a malformed area stops the boot.
5. Lay the database over the file state: stored area documents, the saved area order, the boards,
   the reports, and the roster.
6. Compile every `#MOBPROGS` block. A single failed program disables that trigger, not the server.
7. Build world indexes and apply exit fixups.
8. Seed the default areas once.
9. Start the pulse loop, then Kestrel with `/ws`. The admin REPL, if enabled, binds loopback beside Kestrel.

Fail fast on steps 1 to 5. Steps 6 to 9 can report and continue where noted. The two-step shape of
steps 3 to 5 is the rule from 6.16: files first, then the database over them, with the schema applied
before either.

## 5. Shutdown sequence

1. Stop accepting new WebSocket connections.
2. `shutdown` snapshots every attached player into the save queue.
3. Stop the pulse loop after the current pulse completes.
4. Close the save and delete queues and wait for both worker loops to drain.
5. Dispose the database connection, which is also the checkpoint: SQLite folds the
   WAL back into the main file and removes `-wal` and `-shm` as the last connection
   closes.
6. Exit.

Step 4 is bounded by `HostOptions.ShutdownTimeout`, which is 30 seconds. If a stop
takes that long the host logs it and carries on, which is the signal that writes
are far slower than the project's storage implies. A SIGTERM on an idle world
exits in about a tenth of a second.

Steps 1 and 3 are the host's own job, and step 2 is `ServerControl.Halt`. Step 4
is milestone 6.6, so the drain is real rather than a token that abandons the
queue. A dropped socket is covered too, by milestone 6.7: the transport snapshots
the character before it detaches them, so a client that vanishes costs nothing.

Do not kill the process during a write transaction. WAL protects committed
data, but an unclean stop leaves `-wal` and `-shm` files that need recovery.

## 6. Health checks

| Check | Expected |
| --- | --- |
| `GET /` | HTTP 200, the browser client |
| `GET /healthz` | HTTP 200 JSON: `status`, `areas`, `rooms`, `characters`, `connections` |
| `GET /metrics` | HTTP 200 Prometheus text with the `rotmud_` families; set `RotMud:MetricsEnabled=false` to remove the route |
| Loop pulse counter | Increases 4 times per second |
| Area count | Nonzero and equal to the entries in `area.lst` |
| Database | `SELECT 1` succeeds within the busy timeout |
| Log | No repeated reset or load failures |

A loop that stops advancing is the most serious failure. It means a handler is
blocking. Capture a stack dump before restarting if the process is still alive.

### Prometheus metrics

`GET /metrics` is the OpenTelemetry Prometheus scrape. It publishes the `RotMud`
meter: pulse and command duration histograms, pulse, command, and command-failure
counters, and gauges for active sessions, world characters, managed heap bytes,
and total allocated bytes. The `RotMud.Server` activity source publishes `pulse`,
`command`, `session`, and `save` spans to a tracing exporter, but this endpoint
carries no traces. Tags are limited to transport and outcome words; a character
name or command line never appears there.

The endpoint is on by default in Development and Production. Set
`RotMud:MetricsEnabled=false` when a deployment should not expose it. It has no
authentication and is intended for a loopback scrape, a private network, or a
reverse proxy that restricts access.

### Test-control surface

The `/test/state`, `/test/reset`, and `/test/seed/rng` routes exist only for the
throwaway k6 host. They are mapped only when `RotMud:TestControl:Enabled=true`,
and every request is also refused with 404 unless the host is Development, the
remote address is loopback, and `Authorization: Bearer <token>` matches
`RotMud:TestControl:Token` using a constant-time comparison. An empty token
refuses every request. Leave the surface off in a deployment; the gates make an
accidental enablement visible, but it is still a test seam.

`GET /test/state` returns `areas`, `rooms`, `characters`, `objects`, and
`sessions`. `POST /test/reset` removes the live instances, reseeds the gameplay
generator, repopulates every area, and returns the same state document.
`POST /test/seed/rng` takes `{"seed": 42}` and replaces the gameplay generator.

```bash
curl -H 'Authorization: Bearer secret' http://127.0.0.1:5286/test/state
curl -X POST -H 'Authorization: Bearer secret' -H 'Content-Type: application/json' \
  -d '{"seed": 42}' http://127.0.0.1:5286/test/seed/rng
curl -X POST -H 'Authorization: Bearer secret' http://127.0.0.1:5286/test/reset
```

## 7. Logs

- The console provider stays on and is the only sink by default. `Logging:File:Enabled` adds a
  second provider that appends to `Logging:File:Path`, which is `content/logs/rotmud.log` under the
  repository root unless it is rooted, so a stop leaves a record after the terminal has scrolled.
  The key is off in `appsettings.json` because that is what a container wants: the log driver
  already collects stdout, and a file would be a second copy in a directory the operator did not
  choose.
- A container therefore mounts the runtime directories writable and nothing else: `content/data/`
  for the SQLite file at `RotMud:DatabasePath` with its `-wal` and `-shm` partners, and
  `content/logs/` when `Logging:File:Enabled` is set. With the sink off, `content/data/` is the only
  writable path. Everything else is read only: the corpus at `RotMud:AreasDirectory`, the licence
  help at `RotMud:LicensingHelpPath`, and the songs beside the corpus. `ReadOnlyCorpusTests` is the
  regression test for that promise. A sink an operator wants on a separate volume is still
  supported: set `Logging:File:Enabled=true` and point `Logging:File:Path` at it.
- `Logging:File:Level` is the floor for the file sink alone, so a file at `Information` beside a
  console at `Warning` is a supported split. An explicit category rule under `Logging:LogLevel` still
  narrows the file: it applies at the stricter of the two levels, so `Microsoft.AspNetCore` records
  nothing below `Warning` in either sink.
- The file is opened lazily by one background writer and each line is flushed as it is written.
  The queue is bounded and drops its oldest entry when full, so a full disk cannot stall the pulse
  loop. Rotation is the operator's job: the sink never renames a file it holds open.
- An unhandled exception is printed to standard error by the runtime, not through the logging
  pipeline, so a fatal crash reaches the terminal and not the file.
- Use structured logging with categories: `RotMud.Server.Net`,
  `RotMud.Server.Loop`, `RotMud.Server.Persistence`, `RotMud.IO.Area`,
  `RotMud.MobProg`.
- Log connection open and close with a connection id, not the password.
- Log area load summaries: file, mobiles, objects, rooms, resets, programs.
- Log every save failure with the character id and the exception type.
- Never log passwords, password frames, hashes, or salts.
- Keep wiznet audit lines in a separate sink if the operator wants them.

### File logging and rotation

The console provider is always on. The file sink is opt-in, writes beside it, and is the record that
survives a restart, so a public host should turn it on:

```bash
# /etc/rotmud/rotmud.env
Logging__File__Enabled=true
Logging__File__Path=/opt/rotmud/content/logs/rotmud.log
Logging__File__Level=Information
```

The path is absolute here; a relative value resolves against the application directory. `install.sh`
already creates `content/logs` as `rotmud:rotmud` with mode `0750`, and the sink creates the
directory when it is missing. Restart the unit after the change:

```bash
sudo systemctl restart rotmud
ls -l /opt/rotmud/content/logs/
```

The sink holds the file open and never renames it, so rotation has to copy and truncate rather than
move the inode. Debian's logrotate runs daily from `logrotate.timer`; add one drop-in:

```bash
sudo tee /etc/logrotate.d/rotmud >/dev/null <<'CONF'
/opt/rotmud/content/logs/*.log {
    daily
    rotate 14
    maxage 14
    missingok
    notifempty
    compress
    delaycompress
    copytruncate
    dateext
    su rotmud rotmud
}
CONF
```

`daily` uses the distribution timer, which is 00:15 UTC on Debian 13 by default. `rotate 14` keeps
at most fourteen archives, and `maxage 14` removes any rotated file older than fourteen days.
`copytruncate` is what keeps the open writer working: the current file is copied to
`rotmud.log-YYYYMMDD` and then truncated in place, so the process never loses its handle. The
writer notices the zeroed length before its next entry and returns to the start, so no NUL padding
is left behind. `su rotmud rotmud` lets logrotate work inside the `0750` directory.

Verify a rotation by hand once:

```bash
sudo logrotate -d /etc/logrotate.d/rotmud        # what it would do
sudo logrotate -f /etc/logrotate.d/rotmud        # rotate now
ls -l /opt/rotmud/content/logs/
sudo systemctl list-timers logrotate.timer --no-pager
```

After a forced rotation the live file is empty and the archive holds the previous contents. Open a
session or restart the unit; the live file grows again, which proves `copytruncate` kept a working
handle. The debug run prints the retention it computed: `after 1 days ... (14 rotations), old logs
are removed after 14 days`.

## 8. Schema migrations

The database starts as an empty file, and its shape arrives from the ordered scripts under
`RotMud:MigrationsDirectory`, which boot applies before anything reads a store. Working with them
has its own page: [schema migrations](migrations.md) covers the six `--migrate` verbs, which one to
reach for, the snapshot workflow, the refusals, and how to verify a release. The script format is
`content/migrations/README.md`.

Two rules hold everywhere: an applied script is never edited, apart from the recorded seed-hash
scrub that needs the ledger re-stamp in section 11, and boot never rolls back, so a restart can only
move a database forward.

## 9. Backup and restore

The server owns the backup format. `--backup`, `--restore`, `--backups`, and `--prune-backups` use the
SQLite online backup API through `Microsoft.Data.Sqlite`, so a copy is consistent while the world runs
and no `sqlite3` binary is needed on the host. `tools/rotmud-db.sh` is the operator wrapper:

```bash
tools/rotmud-db.sh backup                     # content/data/rotmud-YYYYMMDD.db, then prune
tools/rotmud-db.sh list                       # what exists, newest first
tools/rotmud-db.sh prune --keep 7             # or --days 14, or --retain age
tools/rotmud-db.sh restore --from content/data/rotmud-20261208.db
```

The script ships in the release and `install.sh` copies it into the prefix, so on a server it is one
command with no arguments. It works out the database and the executable from where it sits, which is
why the same file runs from a checkout, an unpacked archive, and `/opt/rotmud`:

```bash
sudo /opt/rotmud/rotmud-db.sh backup
sudo /opt/rotmud/rotmud-db.sh list
sudo /opt/rotmud/rotmud-db.sh backup --out /var/backups/rotmud-$(date +%F).db
sudo /opt/rotmud/rotmud-db.sh restore --from content/data/rotmud-20261208.db
```

The verbs can be called on the executable directly, which is what the script does:
`/opt/rotmud/RotMud.Server --backups`, `--backup --out FILE`, `--prune-backups --keep 7`,
`--restore FILE`.

`--backup` writes `rotmud-YYYYMMDD.db` beside the database by default, a second backup on the same day
adds `-HHMMSS`, and `--out` names the file instead. A backup is switched out of WAL before it is
returned, so it is one file that another machine can open with nothing beside it. A restore copies
pages into the live database rather than replacing the file, which keeps the owner, the mode, and the
inode, and it writes `rotmud-before-restore-<stamp>.db` first. It refuses a missing file, a file that
is not a RotMud database, a failed `integrity_check`, a ledger newer than the build, and a database
whose `-wal` or `-shm` files exist, which is how a running server is detected: an idle WAL server
holds no lock between saves, so only the side files tell the truth. Stop the unit, or pass `--force`
when nothing is running.

### In the container

The stack in `tools/rotmud-stack.sh` mounts a host content tree, so the same verbs run inside the
container and the files land where an operator can see them:

```bash
tools/rotmud-stack.sh backup                    # into <content>/data
tools/rotmud-stack.sh backup --out /var/backups/rotmud.db
tools/rotmud-stack.sh list
tools/rotmud-stack.sh prune --keep 7
tools/rotmud-stack.sh restore --from <content>/data/rotmud-20261208.db
tools/rotmud-stack.sh content                  # settings, database, backups, and logs paths
```

`restore` stops the container, runs the verb in a one-off container, and starts it again; the nightly
worker runs inside the same container and writes into the same tree. Settings live in
`tools/rotmud-stack/stack.env`, which compose passes to the server as an env file.

### The schedule

The server writes one backup a day at 09:00 UTC by default and prunes to the newest fourteen. It is
driven by `RotMud:Backup`, in `appsettings.json` or the environment:

| Key | Default | Meaning |
| --- | --- | --- |
| `Enabled` | `true` | whether the worker runs at all |
| `Directory` | empty | empty means the database's own directory |
| `Frequency` | `Daily` | `Daily` uses `TimeOfDayUtc`, `Interval` uses `IntervalMinutes` |
| `TimeOfDayUtc` | `09:00` | UTC time of the daily run |
| `IntervalMinutes` | `1440` | minutes between runs when `Frequency` is `Interval` |
| `Retention` | `Count` | `Count`, `Age`, or `Both` |
| `RetentionCount` | `14` | files kept by the count rule |
| `RetentionDays` | `14` | days kept by the age rule |

With the systemd unit, put the overrides in `/etc/rotmud/rotmud.env`:

```bash
RotMud__Backup__TimeOfDayUtc=03:30
RotMud__Backup__Retention=Age
RotMud__Backup__RetentionDays=30
```

The age rule never deletes the newest backup, so a server that was off for a month keeps the last copy
it made instead of pruning to nothing. The container stack keeps backups inside the `content/data`
volume; a host that wants them somewhere else sets `RotMud__Backup__Directory` and mounts that path.

### Doing it by hand

If the binary is not available, the SQLite CLI writes an equivalent single file:

```bash
sqlite3 rotmud.db ".backup 'backup-$(date +%F).db'"
```

Do not copy a live database by copying the three files individually. Use the backup API or a
checkpoint plus a stopped server.

To restore by hand, stop the server, move `rotmud.db`, `-wal`, and `-shm` aside, then copy the backup
into place as the service account:
`install -o rotmud -g rotmud -m 640 backup.db /opt/rotmud/content/data/rotmud.db`, verify with
`PRAGMA integrity_check;`, and start the server.

### Moving a database between machines

A `.backup` snapshot is the file to carry, not the live triple of `rotmud.db`, `-wal`, and `-shm`.
Take it where the source file is writable: `sqlite3 content/data/rotmud.db ".backup '/tmp/snapshot.db'"`,
then `pragma integrity_check` and `select version from schema_migrations order by version` on the
snapshot. Copy that one file, and put it in place with the ownership step from the restore list.

Ownership is not cosmetic. On a prefix installed by `install.sh`, `content/data` belongs to `rotmud`,
so a root-owned `0644` database in that directory still opens and the server still answers
`/healthz`, but every write fails with `attempt to write a readonly database (8)` the first time a
character or a board is saved. Confirm the service account can write before starting:

```bash
sudo -u rotmud test -w /opt/rotmud/content/data/rotmud.db && echo writable
```

Delete any `rotmud.db-wal` and `rotmud.db-shm` beside the file being replaced. A WAL from the old
database is not a journal for the new one.

Both sides must agree on the schema. The release applies pending versions at boot, and it refuses to
start when an applied version's checksum disagrees with the shipped script, so move a snapshot
between builds of the same release or migrate it first with `--migrate status`.

Take a backup before any `--migrate down`. A rollback runs the `down.sql` of every version above the
target, and the baseline's is the one that drops every table; there is no undo for it beyond the copy
you took first.

The boards live in the same file as the characters. Each note is a row in `notes`, each
`bug`, `typo`, `dump`, and `shutdown` line is a row in `reports`, and the immortal roster is
rows in `wizlist`, so one backup of the database is the whole game. A legacy directory of
board files under `RotMud:BoardsDirectory` is imported once, when the tables are still empty,
and is never read or written again.

#### From this checkout to a server

The release archive never carries `content/data/`, so the database travels as its own file. Take a
snapshot of the development database rather than copying the live triple:

```bash
# 1. From the repository root. The verb uses the online backup API, so a running local server is
#    fine. Without a built binary it falls back to dotnet; see "Doing it by hand" for sqlite3.
tools/rotmud-db.sh backup --out /tmp/rotmud-dev.db

# 2. Prove the snapshot before it leaves the machine.
sqlite3 /tmp/rotmud-dev.db 'pragma integrity_check; select max(version) from schema_migrations;'

# 3. Copy it to the server. It holds password hashes and board text, so keep it private.
scp -i ~/.ssh/id_ed25519 /tmp/rotmud-dev.db root@203.0.113.10:/tmp/rotmud-dev.db
```

Then, on the server, restore through the installed wrapper. It stops `rotmud.service`, writes a
`rotmud-before-restore-<stamp>.db` safety copy, copies the pages into the live file, and starts the
unit again:

```bash
ssh -i ~/.ssh/id_ed25519 root@203.0.113.10
chmod 600 /tmp/rotmud-dev.db
/opt/rotmud/rotmud-db.sh restore --from /tmp/rotmud-dev.db
rm -f /tmp/rotmud-dev.db
systemctl is-active rotmud
journalctl -u rotmud -n 30 --no-pager | grep -E 'Migrations:|read 62 area files'
curl -sS http://127.0.0.1:5000/healthz
```

`/healthz` reports `characters` and `storedCharacters`; both should match the development world, and
a login with a development character should reach play.

Rules that make the move safe:

- Deploy the build before restoring. A snapshot whose `schema_migrations` version is newer than the
  installed binary is refused, because that build cannot read a future schema. An older snapshot is
  upgraded by the migrations at the next boot, and the log line above shows the movement.
- Take the snapshot with the backup verb or `sqlite3 ".backup"`. Never copy `rotmud.db`,
  `rotmud.db-wal`, and `rotmud.db-shm` while the source server runs.
- A restore replaces the whole world: characters, boards, reports, and the roster. The wrapper
  writes a safety copy first, but take a backup of the server's own database before the first
  restore if it holds anything worth keeping.
- The development database carries whatever staff passwords it had. Rotate or delete them before
  the server is reachable, as [seeded accounts](#seeded-accounts) says.

The reverse trip uses the same steps with the roles swapped: back up on the server, copy the file
home, and restore against the checkout with `tools/rotmud-db.sh restore --from /tmp/server.db`.

## 10. Incident procedures

| Symptom | Action |
| --- | --- |
| Loop stopped, clients frozen | Capture a dump, then restart. Inspect the last command and REPL submission |
| Area load failure | Read the file and line from the log. Fix the area or remove it from `area.lst` |
| MobProg load failure | The trigger is disabled. Inspect the parser diagnostics in the log |
| Database locked | Confirm a single writer task. Increase `busy_timeout` only after fixing the cause |
| Slow consumer | The connection closes with code 4002. Check the client or network |
| Disk full | Stop writes, free space, verify SQLite integrity, restart |
| Suspected credential leak | Rotate the affected accounts, force resets, audit login logs. A leaked REPL token opens the live-world evaluator, so rotate `RotMud__Repl__Token`, restart the server, and prefer `RotMud__Repl__Enabled=false` until the new token is in place |

## 11. Security posture

See [the security model](../architecture/security.md) and
[the persistence schema](../persistence/schema.md). The short version:

- Argon2id only, no legacy hashes.
- No world mutation outside the pulse loop.
- Admin REPL off by default, on loopback only, behind a constant-time token
  compare and an in-play immortal gate.
- WSS in production, origin allowlist on the WebSocket.
- No secrets in logs or the JSON character document.

### Seeded accounts

The default set ships two characters: `webber` at level 1, the mortal test
character, and `torvold` at level 110, the implementor the live probes use. Neither
has a password of its own: `password_hash` is empty, and the hasher refuses an empty
string. A row like that is admitted only when `RotMud__DefaultPassword` is set, so
the first step of any deployment that will be reachable is to claim the accounts you
want and delete the rest:

```bash
# In .env, for the claim: a deployment-specific value, never the one in .env.example.
RotMud__DefaultPassword=choose-a-bootstrap-secret

sqlite3 content/data/rotmud.db "SELECT name_normalized, level, updated_at FROM characters ORDER BY level DESC;"
sqlite3 content/data/rotmud.db "DELETE FROM characters WHERE name_normalized = 'webber';"  # or whichever you do not want
```

Log in with the bootstrap value, run `password`, and the notice stops; the row now
has a hash of its own. Delete `RotMud__DefaultPassword` and restart once the
accounts have owners, because while it is set the boot logs a warning and every
empty-hash row still accepts it. A fresh database does not warn about the seeded
staff row, since its hash is empty; the `SELECT` above is how you confirm which rows
remain. Deleting the row works too, and the snapshot only puts it back on a database
that is rolled back past it.

Do this before the port is open, not after. The main app does not host the old
loopback session, and the optional admin REPL token should be rotated if it leaked.

#### A database that ran the earlier seed

A database seeded before the published hashes were removed still holds those rows,
and boot refuses it because the bytes of `0002_seed_characters` changed. Stop the
server, back the file up, and re-stamp the ledger row with the checksums of the
shipped scripts:

```bash
sudo /opt/rotmud/rotmud-db.sh backup
sha256sum /opt/rotmud/content/migrations/0002_seed_characters/up.sql /opt/rotmud/content/migrations/0002_seed_characters/down.sql
sqlite3 /opt/rotmud/content/data/rotmud.db "UPDATE schema_migrations SET checksum='<up>', down_checksum='<down>' WHERE name='seed_characters';"
sudo /opt/rotmud/RotMud.Server --migrate status
```

Then rotate or delete the seeded accounts as before. The stored hashes are the ones
the old file carried, so `torvold` still logs in with that password until somebody
changes it, and the boot keeps warning until it does. The down script compares the
hash the file now ships, so a rollback leaves those old rows in place; delete them
by hand if you go back. A fresh database needs none of this.

## 12. Licence obligations

RotMud is a derivative of RoT 1.4, ROM 2.4, Merc Diku Mud, and DikuMud. The
upstream licences are not MIT and they bind every running instance; the full
texts and a mapping of each duty are in `THIRD-PARTY-NOTICES.md`.

### Pre-flight on a bundle

Run the four checks against the bundle that will be deployed, not against the source tree.
`LicensingComplianceTests` guards the same duties in the unit suite, but it builds its own world;
the bundle is what a player sees.

**1. The deployed content is the shipped corpus.** Unpack the release and point the export check at
its `content/`. It compares every file `area.lst` names, plus `music.txt` and the list itself,
against `rot14-src/area`, and requires `licensing.are` and `game-help.are` to be present in the
deployed tree:

```bash
tools/release/package.sh --out /tmp/licence
mkdir -p /tmp/licence/bundle
tar -xzf /tmp/licence/rotmud-*-linux-x64.tar.gz -C /tmp/licence/bundle --strip-components=1
tools/export-content.sh --check --content /tmp/licence/bundle/content
```

It exits zero with `... matches ... (64 files, 0 extra)` and names every file that differs, is
missing, or is an unshipped extra.

**2. Start the bundle on a scratch database.** The seeded characters carry no credential, so the
bootstrap password is what admits one. `--binary` keeps the pid file and console log:

```bash
export RotMud__DefaultPassword=licence-check
tools/rotmud.sh up --binary /tmp/licence/bundle/RotMud.Server --port 5988 \
    --db /tmp/licence/rotmud.db --pid /tmp/licence/rotmud.pid --log /tmp/licence/rotmud.out
```

The helper forwards the environment it was started with, so the export is what the bundle sees. Use
a value that is not reused anywhere else.

**3. Log in as the seeded mortal.** Open `http://127.0.0.1:5988/`, or attach the same protocol with
`websocat --text --binary-prefix=@BIN@ ws://127.0.0.1:5988/ws` and send:

| Send | Expect |
| --- | --- |
| `@BIN@{"type":"client.hello","protocol":1,"client":"licence"}` | the banner, then the name prompt |
| `webber` | `Password:` |
| `licence-check` | the message of the day |
| an empty line (return) | `Welcome to ROT 1.4.` and the prompt |
| `scroll 0` | the prompt; the pager is off from here |

`scroll 0` matters: the long entries page at 22 lines, and a word sent while a page waits only
cancels it, which looks like a missing entry.

**4. Read the four duties.** At level 1, a seeded mortal:

| Command | Must show |
| --- | --- |
| the banner | Sebastian Hammer, Michael Seifert, Hans Henrik Staerfeldt, Tom Madsen, and Katja Nyboe; the RoT 1.4 notice (1996-1997, Russ Walsh); the ROM 2.4 notice (1993-1994, Russ Taylor) |
| `credits` | `Original game idea, concept, and design`, the five authors, and the `@freja.diku.dk` addresses |
| `help merc` | `This mud is based on Merc 2.1, created by Furey, Hatchet, and Kahn`, the Merc help text as shipped |
| `help rom` | `ROM started in early February 1993`, the shipped ROM entry |
| `help rot` | `RoT is a ROM2.4 derived mud` and `copyright 1996-1997 by Russ Walsh` |

The merc, rom, and rot topics are answered by `content/area/rot.are`, which the boot loads before
`content/licensing.are`; the licensing copies answer only when a corpus lacks them. All four
entries are level `-1`, so any player can read them. Stop the run with
`tools/rotmud.sh down --pid /tmp/licence/rotmud.pid`.

### Operator duties

- Confirm the game takes no payment and is reachable from the public internet, per the RoT terms.
- Notify the DikuMud creators and the ROM author before opening. This is a human duty and cannot be
  automated.
- Keep the licence texts (`rot14-src/doc/` or
  [THIRD-PARTY-NOTICES.md](../../THIRD-PARTY-NOTICES.md)) with the instance, so the original
  copyright notices ship with the build.

Never stub out `credits`, edit the four licence help entries, or trim the banner credits, including
when rebranding the game.

## Related

- [Release packaging and installation](release.md)
- [Security model](../architecture/security.md)
- [Persistence schema](../persistence/schema.md)
- [Testing and benchmarking](../development/testing.md)
