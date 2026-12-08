# The toolchain that builds a release. A Native AOT executable links the libc it was compiled
# against, so a binary built on a rolling host asks for symbols that a mature server does not have:
# built on this machine it required GLIBC_2.38 and was refused by Debian 12 and Ubuntu 22.04. This
# image pins the floor at Debian 12 (glibc 2.36) so every release runs on Debian 12, Ubuntu 22.04,
# and anything newer.
#
# Both images are pinned by digest. The SDK is taken from the official image rather than installed
# from the network, and it runs on the older base because the .NET toolchain ships against a much
# older glibc than the image it ships in.
#
# Raise the floor deliberately, never by floating a tag:
#   docker build --build-arg BASE_IMAGE=debian:trixie-slim ...
# and pass the matching --base to tools/release/package.sh so the floor assertion follows.
ARG SDK_IMAGE=mcr.microsoft.com/dotnet/sdk@sha256:df45bb838cf806ad4436aac1bf2246187824dd6b87c7c6d08b35238a33a57112
ARG BASE_IMAGE=debian@sha256:e67eeead736ff7bbe258ef088bff683635c561b1fcfefad0806c1df4ab49ce0e

FROM ${SDK_IMAGE} AS sdk

FROM ${BASE_IMAGE}

# clang and zlib1g-dev are the Native AOT prerequisites; binutils supplies readelf, which the floor
# assertion reads; ICU is what the .NET SDK itself needs to start once /usr/share/dotnet is copied in,
# and it is also the runtime library every published server loads. The ICU package name carries the
# distribution's major version, so it is an argument rather than a constant: libicu72 on bookworm,
# libicu76 on trixie. package.sh passes the name that matches the base it selected.
ARG ICU_PACKAGE=libicu72

RUN apt-get update \
    && apt-get install -y --no-install-recommends \
        binutils \
        ca-certificates \
        clang \
        "${ICU_PACKAGE}" \
        zlib1g-dev \
    && rm -rf /var/lib/apt/lists/*

COPY --from=sdk /usr/share/dotnet /usr/share/dotnet

ENV DOTNET_ROOT=/usr/share/dotnet \
    PATH=/usr/share/dotnet:$PATH \
    DOTNET_CLI_TELEMETRY_OPTOUT=1 \
    DOTNET_NOLOGO=1 \
    DOTNET_SKIP_FIRST_TIME_EXPERIENCE=1

# The build runs as the invoking user so the tree and the output directory keep their ownership.
WORKDIR /src
