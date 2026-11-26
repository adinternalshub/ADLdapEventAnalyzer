# Using AD LDAP Event Analyzer

This guide explains every part of the window and every command-line option.

## 1. Before the first scan

| Step | Where | Why |
|---|---|---|
| Set `16 LDAP Interface Events` = `2` | Registry of each DC: `HKLM\SYSTEM\CurrentControlSet\Services\NTDS\Diagnostics` | Without it the DC does not write event 2889, so you get counts but no client list. |
| Add your account to **Event Log Readers** | Active Directory Users and Computers, `Builtin` container of the domain | Lets a normal user read the Directory Service log on the DCs. Sign out and in again afterwards. |
| Enable **Remote Event Log Management** firewall rules | Windows Defender Firewall on the DCs (usually through Group Policy) | The tool reads the log remotely over RPC. |
| Collect for a while | - | Event 2889 is written from the moment logging is on. Older binds are not in the log. |

How long the events stay depends on the size of the Directory Service log. If 2889 events are many, increase the
log size on the DCs or scan more often.

## 2. Scan setup tab

**Domains to scan** - the tool reads your forest and lists its domains with the number of DCs. Ticking a domain
ticks all of its DCs; unticking it unticks them. To scan a domain outside your forest, or a single DC, type its name
in the box and press **+ Add** (a name that is not a domain is tried as a DC name).

**Domain controllers** - one row per DC with domain, site and OS. Tick the **Scan** box of the DCs you want.
**Select all** and **Select none** act on every DC in the list. **Test access** reads one event from each ticked DC
and tells you if the log can be read, if access is denied, or if no 2889 event exists yet.

**What to fetch**

| Option | Meaning |
|---|---|
| Time range | Last 24 hours, 7, 30 or 90 days, or everything in the log. |
| Max events per DC | Stops reading a DC after this many events (newest first). `0` = no limit. The DC is marked *Stopped at the per-DC limit*. |
| 2889 | Each unprotected bind: client IP and port, account, binding type. |
| 2887 / 2888 | 24-hour summaries of unprotected binds the DC allowed / rejected. |
| 2886 / 3041 | Warnings that the DC does not require signing / does not enforce channel binding. |
| 3039 / 3040 / 3074 / 3075 | Channel binding: LDAPS binds that failed, 24-hour summary, binds that would fail, binds without a token. |

**Speed**

| Option | Default | Meaning |
|---|---|---|
| DCs queried in parallel | 8 | How many DCs are read at the same time. Lower it on slow WAN links. |
| Name lookups in parallel | 32 | How many DNS lookups run at the same time. |
| Timeout per DC | 120 s | A DC that takes longer is stopped and marked *Timeout*; events already read are kept. |
| Resolve client IP addresses to names | on | PTR lookup, then a forward lookup to check that the name points back to the address. |

**Logging and output**

| Option | Meaning |
|---|---|
| Log level | *Info* - the main steps. *Verbose* - each DC and each stage. *Debug* - every query, XPath and timing. |
| Save the raw event XML | Writes every event as XML next to the export. Useful when an event is parsed in an unexpected way. Can be large. |
| Output folder | Default `%USERPROFILE%\Desktop\ADLdapEventAnalyzer`. Created if missing. |
| Save when the scan ends | CSV and/or Excel are written automatically at the end of each scan. |

**Scan progress** - one row per DC with its status (*Queued, Querying, OK, Failed, Timeout, Cancelled*), the
number of events and client binds, the time taken and a message.

## 3. Dashboard

| Tile or chart | Meaning |
|---|---|
| Unprotected binds (2889) | Number of 2889 events in the time range. |
| Clients | Distinct client addresses. |
| Accounts | Distinct accounts used in those binds. |
| Passwords in clear text | Clients that used at least one simple bind without TLS. Fix these first. |
| Rejected binds (2888) | From the newest 24-hour summaries: binds a DC refused because it requires signing. |
| Domain controllers | DCs read successfully / DCs selected. |
| Unprotected binds per day | Stacked by type: simple, SASL without signing, channel binding. |
| Type of bind | Share of each type; the centre shows the share of clear-text binds. |
| Top clients (host name / IP) | Clients with most binds: short host name, then the IP address. |
| Top accounts | Accounts with most binds. |
| Client binds per domain controller | Where the binds land. |

## 4. Clients tab

One row per client address with: **Client IP**, **Resolved name** (*no PTR record* when DNS has none,
*unverified* when the name does not point back to the address), **Accounts**, **Type of bind** (the worst type
seen), **Binds**, **Simple**, **SASL unsigned**, **Ports** (number of distinct source ports), **Client ports**
(the ports themselves), **Seen on DCs**, **First seen** and **Last seen**.

Filter by IP, name or account, or by type. **Double-click a row** to open the Events tab filtered to that client.

## 5. Events tab

Every event read, newest first: **Time**, **Domain controller**, **Event**, **Client IP**, **Client name**,
**Client port**, **Account**, **Binding type** (`0` SASL without signing, `1` simple without TLS), **Type of bind**
and **Detail**. Filter by text or event group. The screen can be filtered; the export always contains all events.

## 6. Domain controllers tab

Per DC: status, events, client binds, seconds, **LDAP signing** and **Channel binding** posture, the newest
24-hour counts from 2887, 2888 and 3040, channel binding failures (3039), and the error text if the DC could not be
read. The posture comes from the DC's own events: the newest 2886/2887/2888 for signing and 3041 for channel
binding.

## 7. Log tab

The run log in colour, with a level filter, **Copy** and **Open folder**. The same log is written to the output
folder as `ADLdapEventAnalyzer_<time>.log` when a scan starts.

## 8. Export

**Export** in the header saves CSV, Excel or both, to the output folder or to another folder. See the
[README](../README.md#output) for the list of files.

## 9. Command line

```text
ADLdapEventAnalyzer.exe /scan [/domain:<a,b> | /forest | /dc:<a,b>] [/days:<n>] [/max:<n>]
                        [/parallel:<n>] [/dns:<n>] [/timeout:<sec>] [/noresolve]
                        [/events:2889,summary,posture,cbt] [/log:info|verbose|debug]
                        [/out:<folder>] [/format:csv|xlsx|both] [/raw]
```

Examples:

```bat
:: Your own domain, last 7 days, both formats, to the default folder
start /wait ADLdapEventAnalyzer.exe /scan

:: Every domain in the forest, last 30 days, 16 DCs at a time, debug log
start /wait ADLdapEventAnalyzer.exe /scan /forest /days:30 /parallel:16 /log:debug

:: Two DCs only, per-bind events only, CSV to a share
start /wait ADLdapEventAnalyzer.exe /scan /dc:DC01.corp.example.com,DC02.corp.example.com /events:2889 /format:csv /out:\\fileserver\ldap-reports
```

As a scheduled task, run it under an account that is in Event Log Readers, with *Run whether user is logged on or
not* and **without** *Run with highest privileges*. Exit codes: `0` all DCs read, `1` some DCs failed or timed out or
the scan was stopped, `2` bad arguments or nothing to scan.

## 10. Troubleshooting

| Message | Cause and fix |
|---|---|
| Access denied - add the account to Event Log Readers | The account cannot read the Directory Service log on that DC. Add it to the domain's Event Log Readers group and sign in again. |
| The RPC server is unavailable | The DC is down, blocked by a firewall, or the Remote Event Log Management rules are off. |
| Log readable, but no event 2889 at all | `16 LDAP Interface Events` is not `2` on that DC, or no client has made an unprotected bind since. |
| Timeout | Raise the timeout, lower *Max events per DC*, or shorten the time range. |
| Every name shows *no PTR record* | The clients have no reverse DNS records. Their IP addresses are still listed. |
