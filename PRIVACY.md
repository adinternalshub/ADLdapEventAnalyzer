# Privacy policy: AD LDAP Event Analyzer

This policy covers AD LDAP Event Analyzer, the free, open-source tool published by ADInternals Hub (Jinish Kunjilikkattil) at
https://github.com/adinternalshub/ADLdapEventAnalyzer.
It runs entirely on your own computer. Everything it reads stays on your computer and your network.

## What it reads

When you start a scan, AD LDAP Event Analyzer reads from the domain controllers you select:

- the **Directory Service event log**: LDAP signing and channel binding events 2886, 2887, 2888, 2889, 3039, 3040, 3041,
  3074 and 3075. These contain the client IP address and port, the account the client used, the type of bind and the
  time;
- the forest, domain and domain-controller list, to show you what to select.

To show host names, it does a reverse DNS lookup for each client IP address, with a forward lookup to check it, against
your own DNS servers.

## What it stores, and where

It writes files only when you export or when a scan runs with logging on:

| File | What it contains | Default location |
|---|---|---|
| CSV files and Excel workbook (.xlsx) | Client IP addresses, ports, host names, account names, DC names, bind types, counts, first and last seen | `Desktop\ADLdapEventAnalyzer` (your profile folder if there is no Desktop), or the folder you choose |
| Run log | What was collected, from which DC, how long it took, and errors; at Verbose or Debug level also client addresses and account names | Next to the export |
| Raw event XML (optional, off by default) | The original event records | Next to the export |

Nothing is kept between sessions. When you close the window, everything it read is gone unless you exported it.

## Retention and deletion

There is no retention period because the tool keeps nothing itself. Exported files stay until you delete them. Delete
the `ADLdapEventAnalyzer` folder on your Desktop (or the folder you chose) to remove everything the tool wrote.

## What it does not do

- No telemetry, analytics, crash reporting, update checks or advertising. The tool never connects to the internet, to
  ADInternals Hub or to any third party.
- No data is sent to the author. I never see what you scan or what the tool finds.
- No settings, history or credentials are written to the registry, to AppData or anywhere else on the computer.
- It never changes anything in Active Directory or on the domain controllers. It only reads.

## Credentials

If you give it an alternate account, the password is held in memory only for the session and is never written to disk,
to a report or to a log. With no alternate account, it uses the Windows sign-in of the person running it (Kerberos or
NTLM).

## Your control over the data

- You decide when the tool runs, against which domain controllers, and whether any file is saved.
- Everything it saves is a normal file in a folder you can see. Delete the file or the folder and the data is gone; the
  tool keeps no other copy.
- The reports hold information about your directory. Treat them as internal and confidential: store them where only the
  right people can read them, and delete them when the work is done.

## Changes to this policy

Changes are made in this file, so its full history is public in the repository. The version below applies to every
release up to the date shown.

## Contact

Questions about privacy: support@adinternalshub.com, or open an issue in this repository.

Last updated: 1 January 2027
