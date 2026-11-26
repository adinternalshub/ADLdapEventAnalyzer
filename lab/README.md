# Lab: create known binds and check that the tool finds them

**Lab domains only.** `Invoke-LdapBindLab.ps1` sends a real password in clear text in some cases. Use a disposable
test account in an isolated lab, never production credentials.

## What it does

The script performs **one** bind of the kind you choose against a lab DC, then reads one attribute that carries a
marker string. Each kind of bind leaves a different trace in the DC's event log:

| Case | Bind | Expected in AD LDAP Event Analyzer |
|---|---|---|
| `SimpleClear` | Simple bind on 389, no TLS | One 2889 event, binding type `1`, *Simple bind (clear text)* |
| `StartTls` | StartTLS on 389, then simple bind | No 2889 event (TLS protects the bind) |
| `StartTlsBadName` | StartTLS to the DC's IP address; the certificate name check fails and the script stops | No bind, no 2889 event |
| `StartTlsFallback` | Same failure, then a careless fallback to plain LDAP | One 2889 event, binding type `1` |
| `SaslSigned` | Kerberos (Negotiate) bind with signing | No 2889 event |
| `SaslSealed` | Kerberos bind with signing and sealing | No 2889 event |
| `Ldaps` | Simple bind on 636 | No 2889 event |
| `LdapsSasl` | Kerberos bind on 636 | No 2889 event (channel binding events only if policy and logging are set) |
| `Setup` / `Cleanup` | Create / delete the lab user `ldap-lab-user` | - |

## Steps

1. On the lab DC set `16 LDAP Interface Events` to `2` (see [docs/EVENTS.md](../docs/EVENTS.md)).
2. Create the lab user (needs the ActiveDirectory module):
   `.\Invoke-LdapBindLab.ps1 -Server DC01.lab.example -Case Setup`
3. Run the cases you want from a lab client and note the time:
   `.\Invoke-LdapBindLab.ps1 -Server DC01.lab.example -Case SimpleClear`
4. Run `ADLdapEventAnalyzer.exe`, select the lab DC, time range *Last 24 hours*, and press **Start scan**.
5. Check the **Clients** and **Events** tabs against the table above.
6. Delete the lab user: `.\Invoke-LdapBindLab.ps1 -Server DC01.lab.example -Case Cleanup`

The StartTLS cases need a server certificate on the DC (LDAPS working).
