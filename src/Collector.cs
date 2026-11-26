// ADLdapEventAnalyzer - Collector.cs
// Project: ADLdapEventAnalyzer | Author: Jinish Kunjilikkattil | https://adinternalshub.com/ | MIT License
// Reads the Directory Service log of many domain controllers in parallel (EventLogSession over RPC, current user),
// parses events 2886-2889 and 3039-3075, groups the client events by address and resolves the addresses to names.
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Diagnostics.Eventing.Reader;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Security.Principal;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace ADLdapEventAnalyzer
{
    public class Collector
    {
        readonly ScanSettings S;
        readonly Logger L;
        public event Action<DcResult> DcChanged;
        public event Action<string, int, int> Stage;          // text, done, total
        public readonly ConcurrentQueue<string> RawXml = new ConcurrentQueue<string>();

        static readonly ConcurrentDictionary<string, Tuple<string, bool>> DnsCache =
            new ConcurrentDictionary<string, Tuple<string, bool>>(StringComparer.OrdinalIgnoreCase);

        static readonly Regex RxClient = new Regex(@"Client IP address:\s*(\S+)", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        static readonly Regex RxIdentity = new Regex(@"(?:authenticate as|Identity[^:\r\n]*):\s*([^\r\n]*)", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        static readonly Regex RxBinding = new Regex(@"Binding Type:\s*(\d+)", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        static readonly Regex RxSimpleCount = new Regex(@"simple binds[^:\r\n]*:\s*(\d+)", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        static readonly Regex RxSaslCount = new Regex(@"(?:Negotiate|Kerberos|NTLM|Digest)[^:\r\n]*binds[^:\r\n]*:\s*(\d+)", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        static readonly Regex RxFirstNumber = new Regex(@"(\d+)", RegexOptions.Compiled);

        public Collector(ScanSettings settings, Logger log) { S = settings; L = log; }

        void Fire(DcResult d) { var h = DcChanged; if (h != null) { try { h(d); } catch { } } }
        void FireStage(string t, int done, int total) { var h = Stage; if (h != null) { try { h(t, done, total); } catch { } } }

        public static string BuildXPath(List<int> ids, int days)
        {
            string idPart = string.Join(" or ", ids.Select(i => "EventID=" + i));
            string q = "*[System[(" + idPart + ")";
            if (days > 0) q += " and TimeCreated[timediff(@SystemTime) <= " + ((long)days * 86400000L).ToString(CultureInfo.InvariantCulture) + "]";
            return q + "]]";
        }

        public ScanResult Run(CancellationToken ct)
        {
            var r = new ScanResult { Settings = S, Started = DateTime.Now, Machine = Environment.MachineName };
            try
            {
                var id = WindowsIdentity.GetCurrent();
                r.RunBy = id.Name;
                r.Elevated = new WindowsPrincipal(id).IsInRole(WindowsBuiltInRole.Administrator);
            }
            catch { }
            L.Info(Branding.Title + " " + Branding.Version + " started as " + r.RunBy + (r.Elevated ? " (elevated)" : " (not elevated)") + " on " + r.Machine);
            var ids = S.EventIds();
            if (ids.Count == 0) { L.Error("No event groups selected - nothing to read."); r.Finished = DateTime.Now; return r; }
            L.Verbose("Settings: range=" + S.RangeText() + ", max events per DC=" + (S.MaxEventsPerDc > 0 ? S.MaxEventsPerDc.ToString() : "no limit") +
                      ", events=" + string.Join(",", ids) + ", parallel DCs=" + S.ParallelDcs + ", parallel DNS=" + S.ParallelDns +
                      ", timeout=" + S.TimeoutSec + " s, resolve names=" + S.ResolveNames + ", log=" + S.Level + ", raw XML=" + S.SaveRawXml);
            string xpath = BuildXPath(ids, S.Days);
            L.Debug("XPath: " + xpath);

            foreach (var t in S.Targets.Where(x => x.Selected)) r.Dcs.Add(new DcResult { Target = t });
            L.Info(r.Dcs.Count + " domain controller(s) selected in " + r.DomainsText());
            foreach (var d in r.Dcs) Fire(d);

            var bag = new ConcurrentBag<BindEvent>();
            int done = 0;
            FireStage("Querying domain controllers", 0, r.Dcs.Count);
            RunWorkers(r.Dcs, S.ParallelDcs, ct, d =>
            {
                try { QueryDc(d, xpath, ct, bag); }
                catch (Exception ex) { d.Status = "Failed"; d.Error = ex.Message; L.Error("[" + d.Target.Short + "] " + ex); Fire(d); }
                int n = Interlocked.Increment(ref done);
                FireStage("Querying domain controllers", n, r.Dcs.Count);
            });
            foreach (var d in r.Dcs.Where(x => x.Status == "Queued")) { d.Status = "Cancelled"; d.Error = "Cancelled before it started"; Fire(d); }

            r.Cancelled = ct.IsCancellationRequested;
            r.Events = bag.OrderByDescending(e => e.Time).ToList();
            r.Clients = Group(r.Events);
            L.Info("Grouped " + r.Events.Count(e => e.IsClientEvent).ToString("N0") + " client events into " + r.Clients.Count + " client address(es)");

            if (S.ResolveNames && !r.Cancelled && r.Clients.Count > 0) Resolve(r.Clients, ct);
            ApplyNames(r);

            r.Finished = DateTime.Now;
            int ok = r.Dcs.Count(d => d.Status == "OK"), bad = r.Dcs.Count - ok;
            L.Info("Finished in " + r.Seconds.ToString("0.0") + " s: " + ok + " DC(s) OK, " + bad + " not OK, " + r.Events.Count.ToString("N0") + " events, " + r.Clients.Count + " clients" + (r.Cancelled ? " (cancelled)" : ""));
            return r;
        }

        static void RunWorkers<T>(IList<T> items, int degree, CancellationToken ct, Action<T> work)
        {
            if (items.Count == 0) return;
            var q = new ConcurrentQueue<T>(items);
            int n = Math.Max(1, Math.Min(degree, items.Count));
            var th = new Task[n];
            for (int i = 0; i < n; i++)
            {
                th[i] = Task.Factory.StartNew(() =>
                {
                    T it;
                    while (!ct.IsCancellationRequested && q.TryDequeue(out it)) work(it);
                }, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
            }
            Task.WaitAll(th);
        }

        void QueryDc(DcResult d, string xpath, CancellationToken ct, ConcurrentBag<BindEvent> bag)
        {
            string tag = "[" + d.Target.Short + "] ";
            d.Status = "Querying";
            Fire(d);
            var sw = Stopwatch.StartNew();
            var local = new List<BindEvent>();
            L.Verbose(tag + "connecting to " + d.Target.Name + " (RPC) and reading the Directory Service log");
            using (var tcts = CancellationTokenSource.CreateLinkedTokenSource(ct))
            {
                tcts.CancelAfter(TimeSpan.FromSeconds(Math.Max(5, S.TimeoutSec)));
                try
                {
                    ReadDc(d, xpath, tcts.Token, local, sw);
                    d.Status = "OK";
                }
                catch (Exception ex)
                {
                    if (tcts.IsCancellationRequested)
                    {
                        if (ct.IsCancellationRequested) { d.Status = "Cancelled"; d.Error = "Cancelled by the user"; }
                        else { d.Status = "Timeout"; d.Error = "No complete answer within " + S.TimeoutSec + " s - the events read so far are kept"; d.Truncated = true; }
                    }
                    else
                    {
                        d.Status = "Failed";
                        d.Error = Friendly(ex);
                    }
                    L.Debug(tag + ex.GetType().FullName + ": " + ex.Message);
                }
            }
            foreach (var e in local) bag.Add(e);
            d.Events = local.Count;
            d.ClientEvents = local.Count(e => e.IsClientEvent);
            d.Seconds = sw.Elapsed.TotalSeconds;
            Interpret(d);
            if (d.Status == "OK")
                L.Info(tag + "done: " + d.Events.ToString("N0") + " events (" + d.ClientEvents.ToString("N0") + " client binds) in " + d.Seconds.ToString("0.0") + " s" + (d.Truncated ? " - stopped at the per-DC limit" : ""));
            else
                (d.Status == "Cancelled" ? (Action<string>)L.Warn : L.Error)(tag + d.Status + ": " + d.Error);
            Fire(d);
        }

        void ReadDc(DcResult d, string xpath, CancellationToken tok, List<BindEvent> local, Stopwatch sw)
        {
            string tag = "[" + d.Target.Short + "] ";
            using (var session = new EventLogSession(d.Target.Name))
            using (tok.Register(() => { try { session.CancelCurrentOperations(); } catch { } }))
            {
                var q = new EventLogQuery("Directory Service", PathType.LogName, xpath) { Session = session, ReverseDirection = true };
                int n = 0;
                using (var reader = new EventLogReader(q))
                {
                    reader.BatchSize = 512;
                    L.Debug(tag + "query opened after " + sw.ElapsedMilliseconds + " ms");
                    while (true)
                    {
                        tok.ThrowIfCancellationRequested();
                        EventRecord rec = reader.ReadEvent();
                        if (rec == null) break;
                        using (rec)
                        {
                            Parse(rec, d, local);
                            if (S.SaveRawXml) { try { RawXml.Enqueue(rec.ToXml()); } catch { } }
                        }
                        n++;
                        if (n % 1000 == 0) L.Debug(tag + n.ToString("N0") + " events read after " + sw.ElapsedMilliseconds + " ms");
                        if (S.MaxEventsPerDc > 0 && n >= S.MaxEventsPerDc)
                        {
                            d.Truncated = true;
                            L.Warn(tag + "reached the limit of " + S.MaxEventsPerDc.ToString("N0") + " events - the newest are kept, older ones are skipped");
                            break;
                        }
                    }
                }
                // Start-up warnings are written once per boot, so look for the newest one regardless of the time range.
                if (S.EvPosture)
                {
                    if (d.Last2886 == null) d.Last2886 = Newest(session, 2886, tok, tag);
                    if (d.Last3041 == null) d.Last3041 = Newest(session, 3041, tok, tag);
                }
            }
        }

        DateTime? Newest(EventLogSession session, int id, CancellationToken tok, string tag)
        {
            try
            {
                var q = new EventLogQuery("Directory Service", PathType.LogName, "*[System[(EventID=" + id + ")]]") { Session = session, ReverseDirection = true };
                using (var reader = new EventLogReader(q))
                {
                    tok.ThrowIfCancellationRequested();
                    using (var rec = reader.ReadEvent())
                    {
                        if (rec != null) { L.Debug(tag + "newest " + id + ": " + rec.TimeCreated); return rec.TimeCreated; }
                    }
                }
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception ex) { L.Debug(tag + "lookup of " + id + " failed: " + ex.Message); }
            return null;
        }

        static string[] Props(EventRecord rec)
        {
            try
            {
                var p = rec.Properties;
                var a = new string[p.Count];
                for (int i = 0; i < p.Count; i++) a[i] = p[i].Value == null ? "" : Convert.ToString(p[i].Value, CultureInfo.InvariantCulture).Trim();
                return a;
            }
            catch { return new string[0]; }
        }

        static string Get(string[] p, int i) { return i < p.Length ? p[i] : ""; }

        static string Msg(EventRecord rec)
        {
            try { return rec.FormatDescription() ?? ""; } catch { return ""; }
        }

        static string Rx(string text, Regex rx)
        {
            if (string.IsNullOrEmpty(text)) return "";
            var m = rx.Match(text);
            return m.Success ? m.Groups[1].Value.Trim() : "";
        }

        static long Num(string s)
        {
            long v;
            return long.TryParse((s ?? "").Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out v) ? v : -1;
        }

        /// <summary>Splits "10.0.0.5:51234", "[fe80::1]:51234" or a bare address into address and port.</summary>
        public static void SplitIp(string s, out string ip, out string port)
        {
            ip = (s ?? "").Trim();
            port = "";
            if (ip.StartsWith("["))
            {
                int close = ip.IndexOf(']');
                if (close > 0)
                {
                    string rest = ip.Substring(close + 1);
                    port = rest.StartsWith(":") ? rest.Substring(1) : "";
                    ip = ip.Substring(1, close - 1);
                }
                return;
            }
            int first = ip.IndexOf(':'), last = ip.LastIndexOf(':');
            if (first > 0 && first == last)
            {
                port = ip.Substring(last + 1);
                ip = ip.Substring(0, last);
            }
        }

        void Parse(EventRecord rec, DcResult d, List<BindEvent> local)
        {
            int id = rec.Id;
            DateTime t = rec.TimeCreated ?? DateTime.MinValue;
            var e = new BindEvent { Time = t, Dc = d.Target.Short, Domain = d.Target.Domain, EventId = id };
            string[] p = Props(rec);
            string msg;
            switch (id)
            {
                case 2889:
                    {
                        string ipport = Get(p, 0), acct = Get(p, 1), bt = Get(p, 2);
                        if (ipport == "")
                        {
                            msg = Msg(rec);
                            ipport = Rx(msg, RxClient); acct = Rx(msg, RxIdentity); bt = Rx(msg, RxBinding);
                        }
                        SplitIp(ipport, out e.ClientIp, out e.ClientPort);
                        e.Account = acct;
                        e.BindingRaw = bt;
                        e.Kind = bt == "1" ? BindKind.Simple : bt == "0" ? BindKind.Sasl : bt == "" ? BindKind.Unknown : "Binding type " + bt;
                        e.Detail = bt == "1" ? "Simple bind without TLS: the password crossed the network readable"
                                 : bt == "0" ? "SASL bind without signing: no password sent, but the session can be changed or relayed"
                                 : "Unprotected bind";
                        break;
                    }
                case 3039:
                case 3074:
                case 3075:
                    {
                        msg = Msg(rec);
                        string ipport = Rx(msg, RxClient), acct = Rx(msg, RxIdentity);
                        if (ipport == "") { ipport = Get(p, 0); acct = Get(p, 1); }
                        SplitIp(ipport, out e.ClientIp, out e.ClientPort);
                        e.Account = acct;
                        e.BindingRaw = Rx(msg, RxBinding);
                        e.Kind = id == 3039 ? BindKind.CbtFail : id == 3074 ? BindKind.CbtWould : BindKind.CbtNoToken;
                        if (id == 3039) d.CbtFailures++;
                        break;
                    }
                case 2887:
                case 2888:
                    {
                        msg = Msg(rec);
                        long simple = Num(Rx(msg, RxSimpleCount)), sasl = Num(Rx(msg, RxSaslCount));
                        if (simple < 0 && sasl < 0) { simple = Num(Get(p, 0)); sasl = Num(Get(p, 1)); }
                        e.Detail = (id == 2887 ? "24-hour summary, allowed: " : "24-hour summary, rejected: ") +
                                   Fmt(simple) + " simple binds without TLS, " + Fmt(sasl) + " SASL binds without signing";
                        if (id == 2887 && d.Last2887 == null) { d.Last2887 = t; d.AllowedSimple = simple; d.AllowedSasl = sasl; }
                        if (id == 2888 && d.Last2888 == null) { d.Last2888 = t; d.RejectedSimple = simple; d.RejectedSasl = sasl; }
                        break;
                    }
                case 3040:
                    {
                        long n = Num(Get(p, 0));
                        if (n < 0) n = Num(Rx(Msg(rec), RxFirstNumber));
                        e.Detail = "24-hour summary: " + Fmt(n) + " LDAPS binds without channel binding";
                        if (d.UnprotectedLdaps < 0) d.UnprotectedLdaps = n;
                        break;
                    }
                case 2886:
                    if (d.Last2886 == null) d.Last2886 = t;
                    e.Detail = "Start-up warning: this DC does not require LDAP signing";
                    break;
                case 3041:
                    if (d.Last3041 == null) d.Last3041 = t;
                    e.Detail = "Start-up warning: this DC does not enforce LDAP channel binding";
                    break;
                default:
                    e.Detail = "Event " + id;
                    break;
            }
            local.Add(e);
        }

        static string Fmt(long v) { return v < 0 ? "?" : v.ToString("N0"); }

        static void Interpret(DcResult d)
        {
            DateTime notReq = DateTime.MinValue, req = DateTime.MinValue;
            if (d.Last2886.HasValue) notReq = d.Last2886.Value;
            if (d.Last2887.HasValue && d.Last2887.Value > notReq) notReq = d.Last2887.Value;
            if (d.Last2888.HasValue) req = d.Last2888.Value;
            if (req > DateTime.MinValue && req >= notReq) d.Signing = "Required (rejects, 2888 " + req.ToString("yyyy-MM-dd") + ")";
            else if (d.Last2887.HasValue && d.Last2887.Value == notReq) d.Signing = "Not required (allows, 2887 " + notReq.ToString("yyyy-MM-dd") + ")";
            else if (d.Last2886.HasValue) d.Signing = "Not required (2886 " + d.Last2886.Value.ToString("yyyy-MM-dd") + ")";
            else d.Signing = "Unknown (no 2886/2887/2888)";

            if (d.Last3041.HasValue) d.ChannelBinding = "Not enforced (3041 " + d.Last3041.Value.ToString("yyyy-MM-dd") + ")";
            else if (d.CbtFailures > 0) d.ChannelBinding = "Validated (3039 failures seen)";
            else d.ChannelBinding = "Unknown (no 3041)";
        }

        static string Friendly(Exception ex)
        {
            if (ex is UnauthorizedAccessException || ex.Message.IndexOf("Access is denied", StringComparison.OrdinalIgnoreCase) >= 0)
                return "Access denied: this account cannot read the Directory Service log on the DC. Add it to Event Log Readers, or use an account in Domain Admins.";
            if (ex is EventLogNotFoundException)
                return "The Directory Service log was not found - is this a domain controller?";
            if (ex.Message.IndexOf("RPC server is unavailable", StringComparison.OrdinalIgnoreCase) >= 0)
                return "RPC server unavailable: the DC is offline or its firewall blocks Remote Event Log Management (TCP 135 and dynamic RPC ports).";
            return ex.GetType().Name + ": " + ex.Message;
        }

        /// <summary>Copies each client's resolved host name onto its events, for the Events view and export.</summary>
        public static void ApplyNames(ScanResult r)
        {
            var names = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var c in r.Clients) if (c.Ip != "" && c.Name != "") names[c.Ip] = c.Name;
            foreach (var e in r.Events)
            {
                string n;
                if (e.ClientIp != "" && names.TryGetValue(e.ClientIp, out n)) e.ClientName = n;
            }
        }

        static List<ClientSummary> Group(List<BindEvent> events)
        {
            var map = new Dictionary<string, ClientSummary>(StringComparer.OrdinalIgnoreCase);
            foreach (var e in events)
            {
                if (!e.IsClientEvent) continue;
                string key = e.ClientIp == "" ? "(unknown)" : e.ClientIp;
                ClientSummary c;
                if (!map.TryGetValue(key, out c)) { c = new ClientSummary { Ip = key }; map[key] = c; }
                c.Count++;
                if (e.Kind == BindKind.Simple) c.SimpleCount++;
                else if (e.Kind == BindKind.Sasl) c.SaslCount++;
                else if (e.EventId != 2889) c.CbtCount++;
                c.Kinds.Add(e.Kind);
                c.Accounts.Add(e.Account == "" ? "(none)" : e.Account);
                c.Dcs.Add(e.Dc);
                if (e.ClientPort != "") c.Ports.Add(e.ClientPort);
                if (e.Time < c.First) c.First = e.Time;
                if (e.Time > c.Last) c.Last = e.Time;
            }
            return map.Values.OrderByDescending(c => c.Count).ThenBy(c => c.Ip).ToList();
        }

        void Resolve(List<ClientSummary> clients, CancellationToken ct)
        {
            L.Info("Resolving " + clients.Count + " client address(es) with " + S.ParallelDns + " parallel lookups");
            int done = 0;
            var sw = Stopwatch.StartNew();
            FireStage("Resolving client names", 0, clients.Count);
            RunWorkers(clients, S.ParallelDns, ct, c =>
            {
                var r = ResolveOne(c.Ip);
                c.Name = r.Item1;
                c.NameVerified = r.Item2;
                int n = Interlocked.Increment(ref done);
                FireStage("Resolving client names", n, clients.Count);
            });
            int named = clients.Count(c => c.Name != "");
            L.Info("Names found for " + named + " of " + clients.Count + " address(es) in " + sw.Elapsed.TotalSeconds.ToString("0.0") + " s");
        }

        Tuple<string, bool> ResolveOne(string ip)
        {
            Tuple<string, bool> hit;
            if (DnsCache.TryGetValue(ip, out hit)) return hit;
            IPAddress addr;
            var result = Tuple.Create("", false);
            if (IPAddress.TryParse(ip, out addr))
            {
                var sw = Stopwatch.StartNew();
                try
                {
                    var t = Dns.GetHostEntryAsync(addr);
                    if (t.Wait(4000))
                    {
                        string name = t.Result.HostName ?? "";
                        if (name != "" && !string.Equals(name, ip, StringComparison.OrdinalIgnoreCase))
                        {
                            bool ok = false;
                            try
                            {
                                var f = Dns.GetHostAddressesAsync(name);
                                if (f.Wait(4000)) ok = f.Result.Any(a => a.Equals(addr));
                            }
                            catch { }
                            result = Tuple.Create(name, ok);
                            L.Debug("PTR " + ip + " -> " + name + (ok ? " (forward check OK, " : " (forward check failed, ") + sw.ElapsedMilliseconds + " ms)");
                        }
                    }
                    else L.Verbose("PTR " + ip + ": no answer within 4 s");
                }
                catch (Exception ex)
                {
                    var inner = ex is AggregateException && ex.InnerException != null ? ex.InnerException : ex;
                    L.Verbose("PTR " + ip + ": " + inner.Message);
                }
            }
            DnsCache[ip] = result;
            return result;
        }
    }
}
