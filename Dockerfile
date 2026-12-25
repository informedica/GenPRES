# Pinned to the exact SDK patch in global.json (not the floating `10.0` tag) so Docker builds use
# the same feature-band compiler as CI — see DEVELOPMENT.md's "Why the SDK is pinned tightly"
# section (issue #447) for why a floating tag is unsafe here.
FROM mcr.microsoft.com/dotnet/sdk:10.0.302 AS build

WORKDIR /workspace
COPY global.json .
COPY .config .config
RUN dotnet tool restore
COPY .paket .paket
COPY paket.references paket.references
COPY paket.dependencies paket.lock ./
# Each library's own Directory.Build.props imports this root file (via
# GetPathOfFileAbove) to share the single curated <Version>. Without it
# present at /workspace, that Import resolves to an empty path and MSBuild
# fails with MSB4020.
COPY Directory.Build.props .

FROM build AS app-build

# Install node
RUN mkdir /usr/local/nvm
ENV NVM_DIR=/usr/local/nvm
ENV NODE_VERSION=22.12.0
RUN curl https://raw.githubusercontent.com/nvm-sh/nvm/v0.39.1/install.sh | bash \
    && . $NVM_DIR/nvm.sh \
    && nvm install $NODE_VERSION \
    && nvm alias default $NODE_VERSION \
    && nvm use default

ENV NODE_PATH=$NVM_DIR/v$NODE_VERSION/lib/node_modules
ENV PATH=$NVM_DIR/versions/node/v$NODE_VERSION/bin:$PATH

ENV HUSKY=0
COPY Build.fsproj .
COPY build/ build/
COPY src/ src/
# The Bundle target copies the curated runtime data (the cache and the demo help
# settings) from the repo-root data/ folder into deploy/data.
COPY data/cache data/cache
COPY data/config data/config
RUN dotnet run bundle


# The runtime base image, an Ubuntu image, is pinned by digest, so two builds of the same commit start from the same
# runtime and operating system packages. The digest is that of the multi-architecture index, so it resolves to the
# amd64 or the arm64 image, and the tag stays for the reader. tini below is installed at build time and its version is
# not pinned, but the image SBOM made in tag-release.yml records the version that ships. Dependabot proposes a new
# digest when the tag moves.
FROM mcr.microsoft.com/dotnet/aspnet:10.0@sha256:48d998547a4ababd526e52f9d11420393ca8671648025978813ec7f46feae8b4

# Curated single version number for the whole app (server, client, libraries).
# Sourced from the root Directory.Build.props by the caller (see the
# `DockerBuild` FAKE target in Build.fs / DEVELOPMENT.md) so the image label
# always matches what was actually built, without duplicating the version here.
ARG APP_VERSION=0.0.0
LABEL org.opencontainers.image.version="${APP_VERSION}"

# tini as PID 1 (issue #572). With dotnet itself as PID 1 the runtime never died from
# the SIGABRT it sends itself after an unhandled exception, because Linux drops the
# default action of a signal for PID 1: a refused start-up left the container "running"
# with nothing listening. tini reaps and forwards signals, so an abort now ends the
# container (exit 134), a refused start-up exits 1 (see Server.fs, main), and
# `docker stop` still reaches Kestrel for a graceful shutdown. No `--init` needed.
RUN apt-get update \
    && apt-get install -y --no-install-recommends tini \
    && rm -rf /var/lib/apt/lists/*

COPY --from=app-build /workspace/deploy /app

ENV GENPRES_LOG=0
ENV GENPRES_PROD="0"
ENV GENPRES_DEBUG="0"

# Application root: the directory containing data/ (cache, config, logs).
# The deploy bundle is copied to /app, so /app/data is the resolved data root.
# Set explicitly so AppPath resolves without relying on the cwd fallback.
ENV GENPRES_ROOT="/app"

# The defaults above (GENPRES_PROD=0) plus the public demo sheet ID below make a
# bare `docker run -p 8080:8085 informedica/genpres` start a working demo with no
# secrets (issue #541). They match what the image ships: /app/data/cache holds
# only the *.demo files, and demo mode is what reads them. Admin operations stay
# disabled because GENPRES_PASSWORD is empty.
#
# Production is an explicit opt-in at container runtime and needs three things:
#
#   -e GENPRES_PROD=1
#   -e GENPRES_URL_ID="<proprietary_url_id>"
#   -v "$PWD/data/cache:/app/data/cache"   (production reads *.cache, not shipped)
#
# To keep the log files when the container is replaced, set GENPRES_LOG and also mount
# -v "$PWD/data/logs:/app/data/logs". To keep the uploaded resource files, also mount
# -v "$PWD/data/upload:/app/data/upload".
#
# GENPRES_PASSWORD is optional: without it the server starts with admin operations
# disabled and warns (#590); to enable them pass 16+ characters (fewer refuses):
#
#   -e GENPRES_PASSWORD="<admin_password, 16+ chars>"
#
# `docker compose up -d` with the repo-root compose.yaml wires all of this from .env.
#
# SECURITY: the proprietary production GENPRES_URL_ID is a FAIR asset and MUST
# NOT be baked into the published image; inject it at runtime, ideally via a
# Docker / Kubernetes secret. The ID below is the public demo sheet already
# published in .env.example and the release workflow, so it leaks nothing.
ENV GENPRES_URL_ID=1IZ3sbmrM4W4OuSYELRmCkdxpN9SlBI-5TLSvXWhHVmA
ENV GENPRES_PASSWORD=

WORKDIR /app
EXPOSE 8085
ENTRYPOINT [ "tini", "--", "dotnet", "Informedica.GenPRES.Server.dll" ]