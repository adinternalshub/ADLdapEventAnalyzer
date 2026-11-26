// ADLdapEventAnalyzer - Program.cs
// Project: ADLdapEventAnalyzer | Author: Jinish Kunjilikkattil | https://adinternalshub.com/ | MIT License
// Entry point: the window by default, or a headless scan with /scan for scheduled or scripted use.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

namespace ADLdapEventAnalyzer
{
    static class Program
    {
        const string Help =
@"AD LDAP Event Analyzer {0} - https://adinternalshub.com/

  ADLdapEventAnalyzer.exe                       open the window
  ADLdapEventAnalyzer.exe /scan [options]       scan without a window and save the files

Options for /scan
  /domain:<a,b>      domains to scan (default: your own domain)
  /forest            every domain in your forest
  /dc:<a,b>          only these domain controllers (instead of whole domains)
  /days:<n>          time range in days, 0 = everything in the log (default 7)
  /max:<n>           maximum events per DC, 0 = no limit (default 5000)
  /parallel:<n>      DCs queried at the same time (default 8)
  /dns:<n>           name lookups at the same time (default 32)
  /timeout:<sec>     timeout per DC (default 120)
  /noresolve         do not resolve client addresses to names
  /events:<list>     2889,summary,posture,cbt (default: all)
  /log:<level>       info, verbose or debug (default verbose)
  /out:<folder>      output folder (default: Desktop\ADLdapEventAnalyzer)
  /format:<f>        csv, xlsx or both (default both)
  /raw               also save the raw event XML

Other
  /demo              open the window with sample data
  /snap:<folder>     with /demo: save a PNG of every tab and exit
  /?                 this help

Exit codes: 0 = all DCs OK, 1 = some DCs failed or timed out, 2 = bad arguments or nothing to scan.
No elevation is needed. The account needs Event Log Readers (or Domain Admins) on the DCs.";

        [STAThread]
        static int Main(string[] args)
        {
            var opt = Parse(args);
            if (opt.ContainsKey("?") || opt.ContainsKey("help") || opt.ContainsKey("h"))
            {
                AttachToConsole();
                Console.WriteLine(string.Format(Help, Branding.Version));
                return 0;
            }
            if (opt.ContainsKey("scan")) { AttachToConsole(); return Headless(opt); }
            string icoPath;
            if (opt.TryGetValue("makeicon", out icoPath) && icoPath != "") { WriteIcon(icoPath); return 0; }
            string demoOut;
            if (opt.ContainsKey("demo") && opt.TryGetValue("export", out demoOut) && demoOut != "")
            {
                // Sample export without a window: checks the CSV and Excel writers on any machine.
                var dr = Demo.Make();
                Exporter.WriteCsv(dr, demoOut);
                Exporter.WriteXlsx(dr, demoOut);
                return 0;
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.ThreadException += (s, e) => MessageBox.Show(e.Exception.ToString(), Branding.Title, MessageBoxButtons.OK, MessageBoxIcon.Error);
            var form = new MainForm();
            if (opt.ContainsKey("demo"))
            {
                form.SkipDiscovery = true;
                form.Shown += (s, e) =>
                {
                    form.LoadDemo();
                    string snap;
                    if (opt.TryGetValue("snap", out snap) && snap != "")
                    {
                        form.SaveScreenshots(Environment.ExpandEnvironmentVariables(snap));
                        form.Close();
                    }
                };
            }
            Application.Run(form);
            return 0;
        }

        /// <summary>Build tool helper: writes the application icon (PNG-compressed ICO) from the drawn logo.</summary>
        static void WriteIcon(string path)
        {
            int[] sizes = { 16, 24, 32, 48, 64, 128, 256 };
            var pngs = new List<byte[]>();
            foreach (int s in sizes)
                using (var bmp = Theme.Logo(s))
                using (var ms = new MemoryStream()) { bmp.Save(ms, System.Drawing.Imaging.ImageFormat.Png); pngs.Add(ms.ToArray()); }
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
            using (var w = new BinaryWriter(File.Create(path)))
            {
                w.Write((short)0); w.Write((short)1); w.Write((short)sizes.Length);
                int offset = 6 + 16 * sizes.Length;
                for (int i = 0; i < sizes.Length; i++)
                {
                    w.Write((byte)(sizes[i] >= 256 ? 0 : sizes[i])); w.Write((byte)(sizes[i] >= 256 ? 0 : sizes[i]));
                    w.Write((byte)0); w.Write((byte)0); w.Write((short)1); w.Write((short)32);
                    w.Write(pngs[i].Length); w.Write(offset);
                    offset += pngs[i].Length;
                }
                foreach (var p in pngs) w.Write(p);
            }
        }

        static Dictionary<string, string> Parse(string[] args)
        {
            var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var a in args)
            {
                if (a.Length < 2 || (a[0] != '/' && a[0] != '-')) continue;
                string s = a.TrimStart('/', '-');
                int i = s.IndexOfAny(new[] { ':', '=' });
                if (i > 0) d[s.Substring(0, i)] = s.Substring(i + 1).Trim('"');
                else d[s] = "";
            }
            return d;
        }

        static void AttachToConsole()
        {
            try
            {
                if (NativeMethods.AttachConsole(-1))
                {
                    var o = new StreamWriter(Console.OpenStandardOutput()) { AutoFlush = true };
                    Console.SetOut(o);
                    Console.WriteLine();
                }
            }
            catch { }
        }

        static int Int(Dictionary<string, string> o, string key, int def, int min, int max)
        {
            string v; int n;
            if (!o.TryGetValue(key, out v) || !int.TryParse(v, out n)) return def;
            return Math.Max(min, Math.Min(max, n));
        }

        static List<string> List(Dictionary<string, string> o, string key)
        {
            string v;
            if (!o.TryGetValue(key, out v)) return new List<string>();
            return v.Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim()).ToList();
        }

        static int Headless(Dictionary<string, string> o)
        {
            var log = new Logger();
            string lv;
            log.Level = o.TryGetValue("log", out lv) ? (lv.StartsWith("d", StringComparison.OrdinalIgnoreCase) ? LogLevel.Debug : lv.StartsWith("i", StringComparison.OrdinalIgnoreCase) ? LogLevel.Info : LogLevel.Verbose) : LogLevel.Verbose;
            log.Written += l =>
            {
                var c = Console.ForegroundColor;
                if (l.Level == LogLevel.Error) Console.ForegroundColor = ConsoleColor.Red;
                else if (l.Level == LogLevel.Warn) Console.ForegroundColor = ConsoleColor.Yellow;
                else if (l.Level >= LogLevel.Verbose) Console.ForegroundColor = ConsoleColor.DarkGray;
                Console.WriteLine(l.ToString());
                Console.ForegroundColor = c;
            };

            var s = new ScanSettings();
            s.Level = log.Level;
            s.Days = Int(o, "days", 7, 0, 3650);
            s.MaxEventsPerDc = Int(o, "max", 5000, 0, 100000000);
            s.ParallelDcs = Int(o, "parallel", 8, 1, 64);
            s.ParallelDns = Int(o, "dns", 32, 1, 128);
            s.TimeoutSec = Int(o, "timeout", 120, 10, 7200);
            s.ResolveNames = !o.ContainsKey("noresolve");
            s.SaveRawXml = o.ContainsKey("raw");
            string outDir;
            if (o.TryGetValue("out", out outDir) && outDir != "") s.OutputFolder = Environment.ExpandEnvironmentVariables(outDir);
            string fmt;
            if (o.TryGetValue("format", out fmt))
            {
                fmt = fmt.ToLowerInvariant();
                s.Csv = fmt.Contains("csv") || fmt == "both";
                s.Xlsx = fmt.Contains("xls") || fmt == "both";
            }
            var ev = List(o, "events");
            if (ev.Count > 0)
            {
                Func<string, bool> has = k => ev.Any(x => x.Equals(k, StringComparison.OrdinalIgnoreCase));
                s.Ev2889 = has("2889");
                s.EvSummary = has("summary") || has("2887") || has("2888");
                s.EvPosture = has("posture") || has("2886") || has("3041");
                s.EvCbt = has("cbt") || has("3039") || has("3040") || has("3074") || has("3075");
            }

            var dcs = List(o, "dc");
            var domains = List(o, "domain");
            if (o.ContainsKey("forest")) domains.AddRange(Discovery.ForestDomains(log));
            if (dcs.Count == 0 && domains.Count == 0)
            {
                try { using (var d = System.DirectoryServices.ActiveDirectory.Domain.GetCurrentDomain()) domains.Add(d.Name); }
                catch (Exception ex) { log.Error("Your domain could not be found (" + ex.Message + "). Use /domain: or /dc:."); return 2; }
            }
            foreach (var name in dcs.Concat(domains).Distinct(StringComparer.OrdinalIgnoreCase))
                foreach (var t in Discovery.DomainControllers(name, log))
                    if (!s.Targets.Any(x => string.Equals(x.Name, t.Name, StringComparison.OrdinalIgnoreCase))) s.Targets.Add(t);
            if (s.Targets.Count == 0) { log.Error("No domain controllers to scan."); return 2; }
            if (s.EventIds().Count == 0) { log.Error("No events selected - check /events:."); return 2; }

            try { Directory.CreateDirectory(s.OutputFolder); }
            catch (Exception ex) { log.Error("Output folder: " + ex.Message); return 2; }
            log.OpenFile(Path.Combine(s.OutputFolder, Branding.Name + "_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".log"));

            var cts = new CancellationTokenSource();
            Console.CancelKeyPress += (sender, e) => { e.Cancel = true; log.Warn("Stopping (Ctrl+C)..."); cts.Cancel(); };
            var col = new Collector(s, log);
            ScanResult r;
            try { r = col.Run(cts.Token); }
            catch (Exception ex) { log.Error("Scan failed: " + ex); log.CloseFile(); return 2; }
            r.LogFile = log.FilePath;
            try
            {
                if (s.Csv) foreach (var f in Exporter.WriteCsv(r, s.OutputFolder)) log.Info("Saved " + f);
                if (s.Xlsx) log.Info("Saved " + Exporter.WriteXlsx(r, s.OutputFolder));
                if (s.SaveRawXml && col.RawXml.Count > 0) log.Info("Saved " + Exporter.WriteRawXml(col.RawXml, r, s.OutputFolder));
            }
            catch (Exception ex) { log.Error("Export failed: " + ex.Message); }
            int bad = r.Dcs.Count(d => d.Status != "OK");
            log.Info(string.Format("Done: {0} DCs ({1} not OK), {2:N0} events, {3:N0} clients, {4:0.0} s. Log: {5}", r.Dcs.Count, bad, r.Events.Count, r.Clients.Count, r.Seconds, log.FilePath));
            log.CloseFile();
            return bad > 0 || r.Cancelled ? 1 : 0;
        }
    }
}
