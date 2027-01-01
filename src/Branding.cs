// ADLdapEventAnalyzer - Branding.cs
// Project: ADLdapEventAnalyzer | Author: Jinish Kunjilikkattil | https://adinternalshub.com/ | MIT License
// Product identity. Change naming, version and contact texts here only.
namespace ADLdapEventAnalyzer
{
    public static class Branding
    {
        public const string Name = "ADLdapEventAnalyzer";
        public const string Binary = "ADLdapEventAnalyzer.exe";
        public const string Title = "AD LDAP Event Analyzer";
        public const string Version = "1.0.1";
        public const string BuildDate = "2026-11-26";
        public const string Classification = "Open source (MIT License)";
        public const string Author = "Jinish Kunjilikkattil";
        public const string Team = "ADInternals Hub";
        public const string Website = "https://adinternalshub.com/";
        public const string Project = "https://github.com/adinternalshub/ADLdapEventAnalyzer";
        public const string Email = "support@adinternalshub.com";
        public const string License = "MIT License";
        public const string Copyright = "Copyright (c) 2026 Jinish Kunjilikkattil. Released under the MIT License. See LICENSE for details.";

        public const string Tagline = "Finds clients that bind to your domain controllers without signing, sealing or TLS - events 2886-2889 and 3039-3075";

        public const string Summary =
            "Reads the Directory Service event log of every domain controller you choose and finds the clients that still bind to " +
            "Active Directory without protection: simple binds in clear text, and SASL binds that do not request signing. It turns " +
            "thousands of events into one list of clients - IP address, computer name, account, type of bind, how often and on which " +
            "domain controllers - so you can fix them before you require LDAP signing and channel binding.";

        public static readonly string[] HowItWorks = new string[]
        {
            "Finds the forest, its domains and their domain controllers with the .NET directory classes - no RSAT, no PowerShell modules.",
            "Queries several domain controllers at the same time over the Windows event log remoting protocol (RPC), with a limit you set.",
            "Reads events 2886-2889 and 3039-3075, parses the client address, account and binding type, and groups them by client.",
            "Resolves client addresses to names with reverse DNS (and a forward check), in parallel and cached.",
            "Writes CSV files and an Excel workbook (Excel is not needed), plus a run log. It changes nothing on the domain controllers."
        };

        public const string Requirements =
            "Windows 10/11 or Windows Server 2012 R2 and later with .NET Framework 4.5 or later. Runs as a normal user - no elevation. " +
            "The account needs read access to the Directory Service log on the domain controllers (Event Log Readers or Domain Admins), " +
            "and the domain controllers must allow Remote Event Log Management (RPC). Event 2889 is written only when " +
            "\"16 LDAP Interface Events\" is set to 2 on the domain controller.";

        public static readonly string[][] ReleaseNotes = new string[][]
        {
            new string[] { "1.0.1", "2027-01-01", "Packaging and citation release. No change to what the tool does. Added a privacy policy (PRIVACY.md), CITATION.cff with the author ORCID iD, a code signing policy, winget and Scoop manifests, one-line install instructions, and SHA-256 hashes in every release. Each release is now archived on Zenodo with a DOI." },
            new string[] { "1.0.0", "2026-11-26", "First release: discovery of forest domains and domain controllers with per-DC selection, parallel event collection with throttling and timeouts, client grouping, host name resolution with separate IP, host name and port columns, dashboard, CSV and Excel export, debug log and headless command-line mode." }
        };
    }
}
