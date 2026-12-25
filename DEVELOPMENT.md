# Development on GenPRES

## Getting Started

### Toolchain Requirements

This section is the canonical source for toolchain versions.

- **.NET SDK**: pinned in [`global.json`](global.json) (currently `10.0.302`, `rollForward: latestPatch`)
- **Node.js**: 18.x, 22.x, or 23.x (LTS versions recommended)
- **npm**: 10.x or later

The SDK pin is exact on purpose: a newer feature band can change F# code generation. `global.json`
is the single source of truth. CI passes `global-json-file: global.json` to `actions/setup-dotnet`,
and the `Dockerfile` build stage uses the matching exact SDK image tag. Bumping the feature band is
a deliberate, reviewed edit to `global.json`.

### Setting Up the Development Environment

1. Fork this repository
2. Clone your fork locally
3. Configure the environment as described in [Environment Configuration](#environment-configuration)
4. Run `dotnet tool restore` to install the local tools of `.config/dotnet-tools.json`

#### The F# language MCP server

The shared `.mcp.json` starts the MCP server fslangmcp, a local tool, on `GenPRES.sln` for an AI coding agent
such as Claude Code. The server needs FsAutoComplete as a global tool. Read the
[runtime dependency notes](https://github.com/Neftedollar/FsLangMCP#dependency-security-and-updates) first:
the bootstrap installs or downgrades the global FsAutoComplete, ProjInfo and Fantomas tools to the versions that
fslangmcp pins.

```bash
dotnet tool restore
dotnet fslangmcp --bootstrap-tools
```

Two servers of `.mcp.json` take longer to start than the 30 seconds Claude Code waits by default. fslangmcp loads
the solution before it answers, which took 87 seconds, and the genpres MCP host loads all resources first, which
took 47 seconds. Without a longer wait, Claude Code reports that the server failed to connect. Set the wait, in
milliseconds, in the `env` block of the user settings `~/.claude/settings.json`:

```json
{
  "env": {
    "MCP_TIMEOUT": "120000"
  }
}
```

An `export MCP_TIMEOUT=120000` in the shell profile works only when Claude Code is started from a terminal; the
Claude desktop app does not read the shell profile.

#### The browser MCP servers

The shared `.mcp.json` starts two MCP servers that let an agent work in a browser: chrome-devtools
(`chrome-devtools-mcp`) and Playwright (`@playwright/mcp`). Use the Playwright server to try a locator, or a route
on an api request, in the browser before it goes into a browser test in `tests/Informedica.GenPRES.Browser.Tests`,
which uses Playwright for .NET. Both servers start with `npx`, at the version that `.mcp.json` pins.

The Playwright server runs with `--isolated`, so the browser profile is kept in memory and not saved to disk, and
with `--browser chromium`, the browser the browser tests use. It needs its own build of Chromium, which the browser
tests do not install. Install it once, and again after a change of the version in `.mcp.json`:

```bash
npx @playwright/mcp@0.0.88 install-browser chrome-for-testing
```

The server writes its page snapshots to `.playwright-mcp/` in the working directory, which git ignores.

### Start the application

```bash
dotnet run
```

Open your browser at `http://localhost:5173`.

### The demo launch sequence

In demo mode (`GENPRES_PROD=0`) the server hosts stand-ins for the hospital EHR, the identity
provider, the user registry and the mail service, so the launch, enrolment and signing sequences
run on one machine. The walkthroughs are in
[Testing Workflows](docs/user-guide/testing-workflows.md#workflow-8--launch-sequence), workflows 8 to 11.

#### Cookies and the development proxy

| Cookie | Set by | Attributes | Purpose |
|---|---|---|---|
| `genpres_session` | the callback, on an open | HttpOnly, Strict, `Path=/`, Secure over HTTPS | names the session |
| `genpres_launch_state.<state>` | the answer to `PresentLaunch` | HttpOnly, Lax, `Path=/callback`, `Max-Age` 2 min | proves the callback comes from the browser that started the hop |
| `genpres_stub_identity` | the stub launch page | HttpOnly, Lax, `Path=/`, `Max-Age` 2 min | carries the identity choice and PatientId to the stub identity provider; demo only |
| `genpres_enrolment` | the callback, when the launch suspends into enrolment | HttpOnly, Strict, `Path=/`, `Max-Age` what remains of the code's fifteen minutes | names the enrolment attempt this browser made |

`vite.config.js` proxies `/api`, `/stub`, `/authorize` and `/callback` to the server on port 8085,
so in development the browser talks to one origin and the cookies reach both. In production the
server serves the client itself.

## Build System Architecture

### How `dotnet run` Interacts with FAKE

GenPRES uses [FAKE](https://fake.build/) for build automation. The configuration lives under `build/`:

- **`build/Build.fs`** defines the targets and their dependencies
- **`build/Helpers.fs`** wraps process calls (dotnet, npm, docker)

`dotnet run` from the repository root executes `Build.fsproj`, an F# console application that starts
FAKE. FAKE reads the target name from the arguments (default `Run`) and executes it with its
dependencies.

`Build.fsproj` must stay in the repository root: bare `dotnet run` only finds a project in the
current directory. This is also why plain `dotnet build` and `dotnet test` fail with MSB1011 (two
candidates) and must be given `GenPRES.sln`. The project is listed in `GenPRES.sln` for editor
support but excluded from the solution build, so `dotnet build GenPRES.sln` never overwrites
`Build.dll` while it is running.

### FAKE Build Targets Reference

| Command | Description |
|---|---|
| `dotnet run` | Start server and Fable/Vite dev server with hot reload (default). Creates `.env` from `.env.example` when missing |
| `dotnet run list` | List all targets |
| `dotnet run Build` | Compile the whole solution: libraries, server, tests and the client `.fsproj`. No npm |
| `dotnet run ServerBuild` | Compile only the server and its libraries |
| `dotnet run BenchmarkBuild` | Compile the benchmark projects under `benchmark/` in Release. They are outside `GenPRES.sln`; CI runs this in a separate job |
| `dotnet run ClientBuild` | Compile the client: Fable, then a production Vite bundle. Runs `npm ci` first |
| `dotnet run Clean` | Remove `deploy/` and `dist/`, delete Fable-generated `.jsx` files |
| `dotnet run Bundle` | Production build: publish server, compile client, copy data |
| `dotnet run ServerTests` | Run all Expecto tests with quiet logging |
| `dotnet run DebugTests` | Run every test project one at a time with per-test output and no parallelism; stops at the first failing assembly. Set `GENPRES_PROD=0` without the G-Standaard files under `data/zindex` |
| `dotnet run TestHeadless` | Run the suite through plain `dotnet test` |
| `dotnet run Coverage` | Run the suite with the Code Coverage collector and print line and branch coverage per GenPRES assembly, plus the projects no test loads; writes `coverage/summary.md` and the cobertura report. A failing test ends it without a table. |
| `dotnet run BrowserTests` | Start the server and the client on their own, run the browser tests of `tests/Informedica.GenPRES.Browser.Tests` against them, and stop both. See [The browser tests](#the-browser-tests) |
| `dotnet run CheckVersions` | Verify every built DLL's version matches the root `Directory.Build.props` |
| `dotnet run Localization` | Check `data/localization/localization.tsv` against the `Terms` union (every case has a row, every locale a column, every cell filled) and every English fallback in the client code against its English cell, then print its rows to paste over the Localization sheet |
| `dotnet run Format` | Format all F# source with Fantomas |
| `dotnet run MarkdownLint` | Lint the Markdown files |
| `dotnet run ApiDocs` | Build the fsdocs API reference into `./output/`. Set `FSDOCS_ROOT` to the site base URL |
| `dotnet run ApiDocsWatch` | Live preview of the API reference |
| `dotnet run DockerBuild` | Build the production image, labeled with the version from `Directory.Build.props` |
| `dotnet run DockerRun` | Run the built image with `GENPRES_URL_ID`/`GENPRES_PASSWORD` from the environment |

#### Target Dependency Chains

```text
Clean ──► RestoreClient ──► Bundle
Clean ──► RestoreClient ──► ClientBuild

ServerBuild, BenchmarkBuild, ApiDocs, ApiDocsWatch, Localization   (no prerequisites)

Build ──► Run
RestoreClient ──► Run

Build ──► TestHeadless
Build ──► Coverage
Build ──► ServerTests
Build ──► CheckVersions
Build ──► BrowserTests
RestoreClient ──► BrowserTests
```

`ServerBuild` and `ClientBuild` are additive: nothing depends on them. `Build` stays the full,
npm-free solution build so CI does not run `npm ci` and a Fable compile for every test run.

### What Happens During `dotnet run` (the `Run` target)

`Run` first creates `.env` from `.env.example` when there is none (demo sheet ID, `GENPRES_PROD=0`,
empty password). An existing `.env` is never touched. Only `Run` does this; `Build`, `ServerTests`
and `Bundle` work without a `.env`.

It then starts two processes in parallel:

1. **Server**: `dotnet run --no-restore` in `src/Informedica.GenPRES.Server/`, listening on port `8085`
2. **Client**: `dotnet fable watch … --run npx vite` in `src/Informedica.GenPRES.Client/`, served on
   `http://localhost:5173` with hot module replacement

Output of both is printed with `server:` and `client:` prefixes.

### The browser tests

The browser tests in `tests/Informedica.GenPRES.Browser.Tests` drive the real client in Chromium with
[Playwright for .NET](https://playwright.dev/dotnet/) and check it with Expecto. They test the wiring
of the client that the unit tests of `Client.Core` cannot reach: which parts are disabled while a
request is out, which requests go out, what lands on which page, and the trail of the state machines.
They do not check calculated doses. `ServerTests` leaves them out, because they need a running server
and client.

```bash
dotnet run BrowserTests
```

The target builds the solution and then:

1. Stops with an error when port `5173` or `8085` is in use. Stop the running app first, or move the
   test run to other ports with `GENPRES_TEST_CLIENT_PORT` and `GENPRES_TEST_SERVER_PORT`, for example
   to run the browser tests of a second worktree at the same time.
2. Builds the share `browser-test-share/`: the rules workbook of the test project,
   `Share/rules.xlsx`, and links to the cache, localization and config folders under `data/`. A test
   run therefore does not depend on the live demo spreadsheet.
3. Starts the server with `GENPRES_PROD=0`, so that it mounts the stubs of the EHR, the identity
   provider and the mail service, and with `GENPRES_LOG=d`, so that the client records the trail.
   The server runs on the in-memory session store with the administration password
   `browser-tests`, whatever `.env` sets.
4. Starts the client with Fable in Debug, since a Release build drops the trail, and Vite.
5. Runs every test, then stops the server and the client, also when a test fails.

The output of the server and the client goes to `browser-test-logs/server.log` and
`browser-test-logs/client.log`. Both folders are ignored by git. When a test fails, a screenshot and
the trail of each page of its browser context go to `browser-test-logs/failures/`, in files named
after the client address of the context; the test output names the files. Playwright installs
Chromium on the first run. Set `GENPRES_BROWSER_HEADED` to any value to see the browser window.

CI does not run the browser tests: on a CI runner they failed now and then for reasons of timing.
Run the target locally before a commit that changes the client, `Client.Core`, `Shared`, the server
or the browser tests.

A run takes about three minutes. The target runs the whole suite; to run part of it while you write a
test, start the server and the client as the target does, after one run of the target has built the
share, and run the test project with an Expecto filter:

```bash
# Terminal 1, in src/Informedica.GenPRES.Server
GENPRES_PROD=0 GENPRES_LOG=d GENPRES_PASSWORD=browser-tests GENPRES_SHARE="$PWD/../../browser-test-share" \
GENPRES_DB_CONNECTION= GENPRES_DB_ENGINE= GENPRES_PATIENT_DATA= GENPRES_USER_REGISTRY= \
GENPRES_IDENTITY_PROVIDER= GENPRES_TRUSTED_PROXIES= dotnet run --no-build --no-launch-profile

# Terminal 2, in src/Informedica.GenPRES.Client
GENPRES_PROD=0 GENPRES_LOG=d dotnet fable --configuration Debug -o output -s -e .jsx --run npx vite --strictPort

# Terminal 3, in the root
GENPRES_PASSWORD=browser-tests dotnet run --project tests/Informedica.GenPRES.Browser.Tests -- --filter "Signing"
```

#### Adding a browser test

- Put the test in the suite of the file it belongs to, such as `SigningTests.fs` or `UrlTests.fs`.
  A new suite is a new file with a `[<Tests>]` test list, added to the project file before `Main.fs`.
- The helpers live in `Browser.fs`, one module per area: `Browser` opens the client on a route
  (`Browser.openClient`, `Browser.patientRoute`) and reads the trail, `Api` holds, fails or follows the
  requests to the server, `Launch` opens a Session through the stub launch page, and `Ui`, `Prescribe`,
  `OrderPlan`, `Nutrition`, `Signing` and `Admin` work their part of the client.
- Run each test in its own browser context with `Browser.withPage` or `Browser.withContext`, so that
  the tests can run in parallel. A test that signs launches its own patient with
  `Signing.newPatientId`.
- Wait for a trail line or a request, never for a fixed time. `Browser.lastStep` gives the number of
  the last trail line, and `Browser.waitForTrailLineSince` waits for a line after that number.
  `Api.hold` keeps a request out until the test releases it, and `Api.calls` counts the requests of
  an api method and gives their bodies.
- A test that needs another medication adds its generic to `Scripts/RulesFixture.fsx` of the test
  project and runs the script again, which rewrites `Share/rules.xlsx`.
- See each new test fail once: break the wiring it guards in the client, run it, and restore the
  code. The pull request names the break that was tried.
- Run `dotnet run BrowserTests` three times in a row before a pull request, so that a test that
  depends on timing shows before it lands.

### Paket groups

Packages are managed by [Paket](https://fsprojects.github.io/Paket/) from the root
`paket.dependencies` / `paket.lock`; each project lists what it uses in its own `paket.references`.
The dependencies file has five groups, each resolved independently:

| Group | Used by | Contents |
|---|---|---|
| `Main` (unnamed first section) | `src/` libraries, server, shared contract | everything shipped |
| `Client` | `src/Informedica.GenPRES.Client` | Fable, Elmish, Feliz |
| `Test` | `tests/*` | Expecto, FsCheck, the test SDK and adapter |
| `Build` | the root `Build.fsproj` | FAKE |
| `Benchmark` | `benchmark/*` | BenchmarkDotNet |

Each project references exactly one group (the `benchmark/` projects list `Main` and `Benchmark`).
Paket emits one `PackageReference` per group and package without de-duplicating, so a project on two
groups would get `FSharp.Core` twice and NuGet would warn on every restore. Test projects therefore
get `Unquote`, `MathNet.Numerics.FSharp` and `IcedTasks` transitively from the library under test.
`FSharp.Core` is pinned to the same version in every group; bump all four together.

To add a package: put the `nuget` line in the group of its consumer, add it to the consuming
project's `paket.references` under that group, run `dotnet paket install`, and commit
`paket.dependencies`, `paket.lock` and the touched `paket.references` files.

The restore of a project under `src/`, except the client, fails on a package with a known
vulnerability of any severity (NU1901 to NU1904), locally, in CI and in the Docker build. A test
project fails too, because its restore includes the `src/` projects it references. The other
projects keep these findings as warnings. Update the package to a fixed version. When an advisory
has been assessed as acceptable, list it as a `NuGetAuditSuppress` item in `Directory.Build.props`,
with the reason and the date of the assessment in a comment above it.

### Changelog & Release Automation (EasyBuild.ShipIt)

[EasyBuild.ShipIt](https://github.com/easybuild-org/EasyBuild.ShipIt) derives the next version and
changelog section from conventional-commit history ([ADR-0005](docs/adr/0005-build-system-versioning-and-release.md)).
It is a local dotnet tool, configured in the YAML front matter of `CHANGELOG.md`, and runs in CI on
every push to `master` (see [Release Automation](#release-automation-github-actions)).

ShipIt owns the version number. Its updaters write it to `<Version>` in `Directory.Build.props`, to
the default image tag in `compose.yaml`, and to the commented `GENPRES_IMAGE_TAG` example in
`.env.example`. Do not hand-edit any of the three. Never put a `+` in `<Version>`: the Docker tag
step folds it to `-`, and the updaters do not.

Preview locally:

```bash
dotnet tool restore
dotnet shipit --dry-run --allow-branch master --skip-merge-commit --skip-invalid-commit
```

All three flags are required: the default branch is `master`, merge commits appear in history and
ShipIt throws on them, and a commit that does not follow Conventional Commits (a GitHub-UI "commit
suggestion" bypasses the local hook) would otherwise fail the run. `--dry-run` changes nothing.

#### What reaches the changelog

- Only types like `feat` and `fix` render. `docs`, `build` and `chore` commits never do, so a change
  that must appear in the release notes needs a rendering type.
- Commits that change no files are ignored.
- A `=== changelog ===` block in the **commit message body** (not the PR body) adds detail under the
  entry. It needs an opening and a closing marker; an unterminated block is dropped silently.

  ```text
  fix(server): correct the infusion rate rounding

  === changelog ===
  Rates were rounded to whole mL/h, truncating paediatric doses below 1 mL/h.
  === changelog ===
  ```

### Helper Shell Scripts

Two scripts are tracked. Each starts with `#!/usr/bin/env bash`, runs from the repository root
(except `benchmark/run.sh`), and needs `chmod +x` once.

#### Tracked scripts (in the repo)

- **`benchmark/run.sh`**: runs `sudo dotnet run -c Release "$@"` from the `benchmark/` directory.
  `sudo` is needed by some BenchmarkDotNet diagnostics.
- **`.husky/scripts/format-staged.sh`**: called by the pre-commit hook. Runs Fantomas on the staged
  F# files and re-stages the output. See [CONTRIBUTING.md](CONTRIBUTING.md#code-formatting-pre-commit-hook).

#### Docker wrappers

The `DockerBuild` and `DockerRun` targets work from any shell.

**Build**: `dotnet run DockerBuild` reads the version from `Directory.Build.props` and passes it as
`APP_VERSION`, so the image label matches what was built. `DOCKER_PLATFORM` cross-builds
(`DOCKER_PLATFORM=linux/amd64 dotnet run DockerBuild`), `DOCKER_IMAGE` overrides the default
`informedica/genpres` name.

**Run**: `dotnet run DockerRun` reads `GENPRES_URL_ID` and `GENPRES_PASSWORD` from the environment
and fails fast if either is missing. It mounts the host's `data/cache` onto `/app/data/cache` and
forwards `GENPRES_PROD`. Source `.env` first:

```bash
set -a; source .env; set +a
dotnet run DockerRun
```

**Run a published image**: the tracked `compose.yaml` runs the image from Docker Hub with port,
secrets and mode read from `.env`. The image tag defaults to the current release; ShipIt bumps it on
every release PR. Set `GENPRES_IMAGE_TAG` in `.env` only to pin a different version.

```bash
cp .env.example .env            # once; for production, set the secrets
git pull && docker compose pull # after each release
docker compose up -d            # http://localhost:8080
docker compose logs -f genpres
```

The image is published a few minutes after the release PR merges; a `docker compose pull` in that
window fails with "manifest unknown". The image itself defaults to demo mode, so a bare
`docker run -p 8080:8085 informedica/genpres:<tag>` works with no flags. `GENPRES_PROD=1` needs the
proprietary `GENPRES_URL_ID` and the `data/cache` bind mount: production reads `*.cache`, the image
ships only `*.demo`. A production server with a session store runs it on PostgreSQL, see
*Session store on PostgreSQL* below. `compose.yaml` forwards only the `GENPRES_*` keys. For a demo that keeps its
signed order plans across a recreated container, set `GENPRES_DB_CONNECTION="Data Source=data/db/genpres.db"`
in `.env`; `compose.yaml` mounts `./data/db` for it.

**Data kept outside the container**: an update or a return to a previous version replaces the
container, and with it everything under `/app/data` that is not on a mounted volume. `compose.yaml`
mounts these host folders:

| Host folder | Container path | What it holds |
|---|---|---|
| `data/db` | `/app/data/db` | The SQLite session store for test and development, when `GENPRES_DB_CONNECTION` points there; production refuses SQLite and runs the store on PostgreSQL |
| `data/cache` | `/app/data/cache` | The `*.cache` files production reads; the image ships only `*.demo` |
| `data/logs` | `/app/data/logs` | The log files, written when `GENPRES_LOG` is set; in production the only record of how a dose was calculated |
| `data/upload` | `/app/data/upload` | The uploaded resource files, which the server reads before the original files |

Keep these folders when you update the deployment, and back them up with the host.

**Uploaded resource files**: a file in `data/upload` goes before the file with the same name on the share or in
`data/cache`, and an uploaded `rules.xlsx` goes before the workbook on the share and the spreadsheet of
`GENPRES_URL_ID`. This holds for `rules.xlsx`, `localization.tsv`, `help.json` and the product, substance, rule and
group cache files. The server uses an uploaded cache file after a restart, an uploaded `rules.xlsx` after a restart or
a reload of the resources, and an uploaded `localization.tsv` or `help.json` after a reload of the page.
An admin uploads a file with `POST /api/resource-file/<key>`. A cache file can be 1 GB and another file 100 MB. A
reverse proxy in front of the server can have a lower limit for the body of a request; raise it to upload a cache file.
The check of the dose rules against the G-Standaard uses its Units and Frequencies sheets only after a restart.
The start-up checks do not change: a share must still hold its required files, and without a share `GENPRES_URL_ID`
must be set.

**Resources from a share**: the server can read the cache files, the rules workbook, the
localization and the help settings from a share in the local network, in place of `data/cache`, the
spreadsheet of `GENPRES_URL_ID`, the Localization sheet and `data/config/help.json`.
`compose.share.yaml` mounts the share read-only at `/app/share` and sets `GENPRES_SHARE` to that
directory. Switch it on in `.env`:

```bash
COMPOSE_FILE=compose.yaml:compose.share.yaml   # on Windows: compose.yaml;compose.share.yaml
GENPRES_SHARE_TYPE=cifs                        # or nfs
GENPRES_SHARE_DEVICE=//192.168.1.10/genpres    # nfs: :/export/genpres
GENPRES_SHARE_OPTIONS=username=genpres,password=...,vers=3.0,uid=1000,gid=1000   # nfs: addr=192.168.1.10,nfsvers=4
```

The share holds:

| Path on the share | What it holds | Required |
|---|---|---|
| `cache/` | The cache files product, substance, rule and group: `*.cache` in production, `*.demo` otherwise | Yes, the four files of the mode |
| `rules/rules.xlsx` | The rules workbook, an xlsx export of the spreadsheet | Yes |
| `localization/localization.tsv` | The localization, as `data/localization/localization.tsv` | Yes |
| `config/help.json` | The help settings, as `data/config/help.json` | No |

With `GENPRES_SHARE` set, the server ignores `GENPRES_URL_ID` and refuses to start, with exit code
`1` and a message that names the files, when the directory cannot be read or a required file is
missing or cannot be read. The server reads the share at start-up, so a change on the share takes
effect after `docker compose restart`. Docker keeps the options a volume was created with: after a
change of the share settings, remove the share volume first with `docker compose down`, then
`docker volume rm <project>_share`, where the project is the name of the folder that holds
`compose.yaml` (`docker volume ls` lists the volume). Do not use `docker compose down -v`: with
`compose.postgres.yaml` switched on it also removes the database.

A CIFS password in `GENPRES_SHARE_OPTIONS` is for development and testing. The Docker daemon uses it
to mount the volume; GenPRES never sees it. In production, keep the password out of `.env` with one of
these setups:

1. The host mounts the share (fstab, autofs or a systemd mount) with a credentials file that only
   root can read, and compose bind-mounts the host directory (`type: none`, `o: bind`).
2. Kerberos (`sec=krb5`) with the domain account of the host, set up on the host: no password.
3. NFS with an export limited to the IP address of the host, read-only: no password.
4. On Kubernetes, the SMB CSI driver with the password in a Kubernetes Secret.

Compose secrets cannot supply the password: they are files inside the container, and the
`driver_opts` of a volume cannot read them.

**Session store on PostgreSQL**: production refuses a SQLite store and runs the session store on
PostgreSQL. `compose.postgres.yaml` adds a `postgres:17` service, `genpres-db`, and points GenPRES at
it: it sets `GENPRES_DB_ENGINE=postgres` and `GENPRES_DB_CONNECTION`, and GenPRES starts once the
database is ready and creates the tables. The same override serves a demo and a production server.
Switch it on in `.env`:

```bash
COMPOSE_FILE=compose.yaml:compose.postgres.yaml   # on Windows: compose.yaml;compose.postgres.yaml
GENPRES_DB_PASSWORD=<password>                     # required
```

With the share as well, list the three files: `compose.yaml:compose.share.yaml:compose.postgres.yaml`.
The database and its user are both named `genpres`. Its port is not published, so only the services
of the compose project reach it; to look inside, run `docker compose exec genpres-db psql -U genpres`.
A production server that uses a PostgreSQL server run elsewhere needs no override: set
`GENPRES_DB_ENGINE=postgres` and an Npgsql connection string in `GENPRES_DB_CONNECTION` in `.env`.

The data lives in the named volume `genpres-db`, which survives a recreated container.
`docker compose down -v` removes it and starts from nothing; with `compose.share.yaml` switched on it
removes the share volume too, which is recreated at the next start. Compose runs no backup;
scheduling the backups and keeping them is up to operations. A backup and its restore into a fresh
volume:

```bash
docker compose exec -T genpres-db pg_dump -U genpres -Fc genpres > genpres.dump   # backup

docker compose down -v                    # restore: start from an empty volume
docker compose up -d --wait genpres-db    # the database only, so GenPRES does not create the tables
docker compose exec -T genpres-db pg_restore -U genpres -d genpres < genpres.dump
docker compose up -d
```

**Exit codes**: the image runs `tini` as PID 1. A refused start-up (short production password,
unknown `GENPRES_LANG`, neither `GENPRES_SHARE` nor `GENPRES_URL_ID`, a share that is not mounted or
misses or cannot read a required file) prints one message and exits `1`, a crash exits `134`, and
`docker stop` reaches Kestrel for a graceful shutdown. Read them with `docker ps -a`.

**Browser caching after an update**: the server sends `Cache-Control: no-cache` on `index.html` and
`immutable` on the content-hashed bundles under `/assets/`, so a browser picks up a new container
without a hard refresh. Behind nginx that serves static `html` files directly (Plesk), the header never reaches the
browser: drop `html` from that list or add `add_header Cache-Control "no-cache"` for `/` and
`/index.html`. Check with `curl -sI https://<host>/ | grep -i cache-control`.

### CI/CD Pipeline (GitHub Actions)

`.github/workflows/build.yml` runs on every push or pull request to `master` on Ubuntu and
Windows:

1. Checkout
2. Install the .NET SDK from `global.json`
3. `dotnet tool restore`
4. `dotnet fantomas --check .` (fails on unformatted code)
5. `dotnet fsi scripts/CheckCodeStyle.fsx` (fails on a new code style finding, see
   [CONTRIBUTING.md](CONTRIBUTING.md#code-style-check))
6. `dotnet run ServerTests`

CI sets `CI: true` and `GENPRES_DEBUG: 1`. It does not set `GENPRES_URL_ID`, so tests run against
demo and cached data only. A separate `benchmark` job runs `dotnet run BenchmarkBuild`, because the
benchmark projects are outside `GenPRES.sln` and the matrix never compiles them.

### API Documentation (GitHub Actions)

`.github/workflows/docs.yml` runs `dotnet run ApiDocs` on every push to `master` and publishes to
GitHub Pages at `https://informedica.github.io/GenPRES/`. It is a separate workflow so a docs failure
never blocks the test matrix. It does not run on pull requests.

One-time repo setup (admin): Settings → Pages → Build and deployment → Source = "GitHub Actions".

### Release Automation (GitHub Actions)

`.github/workflows/release.yml` runs ShipIt on every push to `master` and opens or updates a draft
release PR on the branch `release/master`. It is separate from `build.yml` so a ShipIt failure never
blocks the test matrix. It needs the repo setting **Settings → Actions → General → "Allow GitHub
Actions to create and approve pull requests"**.

#### Tagging and publishing the Release

`.github/workflows/tag-release.yml` fires when a PR from `release/master` is merged. It:

1. Checks out the merge commit.
2. Runs `scripts/ReleaseNotes.fsx`, which reads `<Version>` from `Directory.Build.props` and extracts
   that version's `CHANGELOG.md` section.
3. Creates an annotated tag `v<version>` on that commit.
4. Creates a draft GitHub Release with the section as body, flagged pre-release when the version is one.
5. In the `publish-sbom` job, which also needs `build-docker-image`, attaches the SBOM and its sha256 file to
   the draft. It also attaches an SBOM of the container image for each architecture, which syft makes in
   `build-docker-image` and osv-scanner scans with the bundle SBOM, and it adds the base image digest from the
   `Dockerfile` to the release notes. It then publishes the release. The repository has immutable releases, so
   the SBOMs must be attached before publishing. When this job fails, the release stays a draft. Before the checks, `scripts/SbomComponents.fsx enrich` writes
   the authors from the package metadata (the nuspec of a NuGet package, the `package.json` of an npm
   package) into the supplier and originator of each package. A package for which no author is found keeps
   `NOASSERTION`: the metadata has none, or it is not found or unreadable. The step lists those packages in
   the job log, marks a NuGet package among them with a warning, and fails when no package of NuGet or of npm
   gets an author, because the lookup is then broken. The job also runs `scripts/TraceMatrix.fsx` and attaches
   its output as `genpres-<tag>.trace-matrix.md` with a sha256 file: each SSRS requirement named in an issue,
   with those issues and the pull requests that close them, as they stand at the release. A manual run keeps
   the trace matrix as a workflow artifact.

Both steps are idempotent, so re-running is safe. The trigger is the merged PR's head ref, which
holds for every merge method.

The tag and Release are created with the workflow's own `GITHUB_TOKEN`, and events from that token
start no further workflow runs. Anything downstream must be a job inside `tag-release.yml`, a
`workflow_dispatch` / `repository_dispatch` call, or use a PAT or GitHub App token.

Preview a release body before merging the release PR:

```bash
dotnet fsi scripts/ReleaseNotes.fsx                                 # current version, to stdout
dotnet fsi scripts/ReleaseNotes.fsx 0.1.2-alpha.2 --out notes.md   # any shipped version, to a file
```

`ReleaseNotes.fsx` resolves the version through `scripts/Versioning.fsx`, the same parser
`dotnet run CheckVersions` uses. The changelog grammar it relies on is pinned by
`scripts/ChangelogTests.fsx`.

#### Publishing the Docker image

The image is published for `linux/amd64` and `linux/arm64`. Two jobs in `tag-release.yml` run
after tagging succeeded:

1. `build-docker-image` builds the `Dockerfile` with `APP_VERSION=<version>` once for each
   architecture, on a GitHub-hosted runner of that architecture (`ubuntu-latest`,
   `ubuntu-24.04-arm`). Each build is smoke-tested with the demo sheet ID and a random password
   (`/` must return 200 within 60 seconds) and checked to exit with code 1 when the server refuses
   to start. The tested image is handed on as a workflow artifact; this job pushes nothing.
2. `publish-docker-image` starts only when both architectures passed. It pushes each tested image
   as `docker.io/informedica/genpres:<version>-amd64` and `:<version>-arm64`, then joins them in
   one manifest list under `:<version>`, plus `:latest` for a stable release. A `docker pull` of
   `:<version>` gets the image for the host's architecture; the `-<arch>` tags pin one.

A failed check on either architecture publishes no tag at all.

Authentication is Docker Hub OIDC; there is no stored registry credential. One-time setup:

1. **Docker Home → `informedica` → OIDC connections → Create OIDC connection.** Add a ruleset with
   subject `repo:informedica/GenPRES:environment:docker-publish`. Copy the connection ID.
2. **GitHub repo → Settings → Environments → New environment** named `docker-publish`. Optionally
   add required reviewers for a manual gate before every push.
3. **GitHub repo → Settings → Secrets and variables → Actions → Variables** add
   `DOCKERHUB_OIDC_CONNECTIONID` = the connection ID (a variable, not a secret).
4. If the connection's **Failures** tab shows a rejected claim on the first run, copy the exact
   `sub` it logged into the ruleset.

The first push creates the Docker Hub repository as private. A Docker Hub org admin must set it to
public afterwards.

### IDE Integration

#### Visual Studio Code

1. Install the **Ionide for F#** extension (`ionide.ionide-fsharp`)
2. Open the repository root folder; Ionide uses `GenPRES.sln` to discover projects

Run `dotnet run`, `dotnet run ServerTests` and `dotnet run Build` from the integrated terminal.

#### JetBrains Rider

Open `GenPRES.sln` (the `.sln` file, not the folder). Run `dotnet run` from the integrated terminal,
or create a **.NET Project** run configuration for the root `Build.fsproj` with the target name as
program argument.

#### Debug Mode in Rider

**Option 1, attach (recommended)**: start `dotnet run`, then **Run → Attach to Process** and pick
`Informedica.GenPRES.Server`.

**Option 2, run the server directly**: a **.NET Project** run configuration for
`Informedica.GenPRES.Server` with working directory `src/Informedica.GenPRES.Server`. Start the
client separately: `dotnet fable watch -o output -s -e .jsx --run npx vite` from
`src/Informedica.GenPRES.Client/`. The server loads `.env` itself via `Env.loadDotEnv()`.

#### Debug Mode in VS Code

Create `.vscode/launch.json`:

```json
{
  "version": "0.2.0",
  "configurations": [
    {
      "name": "Launch GenPRES Server",
      "type": "coreclr",
      "request": "launch",
      "preLaunchTask": "dotnet: build",
      "program": "${workspaceFolder}/src/Informedica.GenPRES.Server/bin/Debug/net10.0/Informedica.GenPRES.Server.dll",
      "args": [],
      "cwd": "${workspaceFolder}/src/Informedica.GenPRES.Server",
      "stopAtEntry": false,
      "serverReadyAction": {
        "action": "openExternally",
        "pattern": "\\bNow listening on:\\s+(https?://\\S+)"
      }
    }
  ]
}
```

Press **F5** to start the server with the debugger attached and start the client in a separate
terminal as above. The C# Dev Kit or the **.NET Install Tool** extension may be required.

## Project Folder Structure

```text
GenPRES/
├── .github/                   # Issue/PR templates, instructions, workflows
├── .husky/                    # Git hooks
├── benchmark/                 # BenchmarkDotNet projects (outside GenPRES.sln)
├── build/                     # FAKE build sources (Build.fsproj stays in the root)
├── data/                      # Application data
│   ├── cache/                 # Cached data files
│   ├── config/                # Configuration files
│   ├── data/                  # JSON data files
│   └── zindex/                # Z-Index drug database files
├── deploy/                    # Deployment output
├── docs/                      # Documentation (see docs/README.md)
│   ├── adr/                   # Architecture Decision Records
│   ├── code-reviews/          # Conformance analyses against external standards
│   ├── data-extraction/       # Dose-rule extraction pipeline
│   ├── domain/                # Domain model specifications
│   ├── implementation-plans/  # Per-issue implementation plans
│   ├── literature/            # Research literature
│   ├── roadmap/               # Backlog, feature requests, fit-gap analyses
│   ├── scenarios/             # Use cases
│   ├── security/              # Security reviews and baseline
│   └── user-guide/            # End-user guide (en/nl) and manual test workflows
├── scripts/                   # Utility scripts
├── src/                       # Source code
└── tests/                     # Test projects, one per library
```

Each `Informedica.*.Lib` under `src/` holds its source files, a `Scripts/` folder with `load.fsx` and the
utility scripts, `paket.references` and an `.fsproj`. Prototype scripts go in a `Scratch/` folder beside
`Scripts/`, which git does not track. Key configuration files: `GenPRES.sln`, `Build.fsproj`,
`Dockerfile`, `compose.yaml`, `paket.dependencies`, `global.json`, `Directory.Build.props`.

Top-level documents: `README.md`, `CHANGELOG.md`, `CONTRIBUTING.md`, `DEVELOPMENT.md` (this file),
`GOVERNANCE.md`, `ROADMAP.md`, `SECURITY.md`, `SUPPORT.md`, `AGENTS.md`, `WARP.md`.

## Project Architecture

- [Architecture Overview](docs/adr/0001-system-architecture.md): stack, server/client structure, Docker hosting
- [Core Domain Model](docs/domain/core-domain.md): transformation pipeline and domain concepts
- [GenFORM](docs/domain/genform-free-text-to-operational-rules.md): free text to Operational Knowledge Rules
- [GenORDER](docs/domain/genorder-operational-rules-to-orders.md): rules to order scenarios
- [GenSOLVER](docs/domain/gensolver-from-orders-to-quantitative-solutions.md): constraint solving

### Technology Stack

GenPRES is built on the [SAFE Stack](https://safe-stack.github.io/) with .NET 10.0:

- **Informedica.GenPRES.Server**: F# with [Saturn](https://saturnframework.org/)
- **Informedica.GenPRES.Client**: F# with [Fable](https://fable.io/docs/) and [Elmish](https://elmish.github.io/elmish/). Its pure code lives in **Informedica.GenPRES.Client.Core**, plain F# that runs under Expecto as well as Fable
- **Testing**: Expecto with FsCheck

### Core Libraries

In dependency order (see [GenFORM Appendix B.3](docs/domain/genform-free-text-to-operational-rules.md#appendix-b3-genform-libraries) for details):

- **Informedica.Utils.Lib**: shared utilities
- **Informedica.Agents.Lib**: agent-based execution (MailboxProcessor)
- **Informedica.Logging.Lib**: concurrent logging
- **Informedica.NLP.Lib**: rule extraction from free text
- **Informedica.GenUNITS.Lib**: unit-safe calculations
- **Informedica.GenSOLVER.Lib**: quantitative constraint solving
- **Informedica.GenCORE.Lib**: core domain model
- **Informedica.ZIndex.Lib**: medication and product database
- **Informedica.ZForm.Lib**: Z-Index dosing reference data
- **Informedica.NKF.Lib**: Kinderformularium dose rule extraction
- **Informedica.FTK.Lib**: Farmacotherapeutisch Kompas dose rule extraction
- **Informedica.GenFORM.Lib**: Operational Knowledge Rules
- **Informedica.GenORDER.Lib**: clinical order scenarios
- **Informedica.GenINTERACT.Lib**: drug interaction rules
- **Informedica.MCP.Lib**: Model Context Protocol for LLM integration
- **Informedica.MCP.Server**: standalone stdio MCP host
- **Informedica.GenPRES.Shared**: shared types and API contract
- **Informedica.GenPRES.Server**: server API and orchestration
- **Informedica.GenPRES.Client.Core**: the client's pure code: models, helpers, policies and state machines
- **Informedica.GenPRES.Client**: web UI

## Code Contribution Guidelines

- Libraries follow the `Informedica.{Domain}.{Lib/Server/Client}` naming convention, each with its own test project
- Follow the [F# Coding Instructions](.github/instructions/fsharp-coding.instructions.md) and the [Commit Message Instructions](.github/instructions/commit-message.instructions.md)
- `.gitignore` is opt-in: you must explicitly add new files with a `!` line

## Domain-Specific Guidelines

GenPRES targets clinical medication workflows and is developed toward Medical Device Regulation
compliance. Any change to dosage calculation, medication lookup or clinical decision support must be
tested thoroughly, keep units and precision exact, validate its input, and give clear error messages.

## Development Workflow

### Git Workflow

1. Fork the repository and clone your fork
2. Add the upstream remote: `git remote add upstream https://github.com/informedica/GenPRES.git`
3. Sync before starting:

   ```bash
   git checkout master
   git fetch upstream
   git merge upstream/master
   git push origin master
   ```

4. Create a feature branch: `git checkout -b feat/your-feature-name`
5. Commit with conventional commit messages: `git commit -m "feat(scope): description"`
6. Merge `upstream/master` again before pushing, then `git push origin feat/your-feature-name`
7. Open a pull request against `informedica/GenPRES`
8. After the merge, delete the branch locally and on your fork

### Opt-in .gitignore Strategy

`.gitignore` excludes everything by default; each tracked path is allowed explicitly. When adding
files, add the allow-line. Proprietary medication cache files are excluded for licensing reasons.

### Environment Configuration

A `.env` file at the project root is the single source of truth for environment variables. It is not
tracked, so secrets are never committed.

#### Quick Setup

1. Nothing, for the demo: the first `dotnet run` copies `.env.example` to `.env`. By hand: `cp .env.example .env`
2. `.env.example` ships with the public demo sheet ID and an empty password, so the demo works as-is
   with admin operations disabled. Set `GENPRES_PASSWORD` to use the admin pages locally. For
   production data, replace `GENPRES_URL_ID` (ask a team member)

Put a `git worktree` **next to** the main checkout, not inside it: the root resolver and
`Env.loadDotEnv` search upward for `.env`, so a nested worktree would pick up the main checkout's
`.env` and `data/`.

```bash
GENPRES_URL_ID=<your-url-id>   # Google Sheets data URL ID (required; .env.example ships the demo ID)
GENPRES_LOG=i                  # Logging level: 0=off, d=debug, i=info, w=warning, e=error; d refuses the start with GENPRES_PROD=1
GENPRES_PROD=0                 # 0=demo (safe default), 1=production data
GENPRES_DEBUG=1                # Debug mode: 0=off, 1=on; 1 refuses the start with GENPRES_PROD=1
GENPRES_LANG=nl                # Default UI language: en, nl, fr, de, es, it
GENPRES_PASSWORD=<password>    # Admin password, see policy below
GENPRES_ROOT=<path>            # Directory holding data/; unset resolves from .env, then data/zindex, then cwd
GENPRES_DB_CONNECTION=<conn>   # Session store connection string; unset = in-memory
GENPRES_DB_ENGINE=sqlite       # Engine of GENPRES_DB_CONNECTION: sqlite or postgres; unset = sqlite, any other value refuses the start, production refuses sqlite
GENPRES_SESSION_IDLE_MINUTES=60 # A Session with no request this long ends; unset = 60, not a positive whole number refuses the start
GENPRES_TIME_ZONE=Europe/Amsterdam # Time zone a patient's age is taken in; unset = Europe/Amsterdam, an unknown id refuses the start
GENPRES_LOCATION=UMCU          # Location a patient without one gets; unset = UMCU, in production no default
GENPRES_PATIENT_DATA=mv6       # Source of the hospital patient data: mv6 or dataplatform; unset = stub EHR patients, any other value refuses the start
GENPRES_PATIENT_DATA_CONNECTION=<conn> # Connection string of the patient data source, for mv6 the production database
GENPRES_PATIENT_DATA_ARCHIVE_CONNECTION=<conn> # Connection string of the mv6 archive database; mv6 only
GENPRES_USER_REGISTRY=mv6      # Source of the users: mv6 or dataplatform, with the patient data connection strings; unset = stub registry, any other value refuses the start
GENPRES_IDENTITY_PROVIDER=entra # Identity provider of a launch: entra for Entra ID; unset = stub identity provider, any other value refuses the start
GENPRES_TENANT_ID=<id>         # Directory (tenant) id of the hospital; required with entra
GENPRES_CLIENT_ID=<id>         # Application (client) id of the app registration of GenPRES; required with entra
GENPRES_CLIENT_SECRET=<secret> # Client secret of the app registration; required with entra, never shown or logged
GENPRES_REDIRECT_URI=<url>     # Callback url of the app registration, path /callback, no query or fragment, https or http on localhost; required with entra
GENPRES_LOGIN_CLAIM=<claim>    # ID token claim that holds the login; unset = preferred_username
GENPRES_SHARE=<path>           # Share with cache/, rules/rules.xlsx, config/help.json, config/patient-data.json and config/patient-data.sql; ignores GENPRES_URL_ID; unset = data/ and GENPRES_URL_ID
GENPRES_TRUSTED_PROXIES=<ips>  # Comma-separated IPs whose X-Forwarded-For is believed; unset = loopback only
SERVER_PORT=8085               # Kestrel's listen port (no GENPRES_ prefix); the Vite dev proxy targets it
```

#### Default language

`GENPRES_LANG` is the UI language a browser starts in; the client asks the server for it at start-up
and falls back to Dutch until then. Accepted values are the ISO 639-1 codes `en`, `nl`, `fr`, `de`,
`es`, `it` in any case; a display name such as `Nederlands` is not. Unset means `nl`; any other value
makes the server refuse to start. An `lan=` URL parameter and a language the user picks both override it.

#### Time zone

`GENPRES_TIME_ZONE` is the time zone whose calendar date a patient's age is taken on, an IANA id
such as `Europe/Amsterdam`. A patient is a day older at local midnight, so on the 18th birthday the
patient is 18 from 00:00 local time, not from 01:00 (CET) or 02:00 (CEST) when the UTC date turns.
Unset means `Europe/Amsterdam`; an id the system does not know makes the server refuse to start.
Session lifetimes and the stored timestamps stay in UTC. The server reads the zone from the
system's time zone database, which the Debian-based `aspnet` runtime image ships.

#### Default location

`GENPRES_LOCATION` is the location, the hospital, that the server fills in for a patient without a
location, before it completes the patient data. The rules with a location then apply to that patient.
Unset means `UMCU` outside production; in production unset means no default, so a patient without a
location gets only the rules without a location.

#### Hospital patient data

`GENPRES_PATIENT_DATA` makes the server read the EHR patient from the hospital's database in place
of the stub EHR patients. `mv6` reads the MV6 production and archive databases, through
`GENPRES_PATIENT_DATA_CONNECTION` and `GENPRES_PATIENT_DATA_ARCHIVE_CONNECTION`, and merges them;
`dataplatform` reads the copy of MV6 on the data platform, through
`GENPRES_PATIENT_DATA_CONNECTION` only. The connection strings are SQL Server connection strings and
secrets; the banner never shows them. Unset means the stub EHR patients. An unknown value or a
missing connection string makes the server refuse to start.

The server reads the parameter id of each value, the department of each logical unit and the schema
of each source from the mapping file `config/patient-data.json`, and the SQL queries from
`config/patient-data.sql` beside it, on the share when `GENPRES_SHARE` is set, else in `data/`. In the
queries file a line `-- name: admissions` starts a query; there are four: `admissions`, `signals`,
`users` and `activePatient`. The repository holds demo files with made-up tables; an installation
replaces both. Each query takes the SQL parameters and returns the columns of its query in the demo
file; a query that does not return one of these columns fails when it runs. When `GENPRES_PATIENT_DATA`
or `GENPRES_USER_REGISTRY` is set, a file that is missing or cannot be parsed, or a query without one
of its parameters or placeholders, makes the server refuse to start.

A query that returns data of another patient or another user than the one asked for fails. The files
decide which data the server reads, so restrict who can change them, and give the connection an account
that can only read.

A read that fails, or a patient id that is not a hospital number of seven digits, gives no patient:
the session opens without EHR data, and the server writes a warning without the patient id.

#### Hospital user registry

`GENPRES_USER_REGISTRY` makes the server look up the user of a launch in the users of the hospital's
database in place of the stub registry, with the same values and connection strings as
`GENPRES_PATIENT_DATA`; MV6 reads the users from the production database only. The role of a user
comes from the user types of the user, through `userTypes` in the mapping file: prescriber when one
user type is a prescriber type, else reader when one is a reader type. A user whose types are not
listed has no role, and the launch is refused. The mapping file is read when either setting is set.

The active patient is the patient file the user has open in the source, the one opened last when more
are open, opened within the last 24 hours in the local time of `GENPRES_TIME_ZONE`. An unknown login,
or a source that cannot be read, refuses the launch with a warning that does not hold the login. A
user without a mail address gets a warning, as a prescriber needs one for a confirmation code.

#### Logging in through Entra ID

`GENPRES_IDENTITY_PROVIDER=entra` makes the user of a launch log in through Entra ID in place of the
stub identity provider. The server redeems the code of the callback at the token endpoint of the
tenant with the client secret, and checks the signature, the issuer, the audience and the lifetime of
the ID token with the signing keys of the tenant.

- The app registration of GenPRES has a redirect url of the platform Web: the value of
  `GENPRES_REDIRECT_URI`, an absolute url with the path `/callback` and without a query or a
  fragment. Entra ID accepts http only on localhost, for example `http://localhost:8085/callback`.
- The client secret of the app registration goes in `GENPRES_CLIENT_SECRET`. The server never shows
  or logs it; the banner shows only whether it is set.
- `GENPRES_LOGIN_CLAIM` names the claim of the ID token that holds the login the user registry
  knows; unset means `preferred_username`. The name is written in the same upper and lower case as
  in the token. Of a value `DOMAIN\login` or `login@domain`, the login is used. Another claim, such
  as `samaccountname`, must be added to the token by the app registration.
- Without `GENPRES_USER_REGISTRY` a development registry knows every login as a prescriber, with the
  patient of the latest launch on the stub launch page as the active patient and a mail address at
  `stub.example`, so the confirmation code is in the stub mail outbox.

A missing setting or a redirect url that is not valid refuses the start. An exchange that gives no
identity, such as a wrong client secret or a token without the claim, refuses the launch with a
warning that names the cause. The request log of ASP.NET is raised to warnings, so the console does
not show the url of the callback with its code; with `GENPRES_LOG` set the request log of the server
still writes the method and the path of every request.

#### Help page

The help page shows the contact details, links and names of the installation. They are not
environment settings: the server reads them at start-up from `data/config/help.json`, with an object
of settings per location. The page shows the settings of the hospital in use, which starts as
`GENPRES_LOCATION`, and names that hospital in the introduction.

The repository holds a `data/config/help.json` with demo values for `UMCU`, the default location of
the demo. An installation replaces the file with its own settings.

```json
{
  "UMCU": {
    "pharmacy": "Apotheek UMCU",
    "malfunction": "Servicedesk · 088 000 0000",
    "feedbackUrl": "mailto:genpres@example.org"
  }
}
```

Each field is one line of text. An absent or blank field, a location without settings and a missing
file show the placeholder of the design, such as `[afdeling] · [telefoon/e-mail]`. A file that
cannot be parsed gives a warning at start-up and the placeholders. In Docker, mount the folder:
`-v "$PWD/data/config:/app/data/config"`.

| Field | What the help page shows |
|---|---|
| `pharmacy` | The name of the pharmacy in the introduction |
| `ehr` | The name of the EHR in the introduction |
| `malfunction` | Whom to contact for a malfunction or an error message |
| `prescribing` | Whom to contact with a question about prescribing |
| `feedback` | Whom to contact with feedback or an improvement |
| `unavailable` | The fallback, and whom to call, when GenPRES is not available |
| `feedbackUrl` | The link of the give feedback card, such as a `mailto:` or a form |
| `problemUrl` | The link of the report a problem card |
| `tourUrl` | The link of the guided tour |

#### Password policy

`GENPRES_PASSWORD` gates all admin operations (settings page, log analysis, resource reload, upload and
restore of the resource files).

- **Development (`GENPRES_PROD=0`)**: any value is accepted.
- **Production (`GENPRES_PROD=1`)**: a missing or blank password starts the server with admin
  operations disabled and prints a warning. A password shorter than 16 characters refuses the start.
  Generate one with `openssl rand -base64 32` and inject it via a secret store.

#### Debugging in production

Debugging is for development against the demo data only. With `GENPRES_PROD=1` the server refuses to
start with `GENPRES_LOG=d` or `GENPRES_DEBUG=1`: the debug level writes the solver trace, with the
patient data, to the order log and slows every calculation. Production logs at `i`, `w` or `e`, or
not at all; those levels stay allowed, because the log files are the only record of how a dose was
calculated. The client trace keeps to the same rule, see [The client trace](#the-client-trace).

Never reuse a development password in production. Never commit a real password.

#### Request logging: clientIP retention, and the log files beside the audit trail

With `GENPRES_LOG` set, the request log writes the caller's `clientIP` in full to `data/logs`. This
is deliberate: GenPRES is reached only through a hospital's launch sequence, so the address is the
hospital's gateway rather than a person's device, and an administrator needs it to correlate an
incident with a launching site. Revisit this if GenPRES is ever exposed where an untrusted client can
reach it directly.

The log files are not the audit trail. The audit of who did what is the `audit_entry` table of the
session store ([ADR-0007](docs/adr/0007-session-persistence.md)): every launch, Session opening and
ending, signature committed or refused, failed PIN entry and PIN change, written in the same
transaction as the act, beside the signed order plan versions in `order_plan`. It is written on
SQLite in demo mode and on PostgreSQL in production, but a production server refuses launches,
Sessions and signatures until the scope decision (#580), the in-memory store audits nothing, and
nothing reads the table back yet (#824).

The log files record how a dose was calculated, which the store does not hold. When investigating a
reported dosing discrepancy, start from the signed order plan version in the store where there is
one, and from the `data/logs/genpres_order_*.log` file for that time window for the calculation.

#### The log files

With `GENPRES_LOG` set, the server writes one file per stream to `data/logs` (`genpres_request_*.log`,
`genpres_order_*.log`, `genpres_resources_*.log`, …) and the MCP host writes `genpres_mcp_*.log`.
Every file holds one JSON object per line:

```json
{"@t":"2026-09-21T21:09:33.1384620+02:00","@l":"Information","EventType":"Request","Text":"GET /api/x from ::1"}
```

`@t` is the time, `@l` the level, `EventType` the kind of message and `Text` the rendered message
with line feeds escaped.

Every upload, refused upload and restore of a resource file is a warning in `genpres_resources_*.log`
with the `EventType` `ResourceFileMessage`. It holds the file and the client IP address, for a stored
file also the size and the SHA-256 hash of the content, and for a refused file the reason. It cannot
name the person, because the admin password is shared. With `GENPRES_LOG=e` or without `GENPRES_LOG`
these messages are not written.

Filter with `jq`:

```bash
# every warning and error of a run, as text
jq -r 'select(."@l" == "Warning" or ."@l" == "Error") | .Text' data/logs/genpres_resources_*.log

# the solver trace of an order log between two times
jq -r 'select(."@t" >= "2026-09-21T21:09" and ."@t" < "2026-09-21T21:10") | .Text' data/logs/genpres_order_*.log
```

The terminal gets the same events as readable text. The file sink blocks the caller rather than drop
an event when its buffer of 100 000 events is full; rendering costs about 4.5 ms per solver event,
so `GENPRES_LOG=d` is for diagnosing one case, not for production load. The admin log analysis reads
these files and refuses one over 50 MB. The order log holds patient data; handle `data/logs` as such.

#### The client trace

A debug build of the client (`dotnet run`, where Fable runs in watch mode) with `GENPRES_LOG` on at
the level `d`, `i`, `w` or `e` traces every Elmish message and the new state to the browser console,
and hands the history to the [Redux DevTools](https://github.com/reduxjs/redux-devtools) browser
extension: message by message, with the state and the diff at every step and export as JSON. It is
for development against the demo data only. It shows the admin password as `***`, because a
development password may be the one a production server takes. The admin token it records is signed
under the server's mode, so a token of a demo or development server never opens a production server,
even one that shares the password. The PINs and the Session tokens it records are issued by the
development server and its stand-ins, and work nowhere else.

The history is for looking, not for going back. Jump, and every other DevTools action that sets the
state, changes nothing: the debugger renders a state through the program it wrapped, and the app's
`React.useElmish` renders through its own hook, which it adds after the debugger. To replay a
sequence, feed the messages to the state machines in FSI.

Beside it runs a readable trail of the state machines: every step of the session, signing, order
context and order plan machines as one line, with the message, the effects it produced and the state
it reached, logged to the console and kept as the last 500 lines.

```text
#21 13:33:18.498 OrderContext Command ReCalcItemProperty cmp=paracetamol itm=paracetamol DoseQuantity 4cfe91b6 -> CallContext ReCalcItemProperty cmp=paracetamol itm=paracetamol DoseQuantity workbench 4cfe91b6 | Changing workbench awaits 4cfe91b6 kept
```

The dose dialog and the nutrition slot each run an Elmish program of their own, and each of their
steps is a line of machine `Order` or `Nutrition`: the message with the field it moves and the
value or the step it carries, the call it makes (`CallUpdate`, `CallReset`, `CallStep`, or the
`UpdateOrderScenario` message it queues), and the component and item selected.
The dialog calls the App from inside its step, so the machine line that call produces is numbered
before the dialog's own line.

```text
#22 13:33:20.114 Order ChangeSubstanceRate 2 field substRate -> ofMsg UpdateOrderScenario | cmp paracetamol item paracetamol
#24 13:33:20.116 Order UpdateOrderScenario 4cfe91b6 -> CallUpdate 4cfe91b6 | cmp paracetamol item paracetamol
```

A pick field records what happened when the user acted on it, as a line of machine `Field` named by
the field's label: a pick or a clear with `onChange` or `dropped`, an auto-pick of a single option,
an `open` that recalculates the field (`reCalc`), an open `blocked loading` or `blocked busy`, a
`close` that restores, and the `recalculated` decision, `NoList` or `ShowList`. The state says
whether the field holds a value and what it lists, `picked of 5`, `none of range`, and
`recalculating` while a recalculation is under way; it never shows the value, since a field can hold
the department.

```text
#25 13:33:24.002 Field open dosering -> reCalc | picked of 4
#28 13:33:24.310 Field recalculated dosering -> ShowList | none of 4 recalculating
```

A context with one scenario shows that scenario: its short order id, its component and its picks,
each with its value when the order holds one (`paracetamol.dos_qty=240 mg`), `open` otherwise.

`genpresTrail()` in the browser console returns the lines as text, and `copy(genpresTrail())` puts
them on the clipboard in Chrome, to paste into an issue or a conversation. Ids and request ids show
their first 8 characters, enough to find the request in the server log. A line shows a patient by
age, gestational age, weight, height and gender, an estimated weight or height marked `est`, and
never a patient's identity, department or location, a user's name, a PIN, a code, a token, a url, an
error text or the argumentation. The department and a filter seeded from the url can hold free text,
so a seed shows only how many picks it carries, and a line break in any text becomes a space. The
lines are described by the `Trail` module in Client.Core and recorded by the `StepTrail` module in
the Client, compiled before the views and components so that they can record through it; the App
tells it when the settings have confirmed the demo data.

It never runs against production, by two independent checks:

- Vite reads `GENPRES_LOG` and `GENPRES_PROD` at start-up, from the environment or the repository
  `.env`; with `GENPRES_PROD=1` the trace, the debugger and the trail are not switched on. A change needs a
  restart of `dotnet run`
- At runtime nothing is recorded until the server settings arrive and say the server runs on the
  demo data; a server started with `GENPRES_PROD=1` never says so, whatever Vite read

A release build (`Bundle`, `ClientBuild`) leaves the trace and the debugger out entirely. The
debugger (Fable.Elmish.Debugger) needs the npm package `jsan`, a development dependency of the
client.

#### How It Works

Environment variables are resolved in this order, highest first:

1. An already-set environment variable (shell, CI, Docker)
2. The `.env` file, loaded by shell scripts or `Env.loadDotEnv()`
3. The hardcoded default in source (demo data)

So a variable set in the shell always overrides `.env`.

#### Loading in Different Contexts

- **Shell**: `set -a; source .env; set +a` before running commands. Quote a value that holds a
  space, a `#` or a `;` (`GENPRES_DB_CONNECTION="Data Source=data/db/genpres.db"`): the shell stops
  an unquoted value at the first space. The rest of the line runs as a command, unless it holds an
  `=` itself: then it is a second assignment and no error shows, so the unquoted connection string
  silently sets `GENPRES_DB_CONNECTION=Data` and `Source=data/db/genpres.db`. `loadDotEnv`, direnv
  and docker compose remove one pair of surrounding quotes. Inside double quotes the shell and
  docker compose expand a `$`, and `loadDotEnv` does not, so put a value that holds a `$` in single
  quotes; then it reads the same in all four
- **F# scripts and IDEs**: `Informedica.Utils.Lib.Env.loadDotEnv()` searches upward for `.env`
- **Docker**: the image defaults to demo mode. For production inject `GENPRES_PROD=1`,
  `GENPRES_URL_ID` and `GENPRES_PASSWORD` at container runtime and mount `data/cache`; `compose.yaml`
  does this from `.env`. Never use `--build-arg` for secrets: the value would persist in the image
  metadata

#### Common Environment Variable Issues

- **Missing GENPRES_URL_ID**: "cannot find column" errors when loading resources. Check that `.env`
  exists and holds a valid ID.
- **GENPRES_PROD other than `0` in development**: may cause authentication or data access issues.
