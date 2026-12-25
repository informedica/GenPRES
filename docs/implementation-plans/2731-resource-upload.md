# Implementation plan for issue #2731: upload the resource files on the settings page

2026-12-25. Drafted for review. Function names and line numbers are from `master` at `1f2d9120`. The code was
prototyped first in the worktree `GenPRES-resource-upload`, which has `1f2d9120` merged in. This implementation plan
migrates that prototype, with the changes named under Chosen approach.

The issues:

- #2731, the upload: `feat(server): upload the resource files on the settings page`
- #2732, the reload, which is step 1: `refactor(genform): move the resource reload to the server`
- #2733, a fault that exists today and that no step waits for:
  `fix(zform): a resource reload keeps the old units`

## Problem description

An admin who wants the server to use another rules workbook, localization, help settings or G-Standaard cache file
needs access to the disk of the server, to the network share or to the Google spreadsheet. The settings page can only
reload the resources from their current source.

## Requirements

Unknown.

## Approaches considered

Where an uploaded file goes:

1. It overwrites the original file.
2. It goes to a directory of its own, which the server reads before the original source.

How a file reaches the server:

1. Through Fable.Remoting, as the other admin commands do.
2. As the body of a plain HTTP request.

When an uploaded G-Standaard cache file is used:

1. At once. The cache files are read through memoized functions (`GenPresProduct.get`, `Substance.get`,
   `DoseRule.get`, `ATCGroup.get`) that cannot be cleared, so a running server would mix old and new files.
2. At the next start of the server.

## Chosen approach

Approach 2 for each. The decisions are the user's, from the prototype, on 2026-12-24:

- **Files**: `rules.xlsx`, `localization.tsv`, `help.json` and the product, substance, rule and group cache files. The
  cache files end in `.cache` in production and in `.demo` otherwise.
- **Uploads are stored in `data/upload`**. They go before the share and the spreadsheet. The original files are never
  changed, and a file that is not uploaded is read from its current source.
- **The files travel over a streaming HTTP endpoint**, because a cache file is too large for Fable.Remoting.
- **An upload and a restore ask for confirmation first.** A restore removes the upload, so the original is used again.
- **An upload of the rules does not reload the resources.** The admin clicks Reload resources.
- **The reload moves from GenFORM to the server**, under its own issue. `CachedResourceProvider.ReloadCache` stays in
  GenFORM.
- **`ResourceUpload.fs` has its own types**, and `ServerApi.Mappers.ResourceFile.fs` maps them to the contract, so the
  dependency rule check needs no new allowance.

When a change is used:

| File | An upload or a restore is used |
| --- | --- |
| Localization, help settings | after the page is reloaded |
| Rules | after Reload resources |
| G-Standaard cache files | after a restart of the server |

While a cache file waits for the restart, the server refuses a reload, so the resources in use stay as they are.

The user made these decisions on 2026-12-25, on the points that the prototype left open or that came up while this
implementation plan was written and reviewed:

- **The units of ZForm get an issue of their own**, #2733. ZForm memoizes the Units sheet
  (`Mapping.fs`, line 64), so the check of the dose rules against the G-Standaard keeps the sheet it read
  first until a restart, also after a reload. A changed spreadsheet has the same fault today. GenFORM reads the Units
  sheet again at every reload, so prescribing is not affected. No step waits for #2733.
- **Every upload, refusal and restore is written to a log file** (step 6), when `GENPRES_LOG` is set. The admin
  password is shared, so the log cannot name the person.
- **The uploaded localization and help settings are read only by the two calls that return them** (step 6),
  `getLocalization` and `getSettings`. The prototype reads both files at every API request.
- **The reasons of a refusal stay in English.** Only an admin sees them.
- **The client and the server both check the size of a file** (steps 5 to 7 and 9): at most 1 GB for a cache file and
  100 MB for another file. The prototype checks it on the server only.
- **The check of a cache file reads every record** (step 2) and refuses a record with a wrong value type or a missing
  field. The prototype only looks for one field in the first record, so a faulty file could replace the file in use
  and fail after the restart.

Four more differences from the prototype. They come from checking the prototype for this implementation plan and need
the agreement of the reviewer:

- **`compose.yaml` mounts `data/upload`** (step 3). Without the mount, an update of the container removes the uploads.
- **The functions that look for an upload take the directory as a parameter** (step 3), so that they can be tested
  without the data directory of the developer.
- **The endpoint and the check of an uploaded file get tests** (step 6). The prototype tests the storage and the
  library functions, not the handler or `checkUpload`.
- **The answer to an upload names the login it was sent under** (step 7). In the prototype, an answer that arrives
  after a logout, a new login and a new upload is counted as an answer to the new upload. The refusal or warning of
  the new upload is then not shown.

Issue #1100 asks for the upload of the G-Standaard source files, from which the server builds the cache files, without
a restart. This implementation plan uploads finished cache files and needs a restart, so it does not resolve #1100.

## Confidence

Medium-high. In the prototype the upload, the refusal, the reload with uploaded rules, a cache file used after a
restart and the restore were checked in the running app with demo data. The dependency rule check passes on the
prototype. In step 9 the upload of the real cache files was checked in production mode, and an upload through a small
test proxy with a body limit. An upload through a real reverse proxy, such as nginx, was not tried.
The risk is a server that reads part of its resources from an upload and part from the original source; steps 3 and 6
name every place that reads a resource.

## Steps

Each step is one pull request. The sizes are the added lines of code in the prototype without comments and blank
lines. The code is ported by hand, file by file, and the tests of a step move with it.

| Step | Content | Size |
| --- | --- | --- |
| 1 | The reload moves to the server | 15 |
| 2 | Check a file before it is used | 50 |
| 3 | Read an uploaded file before the original | 35 |
| 4 | Store, list and restore the uploads | 205 |
| 5 | The contract and its mapper | 160 |
| 6 | The endpoint, the log and the start of the server | 216 |
| 7 | The admin machine and the upload in the client | 207 |
| 8 | The settings page lists and restores the files | 204 |
| 9 | The settings page uploads files | 184 |

Steps 2 and 5 to 9 add code that the prototype does not have or are split differently, so their sizes are estimates.
Steps 4 and 6 to 8 can end just above the limit of 200 lines; they are not shortened for it.

Until step 6 nothing writes to `data/upload`. The functions of steps 2, 4 and 5 are used only by their tests until
step 6. From step 6 a caller with an admin token can upload a file, but the settings page shows it only from step 8
and uploads only from step 9.

### Step 1: the reload moves to the server (genform, genorder, server)

Addresses #2732. No behaviour changes.

- GenFORM `Api.fs`: `reloadCache` (line 31) goes. `logGenFormMessages` (line 17) becomes the public `logLoadMessages`,
  because the server now logs the messages of a reload. The module comment (line 4) no longer names the reload.
- `ServerApi.Adapters.fs`: a module `ResourceReload` with `reload logger provider`, before the module `RuleSets`. It
  calls `ReloadCache` of a `CachedResourceProvider` and logs the messages, and raises an `ArgumentException` for
  another provider, as `reloadCache` does. The admin port (line 445) calls it.
- GenORDER: the command `OrderContext.ReloadResources` goes, which no caller sends: its case and its three matches in
  `OrderContext.fs` (lines 450, 516, 558 and 2003), `reloadResources` (line 1887), and the match in `OrderPlan.fs`
  (line 129).
- `scripts/CheckCodeStyle.baseline.tsv`: the entries of the removed case and function (lines 472 and 498) go, with
  `--prune-baseline`.
- Tests: `ResourceErrorTests.fs` gets a test that a reload runs the loader again, and its comment (line 357) names the
  new function. The existing test of a failed reload (line 368) stays unchanged.

### Step 2: check a file before it is used (utils, zindex, genform)

No behaviour changes.

- Utils `Workbook.fs`: `getWorkbook source`, taken out of `getSheet` (line 139), returns all sheets of a workbook.
  `hiddenRowsWarnings` returns the warning of `hiddenRowsWarning` (line 166) for every sheet with hidden rows.
- ZIndex `Json.fs`: `checkCache<'T> path` reads a cache file as a stream and each record as a `'T`, one at a time. It
  returns an error for a file that is not a JSON array of objects, has no records or is incomplete, and for a record
  with a wrong value type or a missing field. A file of another kind lacks the fields, so it is refused too. A field
  that is present with the value null is accepted. `Json.getCache` does not change; it reads a missing field as null
  or zero.
- GenFORM `Resources.fs`: `sourceOnlyRegistry` is `defaultRegistry` (line 542) with empty G-Standaard products and an
  empty Kinderformularium index. `loadSourceOnly` loads it. A rules workbook can then be checked on a server without
  cache files.
- Tests: `hiddenRowsWarnings` with and without hidden rows; `checkCache` for a complete file and for each reason of
  refusal, with the faulty record after a correct one; `loadSourceOnly` for the workbook of the browser tests, for a
  file that is not a workbook and for a workbook without a required sheet. The tests of `checkCache` and
  `loadSourceOnly` are in `ResourceUploadTests.fs` in the prototype and move to the test projects of ZIndex and
  GenFORM. The tests of a wrong value type and of a missing field are new.

### Step 3: read an uploaded file before the original (zindex, zform, genform, server, mcp, docker)

A file in `data/upload` is used from the next start. Without that directory nothing changes.

- ZIndex `FilePath.fs`: `uploadDir`; `uploadedIn dir path` and `uploadedOr path`, which return the uploaded file, else
  the path; `uploadedRulesIn dir source` and `uploadedRulesOr source`, which return the uploaded workbook, else the
  source.
- The four readers of the cache files take `uploadedOr`: `GenPresProduct.fs` (line 82), `Substance.fs` (line 57),
  `DoseRule.fs` (line 496) and `ATCGroup.fs` (line 135). `FilePath.productCache` and its siblings keep returning the
  original, so `Json.clearCache` (line 42) never deletes an upload.
- ZForm `Utils.fs` (line 94) takes `uploadedRulesOr` for the Units and Frequencies sheets.
- GenFORM `Api.fs`: `getCachedProviderFrom logger getSource` asks for the source at every load. `getCachedProvider`
  (line 24) calls it with a fixed source, so the benchmark and the scripts that call it do not change.
- `Server.fs`: `Host.resourceProvider` (line 1112) takes `getSource`, and `main` (line 1454) passes
  `startup.Rules` through `uploadedRulesOr`.
- MCP `Program.fs` (line 46) takes `uploadedRulesOr`, because the MCP server reads the uploaded cache files too.
- `compose.yaml` mounts `./data/upload` on `/app/data/upload`. `DEVELOPMENT.md` adds the folder to the table of data
  kept outside the container (line 381) and says that an upload goes before the share and the spreadsheet, and that
  the share must still hold its required files. `CONTRIBUTING.md` notes the change in deployment.
- `CreateCache.fsx` deletes the original cache files and loads them again to build new ones. With an uploaded cache
  file it would read the upload instead. Its opening comment says that `data/upload` must hold no cache files.
- Tests: `uploadedIn` with and without an upload; `uploadedRulesIn` with and without an upload; a
  provider of `getCachedProviderFrom` asks for the source again on a reload.

### Step 4: store, list and restore the uploads (server)

- `ResourceUpload.fs`, new, after `LogAnalyzer.fs` in the project file:
  - the types `FileKind`, `StoredFile`, `PendingChange`, `FileUse`, `OriginalFile` and `FileStatus`, and the module
    `FileKind` with `all`, `isCache`, `key`, `ofKey` and `fileName`;
  - `listIn` lists the files with their upload, whether the upload is in use and what waits for the restart;
  - `storeIn` writes the content to a temporary file, checks it and activates it. A refused or broken upload changes
    nothing, and the temporary file is always removed;
  - `activateIn` replaces the upload. A cache file goes to `data/upload/pending` until the next start;
  - `restoreIn` removes the upload. A cache file that waits is dropped at once; for a cache file in use a marker file
    is written, and the upload is removed at the next start;
  - `applyPendingIn` applies the waiting changes;
  - `waitsForRestartIn` and `reloadUnlessWaiting` refuse a reload while a cache file waits.
- Tests, in a temporary directory: the tests of `ResourceUploadTests.fs` that call these functions.

### Step 5: the contract and its mapper (api, server)

- `Shared/Api.fs`, after the module `AdminCommand` (line 455): `ResourceFileKind`, `UploadedFile`, `PendingFile`,
  `ResourceFileUse`, `ResourceFileOriginal`, `ResourceFile`, the module `ResourceFileKind` with `key` and `maxBytes`,
  the size limit per kind, and `IResourceFileApi` with `listResourceFiles` and `restoreResourceFile`.
- `ServerApi.Mappers.ResourceFile.fs`, new, after `ServerApi.Mappers.Session.fs`: maps the types of step 4 to the
  contract.
- `ServerApi.Commands.fs`, after the module `AdminCommand`: the module `ResourceFileCommand` with `api`, which checks
  the admin token before each call. `api` takes the upload directory and the conversion to local time as parameters.
- `ResourceUpload.fs`: `originalOf`, which `api` uses to tell whether a cache file has an original.
- `StoredAt` is in UTC. The mapper converts it to the time zone of `GENPRES_TIME_ZONE`, so the settings page shows the
  local time of an upload.
- Tests: every kind maps to the contract and back with the same key; every stored file name starts with the contract
  key of its kind; the size limit of a cache file and of another file; a refused and an accepted token; a restore that
  cannot be written; the time of an upload in the given time zone; `originalOf` with and without the original file.

### Step 6: the endpoint and the start of the server (server)

- `ResourceUpload.fs`: `tryFindIn`, which returns the path of an upload that is not a cache file, `activeIn`, which
  returns the names of the uploaded files in use, and `sha256`, the hash of a file.
- `ResourceUpload.fs`: `applyPendingIn` also deletes the `.tmp` files in the upload directory, which stay there when the
  server stops during an upload. It does so also when there is no `pending` directory.
- `Server.fs`, `Http`: `receiveResourceFile`, for `POST /api/resource-file/<key>` with the admin token as bearer
  token. It is not in `ResourceUpload.fs`, because `Scripts/load.fsx` loads that file without ASP.NET. The token is
  checked before the body is read. The answers are 204 for a stored file, 200 with one warning per line, 401 for an
  invalid token, 404 for an unknown key, 413 for a file over the limit, 422 for a refused file and 500 when the file
  cannot be written. `Host` passes the size limit of the contract.
- Before `receiveResourceFile` reads the body, it sets the request body limit of that request to the size limit, through
  `IHttpMaxRequestBodySizeFeature`. Otherwise Kestrel refuses every body over its default limit of 30,000,000 bytes,
  and a cache file can be larger. The limit of the other requests does not change.
- The log: each upload, refusal and restore is one event in the resources log (`genpres_resources_*.log`), with the
  resource file and the client IP address, for an upload also the size and the SHA-256 hash of the content, and for a
  refusal the reason. The time is part of every event. The level is Warning, because a server with `GENPRES_LOG=w`
  does not write informative events. The message type goes beside `ServerLogging.Message` in `Logging.fs` (line 25).
  The client IP address of a restore comes from the request, so `IResourceFileApi` is built per request.
- `Server.fs`, `Host`:
  - `checkUpload` checks each kind: the rules with `loadSourceOnly` and without a logger, the localization with
    `Config.readLocalization` (line 706) and `checkLocalization`, the help settings with `Config.readHelp` (line 686),
    each cache file with `checkCache` for the type of its records. `checkLocalization` refuses a file whose columns are
    not Term and the six languages in their fixed order, or with a term that has too few columns, because the client
    reads each language from a fixed column. A rules workbook without dose rules is refused, which the user decided on
    2026-12-25: it loads without an error, and after a reload nothing could be prescribed;
  - `currentLocalization` and `withCurrentHelp` return the uploaded file, or the value of the start when there is none
    or it cannot be read. `CompositionRoot.compose` (line 14) and `createServerApi` (line 147) take the localization
    as a function, which only `getLocalization` calls. The settings are a function already, so the help settings are
    read inside it. The callers of `compose` in `StubAdapterTests.fs` and in `Scripts/ScenarioReplay.fsx` (line 120)
    change with it;
  - `applyPendingUploads` calls `applyPendingIn` and returns an error when a file cannot be written;
  - `build` (line 1119) takes the upload directory and `loadedRules`, refuses a reload while a cache file waits, passes
    the current localization and help settings to `createServerApi`, and mounts the endpoint and `IResourceFileApi`
    before `webApi` (line 1325).
    `IResourceFileApi` gets the conversion to the time zone of `GENPRES_TIME_ZONE`.
- `Server.fs`, `main`: `applyPendingUploads` runs before the banner, which names the uploaded files in use, and before
  `Host.resourceProvider`, which reads the first cache file. An error refuses the start with a message. The source
  function of step 3 also records the uploaded workbook of the last load, so the settings page can show that the rules
  wait for a reload.
- `Server.fs`, `Config.banner`: the section on the data files and rules names the uploaded files in use.
- `SECURITY.md`: the upload and the restore are gated by the admin token, like the other admin operations (line 132).
  `DEVELOPMENT.md` (line 924) adds the upload to the operations that `GENPRES_PASSWORD` gates, names the size limits
  and the limit that a reverse proxy can have, and says in the section on the log files that uploads are logged.
- Tests: `receiveResourceFile` for each status, with an upload directory that the test passes in; a request with an
  invalid token whose body is not read; on a running Kestrel server, a body over 30,000,000 bytes is stored and a body
  over a small limit that the test passes in gets a 413; `checkUpload` for a valid and a refused file of each kind, and
  for a rules workbook with a hidden row; `applyPendingIn` deletes the `.tmp` files, with and without a `pending`
  directory; the logged event of an upload, a refusal and a restore; the localization is read at each `getLocalization`
  call and not by `getSettings`; a listing through the server shows the time of an upload in the zone of
  `GENPRES_TIME_ZONE`.

### Step 7: the admin machine and the upload in the client (client)

- Client.Core `AdminMachine.fs`: the types `PickedFile` and `UploadProblem`; the messages `ListResourceFiles`,
  `UploadFiles` and `RestoreFile`; the effects `FetchResourceFiles`, `Upload` and `Restore`, and the landings of their
  answers. One listing, upload or restore runs at a time. After the last answer the files are listed again, also when
  an upload failed. A reload of the resources lists the files again too.
- Client.Core `ResourceFilePolicy.fs`, new, in `Policies`: `extension` and `tryMatch`, which matches the name of a
  picked file with a resource file. A name with an extension that only one resource file has matches by extension. The
  cache files share an extension, so there the start of the name decides. A `.demo` file is refused in production, and
  a `.cache` file in demo mode.
- `PickedFile` holds the size of the file. A file over `maxBytes` is not sent and becomes an `UploadProblem`.
- `Landing.Upload` carries the login attempt, as `Landing.Login` does. An answer of an earlier login is ignored.
- `Loads.fs`, `BusyPolicy.fs` (line 42), `ServerErrorPolicy.fs` and `Trail.fs` get the new load, error source,
  messages and effects. The trail holds the names of the files and never the token or the text of an error.
- Client `FileUpload.fs`, new, before `TabChannel.fs`: posts a file as the body of a request, so that the browser
  streams it. `App.fs` runs the three effects. They are in this step because the match on the effects in `App.fs` must
  stay complete.
- `ARCHITECTURE.md`: the table of the client layers (line 114) and the diagram (line 161) say that the client uploads a
  resource file with a plain HTTP request, next to the calls through Fable.Remoting.
- Tests: the tests of `AdminMachineTests.fs`, `BusyTests.fs` and `ServerErrorPolicyTests.fs`; the matching of
  names; and two new tests: an answer to an upload of an earlier login changes nothing while a new upload runs, and a
  file that is too large is reported and not sent, while the other picked files are.

### Step 8: the settings page lists and restores the files (client)

- `ResourceFileText.fs` in Client.Core names the resource files. `Terms.fs` and `localization.tsv` get the terms that
  this step shows.
- `ResourceFilePolicy.fs` gets `canRestore`, which decides whether an upload can be removed, with tests for each case.
  In the prototype the view decides this.
- `AppEnv.IResourceFiles` with the files, the listing and the restore; `App.fs` and `Client.fs` provide them.
- `Views/Settings.fs`: a table above the log files with, per resource file, the file in use, the change that waits for
  a restart, and a button that removes the upload after a confirmation. When the server
  has no original file, the confirmation says so.
- `Views/Settings.fs` gets a test id on the table of log files, and `Browser.fs` (line 1653) in the browser tests looks
  for the rows in that table, because the page now has two tables. The table of resource files gets a test id too, and
  the browser test of the login checks that it lists the seven files.
- Check in the browser, after picking the hospital and the department: the table with and without an upload, a restore,
  and the texts in each language. Also a restore, a new upload and another restore of the same cache file: the table
  then shows that the first upload is still in use and can be restored.

### Step 9: the settings page uploads files (client)

- `Views/Settings.fs`: a button that picks one or more files, a confirmation that names the resource files that are
  replaced, and a notice for each file that matches no resource file, is too large, is refused or has a warning.
- Client.Core `AdminMachine.fs`: `sortPicked` sorts the picked files into the uploads and the problems. The view uses it
  too, so the confirmation names only the files that are sent.
- Client.Core `ResourceFilePolicy.fs`: `uploadResult` reads the answer to an upload, in place of `FileUpload.fs`. It
  gives a clear reason when the connection fails, which was "HTTP status 0", and when the answer is an HTML page, such
  as the 413 answer of a reverse proxy.
- `AppEnv.IResourceFiles` gets the upload and its problems. `Terms.fs` and `localization.tsv` get the remaining terms.
- `ResourceUpload.fs`: `withoutPath` replaces the path of the file on the server in the reason of a refusal by "the
  uploaded file". The user decided this on 2026-12-25. For some sheets the reason also has the name of a function, such
  as `getRouteMapping`; that name stays.
- The test id of the file input in the prototype is not migrated, because no test uses it.
- Check in the browser, after picking the hospital and the department: an upload of each kind, two files for the same
  resource file, a refused file, a rules workbook with hidden rows, the reload after an upload of the rules, the
  refused reload while a cache file waits, and the restart. Once in production mode with the real cache files.
- Check an upload of a cache file through a reverse proxy: once with a body limit of the proxy below the size of the
  file, which gives a notice, and once with a higher limit, which stores the file.

This step resolves #2731.

## After the migration

The prototype worktree `GenPRES-resource-upload` and its branch `proto/resource-upload` are removed when the user
agrees.
