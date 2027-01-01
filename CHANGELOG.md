# Changelog

All notable changes to this project are documented here. This project adheres to
[Semantic Versioning](https://semver.org/).

## [1.0.1] - 2027-01-01
### Added
- `PRIVACY.md`: what the tool reads and stores, where, retention and deletion, and your controls.
- `CITATION.cff` with the author's ORCID iD, so GitHub shows **Cite this repository**. Releases are archived on Zenodo with a DOI.
- `CODE_SIGNING_POLICY.md`, winget and Scoop manifests, and one-line install instructions in the README.
- Every release lists the SHA-256 hash of each file.

No change to what the tool does.

## [1.0.0] - 2026-11-26
### Added
- First public release under the MIT License.
- Discovery of the forest, its domains and their domain controllers; per-domain and per-DC selection with Select all / Select none; add a domain or a single DC by name; Test access per DC.
- Parallel collection of events 2886, 2887, 2888, 2889, 3039, 3040, 3041, 3074 and 3075 from the Directory Service log, with a limit on parallel DCs, a timeout per DC, a maximum number of events per DC and a stop button.
- Parsing of the client address and port, account and binding type, with a fallback to the message text.
- Grouping by client address; reverse DNS name resolution (parallel, cached, with a forward check).
- Separate Client IP, Client name and Client port columns in the Events view and export; source ports per client in the Clients view and export.
- Signing and channel binding posture per DC from its own events, with the newest 24-hour counts.
- Dashboard: key numbers, binds per day by type, share of clear-text binds, top clients (host name / IP), top accounts, binds per DC.
- Export to CSV (UTF-8, formula-safe) and to an Excel workbook (.xlsx), saved to `Desktop\ADLdapEventAnalyzer` by default.
- Run log with Info / Verbose / Debug levels, written next to the export; optional raw event XML.
- Command-line mode (`/scan`) with exit codes, and `/demo` sample data.
- Runs as the signed-in user (`asInvoker` manifest); no elevation needed.
- Lab script `lab/Invoke-LdapBindLab.ps1` to create known binds for testing.
