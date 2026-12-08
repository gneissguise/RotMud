# Release Packaging and Installation

**Status:** Reference. Builds a self-contained tarball and installs, updates, or removes it on a
Linux server with systemd. Checked against the tree on 2026-12-08.

The server is one Native AOT executable plus one native library, the settings file, and the
`content/` tree. The release scripts wrap that into a versioned archive and keep the installed tree,
the service account, and the systemd unit consistent across versions.

## 1. Build the tarball

```bash
tools/release/package.sh
```

It publishes `src/RotMud.Server` for `linux-x64` with `--self-contained true`, removes debug
information and the unused static web assets manifest, copies the licence texts and the three
management scripts, and writes:

```text
artifacts/release/rotmud-<version>-linux-x64.tar.gz
artifacts/release/rotmud-<version>-linux-x64.tar.gz.sha256
```

`--rid linux-arm64` builds for another architecture, and `--out DIR` writes somewhere else. The
version comes from `Directory.Build.props`. The script fails if a required file is missing from the
archive or if runtime state (`content/data`, `content/logs`) or debug symbols slipped in.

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
```

`content/data/` and `content/logs/` are deliberately absent: the install creates them and owns them
for the service account.

## 3. Server requirements

- Linux with the matching architecture.
- **glibc 2.38 or newer.** Native AOT does not cross-compile, and the executable is linked against
  the build host's libc. A binary built here asks for `GLIBC_2.38` symbols, so it starts on Debian 13,
  Ubuntu 24.04, Fedora 39, Arch, and newer, and fails on Debian 12, Ubuntu 22.04, and RHEL 9 with
  `version 'GLIBC_2.38' not found`. Build on an older glibc when you must support an older target.
- **libicu.** The runtime loads ICU for globalization at startup. A host without it aborts with
  `Couldn't find a valid ICU package installed on the system`. The package is `libicu<version>` on
  Debian and Ubuntu (for example `libicu76`), `libicu` on Fedora and RHEL, and `icu` on Arch.
- systemd for the service. The scripts can run without it, but then nothing starts the server.
- `tar`, `useradd`, `userdel`, `getent`, `chown`, `ldd`, and `stat`, all part of a normal base system.
- Root. The install creates a system account, writes `/opt/rotmud`, and writes a unit under
  `/etc/systemd/system`.

Check both before copying anything over:

```bash
ldd --version | head -1                 # want 2.38 or newer
ldconfig -p | grep libicuuc             # want at least one line
```

`install.sh` and `update.sh` run the same two checks themselves and refuse before creating a user,
writing `/opt/rotmud`, or stopping a running service, because a binary that cannot load leaves the
machine in a worse state than no install at all.

## 4. Fresh install

```bash
sha256sum -c rotmud-0.1.0-linux-x64.tar.gz.sha256
tar -xzf rotmud-0.1.0-linux-x64.tar.gz
sudo ./rotmud-0.1.0-linux-x64/install.sh
```

The script, in order:

1. Verifies the payload is complete, then that this host can load the binary: `ldd` reports no
   missing library or glibc symbol, and `libicu` resolves. It exits nonzero before changing anything
   when either check fails.
2. Creates a system user `rotmud` with a nologin shell and home `/opt/rotmud`, or reports the
   existing account and warns if its shell is not a nologin shell.
3. Refuses if `/opt/rotmud/RotMud.Server` already exists, because an update is the right tool then.
4. Copies the release over `/opt/rotmud` as root, excluding `install.sh`, `update.sh`, and
   `uninstall.sh`.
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
```

After editing it, run `systemctl restart rotmud`. If the database moves outside
`content/data`, add that path to `ReadWritePaths`, or the strict filesystem protection denies it.

## 7. Ownership model

| Path | Owner | Mode | Why |
| --- | --- | --- | --- |
| `/opt/rotmud` and the shipped tree | `root:root` | as published | The service must not edit its own code or content |
| `/opt/rotmud/content/data` | `rotmud:rotmud` | `0750` | SQLite database, WAL, and the legacy board import |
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
sudo ./rotmud-0.1.0-linux-x64/uninstall.sh
```

The script stops `rotmud.service` with SIGTERM and waits up to 20 seconds for it to become
inactive, so the save queue drains and the SQLite WAL folds. If the unit is still active it prints
`systemctl status` and exits nonzero without deleting anything. Otherwise it disables the unit,
removes the unit and `/etc/rotmud/rotmud.env`, and removes everything the release shipped from
`/opt/rotmud`, leaving `content/data` and `content/logs` in place. It then reloads systemd and
clears the failed state.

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

## 10. Troubleshooting

| Symptom | Check |
| --- | --- |
| `install.sh` refuses with "already holds an installation" | Use `update.sh`, or `install.sh --force` to reinstall |
| Service does not become active | `systemctl status rotmud` and `journalctl -u rotmud -n 50` |
| `Permission denied` on the database | `stat -c '%U:%G' /opt/rotmud/content/data`; it must be `rotmud:rotmud` |
| `Read-only file system` in the journal | The configured writable path is outside `ReadWritePaths` |
| Port already in use | Change `ASPNETCORE_URLS` in `/etc/rotmud/rotmud.env` and restart |
| Binary fails with a glibc version error | `ldd --version | head -1` is below 2.38; build on an older glibc or on the target platform |
| `Couldn't find a valid ICU package installed on the system` | Install `libicu<version>` (`libicu` on Fedora and RHEL, `icu` on Arch), then restart |
| `uninstall.sh` reports "still active; nothing was removed" | The unit did not stop in 20 seconds; check `systemctl status rotmud` and the journal, then retry |

## 11. Verification performed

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
  `content/data/rotmud.db`, and folded the WAL on SIGTERM. The same run on `debian:bookworm-slim`
  (glibc 2.36) stopped at the pre-flight with the loader error and created no user, no `/opt/rotmud`,
  and no `/etc/rotmud`; on `trixie` without `libicu` it stopped at the ICU check the same way.

## Related

- [Runbook](runbook.md): startup, shutdown, health, backup, and incident procedures.
- [Schema migrations](migrations.md): the `--migrate` verbs and the snapshot workflow.
- [Licence obligations](runbook.md#12-licence-obligations): what every running instance must keep.
