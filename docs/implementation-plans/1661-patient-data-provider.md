# Implementation plan for issue #1661: the hospital patient data provider and the user registry

2026-12-15. Drafted for review. Function names and line numbers are from `master` at `cdbf3854`. The code was
prototyped first in the worktree `GenPRES-1661-patient-data-provider`, which is based on `18c28cf5`, 43 commits
behind `master`. This plan migrates that prototype.

## Problem description

The server has stub adapters only for the external systems (#1661). This plan covers two of the four ports the issue
names: the patient data port (`EhrPatientPort`, `ServerApi.Ports.fs:203`) and the user registry
(`UserRegistryPort`, line 199). Both read the hospital's MV6 database, or the data platform's copy of it in the
schema `icc_mv6`. The identity provider (Entra ID) and the mail service stay stubs, and production still switches
the session port off, so this plan does not close #1661.

## Approaches considered

Where the code that reads the source lives:

1. In the server, beside `ServerApi.SqlAdapters.fs`.
2. In a new Infrastructure library, `Informedica.DataServices.Lib`, with the pure mapping apart from the SQL, and
   only the port adapters in the server.

How the source is reached: SqlProvider (type provider, schema cache), or plain ADO.NET with
`Microsoft.Data.SqlClient`.

How MV6 and the data platform differ: two sets of queries, or one template with the schema name and the filter on
the current row version.

How a source is chosen: one setting for both ports, or a setting for each port that shares the connection strings.

How the composition root gets the sources: `makeAppEnvWith` takes them as two more parameters, which every caller
passes; or a new function takes them, and `makeAppEnvWith` calls it with neither.

## Chosen approach

The approach of the prototype:

- **A new library, `Informedica.DataServices.Lib`**, in the Infrastructure ring. It references GenCORE only.
  `Types.fs` holds the source rows; `Mapping.fs` and `Users.fs` map the rows, pure; `Sql.fs` holds the queries and
  the reads; `PatientDataProvider.fs` and `UserRegistry.fs` combine them. A test project,
  `Informedica.DataServices.Tests`, goes with it.
- **Plain ADO.NET with `Microsoft.Data.SqlClient`**, in the `Main` Paket group. Parameters are SQL parameters; the
  parameter ids are integers from the mapping file and are inlined.
- **One query template for both sources**: the queries follow MV6 and take the schema name, `dbo` or `icc_mv6`;
  the data platform is read like MV6, without its row version columns. MV6 reads the patient data from the
  production and the archive database and merges them; the users and the user log come from the production
  database only.
- **A setting for each port**: `GENPRES_PATIENT_DATA` and `GENPRES_USER_REGISTRY`, each `mv6` or `dataplatform`;
  unset keeps the stub. Both use `GENPRES_PATIENT_DATA_CONNECTION` and, for `mv6`,
  `GENPRES_PATIENT_DATA_ARCHIVE_CONNECTION`. An unknown value or a missing connection string refuses the start.
- **`makeAppEnvWithSources`** takes the patient data source and the user registry source; `makeAppEnvWith` keeps
  its signature and calls it with `None` for both, so its callers in the tests do not change.
- **The mapping is data, in a file on the share**, read at startup like the rules, the localization and the cache
  files: the parameter id of each value (the weights by kind, the birth weight, the height, the birth date, the
  gestational age and the gender), the department of each logical unit and the role of each user type. The code
  holds no ids, no unit names and no user types.
- **The gender is a signal**, read by its parameter id like the other values; the `GenderID` column of `Patients` and
  the gender map of the prototype go.
- **A read that fails gives no patient or no standing**, with a warning that never holds the patient id or the
  login: the session opens without EHR data (UC-1, 6a), and a launch without a standing is refused.
- **The role of a user** comes from the user types of the user's profiles, read through the role tables
  (`Roles_UserRoles`, `Roles_Profiles`, `Roles_ProfileConfigurations`, `t_UsersType`), not from `Users.UserTypeID`.
  The mapping file gives each user type its role, prescriber or reader. A user with a prescriber type is a
  prescriber, else a user with a reader type is a reader. A user with no listed type, or without a profile, gets no
  role, so the launch is refused.
- **The active patient** is the patient whose file the user has open in `UsersPatientsLog`: the entry without a
  `ToTime` with the latest `FromTime`, opened at most `UserRegistry.maxOpenAge` (24 hours) ago, so an entry left
  open by a crash does not stay active.
- **Integration tests run when `GENPRES_PATIENT_DATA_IT*` is set**, and are skipped otherwise.
- **The documentation says "hospital patient data provider"** in place of "patient data platform", and the old
  statements that GenPRES never reads MetaVision go from `docs/roadmap/feature-patient-persistence.md`.

The changes from the review of the prototype (2026-12-15) are in the prototype. One is left: the fully qualified
names `Informedica.DataServices.Lib.Users.RegisteredUser` and `Informedica.DataServices.Lib.Users.Role` in
`UserMapper.toUserContext` (prototype `ServerApi.Mappers.Session.fs` lines 195, 203 and 204). They are replaced by
an open of `Informedica.DataServices.Lib` in the prototype before step 6.

The mapping file, the gender as a signal and the removal of `Parameters.fs` and `Mapping.defaultSettings` are not
in the prototype yet. They are built there, with their tests, before step 2.

The server has no tests in the prototype yet. The tests of steps 4 and 6 are written in the prototype and pass there
before the step that moves them.

## Confidence

Medium. The prototype builds, the library tests pass (27 passed, 3 integration tests skipped) and the server tests
pass. It has not run against a real MV6 or data platform database. The open points below are facts about the source
that only the hospital can confirm; they change the mapping file or a filter, not the structure. The content of the
mapping file (the parameter ids and the unit names) is the hospital's configuration and not part of this plan.

## Open points for the user

- Which entries of `UsersPatientsLog` count for the active patient. The query takes the latest entry of the user
  without a `ToTime`, whatever the entry is. The table also has the columns `LogType`, `StatusFlag` and
  `SourceOfAccess`, but nothing in the code or in the cached schemas says what they hold. So it is not known whether
  the log has entries other than a user opening a patient file, nor whether one of these columns tells such entries
  apart. A query on the MV6 database that lists the values of the three columns, with the hospital's explanation of
  each value, answers this.
- Whether `t_UsersType`, the role tables and `UsersPatientsLog` exist on the data platform: its cached schema does
  not have them.
- Whether the user types of a user's profiles agree with the user type on the user (`Users.UserTypeID`), which
  AfsprakenProgramma 2019 read. A query on the MV6 database that compares the two for every active user answers this;
  it cannot be run now.

Steps 5 and 6 do not wait for these answers. A change to the active-patient query that follows from them is a step
of its own.

## Steps

Each step is one pull request that addresses #1661, with its tests moved from the prototype. Until step 4 no setting
selects the new library, and the server behaves as before. Step 2 goes over the 200-line limit on shipped code under
`src/`, and its pull request says so: it brings a new library with its types and its pure mapping, about 320 lines.

### Step 1: "hospital patient data provider" in the documentation (docs)

- The documents that say "patient data platform", "the platform" or `PatientDataPlatform` say "hospital patient data
  provider", "patient data provider" or `PatientDataProvider`: the implementation plans 516, 605, 622, 635, 646, 667,
  976, 986, 1075, 1599 and 1616; `docs/roadmap/` (backlog, feature-patient-persistence, fit-gap-ap2019-vs-genpres,
  modular-design-discussion, mvpap2019-gap-overview); `docs/scenarios/integration/` (the V8 document, README,
  actors-and-edges, uc-01, uc-02, uc-03, uc-07, uc-12, and `Integration.fsx`); `docs/security/threat-model.md`;
  `docs/user-guide/testing-workflows.md`.
- `docs/roadmap/feature-patient-persistence.md`, every place that says GenPRES never reads MetaVision: line 5, line
  81, § 4 (GenPRES reads the patient data, read-only, from the hospital patient data provider; it never writes to it
  and never calls back into the main application), § 6 (lines 99 and 100), § 7 criterion 6 (line 110) and § 8
  (line 117).

### Step 2: the library with the patient mapping (dataservices)

- `src/Informedica.DataServices.Lib/`: the project, referencing `Informedica.GenCORE.Lib`; `Types.fs`
  (`ParameterIds`, `AdmissionRow`, `SignalValue`, `SignalRow`, `SourceRecord`) and `Mapping.fs`: the settings
  that hold the parameter ids and the departments of the logical units, without defaults in the code; the parse of
  the mapping file into the settings, with its errors as `SettingsError`; and the mapping of a record to a patient,
  the gender from its signal (`MappingError`, `currentAdmission`, `department`, `name`, `latest`, `weightValue`,
  `heightValue`, `birthDate`, `gestationalAge`, `weight`, `height`, `toPatient`, and the functions the prototype
  adds for the file and the gender).
- `tests/Informedica.DataServices.Tests/`: `Main.fs` and `MappingTests.fs`, without the tests of the
  provider.
- `data/config/patient-data.json`, the demo mapping file, which a test of `MappingTests.fs` parses; its `!` line in
  `.gitignore`, and the comment on `data/config` in `.dockerignore`.
- `GenPRES.sln`, and `.gitignore` with the `!` lines of both folders.
- `scripts/DependencyRule.fsx` (line 50): `Informedica.DataServices.Lib` in `Ring.Infrastructure`. The diagram in
  `ARCHITECTURE.md` is regenerated with `dotnet fsi scripts/ProjectGraph.fsx --write`, which CI checks
  (`.github/workflows/build.yml:87`).
- The scope `dataservices`: in `.husky/scripts/commit-lint.fsx` (line 10) and in the list of library scopes in
  `.github/instructions/commit-message.instructions.md` (line 37).

### Step 3: reading the patient from the source (dataservices)

- `paket.dependencies`: `Microsoft.Data.SqlClient ~> 6` in the `Main` group; `paket.lock`; the library's
  `paket.references`. `CONTRIBUTING.md` notes the new dependency, as it does Npgsql (line 153).
- `Types.fs`: `PatientDataSource`, the source the patient data is read from.
- `Sql.fs`: `mv6`, `dataPlatform`, `admissionsQuery`, `idList`, `signalsQuery` (the parameter ids from
  the settings), `readAll`,
  `addHospitalNumber`, `run`, `readAdmissions`, `readSignals`, `readRecord`.
- `PatientDataProvider.fs`: `ReadError`, `isHospitalNumber`, `merge`, `fetch`, `read`.
- Tests: `SqlTests.fs` (the patient queries), the provider tests of `MappingTests.fs` (a hospital number is seven
  digits, a patient id that is not one never reaches the source, an unreachable source is a `SourceFailed`, merge),
  and the two patient tests of `IntegrationTests.fs`.

### Step 4: the patient data port on the source (server, config)

- `Informedica.GenPRES.Server.fsproj`: the reference to `Informedica.DataServices.Lib`;
  `ServerApi.PatientDataAdapter.fs` after `ServerApi.StubAdapters.fs` (line 24), with `PatientDataAdapter.timeout`
  and `PatientDataAdapter.portAt`.
- The mapping file, `config/patient-data.json`, is read at startup as the help settings are: `Config.Literals` gets
  `PatientDataFileName` beside `HelpFileName` (`Server.fs:302`), and `Config.patientDataFileIn dir` joins it with
  `ConfigDirName`, as `helpFileIn` does (line 316). The directory is the share when `GENPRES_SHARE` is set, else the
  data folder (line 1050), so a share installation does not read the demo file in the image. The prototype, which
  has no share, reads `data/config/patient-data.json`. The start is refused when `GENPRES_PATIENT_DATA` is set and
  the file is missing or cannot be parsed.
- `Server.fs`: `Settings.PatientData`, `PatientDataConnection` and `PatientDataArchiveConnection` (after `Location`,
  line 69), read in `fromEnv` (line 431); `Config.sourceOf` and `Config.patientDataSource`; the check in
  `validateStartup` after the time zone (line 373), and its comment (line 364); the banner (line 540); the source
  passed to `makeAppEnvWithSources` (line 847).
- `ServerApi.Adapters.fs`: `makeAppEnvWithSources` takes the patient data source, with the parameters of
  `makeAppEnvWith` (line 343), and uses `PatientDataAdapter.portAt` in place of `StubEhrPatient.portAt` (line 459)
  when it is set. `makeAppEnvWith` calls it with `None`.
- `ARCHITECTURE.md`: the diagram regenerated with `ProjectGraph.fsx --write`, for the server's new reference.
- `DEVELOPMENT.md`: the three keys in the list of environment keys (line 647) and a paragraph on them.
- Tests, written in the prototype first: `ConfigTests.fs`: unset is the stub, `mv6` needs both connection strings,
  `dataplatform` one, an unknown value refuses the start, `fromEnv` reads the keys. The port over a source that
  cannot be read gives no patient and a warning without the patient id. A missing or unparsable mapping file
  refuses the start.

### Step 5: the user registry in the library (dataservices)

- `Types.fs`: `Role`; `UserRow`, a row per user type of the user, with its `UserId`. `Users.fs`: `RegisteredUser`,
  `normalizeLogin`, `role`, `toRegisteredUser`.
- `Mapping.fs`: `Settings.UserTypes`, the role of each user type, read from `userTypes` in the mapping file, with
  `SettingsError.UnknownRole`; `fullName` in place of `name`, shared with `Users`. `data/config/patient-data.json`:
  `userTypes` with Artsen and Supervisor as prescribers.
- `Sql.fs`: `loginCondition`, `usersQuery`, `domainLoginPattern`, `addLogin`, `readUsers`, `activePatientQuery`,
  `readActivePatient`. `UserRegistry.fs`: `connectionOf`, `read`, `maxOpenAge`, `activePatient`.
- Tests: `UsersTests.fs`, the user tests of `SqlTests.fs`, and the user test of `IntegrationTests.fs`.

### Step 6: the user registry port on the source (server, config)

- `ServerApi.PatientDataAdapter.fs`, renamed to `ServerApi.SourceAdapters.fs` as it holds both adapters over a
  `PatientDataSource`, and its tests to `SourceAdaptersTests.fs`: `UserRegistryAdapter` with `standing`, `port` and
  `activePatientFrom`. A user without a mail address gets an empty address and a warning.
- `ServerApi.Mappers.Session.fs`: `UserMapper.toUserContext`, which maps a registered user and the identity to the
  user of a session.
- `ServerApi.Session.fs`: `LocalDate.localTime` (line 406), the time in a time zone of a moment in UTC; `ofUtc`
  takes its date.
- `Server.fs`: `Settings.UserRegistry` read from `GENPRES_USER_REGISTRY`; `Config.userRegistry`, the source with the
  mapping, through `withMapping`, which `patientData` shares; the check in `validateStartup`; the banner. The mapping
  file is read when either `GENPRES_PATIENT_DATA` or `GENPRES_USER_REGISTRY` is set, as the user registry takes the
  roles of the user types from it.
- `ServerApi.Adapters.fs`: `makeAppEnvWithSources` takes the user registry source and uses `UserRegistryAdapter.port`
  in place of `directory.registry` (line 456) when it is set; the active patient is read in the local time of `zone`
  through `LocalDate.localTime`. `makeAppEnvWith` passes `None` for it too.
- `DEVELOPMENT.md`: `GENPRES_USER_REGISTRY` in the list of environment keys.
- Tests: `ConfigTests.fs` for `GENPRES_USER_REGISTRY`; the mapping of a registered
  user to a standing (the role, the empty mail address with its warning); the port over a source that cannot be read
  gives no standing and a warning without the login; a launch without a standing is refused.

After step 6 the prototype worktree and its branch are removed. The identity provider, the mail service and the
session port in production remain open in #1661.
