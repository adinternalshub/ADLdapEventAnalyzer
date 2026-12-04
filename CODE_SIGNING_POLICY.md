# Code signing policy

This policy covers the Windows files that AD LDAP Event Analyzer publishes on the
[Releases](https://github.com/adinternalshub/ADLdapEventAnalyzer/releases) page: `ADLdapEventAnalyzer.exe` and `ADLdapEventAnalyzer.exe.config`.

## Status

AD LDAP Event Analyzer is applying to the [SignPath Foundation](https://signpath.org/) open-source program. Once the application
is approved, release builds will carry this line:

> Free code signing provided by [SignPath.io](https://signpath.io), certificate by [SignPath Foundation](https://signpath.org).

Until then, release files are unsigned. Every release lists the SHA-256 hash of each file.

## How a release is built

- Every release file is built by GitHub Actions ([`build.yml`](.github/workflows/build.yml)) from a tag in this public
  repository, with the .NET Framework compiler that ships with Windows. Nothing is built or signed on a personal computer.
- Only files built from this repository's source are signed. No third-party binaries are included.

## Team roles

| Role | Who |
|---|---|
| Committers and reviewers | [Jinish Kunjilikkattil (@adinternalshub)](https://github.com/adinternalshub) |
| Approvers (approve each signing request) | [Jinish Kunjilikkattil (@adinternalshub)](https://github.com/adinternalshub) |

All team members use multi-factor authentication on GitHub and SignPath.

## Privacy

It reads the Directory Service event log of the domain controllers you select and does reverse and forward DNS lookups for client addresses. It sends nothing anywhere else: no telemetry, no update check, no phone-home. Reports and exports are written only where you save them.

## Contact

Report a problem with a signed file to support@adinternalshub.com, or see [SECURITY.md](SECURITY.md).
