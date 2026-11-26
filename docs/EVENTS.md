# Events read by AD LDAP Event Analyzer

All events are in **Applications and Services Logs > Directory Service** on each domain controller, source
`Microsoft-Windows-ActiveDirectory_DomainService`.

## LDAP signing

| Event | When the DC writes it | What the tool takes from it |
|---|---|---|
| 2886 | At Directory Service start-up, when the DC does not require signing. | *LDAP signing: Not required* on the Domain controllers tab. |
| 2887 | Once every 24 hours, when the DC **allowed** unprotected binds. | The number of simple binds without TLS and SASL binds without signing it allowed. |
| 2888 | Once every 24 hours, when the DC **rejected** unprotected binds because it requires signing. | The number of binds it rejected. |
| 2889 | For each unprotected bind, only when `16 LDAP Interface Events` is set to `2`. | Client IP address and port, account, binding type (`0` SASL without signing, `1` simple bind without TLS). |

## LDAP channel binding

| Event | When the DC writes it | What the tool takes from it |
|---|---|---|
| 3039 | A client's LDAPS bind fails channel binding validation (diagnostic level 2). | Client, account, counted as a channel binding failure. |
| 3040 | Once every 24 hours, when the channel binding policy is *Never* and unprotected LDAPS binds happened. | The number of LDAPS binds without channel binding. |
| 3041 | At start-up or every 24 hours, when the channel binding policy is *Never*. | *Channel binding: Not enforced*. |
| 3074 | A client's LDAPS bind **would** fail channel binding under enforcement (diagnostic level 2). | Client and account. |
| 3075 | A channel-binding-capable client did not send channel binding information (diagnostic level 2). | Client and account. |

Events 3039, 3074 and 3075 are written only when the channel binding policy is *When supported* or *Always*.
Events 3074 and 3075 need Windows Server 2022 (August 2023 update), Windows Server 2019 (October 2023 update) or
Windows Server 2025.

## Turning on per-client events

```bat
reg add HKLM\SYSTEM\CurrentControlSet\Services\NTDS\Diagnostics /v "16 LDAP Interface Events" /t REG_DWORD /d 2 /f
```

Set the value back to `0` after the investigation.

## Microsoft references

- [LDAP signing overview for AD DS](https://learn.microsoft.com/windows-server/identity/ad-ds/ldap-signing)
- [LDAP channel binding overview for AD DS](https://learn.microsoft.com/windows-server/identity/ad-ds/ldap-channel-binding)
- [How to enable LDAP signing in Windows Server](https://learn.microsoft.com/troubleshoot/windows-server/active-directory/enable-ldap-signing-in-windows-server)
- [How to configure Active Directory and LDS diagnostic event logging](https://learn.microsoft.com/troubleshoot/windows-server/active-directory/configure-ad-and-lds-event-logging)
- [2020, 2023 and 2024 LDAP channel binding and LDAP signing requirements for Windows (KB4520412)](https://support.microsoft.com/topic/2020-2023-and-2024-ldap-channel-binding-and-ldap-signing-requirements-for-windows-kb4520412-ef185fb8-00f7-167d-744c-f299a66fc00a)
