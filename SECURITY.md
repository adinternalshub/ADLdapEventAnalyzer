# Security policy

## The tool itself

AD LDAP Event Analyzer is a **read-only** tool. It:

- reads the `Directory Service` event log of the domain controllers you select, over the Windows event log remoting protocol (RPC);
- reads directory topology (forest, domains, domain controllers) through the .NET directory classes;
- looks up client addresses in DNS (PTR, then a forward check);
- runs as the signed-in user and never asks for elevation;
- **changes nothing** on the domain controllers or in the directory, and contacts no internet resource.

Exports (CSV, XLSX, log, raw XML) contain client IP addresses, host names and account names. Treat them as
confidential and store them accordingly. The `.gitignore` in this repository never commits tool output.

## Reporting a vulnerability

If you believe you have found a security issue in the **code**, please report it privately rather than opening a
public issue:

- use GitHub's **private vulnerability reporting** on this repository, or
- e-mail **support@adinternalshub.com**.

Please include the version, the environment and the steps to reproduce. You will receive an acknowledgement, and a
fix or mitigation will be prioritised.

## Supported versions

The latest release is supported. Older versions are not maintained.
