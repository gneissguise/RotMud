# Release Packaging and Installation

**Status:** Reference. Builds a self-contained tarball in a pinned Debian container, then installs,
updates, removes, containerizes, or deploys it over ssh. Checked against the tree on 2026-12-08.

The server is one Native AOT executable plus one native library, the settings file, and the
`content/` tree. The release scripts wrap that into a versioned archive and keep the installed tree,
the service account, and the systemd unit consistent across versions. Four ways to run it share that
archive: `install.sh` on a systemd host, `update.sh` over an existing install, the container stack in
`tools/rotmud-stack.sh`, and `tools/release/deploy.sh` driving either of the first two over ssh.

## 1. Build the tarball

```bash
tools/release/package.sh
```

It publishes `src/RotMud.Server` for `linux-x64` with `--self-contained true` **inside
`tools/release/build.Dockerfile`**, removes debug information and the unused static web assets
manifest, copies the licence texts and the three management scripts, and writes:

```text
artifacts/release/rotmud-<version>-linux-x64.tar.gz
artifacts/release/rotmud-<version>-linux-x64.tar.gz.sha256
```

`--rid linux-arm64` builds for another architecture, and `--out DIR` writes somewhere else. The
version comes from `Directory.Build.props`. The script fails if a required file is missing from the
archive or if runtime state (`content/data`, `content/logs`) or debug symbols slipped in. The
checksum records the bare file name, so `sha256sum -c` works wherever the archive is copied.

### Why a container builds it

A Native AOT executable links the libc it was compiled against. Built on a rolling host it asked for
`GLIBC_2.38`, which Debian 12 and Ubuntu 22.04 do not have, so the same tarball installed on a new
distribution and was refused on a mature one. The floor has to be a property of the release, not of
whoever ran the build.

The image is `debian:bookworm-slim` (glibc 2.36) with `/usr/share/dotnet` copied from the official
`.NET` SDK image and `clang`, `zlib1g-dev`, `binutils`, `ca-certificates`, and `libicu72` added. Both
base images are pinned by digest in `build.Dockerfile`, and the ICU package name follows the base
because Debian versions it. The resulting executable needs `GLIBC_2.34`, so the archive runs on
Debian 12, Ubuntu 22.04, and newer.

The container build keeps its `bin` and `obj` under `artifacts/release`, never in the tree. A native
build leaves native objects in `src/*/obj`, and an incremental publish reuses them, which silently
keeps the host's glibc in a container build. Isolating the intermediates is what makes the floor a
property of the image rather than of whichever build ran last.

| Command | Effect |
| --- | --- |
| `tools/release/package.sh` | build in the pinned container (the default) |
| `tools/release/package.sh --native` | build on this host; the floor becomes the host's glibc, and the build warns instead of refusing |
| `tools/release/package.sh --base trixie` | build against Debian 13 (glibc 2.41) |
| `tools/release/package.sh --rebuild-image` | rebuild the build image, for example after an edit |

After the publish, `tools/release/check-glibc-floor.sh` reads `readelf --version-info` on the
executable and on `libe_sqlite3.so`. In the container it asserts: a binary that asks for a symbol above
the base image's glibc fails the build, so a mis-staged toolchain cannot produce an archive that only
runs on the builder. With `--native` it reports the requirement and warns, because the escape hatch has
to work, and `--max-glibc 2.36` turns that report into an assertion when a native build should be held
to the release floor. Building needs docker; the install pre-flight still refuses such an archive on a
host that cannot load it.

Raising the floor is a deliberate change: edit the digest in `build.Dockerfile`, pass the matching
`--base`, and record it in the changelog. A floating tag would silently move the floor on every build.

## 2. What the archive contains

```text
rotmud-<version>-linux-x64/
  RotMud.Server                 native executable, no runtime required
  libe_sqlite3.so               native SQLite
  appsettings.json              shipped defaults
  content/area/                 the corpus
  content/migrations/           the schema scripts
  content/wwwroot/              the browser client
  content/licensing.are
  content/game-help.are
  LICENSE
  THIRD-PARTY-NOTICES.md
  install.sh
  update.sh
  uninstall.sh
  rotmud-db.sh                  backup and restore, installed into the prefix
```

`content/data/` and `content/logs/` are deliberately absent: the install creates them and owns them
for the service account.

`install.sh`, `update.sh`, and `uninstall.sh` stay in the unpacked archive because they are run once
per release. `rotmud-db.sh` is also copied into the prefix, because a backup is a recurring job:
after an install it lives at `/opt/rotmud/rotmud-db.sh`, owned `root:root` and mode `0755`, and it
finds the database and the executable from where it sits. It runs from all three placements without
an argument: `tools/rotmud-db.sh` in a checkout, `./rotmud-db.sh` in an unpacked archive, and
`/opt/rotmud/rotmud-db.sh` on a server.

## 3. Server requirements

- Linux with the matching architecture.
- **glibc 2.34 or newer**, which is what the container-built executable asks for, and Debian 12
  carries 2.36. A binary built with `--native` instead asks for the build host's glibc; on a rolling
  host that is `GLIBC_2.38` and Debian 12 answers `version 'GLIBC_2.38' not found`.
- **libicu.** The runtime loads ICU for globalization at startup. A host without it aborts with
  `Couldn't find a valid ICU package installed on the system`. The package is `libicu<version>` on
  Debian and Ubuntu (for example `libicu76`), `libicu` on Fedora and RHEL, and `icu` on Arch.
- systemd for the service. The scripts can run without it, but then nothing starts the server.
- `tar`, `useradd`, `userdel`, `getent`, `chown`, `ldd`, and `stat`, all part of a normal base system.
- Root. The install creates a system account, writes `/opt/rotmud`, and writes a unit under
  `/etc/systemd/system`.
- Docker, on the machine that builds the release. It is not needed on the server unless that server
  runs the container stack instead of systemd.

### Packages on a fresh Debian or Ubuntu host

The base system already carries everything `install.sh` needs: `tar`, `gzip`, `useradd`, `getent`,
`stat`, `chown`, `ldd`, and `ldconfig`. One extra package is required, and four are useful for
operating the host. Nothing from the .NET SDK or runtime is installed: the release is Native AOT and
self-contained.

```bash
apt-get update

# required: tools/release/deploy.sh checks /healthz on the server after an install
apt-get install -y curl

# recommended: database inspection, the REPL check, DNS checks, and JSON output
apt-get install -y sqlite3 netcat-openbsd bind9-dnsutils jq
```

| Package | Why |
| --- | --- |
| `curl` | `tools/release/deploy.sh` runs `curl -fsS http://127.0.0.1:PORT/healthz` on the host, and the runbook's checks use it |
| `sqlite3` | inspect `content/data/rotmud.db`, and run `PRAGMA integrity_check` on a backup |
| `netcat-openbsd` | the documented REPL check, `nc 127.0.0.1 4040` |
| `bind9-dnsutils` | `dig` for the DNS records, including a proxied host |
| `jq` | read `/healthz` and other JSON |

Debian and Ubuntu use the same package names. The ICU package name follows the release
(`libicu70` on Ubuntu 22.04, `libicu74` on 24.04, `libicu76` on Debian 13); `install.sh` refuses when
it cannot resolve `libicuuc`. A host that cannot make outbound HTTPS connections needs
`ca-certificates`, which both distributions install by default.

Check the glibc and ICU floors before copying anything over:

```bash
ldd --version | head -1                 # want 2.34 or newer
ldconfig -p | grep libicuuc             # want at least one line
```

`install.sh` and `update.sh` run the same two checks themselves and refuse before creating a user,
writing `/opt/rotmud`, or stopping a running service, because a binary that cannot load leaves the
machine in a worse state than no install at all. The glibc check reports whatever the loader says, so
it names the real requirement of the archive in front of it rather than a number written here.

## 4. Fresh install

```bash
sha256sum -c rotmud-1.0.0-linux-x64.tar.gz.sha256
tar -xzf rotmud-1.0.0-linux-x64.tar.gz
sudo ./rotmud-1.0.0-linux-x64/install.sh
```

The script, in order:

1. Verifies the payload is complete, then that this host can load the binary: `ldd` reports no
   missing library or glibc symbol, and `libicu` resolves. It exits nonzero before changing anything
   when either check fails.
2. Creates a system user `rotmud` with a nologin shell and home `/opt/rotmud`, or reports the
   existing account and warns if its shell is not a nologin shell.
3. Refuses if `/opt/rotmud/RotMud.Server` already exists, because an update is the right tool then.
4. Copies the release over `/opt/rotmud` as root, excluding `install.sh`, `update.sh`, and
   `uninstall.sh`. `rotmud-db.sh` is copied with the rest, so the backup and restore commands are
   available on the server afterwards.
5. Checks the owner of `/opt/rotmud` and runs a recursive `chown root:root` when it is not already
   root-owned.
6. Creates `content/data` and `content/logs` if missing, and gives both to `rotmud:rotmud` with mode
   `0750`. If they exist, it verifies and repairs the ownership.
7. Writes `/etc/rotmud/rotmud.env` (mode `0640`, `root:rotmud`) with the listen address and
   environment, unless the file already exists.
8. Writes `/etc/systemd/system/rotmud.service`, reloads systemd, enables the unit, and starts it.
9. Fails with the unit status when the service does not become active.

Options: `--port`, `--prefix`, `--user`, `--group`, `--systemd-dir`, `--config-dir`, and `--force`
to reinstall over an existing tree while keeping runtime state.

## 5. Update

```bash
sha256sum -c rotmud-0.2.0-linux-x64.tar.gz.sha256
tar -xzf rotmud-0.2.0-linux-x64.tar.gz
sudo ./rotmud-0.2.0-linux-x64/update.sh
```

The update:

1. Requires an existing `/opt/rotmud/RotMud.Server`, so a first install still goes through
   `install.sh`, and runs the same glibc and libicu pre-flight so a bad release never stops a working
   service.
2. Stops `rotmud.service` with SIGTERM, which drains the save queue and folds the SQLite WAL.
3. Copies `RotMud.Server` and `appsettings.json` to `*.previous`.
4. Replaces the shipped tree while excluding `content/data` and `content/logs`.
5. Removes files the new release no longer ships from `content/area`, `content/migrations`,
   `content/wwwroot`, and the `.are` files at the content root, so the tree matches the release
   exactly without touching runtime state.
6. Reasserts the ownership rules and refreshes the unit file. `/etc/rotmud/rotmud.env` is left alone.
7. Starts the service and waits for `systemctl is-active`. If it does not become active, it restores
   the previous binary and settings, restarts, prints the unit status, and exits nonzero.

`content/data/` is never removed, so characters and boards survive an update.

## 6. The systemd unit

```ini
[Unit]
Description=RotMud MUD server
After=network-online.target
Wants=network-online.target

[Service]
Type=simple
User=rotmud
Group=rotmud
WorkingDirectory=/opt/rotmud
EnvironmentFile=-/etc/rotmud/rotmud.env
ExecStart=/opt/rotmud/RotMud.Server
KillSignal=SIGTERM
TimeoutStopSec=35
Restart=on-failure
RestartSec=5
NoNewPrivileges=true
PrivateTmp=true
ProtectSystem=strict
ProtectHome=true
ReadWritePaths=/opt/rotmud/content/data /opt/rotmud/content/logs

[Install]
WantedBy=multi-user.target
```

`WorkingDirectory` is the content root, which is how `content/` resolves. `ProtectSystem=strict`
makes the whole filesystem read-only to the service except the two runtime directories, so the
corpus, the client, and the schema scripts cannot be modified by a running game. `KillSignal=SIGTERM`
is the graceful stop; `TimeoutStopSec=35` leaves margin over the host's 30-second shutdown timeout.

The environment file is the operator's surface for settings:

```bash
# /etc/rotmud/rotmud.env
ASPNETCORE_URLS=http://0.0.0.0:5000
ASPNETCORE_ENVIRONMENT=Production
# RotMud__DatabasePath=/var/lib/rotmud/rotmud.db
# RotMud__Backup__TimeOfDayUtc=03:30
# RotMud__Backup__RetentionDays=30
```

After editing it, run `systemctl restart rotmud`. If the database moves outside
`content/data`, add that path to `ReadWritePaths`, or the strict filesystem protection denies it.

### Backing up on the server

The installed `rotmud-db.sh` needs no arguments on a host installed by `install.sh`:

```bash
sudo /opt/rotmud/rotmud-db.sh backup                     # into content/data, then prune
sudo /opt/rotmud/rotmud-db.sh list
sudo /opt/rotmud/rotmud-db.sh backup --out /var/backups/rotmud.db
sudo /opt/rotmud/rotmud-db.sh restore --from content/data/rotmud-20261208.db
```

`backup` runs the server's `--backup` verb as root, so the copy is a `root:root` file in a
`rotmud:rotmud` directory: readable by the service and not editable by it. Retention deletes files
through the directory, so a nightly prune still removes a copy a person made. `restore` stops
`rotmud.service`, restores, and starts it again; run it as root, or pass `--no-systemd` after stopping
the unit by hand.

## 7. Ownership model

| Path | Owner | Mode | Why |
| --- | --- | --- | --- |
| `/opt/rotmud` and the shipped tree | `root:root` | as published | The service must not edit its own code or content |
| `/opt/rotmud/content/data` | `rotmud:rotmud` | `0750` | SQLite database, WAL, backups, and the legacy board import |
| `/opt/rotmud/content/logs` | `rotmud:rotmud` | `0750` | Opt-in file log |
| `/etc/rotmud` | `root:rotmud` | `0750` | Service settings |
| `/etc/rotmud/rotmud.env` | `root:rotmud` | `0640` | Settings may hold secrets |
| `/etc/systemd/system/rotmud.service` | `root:root` | `0644` | The unit |

## 8. Rollback

An update keeps `RotMud.Server.previous` and `appsettings.json.previous` in `/opt/rotmud`, and
restores them automatically when the new service does not become active. For a manual rollback:

```bash
sudo systemctl stop rotmud
sudo mv /opt/rotmud/RotMud.Server.previous /opt/rotmud/RotMud.Server
sudo mv /opt/rotmud/appsettings.json.previous /opt/rotmud/appsettings.json
sudo systemctl start rotmud
```

The database is never rolled back by the scripts. Applying a schema version is a deliberate operator
step; see [schema migrations](migrations.md).

## 9. Uninstall

```bash
sudo ./rotmud-1.0.0-linux-x64/uninstall.sh
```

The script stops `rotmud.service` with SIGTERM and waits up to 20 seconds for it to become
inactive, so the save queue drains and the SQLite WAL folds. If the unit is still active it prints
`systemctl status` and exits nonzero without deleting anything. Otherwise it disables the unit,
removes the unit and `/etc/rotmud/rotmud.env`, and removes everything the release shipped from
`/opt/rotmud`, including `rotmud-db.sh`, leaving `content/data` and `content/logs` in place. It then
reloads systemd and clears the failed state.

| Flag | Effect |
| --- | --- |
| `--purge` | also delete `content/data`, `content/logs`, and `/opt/rotmud` |
| `--remove-user` | delete the `rotmud` account with `userdel` |
| `--dry-run` | print every action without changing anything |
| `--force` | remove the remaining tree even when `RotMud.Server` is already gone |
| `--prefix`, `--user`, `--group`, `--systemd-dir`, `--config-dir` | point at a non-default layout |
| `--no-systemd`, `--no-user` | skip systemd and account handling in a test |

Runtime state survives by default: the characters, boards, and logs are the part of an installation
that the world cannot regenerate. The account and the `.env` file also survive, so a reinstall into
the same prefix keeps working. A second run against a prefix that only holds runtime state reports
that there is nothing to remove and exits zero. To destroy everything, run it again with `--purge
--remove-user`.

`--purge` does not take a backup. Copy `content/data` elsewhere first if the characters matter.

## 10. Run it in a container

A host with docker and no systemd runs the same archive through the stack in `tools/rotmud-stack.sh`.
The image is built from the extracted release, so nothing is compiled on the server and the container
runs the exact executable the install scripts ship.

```bash
tools/release/package.sh                 # the archive the image is built from
tools/rotmud-stack.sh up                 # seed the content tree, build, start, wait for /healthz
tools/rotmud-stack.sh status
tools/rotmud-stack.sh logs
tools/rotmud-stack.sh content            # where the settings, database, backups, and logs are
tools/rotmud-stack.sh backup             # write a backup now, into the content tree
tools/rotmud-stack.sh restore --from FILE   # stop, restore, start
tools/rotmud-stack.sh down               # SIGTERM, content tree kept
tools/rotmud-stack.sh down --purge       # stop and delete the stack's own content tree
```

| Verb | Effect |
| --- | --- |
| `up` | seed the content tree from the newest archive, build `rotmud/rotmud:local`, start it, poll `/healthz` |
| `build` | seed and build without starting |
| `content` | print the host paths for the settings, database, backups, and logs |
| `backup [--out FILE]` | run `--backup` in the container; `--out` copies the file anywhere on the host |
| `list` | run `--backups` in the container |
| `prune [--keep N \| --days N \| --retain MODE]` | run `--prune-backups` in the container |
| `restore --from FILE` | stop the stack, run `--restore` in a one-off container, start again, poll `/healthz` |
| `down` | stop with SIGTERM and a 40 second grace period, keeping the content tree |
| `down --purge` | stop and delete the content tree, but only when it is the stack's own under `artifacts/stack` |
| `status` | compose state and whether `/healthz` answers on the published port |
| `logs`, `shell` | follow the server log, or open a shell as the service account |
| `--check` | verify docker, compose, the compose file, and the content tree without changing anything |

### The content tree is yours

The stack mounts a real host directory, not a named volume. The area files, the browser client, the
migration scripts, the database, the backups, and the logs are all files the operator can read and
edit:

```text
artifacts/stack/content/        the whole tree, seeded once from the release
  area/                         area files and area.lst, editable in place
  wwwroot/                      the browser client
  migrations/                   the schema scripts
  licensing.are, game-help.are
  data/rotmud.db                the database
  data/rotmud-YYYYMMDD.db       the nightly and manual backups
  logs/                         the opt-in file log
```

`--reseed` copies the shipped files from the archive over the tree again and never touches `data` or
`logs`, which is the split `install.sh` and `update.sh` make. `MUD_ROTMUD_CONTENT` or `--content DIR`
points the stack at a different tree.

The stack runs as the account that started it, so everything it writes belongs to that account: no
root-owned database, no `chown` before a restore. A root operator maps to the image's uid 10001, and
only `data` and `logs` are handed over. Settings live in
[`tools/rotmud-stack/stack.env`](../../tools/rotmud-stack/stack.env), which compose reads as an
`env_file`; `MUD_ROTMUD_ENV_FILE` names another file. Every key the server reads can go there,
including the backup schedule and the file log.

The container mirrors the unit's posture: a non-root account, a read-only root filesystem with a
tmpfs for `/tmp`, `no-new-privileges`, the same SIGTERM stop, and a healthcheck on `/healthz`. Only
the mounted content tree is writable.

`MUD_ROTMUD_PORT` changes the published port (loopback only), `MUD_ROTMUD_ARCHIVE` names a different
tarball, `MUD_ROTMUD_PROJECT` runs a second stack with its own compose project, and `DOCKER` names the
binary. For anything reachable from outside, terminate TLS in front of the published port; the stack
does not publish on the public interface, exactly like the comparison stack in
`tools/rot14-stack.sh`.

## 11. Deploy over ssh

`tools/release/deploy.sh` packages, copies, installs or updates, and then proves the host is running:

```bash
tools/release/deploy.sh --host vps.example.com
tools/release/deploy.sh --host vps --user deploy --sudo
tools/release/deploy.sh --host vps --action update
tools/release/deploy.sh --host vps --verify
tools/release/deploy.sh --host vps --action uninstall --purge --yes
```

What it does, in order:

1. Packages a release, or takes `--archive` when one is already built.
2. Verifies the archive against its `.sha256` locally, so a truncated file fails at home.
3. Connects over ssh with `BatchMode=yes` and `StrictHostKeyChecking=accept-new`. Host keys are
   accepted on first use and verified afterwards; the script never disables verification. Use an ssh
   agent or `--identity`, because there is no password prompt.
4. Chooses `install` or `update` from whether the remote prefix holds `RotMud.Server`, unless
   `--action` says which.
5. Copies the archive and its checksum to `/tmp/rotmud-deploy-<timestamp>`, verifies the checksum
   there, and extracts it as the ssh user.
6. Runs `install.sh`, `update.sh`, or `uninstall.sh` from the extracted directory, through `sudo -n`
   when `--sudo` is given. These are the same scripts a hand-run deployment uses.
7. Polls `/healthz` for up to `--timeout` seconds, then asserts the result:
   the unit is active, `/healthz` reports areas and rooms, `content/data` and `content/logs` belong to
   the service account, and the service account can write the database.

That last check is the one a health check hides. A root-owned database in a `rotmud`-owned directory
opens read-only, the server boots, `/healthz` answers, and every save then fails with
`attempt to write a readonly database`. `--verify` runs the same assertions against a host and changes
nothing, so it is safe to run from a monitoring job:

```text
deploy: PASS unit active
deploy: PASS server writable by its account
deploy: PASS content/data owned by rotmud
deploy: PASS content/logs owned by rotmud
deploy: PASS /healthz areas=62 rooms=4072
```

`--dry-run` prints every remote command without changing anything, `--keep` leaves the tarball in
`/tmp` for a later run, `--prefix` and `--service-user` follow a non-default layout, `--purge` and
`--remove-user` pass through to `uninstall.sh`, `--no-verify` skips the assertions after a change, and
`--yes` skips the confirmation that `uninstall` otherwise asks for.

### From this checkout to a new server

One command builds the release and installs it. `--host` takes a bare host, so the account and the
key are separate arguments; `--identity` supplies the key, because the connection runs in batch mode
and never prompts for a password.

```bash
# from the repository root; docker must be installed for the pinned container build
tools/release/deploy.sh \
  --host 203.0.113.10 \
  --user root \
  --identity ~/.ssh/id_ed25519
```

The script packages the current tree, copies the archive and its checksum to
`/tmp/rotmud-deploy-<stamp>`, runs `install.sh` because the remote prefix is empty, and then asserts
the result. Expect five `deploy: PASS` lines and a final `deploy: PASS /healthz areas=... rooms=...`.
Host keys are accepted on first use and verified afterwards.

To build first and deploy a specific archive:

```bash
tools/release/package.sh
ls artifacts/release/                 # rotmud-<version>-linux-x64.tar.gz and .sha256
tools/release/deploy.sh \
  --host 203.0.113.10 \
  --identity ~/.ssh/id_ed25519 \
  --archive artifacts/release/rotmud-1.0.0-linux-x64.tar.gz
```

`--dry-run` prints every remote command and changes nothing, and `--verify` runs only the assertions
against an installed host, which makes it safe to run from monitoring. Later releases use the same
command; the script chooses `update.sh` because `RotMud.Server` already exists in the prefix.

If docker is not available on the build machine, `tools/release/package.sh --native` builds on the
host instead. That archive links this host's glibc, so deploy it only to a server at or above that
version.

Check the installed service directly:

```bash
ssh -i ~/.ssh/id_ed25519 root@203.0.113.10 'journalctl -u rotmud -n 40 --no-pager'
```

The archive never carries `content/data/`. To seed the new installation with this checkout's world,
follow [moving a database between machines](runbook.md#moving-a-database-between-machines).

## 12. Troubleshooting

| Symptom | Check |
| --- | --- |
| `install.sh` refuses with "already holds an installation" | Use `update.sh`, or `install.sh --force` to reinstall |
| Service does not become active | `systemctl status rotmud` and `journalctl -u rotmud -n 50` |
| `Permission denied` on the database | `stat -c '%U:%G' /opt/rotmud/content/data`; it must be `rotmud:rotmud` |
| `Read-only file system` in the journal | The configured writable path is outside `ReadWritePaths` |
| Port already in use | Change `ASPNETCORE_URLS` in `/etc/rotmud/rotmud.env` and restart |
| Binary fails with a glibc version error | Compare `ldd --version` with the binary's requirement; rebuild on an older glibc or on the target platform |
| `Couldn't find a valid ICU package installed on the system` | Install `libicu<version>` (`libicu` on Fedora and RHEL, `icu` on Arch), then restart |
| `uninstall.sh` reports "still active; nothing was removed" | The unit did not stop in 20 seconds; check `systemctl status rotmud` and the journal, then retry |
| `rotmud-db.sh` says the database is open | The unit is still running; `restore` stops it when run as root, so check that and the `-wal` files |
| `rotmud-stack.sh` says the host port is in use | Set `MUD_ROTMUD_PORT` to a free port; the container always listens on 5000 |
| `deploy.sh` cannot reach the host | Check the account, the key (an agent or `--identity`), and the ssh port; the script uses `BatchMode=yes`, so a password cannot be typed |

## 13. Verification performed

The scripts were exercised on this tree:

- `package.sh` built a 13 MB archive containing the executable, the SQLite library, 64 area files,
  both migration versions, all client files, both help files, and the two scripts, with no runtime
  state and no debug symbols.
- A fresh install in a disposable container created the `rotmud` nologin account, installed
  `/opt/rotmud` as `root:root`, created `content/data` and `content/logs` as `rotmud:rotmud`, wrote
  `/etc/rotmud/rotmud.env` and `/etc/systemd/system/rotmud.service`. The generated unit passed
  `systemd-analyze verify`.
- An update in the same container kept a sentinel file in `content/data`, removed a stale area file,
  refreshed the unit, and preserved the two runtime directories' ownership.
- On the host, the installed tree booted, answered `/healthz` with 62 areas and 4,072 rooms, served
  `/`, and stopped on SIGTERM with the WAL folded.
- An uninstall in the same container called `systemctl stop`, `disable`, `daemon-reload`, and
  `reset-failed`, removed the account with `--remove-user`, removed the unit, the environment file,
  and every shipped file, and kept a sentinel in `content/data`. A second run reported nothing to
  remove and exited zero. `--purge` deleted the runtime state and the prefix. With the unit forced
  active, the script exited nonzero and removed nothing.
- On the host, a dry run listed every path it would remove and changed nothing; a real run left only
  `content/data` and `content/logs`; `--purge` left the prefix empty.
- The whole VPS flow was replayed from a tarball: copy, extract under `/tmp`, `install.sh` as root
  with default arguments. On `debian:trixie-slim` (glibc 2.41) with `libicu76` it created the account,
  `/opt/rotmud`, both runtime directories, and the unit, and the installed tree then booted as `rotmud`
  from `/opt/rotmud`, answered `/healthz` with 62 areas and 4,072 rooms, served `/` with 200, wrote
  `content/data/rotmud.db`, and folded the WAL on SIGTERM. On `trixie` without `libicu` it stopped at
  the ICU check before creating anything. Before the container build existed, the same run on
  `debian:bookworm-slim` (glibc 2.36) stopped at the pre-flight with `version 'GLIBC_2.38' not found`.
- Building through `tools/release/package.sh` in the pinned image produced a 13 MB archive whose
  executable and SQLite library both need only `GLIBC_2.34`. That archive then installed and booted
  on `debian:bookworm-slim` with `libicu72`, the case the native build could not do, answering
  `/healthz` with 62 areas and 4,072 rooms and folding the WAL on SIGTERM.
- `tools/rotmud-stack.sh up` seeded `artifacts/stack/content` from the archive, built the image, and
  answered `/healthz` with 62 areas and 4,072 rooms; the tree on the host held `area`, `wwwroot`,
  `migrations`, `data`, and `logs`, and everything the container wrote was owned by the operator
  (`justin:justin` in the container as uid 1000). `content` printed those paths. `backup` wrote
  `content/data/rotmud-20261208.db` in the container and the file appeared on the host; `backup --out
  /tmp/stack-copy.db` copied it out through the mounted tree and the copy passed `integrity_check`;
  `list` showed the files newest first; `prune --keep 1` removed the older one. `restore --from` a
  backup stopped the stack, ran the verb in a one-off container, started it again, and `/healthz`
  answered with the restored database, a marker table added before the restore gone and a
  `rotmud-before-restore-<stamp>.db` safety copy kept. With `Logging__File__Enabled=true` in an env
  file, `content/logs/rotmud.log` was written and readable on the host. `down --purge` removed the
  stack's own tree and left a tree named with `--content` alone.
- `rotmud-db.sh` shipped in the archive and ran from all three placements on a `debian:bookworm-slim`
  container: `./rotmud-db.sh list` in the unpacked archive, `/opt/rotmud/rotmud-db.sh backup` after
  `install.sh` put it there `root:root 0755`, and the checkout copy. The installed one wrote
  `content/data/rotmud-20261208.db`, listed it, restored it after stopping the unit and started it
  again with `/healthz` answering and a marker table gone, and wrote `--out /root/copy.db` that passed
  `integrity_check`. `update.sh` kept the script and `uninstall.sh` removed it while keeping the
  backups.
- The backup verbs ran against a copy of a real database: `--backup` wrote `rotmud-20261208.db` and
  a second run the same day wrote `rotmud-20261208-182121.db`; `--backups` listed them newest first;
  `--prune-backups --keep 3` kept the three newest; `--retain age --days 14` removed the old ones and
  left the newest even when everything was older than the limit; `--restore` reverted a marker table
  and kept `rotmud-before-restore-<stamp>.db`; a restore of a file that is not a database, of a missing
  file, and of the database itself each exited 1 with the reason; and a restore while the server was
  running was refused with `is open: its WAL files are present`, succeeding once the server stopped.
- `tools/release/deploy.sh` against a `debian:bookworm-slim` container running `sshd`: a first run
  chose `install`, created the account, tree, unit, and directories, waited for `/healthz`, and passed
  all five assertions; a second run chose `update` and passed again; `--action uninstall --yes` removed
  the tree and the unit while keeping `content/data`; `--verify` took 0.4 seconds and changed nothing;
  `--dry-run` printed nine remote commands and left the binary's mtime untouched; a corrupted archive
  failed the local checksum before anything was copied. With the database chowned to root, `--verify`
  failed the writable assertion while `/healthz` still answered, which is the failure the assertions
  exist for.

## Publishing a release

Run the release gates before committing. Date the release notes on the release cut, commit the
reviewed changes, then create and verify an annotated signed tag on that commit. Rebuild and verify
the release archive from the clean tagged commit, not from an earlier working-tree candidate.
Check the tag and remote destination before pushing.

After pushing the tag, an authenticated GitHub CLI can publish the two verified assets:

```bash
gh release create v1.0.0 --repo gneissguise/RotMud --verify-tag \
  --title "RotMud v1.0.0" --notes-file release-notes.md \
  artifacts/release/rotmud-1.0.0-linux-x64.tar.gz \
  artifacts/release/rotmud-1.0.0-linux-x64.tar.gz.sha256
```

Download both published files into a separate directory and run `sha256sum -c` on the downloaded
checksum. Run `tools/verify-deploy.sh --archive` on that downloaded archive as the final bundle
check. `--verify-tag` prevents the CLI from creating a tag implicitly.

## Related

- [Runbook](runbook.md): startup, shutdown, health, backup, and incident procedures.
- [Schema migrations](migrations.md): the `--migrate` verbs and the snapshot workflow.
- [Licence obligations](runbook.md#12-licence-obligations): what every running instance must keep.
