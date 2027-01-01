<p align="center">
  <img src="docs/icon.png" alt="AD LDAP Event Analyzer" width="112">
</p>

<h1 align="center">AD LDAP Event Analyzer</h1>

<p align="center">
  <b>Find every client that still binds to your domain controllers without signing, sealing or TLS - before you enforce LDAP signing and channel binding.</b><br>
  Reads the Directory Service event log &middot; changes nothing &middot; runs as a normal user &middot; one executable.
</p>

<p align="center">
  <img src="https://img.shields.io/badge/license-MIT-blue.svg" alt="MIT License">
  <a href="https://doi.org/10.5281/zenodo.25856145"><img src="https://zenodo.org/badge/DOI/10.5281/zenodo.25856145.svg" alt="DOI"></a>
  <img src="https://img.shields.io/badge/platform-Windows-0078D6.svg" alt="Windows">
  <img src="https://img.shields.io/badge/.NET%20Framework-4.5%2B-512BD4.svg" alt=".NET Framework 4.5+">
  <img src="https://img.shields.io/badge/elevation-not%20required-2ea44f.svg" alt="No elevation required">
  <a href="https://adinternalshub.com/"><img src="https://img.shields.io/badge/adinternalshub.com-0f6c7c.svg" alt="adinternalshub.com"></a>
</p>

<p align="center">
  <img src="docs/images/tour.gif" alt="A tour of AD LDAP Event Analyzer: dashboard, scan setup, clients, events, domain controllers and log" width="900">
</p>

---

## Download

**PowerShell, one line, no installer** (downloads the latest release into the current folder):

```powershell
iwr https://github.com/adinternalshub/ADLdapEventAnalyzer/releases/latest/download/ADLdapEventAnalyzer.exe -OutFile ADLdapEventAnalyzer.exe; .\ADLdapEventAnalyzer.exe
```

**winget** (once Microsoft has reviewed the package):

```powershell
winget install ADInternalsHub.ADLdapEventAnalyzer
```

**Scoop:**

```powershell
scoop install https://raw.githubusercontent.com/adinternalshub/ADLdapEventAnalyzer/main/packaging/scoop/adldapeventanalyzer.json
```

Or download `ADLdapEventAnalyzer.exe` (and the optional `ADLdapEventAnalyzer.exe.config`) from the
[**Releases**](https://github.com/adinternalshub/ADLdapEventAnalyzer/releases/latest) page. There is nothing to install.

**Check what you downloaded.** Every release lists the SHA-256 hash of each file. Compare it before you run the exe on a
server:

```powershell
Get-FileHash .\ADLdapEventAnalyzer.exe -Algorithm SHA256
```

Code signing: this tool is applying for free code signing from the [SignPath Foundation](https://signpath.org/) (see the
[code signing policy](CODE_SIGNING_POLICY.md)). Until that is approved, the exe is not signed, so Windows SmartScreen may
warn on first start. The hashes and the open build log on GitHub Actions show that the file is exactly what the public
source produced.

Want to build it yourself? See [Build](#build).

## How it compares

You can find these clients without this tool. Here is what each way costs you:

| | **AD LDAP Event Analyzer** | Event Viewer (filter on 2889) | Your own PowerShell script (`Get-WinEvent`) |
|---|---|---|---|
| Many DCs at once | **Yes**, in parallel, with a timeout per DC | One DC at a time | Yes, if you write the loop and the error handling |
| One row per client, with host name and accounts | **Yes** (reverse DNS with a forward check) | No, one line per bind | Only if you write the parsing and grouping |
| Source ports and bind type split out | **Yes** | Hidden in the event text | If you parse the XML |
| Channel binding events (3039-3041, 3074, 3075) and DC enforcement status | **Yes** | You read them yourself | If you add them |
| CSV and Excel export, scheduled `/scan` mode | **Yes** | Manual export per DC | If you build it |
| Install | One exe of about 190 KB | Built in | Built in |

Event Viewer is fine for a quick look at one DC. A script is fine if you enjoy maintaining it. This tool is for the week
before enforcement, when you need the full list from every DC and a clear owner for each client.

## Why this tool exists

Microsoft is moving Active Directory to **LDAP signing** and **LDAP channel binding** by default
([ADV190023](https://msrc.microsoft.com/update-guide/vulnerability/ADV190023),
[KB4520412](https://support.microsoft.com/topic/2020-2023-and-2024-ldap-channel-binding-and-ldap-signing-requirements-for-windows-kb4520412-ef185fb8-00f7-167d-744c-f299a66fc00a)).
New Windows Server 2025 domain controllers already require signing. The moment a DC requires it, every
application, appliance and script that still uses an unprotected bind stops working:

- a **simple bind** on port 389 without TLS sends the password across the network in clear text;
- a **SASL bind without signing** (Negotiate, Kerberos, NTLM) sends no password, but the rest of the session can be read, changed or relayed.

The domain controllers already know who these clients are. With diagnostic logging turned on, each DC writes
**event 2889** for every unprotected bind: the client IP address and port, the account, and the type of bind.
The problem is that the events are spread over many DCs, many days and thousands of entries.

**AD LDAP Event Analyzer** collects them from all the DCs you choose at the same time, turns them into one list
of clients with host names, and shows you what to fix first.

## Features

- **Discovery** of the forest, its domains and their domain controllers. Tick a whole domain or single DCs, **Select all / Select none**, or add a domain or DC by name.
- **Parallel collection** from many DCs at once, with a limit you set, a timeout per DC and a stop button. One slow or unreachable DC never blocks the others.
- **All the relevant events**: 2889 (each unprotected bind), 2887/2888 (24-hour summaries), 2886/3041 (DC start-up warnings), 3039/3040/3074/3075 (channel binding).
- **One row per client**: IP address, **resolved host name** (reverse DNS with a forward check), accounts, type of bind, number of binds, **source ports**, DCs, first and last seen.
- **Events view** with separate **Client IP**, **Client name** and **Client port** columns, filters and a link from each client to its events.
- **Domain controller view**: whether each DC requires LDAP signing and enforces channel binding, taken from its own events, plus the newest 24-hour counts.
- **Dashboard**: key numbers, binds per day by type, share of clear-text binds, top clients (host name / IP), top accounts, binds per DC.
- **Export** to CSV and to an Excel workbook (.xlsx, Excel is not needed to create it). Saved to `Desktop\ADLdapEventAnalyzer` by default.
- **Run log** with Info / Verbose / Debug levels, written next to the export. Optional raw event XML for troubleshooting.
- **Command-line mode** (`/scan`) for scheduled tasks, with exit codes.
- **Read-only**: it reads event logs and DNS. It changes nothing on the domain controllers or in the directory.

## Screenshots

| Scan setup | Clients |
|---|---|
| <img src="docs/images/scan-setup.png" alt="Scan setup" width="440"> | <img src="docs/images/clients.png" alt="Clients" width="440"> |
| **Events** | **Domain controllers** |
| <img src="docs/images/events.png" alt="Events" width="440"> | <img src="docs/images/domain-controllers.png" alt="Domain controllers" width="440"> |
| **Log** | **About** |
| <img src="docs/images/log.png" alt="Log" width="440"> | <img src="docs/images/about.png" alt="About" width="440"> |

The screenshots use the built-in sample data (`ADLdapEventAnalyzer.exe /demo`) from a lab forest.

## Requirements

| What | Detail |
|---|---|
| Operating system | Windows 10 / 11, or Windows Server 2012 R2 and later |
| Runtime | .NET Framework 4.5 or later (included in all supported Windows versions) |
| Rights | A normal domain account. **No local administrator rights and no "Run as administrator".** |
| Read access to the log | The account must be able to read the **Directory Service** log on each DC: membership of the domain group **Event Log Readers** (or Domain Admins). |
| Network | Remote event log access to the DCs (RPC). The **Remote Event Log Management** firewall rules must be enabled on the DCs. |
| Per-bind events | Event **2889** is written only when the DC's diagnostic value **16 LDAP Interface Events** is set to **2**. The summaries (2887/2888) and start-up warnings (2886/3041) are always written. |

Turn on event 2889 on a DC (as an administrator of that DC):

```bat
reg add HKLM\SYSTEM\CurrentControlSet\Services\NTDS\Diagnostics /v "16 LDAP Interface Events" /t REG_DWORD /d 2 /f
```

The change takes effect at once. Set it back to `0` when you have finished the investigation, as Microsoft recommends.
Channel binding events 3039, 3074 and 3075 also need diagnostic level 2 and a channel binding policy of
*When supported* or *Always*. See [docs/EVENTS.md](docs/EVENTS.md).

## Quick start

1. Double-click `ADLdapEventAnalyzer.exe` (do **not** use "Run as administrator").
2. **Scan setup** - the tool finds your forest, domains and DCs. Tick the DCs to scan. Press **Test access** to check that each DC can be read.
3. Choose the time range and the event groups, then press **Start scan**.
4. Read the **Dashboard**, then the **Clients** tab. Double-click a client to see its events.
5. The CSV files, the Excel workbook and the log are saved in `Desktop\ADLdapEventAnalyzer`.

## Command line

```text
ADLdapEventAnalyzer.exe                         open the window
ADLdapEventAnalyzer.exe /scan [options]         scan without a window and save the files

  /domain:<a,b>     domains to scan (default: your own domain)
  /forest           every domain in your forest
  /dc:<a,b>         only these domain controllers
  /days:<n>         time range in days, 0 = everything in the log (default 7)
  /max:<n>          maximum events per DC, 0 = no limit (default 5000)
  /parallel:<n>     DCs queried at the same time (default 8)
  /dns:<n>          name lookups at the same time (default 32)
  /timeout:<sec>    timeout per DC (default 120)
  /noresolve        do not resolve client addresses to host names
  /events:<list>    2889,summary,posture,cbt (default: all)
  /log:<level>      info, verbose or debug (default verbose)
  /out:<folder>     output folder (default: Desktop\ADLdapEventAnalyzer)
  /format:<f>       csv, xlsx or both (default both)
  /raw              also save the raw event XML
  /demo             open the window with sample data
  /?                help
```

Exit codes: `0` all DCs read, `1` some DCs failed or timed out (or the scan was stopped), `2` bad arguments or nothing to scan.

From a `cmd` prompt use `start /wait ADLdapEventAnalyzer.exe /scan ...` so the prompt waits for the result.
Examples and the full description of every option are in [docs/USAGE.md](docs/USAGE.md).

## Output

| File | Contents |
|---|---|
| `ADLdapEventAnalyzer_<domains>_<time>.xlsx` | Workbook with the sheets Summary, Clients, Events and DomainControllers. Header row frozen, filters on. |
| `ADLdapEventAnalyzer_<domains>_<time>_Clients.csv` | One row per client address: host name, accounts, type of bind, counts, ports, DCs, first/last seen. |
| `ADLdapEventAnalyzer_<domains>_<time>_Events.csv` | Every event read: time, DC, event ID, client IP, client name, client port, account, binding type. |
| `ADLdapEventAnalyzer_<domains>_<time>_DomainControllers.csv` | Status, timings, signing and channel binding posture, 24-hour counts per DC. |
| `ADLdapEventAnalyzer_<domains>_<time>_Summary.csv` | The key numbers of the run. |
| `ADLdapEventAnalyzer_<time>.log` | The run log. |

CSV files are UTF-8 with a byte order mark, so Excel opens them correctly. Cells that start with `=`, `+`, `-` or `@` are
prefixed so that a spreadsheet does not run them as formulas.

## How it works

1. **Discovery** uses the .NET directory classes (`System.DirectoryServices.ActiveDirectory`). No RSAT, no PowerShell modules.
2. **Collection** opens an `EventLogSession` to each selected DC and runs one XPath query on the `Directory Service` log, newest first, limited by time range and event IDs. A pool of workers queries several DCs at the same time; each DC has its own timeout, and the query is cancelled cleanly when the timeout or the stop button is hit.
3. **Parsing** reads the event properties (client `IP:port`, account, binding type) and falls back to the message text when needed. Binding type `0` is a SASL bind without signing, `1` is a simple bind without TLS.
4. **Grouping** merges the events by client address.
5. **Name resolution** looks up the PTR record of each client, in parallel and cached, then checks that the name resolves back to the same address. A name that does not point back is marked *unverified*.
6. **Posture** - the newest 2886/2887/2888/3041 events tell whether each DC requires signing and enforces channel binding.

## Build

The project builds with the compiler that is part of the .NET Framework on every Windows machine.

```bat
build.cmd
```

The output is `bin\ADLdapEventAnalyzer.exe` with its `.config` file. The GitHub workflow in
[.github/workflows/build.yml](.github/workflows/build.yml) runs the same script and attaches the exe to each release.

## Project layout

```text
ADLdapEventAnalyzer/
|- src/              sources: Program, MainForm, Collector, Discovery, Exporter, Charts, Theme, Models, Logger, Branding, Demo
|- res/              app.ico
|- Properties/       AssemblyInfo.cs
|- docs/             USAGE.md, EVENTS.md, images
|- lab/              Invoke-LdapBindLab.ps1 - creates known binds in a lab to test the tool
|- app.manifest      asInvoker (no elevation), DPI aware
|- build.cmd         build without Visual Studio
`- LICENSE           MIT
```

## Test it in a lab

[`lab/Invoke-LdapBindLab.ps1`](lab/Invoke-LdapBindLab.ps1) performs one bind of a chosen kind (simple in clear
text, StartTLS, signed or sealed Kerberos, LDAPS) against a lab DC. Run a few cases, scan, and check that each
unprotected bind appears with the right client, account and type. See [lab/README.md](lab/README.md).

## Contributing and security

Issues and pull requests are welcome - see [CONTRIBUTING.md](CONTRIBUTING.md). Please report security issues
privately as described in [SECURITY.md](SECURITY.md). Exports contain host names, IP addresses and account names:
treat them as confidential and never attach real ones to a public issue.

## License

Released under the [MIT License](LICENSE). &copy; 2026 Jinish Kunjilikkattil.

## Author

**Jinish Kunjilikkattil** - [adinternalshub.com](https://adinternalshub.com/) - support@adinternalshub.com
Part of the **ADInternals Hub** collection of Active Directory engineering tools.
