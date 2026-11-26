// ADLdapEventAnalyzer - Models.cs
// Project: ADLdapEventAnalyzer | Author: Jinish Kunjilikkattil | https://adinternalshub.com/ | MIT License
// Settings and data model. C# 5 / .NET Framework 4.5 compatible.
using System;
using System.Collections.Generic;
using System.IO;

namespace ADLdapEventAnalyzer
{
    public enum LogLevel { Error = 0, Warn = 1, Info = 2, Verbose = 3, Debug = 4 }

    /// <summary>Everything one scan needs. Filled by the GUI or by command-line switches.</summary>
    public class ScanSettings
    {
        public List<DcTarget> Targets = new List<DcTarget>();
        public int Days = 7;                 // 0 = everything in the log
        public int MaxEventsPerDc = 5000;    // 0 = no limit
        public bool Ev2889 = true;           // each unprotected bind
        public bool EvSummary = true;        // 2887 / 2888
        public bool EvPosture = true;        // 2886 / 3041
        public bool EvCbt = true;            // 3039 / 3040 / 3074 / 3075
        public int ParallelDcs = 8;
        public int ParallelDns = 32;
        public int TimeoutSec = 120;
        public bool ResolveNames = true;
        public LogLevel Level = LogLevel.Verbose;
        public bool SaveRawXml = false;
        public string OutputFolder = DefaultOutputFolder();
        public bool Csv = true;
        public bool Xlsx = true;

        public static string DefaultOutputFolder()
        {
            string desk = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            if (string.IsNullOrEmpty(desk)) desk = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            return Path.Combine(desk, Branding.Name);
        }

        public List<int> EventIds()
        {
            var ids = new List<int>();
            if (Ev2889) ids.Add(2889);
            if (EvSummary) { ids.Add(2887); ids.Add(2888); }
            if (EvPosture) { ids.Add(2886); ids.Add(3041); }
            if (EvCbt) { ids.Add(3039); ids.Add(3040); ids.Add(3074); ids.Add(3075); }
            return ids;
        }

        public string RangeText()
        {
            if (Days <= 0) return "everything in the log";
            if (Days == 1) return "last 24 hours";
            return "last " + Days + " days";
        }
    }

    public class DcTarget
    {
        public string Name = "";      // FQDN
        public string Domain = "";
        public string Site = "";
        public string OS = "";
        public string Address = "";
        public bool Selected = true;
        public bool Manual = false;
        public string Short { get { int i = Name.IndexOf('.'); return i > 0 ? Name.Substring(0, i) : Name; } }
    }

    public static class BindKind
    {
        public const string Simple = "Simple bind (clear text)";
        public const string Sasl = "SASL without signing";
        public const string Unknown = "Unprotected bind (type not logged)";
        public const string CbtFail = "LDAPS bind failed channel binding";
        public const string CbtWould = "LDAPS bind would fail channel binding";
        public const string CbtNoToken = "LDAPS bind sent no channel binding token";
    }

    public class BindEvent
    {
        public DateTime Time;
        public string Dc = "";
        public string Domain = "";
        public int EventId;
        public string ClientIp = "";
        public string ClientPort = "";
        public string ClientName = "";      // filled from the resolved client list after the scan
        public string Account = "";
        public string BindingRaw = "";
        public string Kind = "";
        public string Detail = "";
        public bool IsClientEvent { get { return EventId == 2889 || EventId == 3039 || EventId == 3074 || EventId == 3075; } }
    }

    public class DcResult
    {
        public DcTarget Target;
        public string Status = "Queued";     // Queued, Querying, OK, Failed, Timeout, Cancelled
        public string Error = "";
        public int Events;
        public int ClientEvents;
        public double Seconds;
        public bool Truncated;
        public string Signing = "Unknown";
        public string ChannelBinding = "Unknown";
        public long AllowedSimple = -1, AllowedSasl = -1, RejectedSimple = -1, RejectedSasl = -1;
        public long UnprotectedLdaps = -1;
        public int CbtFailures;
        public DateTime? Last2886, Last3041, Last2887, Last2888;
        public long Allowed24h { get { return (AllowedSimple < 0 && AllowedSasl < 0) ? -1 : Math.Max(0, AllowedSimple) + Math.Max(0, AllowedSasl); } }
        public long Rejected24h { get { return (RejectedSimple < 0 && RejectedSasl < 0) ? -1 : Math.Max(0, RejectedSimple) + Math.Max(0, RejectedSasl); } }
    }

    public class ClientSummary
    {
        public string Ip = "";
        public string Name = "";
        public bool NameVerified;
        public HashSet<string> Accounts = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public HashSet<string> Kinds = new HashSet<string>();
        public HashSet<string> Dcs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public HashSet<string> Ports = new HashSet<string>();
        public int Count, SimpleCount, SaslCount, CbtCount;
        public DateTime First = DateTime.MaxValue, Last = DateTime.MinValue;
        public string MainKind
        {
            get
            {
                if (SimpleCount > 0) return BindKind.Simple;
                if (SaslCount > 0) return BindKind.Sasl;
                if (CbtCount > 0) return BindKind.CbtFail;
                return BindKind.Unknown;
            }
        }
    }

    public class ScanResult
    {
        public ScanSettings Settings;
        public DateTime Started, Finished;
        public string RunBy = "", Machine = "";
        public bool Elevated;
        public bool Cancelled;
        public List<DcResult> Dcs = new List<DcResult>();
        public List<BindEvent> Events = new List<BindEvent>();
        public List<ClientSummary> Clients = new List<ClientSummary>();
        public string LogFile = "";
        public string RawFile = "";
        public double Seconds { get { return (Finished - Started).TotalSeconds; } }
        public string DomainsText()
        {
            var set = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var d in Dcs) if (d.Target != null && d.Target.Domain != "") set.Add(d.Target.Domain);
            return string.Join(", ", set);
        }
        public int Count(int id) { int n = 0; foreach (var e in Events) if (e.EventId == id) n++; return n; }
    }
}
