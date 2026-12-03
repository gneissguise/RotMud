# Runs the original ROT 1.4 engine from rot14-src so a ported behavior can be checked against the
# source that defines it. The source is copied into the image at build time and is never edited.
#
# The C mode is pinned to gnu17. A C23 compiler treats the source's `typedef unsigned char bool`
# and its `int system();` prototype as errors rather than warnings, and both are all over merc.h.
#
# The checked-in area/wizlist.txt is zero bytes, while load_wizlist() in rot14-src/src/wizlist.c
# does not treat an empty file as empty: fread_word() reads EOF until the buffer is full and then
# calls bug() and exit(1). save_wizlist() deletes the file when it has no entries, so the image
# starts without it. A stale rot.who or shutdown.txt from a local run is dropped for the same
# reason, so the startup script never begins with a shutdown pending.
FROM debian:bookworm-slim

ARG ROT_UID=10001

RUN apt-get update \
    && apt-get install -y --no-install-recommends build-essential libcrypt-dev csh vim-tiny \
    && rm -rf /var/lib/apt/lists/*

WORKDIR /opt/rot14
COPY README /opt/rot14/README
COPY area/ /opt/rot14/area/
COPY doc/ /opt/rot14/doc/
COPY src/ /opt/rot14/src/

RUN mkdir -p /opt/rot14/bin /opt/rot14/gods /opt/rot14/log /opt/rot14/player \
    && chmod +x /opt/rot14/area/startup \
    && rm -f /opt/rot14/area/wizlist.txt /opt/rot14/area/rot.who /opt/rot14/area/shutdown.txt \
    && make -C /opt/rot14/src C_FLAGS="-Wall -O -g -std=gnu17" -j"$(nproc)" \
    && rm -f /opt/rot14/src/*.o /opt/rot14/src/rot \
    && groupadd --gid "$ROT_UID" rot \
    && useradd --uid "$ROT_UID" --gid rot --no-create-home --home-dir /opt/rot14 \
        --shell /usr/sbin/nologin rot \
    && chown -R rot:rot /opt/rot14

USER rot

WORKDIR /opt/rot14/area

# The Makefile leaves the binary in bin/ and the documented workflow copies it beside the area
# files, so every start does the same and the area directory's relative paths resolve as they do
# for a hand-built server. A command given to docker run or compose run replaces this one, which
# is what makes `csh ./startup` usable.
CMD ["/bin/sh", "-c", "if [ -n \"$MUD_PARITY_SEED\" ]; then gcc -shared -fPIC -O2 -o /tmp/parityrng.so /opt/rot14/parityrng.c -ldl && export LD_PRELOAD=/tmp/parityrng.so; fi; cp ../bin/rot ./rot && exec ./rot \"${ROT_PORT:-4001}\" \"${ROT_WWW_PORT:-4080}\""]

EXPOSE 4001 4080

# Both ports are read from the kernel's own table rather than dialed: a healthcheck connection
# would appear in the engine's log as a client, once every interval. 4001 is 0x0FA1 and 4080 is
# 0x0FF0, and 0A is the LISTEN state.
HEALTHCHECK --interval=5s --timeout=3s --start-period=20s --retries=12 \
    CMD bash -c 'grep -q ":0FA1 00000000:0000 0A " /proc/net/tcp && grep -q ":0FF0 00000000:0000 0A " /proc/net/tcp'
