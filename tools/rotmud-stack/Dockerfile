# Runs a packaged RotMud release on a host that has docker and no systemd.
#
# The build context is an extracted release tarball, staged by tools/rotmud-stack.sh, so the image
# holds exactly what package.sh produced: the native executable, the SQLite library, the settings,
# and the whole content/ tree. Nothing is compiled here.
#
# The base image is the same Debian the release is built on, so the binary's glibc floor and the
# runtime are the same version by construction. libicu is the one runtime dependency the Native AOT
# executable loads; curl is for the healthcheck.
#
# content/data and content/logs are the only writable paths. compose mounts volumes over them, and
# the image seeds both with the service account's ownership so a fresh volume inherits it.
FROM debian@sha256:e67eeead736ff7bbe258ef088bff683635c561b1fcfefad0806c1df4ab49ce0e

RUN apt-get update \
    && apt-get install -y --no-install-recommends ca-certificates curl libicu72 \
    && rm -rf /var/lib/apt/lists/*

RUN groupadd --gid 10001 rotmud \
    && useradd --uid 10001 --gid rotmud --no-create-home --home-dir /opt/rotmud \
        --shell /usr/sbin/nologin --comment "RotMud service" rotmud

WORKDIR /opt/rotmud

COPY . /opt/rotmud

# The management scripts belong to a systemd host; the image runs the executable directly, and
# tools/rotmud-stack.sh exposes the backup verbs itself.
RUN rm -f /opt/rotmud/install.sh /opt/rotmud/update.sh /opt/rotmud/uninstall.sh /opt/rotmud/rotmud-db.sh \
    && mkdir -p /opt/rotmud/content/data /opt/rotmud/content/logs \
    && chown -R root:root /opt/rotmud \
    && chown rotmud:rotmud /opt/rotmud/content/data /opt/rotmud/content/logs \
    && chmod 0750 /opt/rotmud/content/data /opt/rotmud/content/logs

USER rotmud

ENV ASPNETCORE_URLS=http://0.0.0.0:5000 \
    ASPNETCORE_ENVIRONMENT=Production \
    DOTNET_NOLOGO=1

EXPOSE 5000

HEALTHCHECK --interval=10s --timeout=3s --start-period=20s --retries=6 \
    CMD curl -fsS http://127.0.0.1:5000/healthz >/dev/null || exit 1

CMD ["/opt/rotmud/RotMud.Server"]
