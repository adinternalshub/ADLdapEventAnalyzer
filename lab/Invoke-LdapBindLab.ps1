<#
  Invoke-LdapBindLab.ps1  --  LAB ONLY (Lab L4b)
  Performs one LDAP bind of a chosen kind against a domain controller, then reads one
  attribute that carries a marker string, so you can see in a packet capture exactly
  what each kind of bind exposes on the wire.

  Cases:
    Setup             create the lab user ldap-lab-user with description L4B-MARKER-7731
    SimpleClear       simple bind on port 389, no TLS      -> password and data in clear text
    StartTls          StartTLS on 389, then simple bind    -> everything after StartTLS encrypted
    StartTlsBadName   StartTLS to the DC's IP address      -> certificate name check fails, the script
                      stops and never sends the bind (the correct client behaviour)
    StartTlsFallback  StartTLS to the IP address fails, then the script "falls back" to plain LDAP
                      and binds anyway (the WRONG behaviour, shown so you can see the cost)
    SaslSigned        Kerberos (Negotiate) bind on 389, signing only -> no password, data readable but tamper-proof
    SaslSealed        Kerberos (Negotiate) bind on 389, signing + sealing -> no password, data encrypted
    Ldaps             simple bind on port 636 (TLS from the first byte)
    LdapsSasl         Kerberos (Negotiate) bind on 636 (the case channel binding protects)
    Cleanup           delete the lab user

  Usage   : .\Invoke-LdapBindLab.ps1 -Server TECHDC3.tech.mylab.local -Case SimpleClear
  Needs   : Windows PowerShell 5.1; the ActiveDirectory module for Setup/Cleanup only.
  Author  : Jinish Kunjilikkattil - https://adinternalshub.com/ (MIT License)
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Server,
    [Parameter(Mandatory)]
    [ValidateSet('Setup','SimpleClear','StartTls','StartTlsBadName','StartTlsFallback','SaslSigned','SaslSealed','Ldaps','LdapsSasl','Cleanup')]
    [string]$Case,
    [string]$UserName = 'ldap-lab-user',
    [string]$Marker   = 'L4B-MARKER-7731'
)
Add-Type -AssemblyName System.DirectoryServices.Protocols
$ns = 'System.DirectoryServices.Protocols'

# ---- 1. Setup / Cleanup use the ActiveDirectory module (Kerberos, sealed by default) ----
if ($Case -in 'Setup','Cleanup') {
    Import-Module ActiveDirectory -ErrorAction Stop
    $dom = Get-ADDomain -Server $Server
    if ($Case -eq 'Setup') {
        $pw = Read-Host -AsSecureString "New password for $UserName (lab only - you will see it in the capture)"
        New-ADUser -Server $Server -Name $UserName -SamAccountName $UserName `
            -UserPrincipalName "$UserName@$($dom.DNSRoot)" -Path $dom.UsersContainer `
            -AccountPassword $pw -Enabled $true -Description $Marker
        Write-Host "Created $UserName@$($dom.DNSRoot) with description '$Marker'." -ForegroundColor Green
    } else {
        Remove-ADUser -Server $Server -Identity $UserName -Confirm:$false
        Write-Host "Removed $UserName." -ForegroundColor Green
    }
    return
}

# ---- 2. Build the connection for the chosen case ----
function New-LabConnection([string]$Target, [int]$Port, [bool]$IsDnsName) {
    $id = New-Object "$ns.LdapDirectoryIdentifier"($Target, $Port, $IsDnsName, $false)
    $cn = New-Object "$ns.LdapConnection"($id)
    $cn.SessionOptions.ProtocolVersion = 3
    $cn.SessionOptions.ReferralChasing = [System.DirectoryServices.Protocols.ReferralChasingOptions]::None
    $cn.Timeout = [TimeSpan]::FromSeconds(30)
    if ($Port -eq 636) { $cn.SessionOptions.SecureSocketLayer = $true }
    return $cn
}

$port     = if ($Case -like 'Ldaps*') { 636 } else { 389 }
$useStart = $Case -in 'StartTls','StartTlsBadName','StartTlsFallback'
$byIp     = $Case -in 'StartTlsBadName','StartTlsFallback'
$target   = $Server
if ($byIp) {
    # Connect to the IP address instead of the name: the DC certificate names TECHDC3.tech.mylab.local,
    # not 10.x.x.x, so the client's server identity check must fail.
    $ip = [System.Net.Dns]::GetHostAddresses($Server) | Where-Object { $_.AddressFamily -eq 'InterNetwork' } | Select-Object -First 1
    if (-not $ip) { throw "Could not resolve an IPv4 address for $Server" }
    $target = $ip.IPAddressToString
}
$c = New-LabConnection $target $port (-not $byIp)

$simple  = $Case -in 'SimpleClear','StartTls','StartTlsBadName','StartTlsFallback','Ldaps'
$stopped = $false

Write-Host ''
Write-Host ("  Case {0}  ->  {1}:{2}   client OS {3}" -f $Case, $target, $port, [Environment]::OSVersion.Version) -ForegroundColor Cyan

try {
    # 3. StartTLS: a clear-text extended operation (OID 1.3.6.1.4.1.1466.20037), then a TLS handshake on the same port
    if ($useStart) {
        try {
            $c.SessionOptions.StartTransportLayerSecurity($null)
            Write-Host "  StartTLS      : TLS negotiated on port 389 with $target"
        }
        catch {
            Write-Host "  StartTLS      : FAILED - $($_.Exception.Message)" -ForegroundColor Red
            if ($Case -ne 'StartTlsFallback') {
                # The correct reaction: stop. No bind is sent, so no password leaves this machine.
                Write-Host '  Result        : stopped. No bind was sent, so the password never left this machine.' -ForegroundColor Green
                $stopped = $true
            }
            else {
                # The WRONG reaction, shown on purpose: "TLS did not work, so try again without it".
                Write-Host '  WRONG WAY     : falling back to plain LDAP on a new connection, as a careless client would.' -ForegroundColor Yellow
                $c.Dispose()
                $c = New-LabConnection $target 389 $false
            }
        }
    }

    if (-not $stopped) {
        # 4. The bind itself
        if ($simple) {
            $dnsDomain = $Server.Substring($Server.IndexOf('.') + 1)        # TECHDC3.tech.mylab.local -> tech.mylab.local
            $cred = Get-Credential -UserName "$UserName@$dnsDomain" -Message 'Password of the lab user'
            $c.AuthType = [System.DirectoryServices.Protocols.AuthType]::Basic   # = LDAP simple bind
            $c.Bind($cred.GetNetworkCredential())
        } else {
            $c.AuthType = [System.DirectoryServices.Protocols.AuthType]::Negotiate   # SASL GSS-SPNEGO -> Kerberos
            if ($Case -eq 'SaslSigned') { $c.SessionOptions.Signing = $true; $c.SessionOptions.Sealing = $false }
            if ($Case -eq 'SaslSealed') { $c.SessionOptions.Signing = $true; $c.SessionOptions.Sealing = $true }
            $c.Bind()                                     # current logon session: no password typed or sent
        }
        Write-Host '  Bind          : OK' -ForegroundColor Green

        # 5. Read the marker so you can look for it in the capture
        $rootReq = New-Object "$ns.SearchRequest"('', '(objectClass=*)', 'Base', @('defaultNamingContext'))
        $base    = ([System.DirectoryServices.Protocols.SearchResponse]$c.SendRequest($rootReq)).Entries[0].Attributes['defaultNamingContext'][0]
        $req     = New-Object "$ns.SearchRequest"($base, "(sAMAccountName=$UserName)", 'Subtree', @('description'))
        $res     = [System.DirectoryServices.Protocols.SearchResponse]$c.SendRequest($req)
        $desc    = if ($res.Entries.Count) { $res.Entries[0].Attributes['description'][0] } else { '(lab user not found - run -Case Setup)' }
        Write-Host "  Search        : description = $desc"

        # 6. What the session ended up with (as reported by the client library)
        $o = $c.SessionOptions
        $tls = $o.SecureSocketLayer -or ($useStart -and $Case -ne 'StartTlsFallback')
        Write-Host ("  Session       : TLS={0}  Signing={1}  Sealing={2}" -f $tls, $o.Signing, $o.Sealing)
        if ($Case -eq 'StartTlsFallback') { Write-Host '  Exposure      : the password and the marker just crossed the network in clear text.' -ForegroundColor Red }
    }
}
catch [System.DirectoryServices.Protocols.LdapException] {
    $e = $_.Exception
    Write-Host ("  REFUSED       : LDAP result {0} - {1}" -f $e.ErrorCode, $e.Message) -ForegroundColor Red
    if ($e.ServerErrorMessage) { Write-Host "  Server says   : $($e.ServerErrorMessage)" -ForegroundColor Red }
    if ($e.ErrorCode -eq 8)    { Write-Host '  Meaning       : strongerAuthRequired - the DC requires signing/TLS (hardened).' -ForegroundColor Yellow }
    if ($Case -eq 'StartTlsFallback' -and $e.ErrorCode -eq 8) { Write-Host '  Note          : refused, but the password was already sent in clear text.' -ForegroundColor Yellow }
}
catch {
    Write-Host "  FAILED        : $($_.Exception.Message)" -ForegroundColor Red
    if ($Case -in 'StartTls','Ldaps','LdapsSasl') { Write-Host '  Hint          : TLS needs a server certificate on the DC (see Step 0).' -ForegroundColor Yellow }
}
finally { $c.Dispose() }

$look = @{
    SimpleClear      = 'bindRequest -> "simple" shows the password; searchResEntry shows the marker.'
    StartTls         = 'extendedRequest 1.3.6.1.4.1.1466.20037, extendedResponse success, then TLS records only. No password, no marker.'
    StartTlsBadName  = 'extendedRequest/extendedResponse success, the TLS handshake starts, then the client ends the connection. No bindRequest at all.'
    StartTlsFallback = 'The failed StartTLS as above, then a NEW connection on 389 whose bindRequest "simple" shows the password, and the marker.'
    SaslSigned       = 'bindRequest "sasl" GSS-SPNEGO with a Kerberos AP-REQ. Later messages are SASL-wrapped but the marker is readable.'
    SaslSealed       = 'bindRequest "sasl" GSS-SPNEGO with a Kerberos AP-REQ. Later messages are SASL-wrapped and encrypted: no marker.'
    Ldaps            = 'TLS from the first packet on port 636. Nothing readable.'
    LdapsSasl        = 'TLS from the first packet on port 636. Channel binding ties the Kerberos/NTLM bind to this TLS session.'
}
Write-Host ("  In Wireshark  : " + $look[$Case]) -ForegroundColor DarkCyan
Write-Host ''
