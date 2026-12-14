# Implementation plan for issue #2466: read the cache files, the rules workbook, the localization and the help settings from a network share

2026-12-14. Drafted for review. Function names and line numbers are from `master` at `18c28cf5`. The code was
prototyped in a separate worktree first; this plan migrates that prototype.

## Problem description

The server reads its resources from three places. The Z-Index cache files and the help settings come from the data
directory in the container (`data/cache`, `data/config/help.json`). The rules come from the Google spreadsheet of
`GENPRES_URL_ID`, downloaded as one xlsx workbook. The browser loads the localization from a second Google
spreadsheet itself. A hospital that keeps these resources on a share in its local network has no way to point
GenPRES at that share, and a server without access to Google cannot load its rules.

## Approaches considered

Where the share is set:

1. A host path in a variable, bind-mounted into the container.
2. A Docker volume of the local driver, with the type (CIFS or NFS), the device and the options in variables.
3. Both, chosen by the settings in `.env`.

How the server reads the rules from the share:

1. A second rules source beside the spreadsheet id, chosen by a flag.
2. A union for the source of the workbook, `Path` of an xlsx file or `UrlId` of a spreadsheet, so the workbook
   loader, its cache and every caller take one value.

How the localization reaches the browser when it comes from the share:

1. The client reads the file on the share. The browser has no access to the share.
2. The server reads the file at start-up and serves it; the client falls back to the Google sheet when the server
   has none.

How the share credentials are given in production: in `.env`, through an admin settings page of GenPRES, or outside
GenPRES and Docker on the host.

## Chosen approach

The choices are the user's, made in the issue and during the prototype.

- **One setting, `GENPRES_SHARE`**: the directory of the share in the container. Compose sets it to `/app/share`
  through an override file, `compose.share.yaml`, switched on with `COMPOSE_FILE=compose.yaml:compose.share.yaml`.
  The override mounts the share read-only as a volume of the local driver: `GENPRES_SHARE_TYPE`,
  `GENPRES_SHARE_DEVICE` and `GENPRES_SHARE_OPTIONS` give a CIFS or NFS mount, or a bind mount of a host path
  (`type: none`, `o: bind`).
- **The layout of the share is the layout of the data directory**: `cache/` (as `data/cache`), `rules/rules.xlsx`,
  `localization/localization.tsv`, `config/help.json`. The rules workbook is an xlsx export of the spreadsheet; the
  localization is a TSV in the format of `data/localization/localization.tsv`.
- **When the share is set, `GENPRES_URL_ID` is ignored**, and the banner says so.
- **A share that is set but absent, or misses a required file, refuses the start**, naming the files. Required are
  the rules workbook, the localization and the four cache files of the mode (`.cache` in production, `.demo`
  otherwise). The help settings stay optional, as they are in the data directory. `cache/interactions` and the NKF
  pediatric cache stay under `data/cache`.
- **A change on the share takes effect after a restart of the container.** A `ReloadResources` reads the rules
  workbook again as well.
- **The workbook source is a union**, `Workbook.Source = Path of string | UrlId of string`. The module `Web` in
  Utils.Lib does nothing with the web except the download, so it is renamed `Workbook`; `Workbook.GoogleSheets` keeps
  only the download.
- **Utils.Lib, in the core ring, reads no share setting.** The server reads `GENPRES_SHARE` into its settings and
  holds the layout of the share. ZIndex, in the infrastructure ring, reads `GENPRES_SHARE` itself for its cache
  directory, as it reads `GENPRES_PROD`, because the cache paths are used deep inside its memoized loaders.
- **The server serves the localization** through a new `IServerApi.getLocalization`, read once at start-up.
- **Share credentials in production stay outside GenPRES and Docker.** A CIFS password in `.env` is for development
  and testing only. The documentation gives the production setups: a host mount with a credentials file only root can
  read, Kerberos, NFS limited to the IP address of the host, or the SMB CSI driver with a Kubernetes Secret. No admin
  page for share credentials: the server would have to mount the share itself, start without it, and store the
  password with a key that is again a secret.

## Confidence

High. The prototype passed all server tests (11003 passed, 0 failed, 2 skipped), the dependency rule check and
Fantomas. It was checked with a server run on a share in a scratch directory, with a compose run of the image in
production mode on a bind-mounted share (the cache, the rules workbook and the localization read from the share, the
settings and the localization served, a missing file refusing the start, a help change shown after a restart), and in
the browser. A CIFS mount of a share on a second computer in the local network worked, and the server refused the
start with the files that were left out. An NFS mount was not checked.

## Steps

Each step is one pull request, with its tests moved from the prototype. Steps 1 and 2 change no behaviour. Until
step 5 nothing sets `GENPRES_SHARE`; until step 6 a share does not hold the localization.

### Step 1: rename the module Web to Workbook (utils)

A pure rename: no behaviour changes. It goes over the 200-line limit because the moved functions change indentation,
and the pull request says so.

- `src/Informedica.Utils.Lib/Web.fs` becomes `Workbook.fs`, the module `Workbook` with `[<RequireQualifiedAccess>]`;
  the project file (line 44) and `Scripts/load.fsx` (line 38) follow.
- `Workbook.GoogleSheets` keeps `createWorkbookUrl`, `downloadResult`, `downloadWorkbook` (line 60) and
  `sharingHint`. `getWorkbookWith` (line 86), `clearWorkbookCache`, `sheetRows`, `getSheet` (line 107),
  `hiddenRowsWarning` and `getRowsFromSheetSync` (line 141) move up to `Workbook`.
- The `module Web` wrappers become `module Workbook`, with their callers: GenFORM `Utils.fs` (line 69), NKF `Utils.fs`
  (line 64), ZForm `Utils.fs` (line 67). GenFORM `Resources.fs` aliases `Workbook` in place of `GoogleSheets`
  (line 17).
- `scripts/CheckDependencyRule.fsx`: the banned token `Web.` becomes `Workbook.`, and the allowances follow (the file
  `Workbook.fs` and the seven GenFORM files), so the check still sees every workbook read in the core.
- The scripts `ZIndex.Lib/Scripts/CreateCache.fsx`, `FormularyGpks.fsx` and
  `tests/Informedica.GenSOLVER.Tests/Scripts/DownloadFixtures.fsx`, and the two lines of `AGENTS.md` that name
  `Web.getDataFromSheet`.
- Tests: the Utils tests of the workbook cache use the new names, and the comment in
  `tests/Informedica.ZForm.Tests/Tests.fs` (line 150) names `Workbook.genpresUrlId`. The GenFORM and server tests
  name no `Web` function; they change in step 2.

### Step 2: the workbook source, an xlsx file or a spreadsheet (utils)

No behaviour changes: every caller passes the spreadsheet id.

- `Workbook.fs`: `Source` (`Path of string | UrlId of string`) and `sourceText`, for messages. `readFile path` reads
  an xlsx file and returns an error that names the file. The workbook cache is keyed by the source;
  `getWorkbookWith`, `getSheet` and `getRowsFromSheetSync` take a source, and `getSheet` reads a `Path` and
  downloads a `UrlId`, timed as "workbook read" or "workbook download".
- NKF `Utils.fs`, ZForm `Utils.fs` and the MCP server (`Program.fs`, line 42) wrap their id in `Workbook.Source.UrlId`.
  GenFORM passes the source through unchanged. In GenFORM `Resources.fs`, the comment of `loadFresh` says that a load
  reads the workbook again from the spreadsheet or the workbook file.
- The server: `Startup.Rules: Workbook.Source` replaces `UrlId` (line 148); `validateStartup` (line 258) returns
  `UrlId` of `GENPRES_URL_ID`; `Host.resourceProvider` (line 691) takes the source.
- The three scripts of step 1 pass `Workbook.Source.UrlId`, and so do the scripts that pass a spreadsheet id to
  GenFORM: `GenFORM.Lib/Scripts/ExportSolutionRules.fsx` (line 81, `SolutionRule.getData`),
  `NLP.Lib/Scripts/DoseRuleExtract.fsx` (line 163) and `DoseRuleValidation.fsx` (line 483), and
  `tests/Informedica.GenFORM.Tests/Scripts/DownloadFixtures.fsx` (line 59), the last three through
  `Api.getCachedProviderWithDataUrlId`. Scripts are not built, so each is run once to check it.
- Tests: `sourceText` for both cases, a sheet read from an xlsx file written by the `Xlsx` test fixture, a missing file
  as an error that names the file; the cache tests and the GenFORM registry tests use `Workbook.Source.UrlId`; the
  server config tests expect the source.

### Step 3: the Z-Index cache from the share (zindex)

- `src/Informedica.ZIndex.Lib/FilePath.fs`: the literals `CacheDirName` and `GENPRES_SHARE`; `cacheDirIn dir`;
  `cacheDir ()`, which is `cache` under `GENPRES_SHARE` when that is set and not blank, else under the data
  directory. The cache paths (lines 59 to 88) use `cacheDir ()`.
- Tests: `cacheDirIn`. `cacheDir ()` reads the process environment, which a test cannot set without touching the
  other tests that read the cache files, so the compose check of step 5 covers it.

### Step 4: the unit mapping of ZForm from the rules workbook (zform)

The server reaches the Units sheet outside GenFORM: the dose rule check (`ServerApi.Services.fs:99`
`checkDoseRules`) runs `Check.gStandProvider` (GenFORM `Check.fs:231`), which calls `GStand` in ZForm. `GStand.fs:518`
maps a substance unit with `ValueUnit.unitFromZIndexString`, which is `Mapping.stringToUnit` (`ValueUnit.fs:35`).
That reads the memoized `Mapping.getUnitMapping` (`Mapping.fs:64`), which reads the Units sheet through
`Workbook.getDataFromSheet` in ZForm `Utils.fs:88`, from `GENPRES_URL_ID`. With a share and no `GENPRES_URL_ID` the
check raises `InvalidOperationException`; with both set it downloads the sheet. Either way `GENPRES_URL_ID` is not
ignored, as step 5 says it is.

- ZForm reads the Units sheet, and the Frequencies sheet (`Mapping.fs:69`) that uses the same reader, from the rules
  workbook on the share when a share is set, else from the spreadsheet of `GENPRES_URL_ID`.
- NKF reads `GENPRES_URL_ID` too (`NKF.Lib/Utils.fs:70`), but no project under `src/` references NKF, so the server
  does not reach it; this step leaves it.
- Tests: the source ZForm reads from with and without a share.

Open for the user: how ZForm gets the workbook source. For example, ZForm reads `GENPRES_SHARE` itself, as ZIndex does
for its cache directory, and builds the path of the rules workbook, which then needs the layout of the share in a
place both ZForm and the server reach; or the source is passed in from the composition root through GenFORM's
`Check.gStandProvider` to `GStand` and the unit mapping, which changes the memoized mapping into one per source.

### Step 5: the server reads the share (server, docker)

The behaviour change: with `GENPRES_SHARE` set, the server reads the cache, the rules workbook and the help settings
from the share, and refuses a share that is absent or incomplete.

- `Server.fs`, `Config`:
  - `Settings.Share: string option` (after `Location`, line 65), from `FilePath.GENPRES_SHARE` in `fromEnv`
    (line 303), trimmed, blank as unset.
  - A `Literals` submodule with the names of the directories and files on the share, and `helpFileIn`,
    `localizationFileIn` and `rulesWorkbookIn`.
  - `requiredShareFiles isProd share`: the rules workbook and the four cache files, their names taken from the cache
    functions of `FilePath`. `validateShare dirExists fileExists settings` refuses a share that is not a directory or
    misses files; `validateShareOnDisk` runs it on the file system.
  - `validateStartup`: `Path` of the workbook on the share, else `UrlId` of `GENPRES_URL_ID`; the comment says so.
  - `banner` (line 389): a `GENPRES_SHARE` line, and "ignored (GENPRES_SHARE is set)" for `GENPRES_URL_ID`.
  - `helpPath` (line 325) goes.
- `main` (line 896): builds the settings first, then reads the help file from the share or the data directory;
  runs `validateShareOnDisk` before `validateStartup` (line 928).
- `compose.share.yaml`, new, with `!compose.share.yaml` in `.gitignore`; `.env.example` documents `GENPRES_SHARE`
  and the commented `COMPOSE_FILE`, `GENPRES_SHARE_TYPE`, `GENPRES_SHARE_DEVICE` and `GENPRES_SHARE_OPTIONS`.
- `DEVELOPMENT.md`: `GENPRES_SHARE` in the environment keys (line 559), and a section under the Docker run (line 230)
  on the share: the layout, the required files, the restart, the CIFS and NFS settings, and the production setups for
  the credentials. `CONTRIBUTING.md` notes the new deployment option.
- Tests in `ConfigTests.fs`: `fromEnv` reads the share and treats a blank value as unset; the required files of each
  mode; a missing directory and a missing file refuse the start and name the setting and the files; with a share the
  rules come from the file and the banner says the URL id is ignored; without a share nothing changes.

### Step 6: the localization from the share (server, api, client)

- `Server.fs`, `Config`: `parseLocalization text` splits the lines and the tabs and drops empty lines;
  `readLocalization path` returns an error for a file that cannot be read. `requiredShareFiles` adds the localization.
  `main` reads the localization once when a share is set; a read error refuses the start.
- `Shared/Api.fs`: `IServerApi.getLocalization: unit -> Async<string[][] option>`, after `getSettings` (line 638).
- `ServerApi.CompositionRoot.fs`: `compose` (line 14) and `createServerApi` (line 141) take the localization first,
  and `getLocalization` returns it. `Host.build` (line 698) passes it on.
- Client `App.fs`: `loadLocalization` asks the server, and reads the Localization sheet when the answer is `None`;
  `FetchLocalization` (line 156) uses it.
- `DEVELOPMENT.md`: the localization in the share section.
- Tests: `parseLocalization` (line endings, empty lines, tabs) and `readLocalization` of a missing file;
  `requiredShareFiles` with the localization; the `StubAdapterTests.fs` fixtures pass `None` to `compose`. Two tests
  beside the `getSettings` tests in `StubAdapterTests.fs` (line 3960): `getLocalization` answers the rows the host
  composed with, and `None` when it composed with `None`.

Closes #2466.

## Open points

- How ZForm gets the workbook source, see step 4.

## After the migration

The prototype worktree `GenPRES-2466-network-share` and its branch are removed.
