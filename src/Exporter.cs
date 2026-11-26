// ADLdapEventAnalyzer - Exporter.cs
// Project: ADLdapEventAnalyzer | Author: Jinish Kunjilikkattil | https://adinternalshub.com/ | MIT License
// Writes the scan as CSV files and as an Excel .xlsx workbook built directly as Open XML (Excel is not needed).
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security;
using System.Text;

namespace ADLdapEventAnalyzer
{
    public class Table
    {
        public string Name;
        public string[] Columns;
        public bool[] Numeric;
        public List<object[]> Rows = new List<object[]>();
    }

    public static class Exporter
    {
        public static string Stamp(ScanResult r) { return r.Started.ToString("yyyyMMdd_HHmmss"); }

        public static string BaseName(ScanResult r)
        {
            string dom = r.DomainsText().Replace(", ", "+");
            if (dom.Length > 60) dom = dom.Substring(0, 60);
            foreach (char c in Path.GetInvalidFileNameChars()) dom = dom.Replace(c, '_');
            return Branding.Name + "_" + (dom == "" ? "scan" : dom) + "_" + Stamp(r);
        }

        public static string D(DateTime t) { return t == DateTime.MinValue || t == DateTime.MaxValue ? "" : t.ToString("yyyy-MM-dd HH:mm:ss"); }
        static string D(DateTime? t) { return t.HasValue ? D(t.Value) : ""; }
        static object L(long v) { return v < 0 ? (object)"" : v; }

        /// <summary>The client's source ports, sorted, shortened after 20.</summary>
        public static string PortList(ClientSummary c)
        {
            var ports = c.Ports.Where(p => p != "").Select(p => { int n; return int.TryParse(p, out n) ? n : -1; }).Where(n => n >= 0).OrderBy(n => n).ToList();
            string s = string.Join(", ", ports.Take(20));
            return ports.Count > 20 ? s + " ... (+" + (ports.Count - 20) + ")" : s;
        }

        public static List<Table> Tables(ScanResult r)
        {
            var list = new List<Table>();

            var sum = new Table { Name = "Summary", Columns = new[] { "Item", "Value" }, Numeric = new[] { false, false } };
            Action<string, object> add = (k, v) => sum.Rows.Add(new object[] { k, v });
            add("Tool", Branding.Title + " " + Branding.Version);
            add("Scan started", D(r.Started));
            add("Duration (s)", r.Seconds.ToString("0.0", CultureInfo.InvariantCulture));
            add("Run by", r.RunBy + (r.Elevated ? " (elevated)" : " (not elevated)"));
            add("Computer", r.Machine);
            add("Domains", r.DomainsText());
            add("Time range", r.Settings.RangeText());
            add("Domain controllers", r.Dcs.Count + " (" + r.Dcs.Count(d => d.Status == "OK") + " OK)");
            add("Events read", r.Events.Count);
            add("Unprotected binds (2889)", r.Count(2889));
            add("Simple binds in clear text", r.Events.Count(e => e.Kind == BindKind.Simple));
            add("SASL binds without signing", r.Events.Count(e => e.Kind == BindKind.Sasl));
            add("Channel binding events (3039/3074/3075)", r.Count(3039) + r.Count(3074) + r.Count(3075));
            add("Client addresses", r.Clients.Count);
            add("Accounts", r.Clients.SelectMany(c => c.Accounts).Distinct(StringComparer.OrdinalIgnoreCase).Count());
            add("Cancelled", r.Cancelled ? "yes" : "no");
            add("Website", Branding.Website);
            list.Add(sum);

            var cl = new Table
            {
                Name = "Clients",
                Columns = new[] { "Client IP", "Resolved name", "Name verified", "Accounts", "Type of bind", "Binds", "Simple binds", "SASL unsigned", "Channel binding events", "Seen on DCs", "Distinct ports", "Client ports", "First seen", "Last seen" },
                Numeric = new[] { false, false, false, false, false, true, true, true, true, false, true, false, false, false }
            };
            foreach (var c in r.Clients)
                cl.Rows.Add(new object[] { c.Ip, c.Name, c.Name == "" ? "" : (c.NameVerified ? "yes" : "no"), string.Join("; ", c.Accounts.OrderBy(x => x)), c.MainKind,
                    c.Count, c.SimpleCount, c.SaslCount, c.CbtCount, string.Join(", ", c.Dcs.OrderBy(x => x)), c.Ports.Count, PortList(c), D(c.First), D(c.Last) });
            list.Add(cl);

            var ev = new Table
            {
                Name = "Events",
                Columns = new[] { "Time", "Domain controller", "Domain", "Event ID", "Client IP", "Client name", "Client port", "Account", "Binding type", "Type of bind", "Detail" },
                Numeric = new[] { false, false, false, true, false, false, false, false, false, false, false }
            };
            foreach (var e in r.Events)
                ev.Rows.Add(new object[] { D(e.Time), e.Dc, e.Domain, e.EventId, e.ClientIp, e.ClientName, e.ClientPort, e.Account, e.BindingRaw, e.Kind, e.Detail });
            list.Add(ev);

            var dc = new Table
            {
                Name = "DomainControllers",
                Columns = new[] { "Domain controller", "Domain", "Site", "OS", "Status", "Error", "Events", "Client binds", "Seconds", "Stopped at limit", "LDAP signing", "Channel binding", "Allowed 24h simple (2887)", "Allowed 24h SASL (2887)", "Rejected 24h simple (2888)", "Rejected 24h SASL (2888)", "LDAPS without CBT 24h (3040)", "CBT failures (3039)", "Last 2886", "Last 3041" },
                Numeric = new[] { false, false, false, false, false, false, true, true, true, false, false, false, true, true, true, true, true, true, false, false }
            };
            foreach (var d in r.Dcs)
                dc.Rows.Add(new object[] { d.Target.Name, d.Target.Domain, d.Target.Site, d.Target.OS, d.Status, d.Error, d.Events, d.ClientEvents,
                    Math.Round(d.Seconds, 1), d.Truncated ? "yes" : "no", d.Signing, d.ChannelBinding, L(d.AllowedSimple), L(d.AllowedSasl), L(d.RejectedSimple), L(d.RejectedSasl),
                    L(d.UnprotectedLdaps), d.CbtFailures, D(d.Last2886), D(d.Last3041) });
            list.Add(dc);
            return list;
        }

        // ---------------- CSV ----------------
        public static List<string> WriteCsv(ScanResult r, string folder)
        {
            Directory.CreateDirectory(folder);
            var files = new List<string>();
            string b = BaseName(r);
            foreach (var t in Tables(r))
            {
                string path = Path.Combine(folder, b + "_" + t.Name + ".csv");
                using (var w = new StreamWriter(path, false, new UTF8Encoding(true)))
                {
                    w.WriteLine(string.Join(",", t.Columns.Select(Csv)));
                    foreach (var row in t.Rows) w.WriteLine(string.Join(",", row.Select(v => Csv(Cell(v)))));
                }
                files.Add(path);
            }
            return files;
        }

        static string Cell(object v)
        {
            if (v == null) return "";
            if (v is double) return ((double)v).ToString("0.###", CultureInfo.InvariantCulture);
            return Convert.ToString(v, CultureInfo.InvariantCulture);
        }

        static string Csv(string s)
        {
            s = s ?? "";
            // Neutralise formula injection when the file is opened in a spreadsheet.
            if (s.Length > 0 && "=+-@".IndexOf(s[0]) >= 0 && !IsNumber(s)) s = "'" + s;
            if (s.IndexOfAny(new[] { ',', '"', '\r', '\n' }) >= 0) s = "\"" + s.Replace("\"", "\"\"") + "\"";
            return s;
        }

        static bool IsNumber(string s) { double d; return double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out d); }

        // ---------------- XLSX ----------------
        public static string WriteXlsx(ScanResult r, string folder)
        {
            Directory.CreateDirectory(folder);
            string path = Path.Combine(folder, BaseName(r) + ".xlsx");
            var tables = Tables(r);
            if (File.Exists(path)) File.Delete(path);
            using (var fs = new FileStream(path, FileMode.CreateNew))
            using (var zip = new ZipArchive(fs, ZipArchiveMode.Create))
            {
                var sb = new StringBuilder();
                sb.Append("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\">");
                sb.Append("<Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/><Default Extension=\"xml\" ContentType=\"application/xml\"/>");
                sb.Append("<Override PartName=\"/xl/workbook.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml\"/>");
                sb.Append("<Override PartName=\"/xl/styles.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml\"/>");
                sb.Append("<Override PartName=\"/docProps/core.xml\" ContentType=\"application/vnd.openxmlformats-package.core-properties+xml\"/>");
                for (int i = 1; i <= tables.Count; i++)
                    sb.Append("<Override PartName=\"/xl/worksheets/sheet" + i + ".xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml\"/>");
                sb.Append("</Types>");
                Put(zip, "[Content_Types].xml", sb.ToString());

                Put(zip, "_rels/.rels", "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">" +
                    "<Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument\" Target=\"xl/workbook.xml\"/>" +
                    "<Relationship Id=\"rId2\" Type=\"http://schemas.openxmlformats.org/package/2006/relationships/metadata/core-properties\" Target=\"docProps/core.xml\"/></Relationships>");

                Put(zip, "docProps/core.xml", "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><cp:coreProperties xmlns:cp=\"http://schemas.openxmlformats.org/package/2006/metadata/core-properties\" " +
                    "xmlns:dc=\"http://purl.org/dc/elements/1.1/\" xmlns:dcterms=\"http://purl.org/dc/terms/\" xmlns:xsi=\"http://www.w3.org/2001/XMLSchema-instance\">" +
                    "<dc:title>" + X(Branding.Title + " - " + r.DomainsText()) + "</dc:title><dc:creator>" + X(Branding.Title + " " + Branding.Version) + "</dc:creator>" +
                    "<dcterms:created xsi:type=\"dcterms:W3CDTF\">" + DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ") + "</dcterms:created></cp:coreProperties>");

                sb.Clear();
                sb.Append("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><workbook xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\" xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\"><sheets>");
                for (int i = 1; i <= tables.Count; i++) sb.Append("<sheet name=\"" + X(tables[i - 1].Name) + "\" sheetId=\"" + i + "\" r:id=\"rId" + i + "\"/>");
                sb.Append("</sheets></workbook>");
                Put(zip, "xl/workbook.xml", sb.ToString());

                sb.Clear();
                sb.Append("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">");
                for (int i = 1; i <= tables.Count; i++) sb.Append("<Relationship Id=\"rId" + i + "\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet\" Target=\"worksheets/sheet" + i + ".xml\"/>");
                sb.Append("<Relationship Id=\"rId" + (tables.Count + 1) + "\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles\" Target=\"styles.xml\"/></Relationships>");
                Put(zip, "xl/_rels/workbook.xml.rels", sb.ToString());

                // Styles: 0 normal, 1 bold header on teal with white text.
                Put(zip, "xl/styles.xml", "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><styleSheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\">" +
                    "<fonts count=\"2\"><font><sz val=\"10\"/><name val=\"Segoe UI\"/></font><font><b/><sz val=\"10\"/><color rgb=\"FFFFFFFF\"/><name val=\"Segoe UI\"/></font></fonts>" +
                    "<fills count=\"3\"><fill><patternFill patternType=\"none\"/></fill><fill><patternFill patternType=\"gray125\"/></fill><fill><patternFill patternType=\"solid\"><fgColor rgb=\"FF0F6C7C\"/><bgColor indexed=\"64\"/></patternFill></fill></fills>" +
                    "<borders count=\"1\"><border><left/><right/><top/><bottom/><diagonal/></border></borders>" +
                    "<cellStyleXfs count=\"1\"><xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\"/></cellStyleXfs>" +
                    "<cellXfs count=\"2\"><xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\" xfId=\"0\"/><xf numFmtId=\"0\" fontId=\"1\" fillId=\"2\" borderId=\"0\" xfId=\"0\" applyFont=\"1\" applyFill=\"1\"/></cellXfs>" +
                    "<cellStyles count=\"1\"><cellStyle name=\"Normal\" xfId=\"0\" builtinId=\"0\"/></cellStyles></styleSheet>");

                for (int i = 1; i <= tables.Count; i++) PutSheet(zip, "xl/worksheets/sheet" + i + ".xml", tables[i - 1]);
            }
            return path;
        }

        static void Put(ZipArchive zip, string name, string content)
        {
            var e = zip.CreateEntry(name, CompressionLevel.Optimal);
            using (var w = new StreamWriter(e.Open(), new UTF8Encoding(false))) w.Write(content);
        }

        static void PutSheet(ZipArchive zip, string name, Table t)
        {
            var e = zip.CreateEntry(name, CompressionLevel.Optimal);
            using (var w = new StreamWriter(e.Open(), new UTF8Encoding(false)))
            {
                int cols = t.Columns.Length;
                var widths = new int[cols];
                for (int c = 0; c < cols; c++) widths[c] = Math.Max(8, t.Columns[c].Length + 2);
                int sample = Math.Min(t.Rows.Count, 500);
                for (int r = 0; r < sample; r++)
                    for (int c = 0; c < cols; c++)
                        widths[c] = Math.Min(70, Math.Max(widths[c], Cell(t.Rows[r][c]).Length + 2));

                w.Write("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><worksheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\">");
                w.Write("<sheetViews><sheetView workbookViewId=\"0\"><pane ySplit=\"1\" topLeftCell=\"A2\" activePane=\"bottomLeft\" state=\"frozen\"/></sheetView></sheetViews>");
                w.Write("<cols>");
                for (int c = 0; c < cols; c++) w.Write("<col min=\"" + (c + 1) + "\" max=\"" + (c + 1) + "\" width=\"" + widths[c] + "\" customWidth=\"1\"/>");
                w.Write("</cols><sheetData>");
                w.Write("<row r=\"1\">");
                for (int c = 0; c < cols; c++) w.Write("<c r=\"" + Ref(c, 1) + "\" t=\"inlineStr\" s=\"1\"><is><t>" + X(t.Columns[c]) + "</t></is></c>");
                w.Write("</row>");
                for (int r = 0; r < t.Rows.Count; r++)
                {
                    int rn = r + 2;
                    w.Write("<row r=\"" + rn + "\">");
                    for (int c = 0; c < cols; c++)
                    {
                        object v = t.Rows[r][c];
                        string s = Cell(v);
                        if (s == "") continue;
                        if (t.Numeric[c] && IsNumber(s)) w.Write("<c r=\"" + Ref(c, rn) + "\"><v>" + s + "</v></c>");
                        else w.Write("<c r=\"" + Ref(c, rn) + "\" t=\"inlineStr\"><is><t xml:space=\"preserve\">" + X(s) + "</t></is></c>");
                    }
                    w.Write("</row>");
                }
                w.Write("</sheetData>");
                if (t.Rows.Count > 0) w.Write("<autoFilter ref=\"A1:" + Ref(cols - 1, t.Rows.Count + 1) + "\"/>");
                w.Write("</worksheet>");
            }
        }

        static string Ref(int col, int row)
        {
            string s = "";
            int c = col + 1;
            while (c > 0) { int m = (c - 1) % 26; s = (char)('A' + m) + s; c = (c - 1) / 26; }
            return s + row;
        }

        static string X(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var sb = new StringBuilder(s.Length);
            foreach (char ch in s)
            {
                // Drop characters that are not allowed in XML 1.0.
                if (ch < 0x20 && ch != '\t' && ch != '\n' && ch != '\r') continue;
                sb.Append(ch);
            }
            return SecurityElement.Escape(sb.ToString());
        }

        public static string WriteRawXml(IEnumerable<string> raw, ScanResult r, string folder)
        {
            Directory.CreateDirectory(folder);
            string path = Path.Combine(folder, BaseName(r) + "_RawEvents.xml");
            using (var w = new StreamWriter(path, false, new UTF8Encoding(true)))
            {
                w.WriteLine("<Events>");
                foreach (var x in raw) w.WriteLine(x);
                w.WriteLine("</Events>");
            }
            return path;
        }
    }
}
