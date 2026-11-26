// ADLdapEventAnalyzer - Demo.cs
// Project: ADLdapEventAnalyzer | Author: Jinish Kunjilikkattil | https://adinternalshub.com/ | MIT License
// Sample data for /demo (screenshots and trying the interface without a domain). Lab names only.
using System;
using System.Collections.Generic;
using System.Linq;

namespace ADLdapEventAnalyzer
{
    public static class Demo
    {
        public static ScanResult Make()
        {
            var rnd = new Random(2889);
            var now = DateTime.Now;
            var s = new ScanSettings();
            var r = new ScanResult { Settings = s, Started = now.AddSeconds(-14.6), Finished = now, RunBy = "TECH\\ldap-auditor", Machine = "TECHADMIN01" };
            string[] dcs = { "TECHDC1.tech.mylab.local", "TECHDC2.tech.mylab.local", "TECHDC3.tech.mylab.local" };
            string[] sites = { "Default-First-Site-Name", "Default-First-Site-Name", "Branch-Site" };
            foreach (var n in dcs.Select((v, i) => new { v, i }))
            {
                var t = new DcTarget { Name = n.v, Domain = "tech.mylab.local", Site = sites[n.i], OS = n.i == 2 ? "Windows Server 2019 Datacenter" : "Windows Server 2022 Datacenter", Selected = true };
                s.Targets.Add(t);
                r.Dcs.Add(new DcResult { Target = t, Status = "OK" });
            }
            var clients = new[]
            {
                new { Ip = "10.10.20.41", Name = "app-legacy01.tech.mylab.local", Acc = new[] { "TECH\\svc-legacyapp" }, Kind = 1, W = 34 },
                new { Ip = "10.10.20.57", Name = "printsrv02.tech.mylab.local", Acc = new[] { "TECH\\svc-scan2mail" }, Kind = 1, W = 18 },
                new { Ip = "10.10.30.12", Name = "nas01.tech.mylab.local", Acc = new[] { "TECH\\svc-nas-ldap" }, Kind = 0, W = 22 },
                new { Ip = "10.10.30.88", Name = "", Acc = new[] { "TECH\\svc-vpn" }, Kind = 1, W = 9 },
                new { Ip = "10.10.40.15", Name = "linux-web03.tech.mylab.local", Acc = new[] { "TECH\\svc-sssd", "TECH\\linux-web03$" }, Kind = 0, W = 15 },
                new { Ip = "10.10.40.33", Name = "monitor01.tech.mylab.local", Acc = new[] { "TECH\\svc-monitor" }, Kind = 0, W = 7 },
                new { Ip = "10.10.50.9", Name = "hr-app.tech.mylab.local", Acc = new[] { "TECH\\svc-hrsync" }, Kind = 1, W = 5 },
                new { Ip = "fe80::1c4b:9aa2:3e10:7d21", Name = "", Acc = new[] { "TECH\\jdoe" }, Kind = 0, W = 2 }
            };
            int total = clients.Sum(c => c.W);
            for (int i = 0; i < 640; i++)
            {
                int pick = rnd.Next(total), acc = 0;
                var c = clients[0];
                foreach (var x in clients) { acc += x.W; if (pick < acc) { c = x; break; } }
                var dc = r.Dcs[rnd.Next(3)];
                var ev = new BindEvent
                {
                    Time = now.AddMinutes(-rnd.Next(7 * 24 * 60)),
                    Dc = dc.Target.Short, Domain = "tech.mylab.local", EventId = 2889,
                    ClientIp = c.Ip, ClientPort = rnd.Next(49152, 65535).ToString(),
                    Account = c.Acc[rnd.Next(c.Acc.Length)], BindingRaw = c.Kind.ToString(),
                    Kind = c.Kind == 1 ? BindKind.Simple : BindKind.Sasl
                };
                ev.Detail = c.Kind == 1 ? "Simple bind without TLS: the password crossed the network readable" : "SASL bind without signing: no password sent, but the session can be changed or relayed";
                r.Events.Add(ev);
                dc.Events++; dc.ClientEvents++;
            }
            for (int i = 0; i < 6; i++)
            {
                var dc = r.Dcs[i % 3];
                r.Events.Add(new BindEvent { Time = now.AddHours(-rnd.Next(150)), Dc = dc.Target.Short, Domain = "tech.mylab.local", EventId = 3039, ClientIp = "10.10.40.15", ClientPort = rnd.Next(49152, 65535).ToString(), Account = "TECH\\svc-sssd", Kind = BindKind.CbtFail, Detail = "LDAPS bind without a valid channel binding token" });
                dc.Events++; dc.ClientEvents++; dc.CbtFailures++;
            }
            foreach (var d in r.Dcs)
            {
                d.Seconds = 3.2 + rnd.NextDouble() * 6;
                d.AllowedSimple = rnd.Next(30, 90); d.AllowedSasl = rnd.Next(20, 60);
                d.RejectedSimple = 0; d.RejectedSasl = 0;
                d.UnprotectedLdaps = rnd.Next(0, 4);
                d.Last2886 = now.AddDays(-12); d.Last3041 = now.AddDays(-12); d.Last2887 = now.AddHours(-rnd.Next(1, 23));
                d.Signing = "Not required (2886 at start-up, 2887 allowed binds)";
                d.ChannelBinding = "Not enforced (3041 at start-up)";
                foreach (int id in new[] { 2887, 2886, 3041 })
                {
                    r.Events.Add(new BindEvent
                    {
                        Time = id == 2887 ? d.Last2887.Value : d.Last2886.Value, Dc = d.Target.Short, Domain = "tech.mylab.local", EventId = id, Kind = "",
                        Detail = id == 2887 ? "In the last 24 hours the DC allowed " + d.AllowedSimple + " simple binds without TLS and " + d.AllowedSasl + " SASL binds without signing"
                               : id == 2886 ? "The DC does not require LDAP signing" : "The DC does not enforce LDAP channel binding"
                    });
                    d.Events++;
                }
            }
            r.Events = r.Events.OrderByDescending(e => e.Time).ToList();
            foreach (var g in r.Events.Where(e => e.IsClientEvent).GroupBy(e => e.ClientIp))
            {
                var info = clients.First(c => c.Ip == g.Key);
                var cs = new ClientSummary { Ip = g.Key, Name = info.Name, NameVerified = info.Name != "" };
                foreach (var e in g)
                {
                    cs.Count++;
                    if (e.Kind == BindKind.Simple) cs.SimpleCount++; else if (e.Kind == BindKind.Sasl) cs.SaslCount++; else cs.CbtCount++;
                    cs.Accounts.Add(e.Account); cs.Kinds.Add(e.Kind); cs.Dcs.Add(e.Dc); cs.Ports.Add(e.ClientPort);
                    if (e.Time < cs.First) cs.First = e.Time;
                    if (e.Time > cs.Last) cs.Last = e.Time;
                }
                r.Clients.Add(cs);
            }
            r.Clients = r.Clients.OrderByDescending(c => c.Count).ToList();
            Collector.ApplyNames(r);
            return r;
        }

        public static List<LogLine> LogLines()
        {
            var t = DateTime.Now.AddSeconds(-15);
            Func<int, LogLevel, string, LogLine> L = (ms, l, s) => new LogLine { Time = t.AddMilliseconds(ms), Level = l, Text = s };
            return new List<LogLine>
            {
                L(0, LogLevel.Info, "AD LDAP Event Analyzer 1.0.0 - scan started by TECH\\ldap-auditor on TECHADMIN01 (not elevated)"),
                L(4, LogLevel.Info, "3 domain controller(s), events 2889, 2887, 2888, 2886, 3041, 3039, 3040, 3074, 3075, last 7 days, max 5,000 per DC"),
                L(9, LogLevel.Verbose, "Parallel DCs: 8, name lookups: 32, timeout: 120 s"),
                L(15, LogLevel.Debug, "XPath: *[System[(EventID=2889 or EventID=2887 or EventID=2888 or EventID=2886 or EventID=3041 or EventID=3039 or EventID=3040 or EventID=3074 or EventID=3075) and TimeCreated[timediff(@SystemTime) <= 604800000]]]"),
                L(40, LogLevel.Verbose, "[TECHDC1] opening session to TECHDC1.tech.mylab.local"),
                L(42, LogLevel.Verbose, "[TECHDC2] opening session to TECHDC2.tech.mylab.local"),
                L(44, LogLevel.Verbose, "[TECHDC3] opening session to TECHDC3.tech.mylab.local"),
                L(3900, LogLevel.Debug, "[TECHDC1] batch of 512 events read in 0.41 s"),
                L(5200, LogLevel.Info, "[TECHDC1] OK - 221 events, 218 client binds in 5.2 s"),
                L(6100, LogLevel.Info, "[TECHDC2] OK - 236 events, 233 client binds in 6.1 s"),
                L(8800, LogLevel.Info, "[TECHDC3] OK - 198 events, 195 client binds in 8.8 s"),
                L(8900, LogLevel.Info, "Grouping: 646 client events from 8 client addresses"),
                L(9100, LogLevel.Verbose, "Resolving 8 client addresses with 32 parallel lookups"),
                L(9800, LogLevel.Debug, "PTR 10.10.20.41 -> app-legacy01.tech.mylab.local (forward check OK)"),
                L(11200, LogLevel.Warn, "PTR 10.10.30.88: no record found"),
                L(14600, LogLevel.Info, "Scan complete: 3 DCs, 655 events, 8 clients in 14.6 s")
            };
        }
    }
}
