# Security Policy

## Overview

GenPRES is a medical decision support system for medication safety in pediatric and adult care. Security vulnerabilities in this software could directly impact patient safety. We take security extremely seriously and appreciate responsible disclosure of any security issues.

The current document is a first draft and will be expanded over time to include more details on our security practices, vulnerability management, and best practices for contributors.

## Supported Versions

| Version | Supported          | Status        |
| ------- | ------------------ | ------------- |
| 0.1.x-alpha (current line, see `Directory.Build.props`) | :white_check_mark: | Pre-release, active development |
| Older pre-releases | :x: | Not supported |

Versions are derived by EasyBuild.ShipIt from the commit history; see [DEVELOPMENT.md](DEVELOPMENT.md#changelog--release-automation-easybuildshipit).

## Reporting a Vulnerability

**DO NOT** open a public issue for security vulnerabilities.

### Responsible Disclosure Process

1. **Report privately** via one of these methods:
   - GitHub Security Advisories (preferred): Use the "Report a vulnerability" button in the Security tab

2. **Include in your report:**
   - Description of the vulnerability
   - Steps to reproduce the issue
   - Potential impact (especially related to patient safety)
   - Affected versions
   - Suggested fix (if available)
   - Whether you plan to publicly disclose (and timeline)

3. **Expected response timeline:**
   - GenPRES is maintained by a small team. We respond as soon as possible and keep you informed while we assess and fix the issue.
   - **Security patch release**: Based on severity

4. **Coordinated disclosure:**
   - We will work with you to understand and validate the issue
   - We will develop and test a fix
   - We will coordinate public disclosure timing
   - We will credit you in the security advisory (unless you prefer to remain anonymous)

## Security Vulnerability Severity

We handle reports in order of severity: the more severe the issue, the higher its priority. We do our best to address every report as soon as possible, but cannot guarantee fixed response times.

### Critical (CVE Score 9.0-10.0)

- Remote code execution
- Privilege escalation
- Patient data exposure

### High (CVE Score 7.0-8.9)

- Authentication bypass
- Authorization bypass
- Sensitive data leakage

### Medium (CVE Score 4.0-6.9)

- Information disclosure
- Denial of service

### Low (CVE Score 0.1-3.9)

- Minor information disclosure
- Configuration issues

## Security Best Practices for Contributors

### Code Security

- Never commit sensitive data (credentials, API keys, patient data)
- Use parameterized queries (SQL injection prevention)
- Validate and sanitize all user inputs
- Follow principle of least privilege
- Review [CONTRIBUTING.md](CONTRIBUTING.md) for secure coding guidelines

### Dependency Management

- Keep dependencies up to date
- Review dependency security advisories
- Use Dependabot or similar tools
- Audit third-party packages regularly

### Medical Device Compliance

- Follow MDR (EU Medical Device Regulation 2017/745) security requirements
- Maintain audit logs for all security-relevant events
- Implement access controls appropriate for medical software
- Ensure GDPR compliance for patient data

### Authentication & Authorization

- Implement secure session management
- Use strong password policies
- Support multi-factor authentication where applicable
- Implement proper role-based access control (RBAC)

### Data Protection

- Encrypt sensitive data at rest and in transit
- Implement secure key management
- Follow data minimization principles
- Ensure secure backup and recovery procedures

## Security Measures in GenPRES

> A full posture assessment of GenPRES with file:line evidence, severity per
> deployment context (dev / on-prem / SaaS), MDR / 21 CFR Part 11 mapping,
> and a remediation roadmap is maintained in
> [`docs/security/2026-04-10-security-review.md`](docs/security/2026-04-10-security-review.md).
> The list below is the high-level summary; refer to the security review
> for the authoritative state. The threats themselves, by STRIDE category,
> are kept in [`docs/security/threat-model.md`](docs/security/threat-model.md).

### Current Security Controls

1. **Input Validation**
   - Comprehensive validation of all medication orders
   - Unit of measure validation
   - Dosage range validation
   - Type-safe F# domain modeling
   - `LogAnalyzer` enforces a strict regex allow-list (`^genpres_[A-Za-z0-9_]+\.log$`) on log filenames, explicitly rejects path-traversal segments (`..`, `/`, `\`), and applies a 50 MB size cap

2. **Authentication & token handling**
   - Admin password compared with `CryptographicOperations.FixedTimeEquals` (constant-time, no per-character timing leak), once, at `AdminCommand.ValidatePassword`
   - Every other admin operation (`ListLogFiles`, `AnalyzeLogFile`, `ReloadResources`) is gated by the short-lived HMAC-SHA256 token (1-hour TTL) that exchange issued, signed under the server's mode, so a token of a demo or development server never verifies on a production server that shares its password; signature verification uses `FixedTimeEquals`; the password never travels again
   - The upload, the list and the restore of the resource files (`POST /api/resource-file/<key>` and `IResourceFileApi`) are gated by the same token. The token of an upload is checked before the body is read, the size of the body is limited per resource file, and the content is checked before the server uses the file
   - Auth token kept in browser memory only — never persisted to `localStorage` / `sessionStorage`; cleared on logout
   - Server fails closed: when `GENPRES_PASSWORD` is unset (or empty / whitespace) all admin operations are rejected
   - **Production password policy enforced at startup**: when `GENPRES_PROD=1`, the server refuses to bind any HTTP listener if `GENPRES_PASSWORD` is shorter than 16 characters. A missing, empty or whitespace-only password starts the server with every admin operation disabled and prints a warning. Operators must inject a CSPRNG-generated value (e.g. `openssl rand -base64 32`)

3. **Logging**
   - Calculation operations and requests logged (operational logging)
   - Error conditions recorded
   - Debug logging (`GENPRES_LOG=d`) and debug mode (`GENPRES_DEBUG=1`) refuse the start in production (`GENPRES_PROD=1`)
   - *The audit of who did what is the `audit_entry` table of the session store ([ADR-0007](docs/adr/0007-session-persistence.md)): every launch, Session opening and ending, signature committed or refused, failed PIN entry and PIN change, written in the same transaction as the act. It is written on SQLite in demo mode and on PostgreSQL in production, where launches are refused until the scope decision (#580), and nothing reads it back yet (#824). It is not tamper-evident; a tamper-evident audit trail is a §7.2 remediation item, see [security review F1](docs/security/2026-04-10-security-review.md#f1--no-tamper-evident-audit-trail)*

4. **Data Privacy**
   - Patient data is persisted by the session store ([ADR-0007](docs/adr/0007-session-persistence.md)) and in the log files. The store keeps the signed order plan versions with the patient they were signed on (name and date of birth included), the EHR data each Session opened on, and the weight, height and gestational age measured in a Session. It runs on SQLite in demo and development and on PostgreSQL in production (`GENPRES_DB_ENGINE=postgres`); a production server refuses a SQLite store, and until the scope decision (#580) refuses every launch, Session and signature. The order log holds age, weight and the order; handle `data/logs` as patient data
   - *No retention limit yet: every store table is insert-only and no row is ever deleted. The retention period, and the legal basis for keeping what the audit records, are open questions of plan 516, to be answered before production stores patient data (#580)*
   - GDPR-compliant data handling
   - Secure communication channels
   - **Secrets redacted in startup banner**: `GENPRES_URL_ID` is masked to its last-5 characters prefixed with `***`; `GENPRES_PASSWORD` is shown only as `***` or `NOT SET`; `GENPRES_CLIENT_SECRET`, `GENPRES_DB_CONNECTION` and the two patient data connection strings are shown only as set or unset. The full proprietary Sheet ID never reaches logs, screenshots, or bug reports

5. **Code Security**
   - Type-safe F# implementation
   - Immutable data structures
   - Comprehensive test coverage
   - **Newtonsoft.Json `TypeNameHandling`** is pinned to `None` in `Informedica.Utils.Lib/Json.fs` and guarded by three Expecto regression tests in the `JsonSecurity` sub-module — eliminates the canonical gadget-chain RCE vector by default. A SECURITY block-comment documents the policy; opting in to polymorphic deserialization requires a local `SerializationBinder` allow-list, never a global setting change

6. **Dependency Management**
   - Dependencies pinned via `paket.lock` and `package-lock.json`; updates are reviewed manually
   - **Dependabot security updates** are enabled for the client's npm dependencies and open a pull request per advisory; they do not cover the .NET side, since Dependabot cannot read Paket's lock file
   - **An SPDX 2.2 SBOM** of the release bundle (the server publish output and the client bundle) is attached to each GitHub Release by the `publish-sbom` job in `.github/workflows/tag-release.yml`, and it lists the NuGet and the npm packages that ship
   - **An SPDX 2.2 SBOM of the container image** for each architecture (`genpres-<tag>.image-amd64.spdx.json` and `genpres-<tag>.image-arm64.spdx.json`) is attached to the same release. syft makes it from the image that passed the smoke tests, so it lists the base image layers with their operating system packages, `tini` among them, and the .NET runtime. The `Dockerfile` pins the runtime base image by digest and the release notes record that digest. Dependabot proposes a new digest in a pull request, so the base image changes only through a reviewed change
   - **osv-scanner** checks the SBOMs for known vulnerabilities when the release is made, and `.github/workflows/sbom-scan.yml` checks the bundle and image SBOMs of the newest release every week and keeps a tracking issue of the findings. A finding assessed as acceptable is listed in `osv-scanner.toml` with its reason and a date by which it is assessed again, so the scans leave it out of the report until then
   - No secret scanning (see the checklist below and [security review E8](docs/security/2026-04-10-security-review.md#e8--no-automated-secret-scanning))

7. **Build & Deployment**
   - **Proprietary `GENPRES_URL_ID` is never baked into the published Docker image** — the `Dockerfile` declares `ENV GENPRES_URL_ID=` / `ENV GENPRES_PASSWORD=` with empty defaults so the variables remain discoverable in container management UIs (Plesk, Portainer, Kubernetes manifests). Operators inject the real values at runtime via `docker run -e`, Docker secret, or Kubernetes secret
   - `.env` is gitignored (opt-in `.gitignore` strategy) and never tracked
   - Pre-commit hooks (Husky + Fantomas + markdown-lint) prevent unformatted code from being committed
   - Documented production password policy in `.env.example` and `DEVELOPMENT.md` (Password policy section)

### Security Practices: in place and missing

- [x] **Dependency advisories** — Dependabot security updates on the client's npm packages, and osv-scanner over the SBOMs of each release, for the NuGet and the npm packages and for the packages of the container image, at the release and every week
- [x] **Security-focused code reviews** — the [security review of 2026-04-10](docs/security/2026-04-10-security-review.md) and the [baseline in force](docs/security/security-baseline.md) it produced
- [x] **Threat model** — [STRIDE threat model](docs/security/threat-model.md), a living document revised in a pull request whenever a threat or a mitigation comes to mind
- [ ] **Secret scanning** — no `gitleaks` or equivalent in the pre-commit hook or in CI ([E8](docs/security/2026-04-10-security-review.md#e8--no-automated-secret-scanning))
- [x] **SBOM generation** — an SPDX 2.2 SBOM of the release bundle, and one of the container image for each architecture, attached to each GitHub Release
- [ ] **Advisory checks for the .NET dependencies** — osv-scanner checks the NuGet packages only in the SBOMs of a release. Dependabot does not read `paket.lock`, so no check runs before a release and no pull request is opened for an advisory
- [ ] **Penetration testing** — the review of 2026-04-10 was static with light dynamic verification only; nothing has probed a running deployment
- [ ] **Security certification for medical device software** — tracked with the rest of the MDR work, outside this repository

## Security Incident Response

In the event of a confirmed security incident:

1. **Containment**: Immediate actions to limit impact
2. **Assessment**: Full scope and impact analysis
3. **Remediation**: Fix development and testing
4. **Notification**: Inform affected parties
5. **Documentation**: Record the incident and how it was resolved
6. **Post-mortem**: Lessons learned and process improvements

## Regulatory Compliance

GenPRES is not MDR certified yet. Development is aimed at meeting the EU Medical Device Regulation (MDR 2017/745) and the GDPR; the applicable ISO / NEN standards will be added when the regulatory strategy is settled.

## Recognition

We believe in recognizing security researchers who help keep GenPRES secure:

- Public acknowledgment in security advisories (with permission)
- Credit in CHANGELOG.md for security fixes
- Recognition in the release notes

We currently do not offer a bug bounty program but greatly appreciate responsible disclosure.

## Questions

For non-security questions about GenPRES, please use:

- GitHub Issues for bugs and features
- GitHub Discussions for questions and ideas
- See [SUPPORT.md](SUPPORT.md) for more information

## Updates to This Policy

This security policy may be updated periodically. Check the commit history for changes.
