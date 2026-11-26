// ADLdapEventAnalyzer - MainForm.cs
// Project: ADLdapEventAnalyzer | Author: Jinish Kunjilikkattil | https://adinternalshub.com/ | MIT License
// Windows Forms front-end: Scan setup, Dashboard, Clients, Events, Domain controllers, Log, About.
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Data;
using System.Diagnostics;
using System.Diagnostics.Eventing.Reader;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace ADLdapEventAnalyzer
{
    public class MainForm : Form
    {
        readonly Logger log = new Logger();
        readonly List<DcTarget> targets = new List<DcTarget>();
        ScanResult result;
        Collector lastCollector;
        CancellationTokenSource cts;
        bool running;
        public bool SkipDiscovery;
        Card cDom;
        readonly ConcurrentQueue<LogLine> pendingLog = new ConcurrentQueue<LogLine>();
        readonly System.Windows.Forms.Timer uiTimer = new System.Windows.Forms.Timer();

        HeaderBand header; TabStrip tabs; Panel content; readonly Panel[] pages = new Panel[7];
        Button btnStart, btnExport; ContextMenuStrip exportMenu;
        StatusStrip status; ToolStripStatusLabel stLeft, stPar, stLog, stOut;

        Label lblForest, lblSel; CheckedListBox clbDomains; TextBox txtAdd; DataGridView gridTargets;
        ComboBox cmbRange; NumericUpDown numMax; CheckBox chk2889, chkSummary, chkPosture, chkCbt;
        TrackBar trkDc, trkDns; Label lblDc, lblDns; NumericUpDown numTimeout; CheckBox chkResolve;
        ComboBox cmbLevel; CheckBox chkRaw, chkCsv, chkXlsx; TextBox txtOut;
        ProgressBar prog; Label lblStage; DataGridView gridProg; Card cardProg;
        readonly Dictionary<DcTarget, int> progRow = new Dictionary<DcTarget, int>();
        bool suppressDomainEvents;

        KpiTile[] kpi; DayBars dayBars; Donut donut; BarList topClients, topAccounts, perDc; Label lblDashEmpty; Panel dashBody;

        DataTable dtClients, dtEvents, dtDcs; DataGridView gridClients, gridEvents, gridDcs;
        TextBox txtClientFilter, txtEventFilter; ComboBox cmbKind, cmbEventId; Label lblEventsInfo, lblClientsInfo;

        RichTextBox rtbLog; ComboBox cmbLogView; Label lblLogPath; Label lblAboutRun;

        public MainForm()
        {
            Text = Branding.Title + " " + Branding.Version;
            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            Font = Theme.UiFont(9f);
            BackColor = Theme.Window;
            Size = new Size(1340, 900);
            MinimumSize = new Size(1080, 700);
            StartPosition = FormStartPosition.CenterScreen;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            BuildChrome();
            pages[0] = BuildSetup();
            pages[1] = BuildDashboard();
            pages[2] = BuildClients();
            pages[3] = BuildEvents();
            pages[4] = BuildDcs();
            pages[5] = BuildLog();
            pages[6] = BuildAbout();
            foreach (var p in pages) { p.Dock = DockStyle.Fill; p.Visible = false; content.Controls.Add(p); }
            ShowPage(0);

            log.Written += l => pendingLog.Enqueue(l);
            uiTimer.Interval = 250;
            uiTimer.Tick += (s, e) => DrainLog();
            uiTimer.Start();
            log.Info("Ready. Choose domains and domain controllers on the Scan setup tab, then press Start scan.");
            Shown += (s, e) => { if (!SkipDiscovery && targets.Count == 0) Discover(); };
            FormClosing += (s, e) => { if (cts != null) cts.Cancel(); log.CloseFile(); };
        }

        // ------------------------------------------------------------ chrome
        void BuildChrome()
        {
            content = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Window, Padding = new Padding(16, 14, 16, 8) };
            Controls.Add(content);

            status = new StatusStrip { BackColor = Color.FromArgb(238, 242, 245), SizingGrip = true };
            stLeft = new ToolStripStatusLabel("Ready") { Spring = true, TextAlign = ContentAlignment.MiddleLeft };
            stPar = new ToolStripStatusLabel();
            stLog = new ToolStripStatusLabel();
            stOut = new ToolStripStatusLabel();
            status.Items.AddRange(new ToolStripItem[] { stLeft, stPar, stLog, stOut });
            Controls.Add(status);

            tabs = new TabStrip { Dock = DockStyle.Top };
            tabs.Tabs.AddRange(new[] { "Scan setup", "Dashboard", "Clients", "Events", "Domain controllers", "Log", "About" });
            tabs.SelectedChanged += ShowPage;
            Controls.Add(tabs);

            header = new HeaderBand { Dock = DockStyle.Top };
            btnStart = Theme.MakeButton("\u25B6  Start scan", true);
            btnStart.Click += (s, e) => StartOrStop();
            btnExport = Theme.MakeButton("\u21E9  Export  \u25BE");
            btnExport.BackColor = Color.FromArgb(40, 255, 255, 255);
            btnExport.ForeColor = Color.White;
            btnExport.FlatAppearance.BorderColor = Color.FromArgb(140, 255, 255, 255);
            btnExport.FlatAppearance.MouseOverBackColor = Color.FromArgb(70, 255, 255, 255);
            btnExport.Enabled = false;
            exportMenu = new ContextMenuStrip();
            exportMenu.Items.Add("CSV files", null, (s, e) => DoExport(true, false, null));
            exportMenu.Items.Add("Excel workbook (.xlsx)", null, (s, e) => DoExport(false, true, null));
            exportMenu.Items.Add("CSV and Excel", null, (s, e) => DoExport(true, true, null));
            exportMenu.Items.Add(new ToolStripSeparator());
            exportMenu.Items.Add("Save to another folder...", null, (s, e) =>
            {
                using (var d = new FolderBrowserDialog { Description = "Folder for the export", SelectedPath = txtOut.Text })
                    if (d.ShowDialog(this) == DialogResult.OK) DoExport(chkCsv.Checked || !chkXlsx.Checked, chkXlsx.Checked, d.SelectedPath);
            });
            exportMenu.Items.Add("Open the output folder", null, (s, e) => OpenFolder(txtOut.Text));
            btnExport.Click += (s, e) => exportMenu.Show(btnExport, new Point(0, btnExport.Height));
            header.Controls.Add(btnStart);
            header.Controls.Add(btnExport);
            header.Resize += (s, e) => PlaceHeaderButtons();
            Controls.Add(header);
            PlaceHeaderButtons();
            UpdateStatusBar();
        }

        void PlaceHeaderButtons()
        {
            if (btnExport == null) return;
            btnExport.Location = new Point(header.Width - btnExport.Width - 18, (header.Height - btnExport.Height) / 2);
            btnStart.Location = new Point(btnExport.Left - btnStart.Width - 10, (header.Height - btnStart.Height) / 2);
            header.Invalidate();
        }

        void ShowPage(int i)
        {
            for (int k = 0; k < pages.Length; k++) if (pages[k] != null) pages[k].Visible = k == i;
            if (tabs.Selected != i) { tabs.Selected = i; tabs.Invalidate(); }
            if (i == 5) RenderLog();
        }

        void SetHeaderState(string text, Color dot)
        {
            header.Status = text; header.StatusDot = dot; header.Invalidate();
        }

        void UpdateStatusBar()
        {
            if (stPar == null || trkDc == null) return;
            stPar.Text = "Parallel DCs: " + trkDc.Value;
            stLog.Text = "Log: " + cmbLevel.Text;
            stOut.Text = "Output: " + txtOut.Text;
        }

        // ------------------------------------------------------------ helpers
        static TableLayoutPanel Table(int cols, params float[] percents)
        {
            var t = new TableLayoutPanel { ColumnCount = cols, Dock = DockStyle.Fill, BackColor = Color.White, AutoSize = false };
            for (int i = 0; i < cols; i++)
                t.ColumnStyles.Add(percents.Length > i && percents[i] > 0 ? new ColumnStyle(SizeType.Percent, percents[i]) : new ColumnStyle(SizeType.AutoSize));
            return t;
        }

        static FlowLayoutPanel Flow()
        {
            return new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false, BackColor = Color.White, Margin = new Padding(0, 4, 0, 4), Dock = DockStyle.Fill };
        }

        static Label Note(string text, int width)
        {
            return new Label { Text = text, ForeColor = Theme.Ink3, Font = Theme.UiFont(8.5f), AutoSize = true, MaximumSize = new Size(width, 0), Margin = new Padding(22, 0, 0, 6), BackColor = Color.White };
        }

        static CheckBox Check(string text, bool on)
        {
            return new CheckBox { Text = text, Checked = on, AutoSize = true, Font = Theme.UiFont(9f, FontStyle.Bold), ForeColor = Theme.Ink, Margin = new Padding(3, 6, 3, 0), BackColor = Color.White };
        }

        static Label RowLabel(string text)
        {
            return new Label { Text = text, AutoSize = false, Width = 190, Height = 26, TextAlign = ContentAlignment.MiddleLeft, ForeColor = Theme.Ink2, BackColor = Color.White, Margin = new Padding(0, 4, 8, 0) };
        }

        // ------------------------------------------------------------ Scan setup
        Panel BuildSetup()
        {
            var page = new Panel { AutoScroll = true, BackColor = Theme.Window };
            var grid = new TableLayoutPanel { ColumnCount = 2, Dock = DockStyle.Top, AutoSize = true, BackColor = Theme.Window };
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 54));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 46));

            // --- Domains
            cDom = new Card("Domains to scan") { Dock = DockStyle.Fill, Height = 270, Margin = new Padding(0, 0, 12, 12) };
            cDom.Hint = "Signed in as " + Environment.UserDomainName + "\\" + Environment.UserName + " - no elevation needed";
            var tDom = Table(1, 100);
            var f1 = Flow();
            var btnDiscover = Theme.MakeButton("\u21BB  Discover forest domains");
            btnDiscover.Click += (s, e) => Discover();
            lblForest = new Label { AutoSize = true, ForeColor = Theme.Ink2, Margin = new Padding(12, 8, 0, 0), BackColor = Color.White, Text = "Forest: (not read yet)" };
            f1.Controls.Add(btnDiscover); f1.Controls.Add(lblForest);
            tDom.Controls.Add(f1);
            clbDomains = new CheckedListBox { Dock = DockStyle.Fill, BorderStyle = BorderStyle.None, CheckOnClick = true, IntegralHeight = false, Height = 110, Font = Theme.UiFont(9.5f, FontStyle.Bold), ForeColor = Theme.Ink, BackColor = Color.White };
            clbDomains.ItemCheck += DomainItemCheck;
            tDom.Controls.Add(clbDomains);
            tDom.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            tDom.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            tDom.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            var f2 = new TableLayoutPanel { ColumnCount = 2, Dock = DockStyle.Fill, AutoSize = true, BackColor = Color.White };
            f2.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            f2.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            txtAdd = new TextBox { Dock = DockStyle.Fill, Margin = new Padding(0, 6, 8, 0) };
            SetCue(txtAdd, "Add a domain (fabrikam.local) or a single DC (DC01.fabrikam.local)");
            txtAdd.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; AddDomain(); } };
            var btnAdd = Theme.MakeButton("+ Add");
            btnAdd.Click += (s, e) => AddDomain();
            f2.Controls.Add(txtAdd, 0, 0); f2.Controls.Add(btnAdd, 1, 0);
            tDom.Controls.Add(f2);
            cDom.Controls.Add(tDom);

            // --- DCs
            var cDcs = new Card("Domain controllers") { Dock = DockStyle.Fill, Height = 360, Margin = new Padding(0, 0, 12, 12) };
            var tDcs = Table(1, 100);
            gridTargets = new DataGridView { Dock = DockStyle.Fill };
            Theme.StyleGrid(gridTargets);
            gridTargets.ReadOnly = false;
            gridTargets.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            gridTargets.Columns.Add(new DataGridViewCheckBoxColumn { Name = "Scan", HeaderText = "Scan", FillWeight = 12 });
            foreach (var c in new[] { "Domain controller", "Domain", "Site", "OS" })
                gridTargets.Columns.Add(new DataGridViewTextBoxColumn { Name = c, HeaderText = c, ReadOnly = true, FillWeight = c == "Domain controller" ? 40 : 25 });
            gridTargets.CurrentCellDirtyStateChanged += (s, e) => { if (gridTargets.IsCurrentCellDirty) gridTargets.CommitEdit(DataGridViewDataErrorContexts.Commit); };
            gridTargets.CellValueChanged += (s, e) =>
            {
                if (e.RowIndex < 0 || e.ColumnIndex != 0) return;
                var t = gridTargets.Rows[e.RowIndex].Tag as DcTarget;
                if (t != null) { t.Selected = Convert.ToBoolean(gridTargets.Rows[e.RowIndex].Cells[0].Value); UpdateSelLabel(); }
            };
            tDcs.Controls.Add(gridTargets);
            tDcs.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            var f3 = Flow();
            var bAll = Theme.MakeButton("Select all");
            bAll.Click += (s, e) => SetAllTargets(true);
            var bNone = Theme.MakeButton("Select none");
            bNone.Click += (s, e) => SetAllTargets(false);
            var bTest = Theme.MakeButton("Test access");
            bTest.Click += (s, e) => TestAccess();
            lblSel = new Label { AutoSize = true, ForeColor = Theme.Ink2, Margin = new Padding(12, 8, 0, 0), BackColor = Color.White };
            f3.Controls.AddRange(new Control[] { bAll, bNone, bTest, lblSel });
            tDcs.Controls.Add(f3);
            tDcs.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            var n = Note("Reading the log needs Event Log Readers (or Domain Admins) on the domain controllers and the Remote Event Log Management firewall rules. Local administrator rights are not needed.", 640);
            n.Margin = new Padding(2, 2, 0, 0);
            tDcs.Controls.Add(n);
            tDcs.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            cDcs.Controls.Add(tDcs);

            // --- What to fetch
            var cFetch = new Card("What to fetch") { Dock = DockStyle.Fill, Height = 330, Margin = new Padding(0, 0, 0, 12) };
            var tF = Table(1, 100);
            var r1 = Flow();
            cmbRange = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 200 };
            cmbRange.Items.AddRange(new object[] { "Last 24 hours", "Last 7 days", "Last 30 days", "Last 90 days", "Everything in the log" });
            cmbRange.SelectedIndex = 1;
            r1.Controls.Add(RowLabel("Time range")); r1.Controls.Add(cmbRange);
            tF.Controls.Add(r1);
            var r2 = Flow();
            numMax = new NumericUpDown { Minimum = 0, Maximum = 10000000, Value = 5000, Width = 110, ThousandsSeparator = true };
            r2.Controls.Add(RowLabel("Max events per DC")); r2.Controls.Add(numMax);
            r2.Controls.Add(new Label { Text = "0 = no limit", AutoSize = true, ForeColor = Theme.Ink3, Margin = new Padding(8, 8, 0, 0), BackColor = Color.White });
            tF.Controls.Add(r2);
            chk2889 = Check("2889 - each unprotected bind", true);
            tF.Controls.Add(chk2889);
            tF.Controls.Add(Note("Client IP and port, account, binding type. Needs \"16 LDAP Interface Events\" = 2 on the DC.", 560));
            chkSummary = Check("2887 / 2888 - 24-hour summaries", true);
            tF.Controls.Add(chkSummary);
            tF.Controls.Add(Note("How many unprotected binds the DC allowed (2887) or rejected (2888).", 560));
            chkPosture = Check("2886 / 3041 - DC start-up warnings", true);
            tF.Controls.Add(chkPosture);
            tF.Controls.Add(Note("Written at start-up when the DC does not require signing (2886) or channel binding (3041).", 560));
            chkCbt = Check("3039 / 3040 / 3074 / 3075 - channel binding", true);
            tF.Controls.Add(chkCbt);
            tF.Controls.Add(Note("LDAPS binds that failed, or would fail, channel binding validation.", 560));
            cFetch.Controls.Add(tF);

            // --- Speed
            var cSpeed = new Card("Speed") { Dock = DockStyle.Fill, Height = 230, Margin = new Padding(0, 0, 0, 12) };
            var tS = Table(1, 100);
            var s1 = Flow();
            trkDc = new TrackBar { Minimum = 1, Maximum = 32, Value = 8, TickStyle = TickStyle.None, Width = 180, BackColor = Color.White, AutoSize = false, Height = 28 };
            lblDc = new Label { Text = "8", AutoSize = true, Font = Theme.UiFont(9f, FontStyle.Bold), Margin = new Padding(4, 6, 0, 0), BackColor = Color.White };
            trkDc.ValueChanged += (s, e) => { lblDc.Text = trkDc.Value.ToString(); UpdateStatusBar(); };
            s1.Controls.Add(RowLabel("DCs queried in parallel")); s1.Controls.Add(trkDc); s1.Controls.Add(lblDc);
            tS.Controls.Add(s1);
            var s2 = Flow();
            trkDns = new TrackBar { Minimum = 1, Maximum = 64, Value = 32, TickStyle = TickStyle.None, Width = 180, BackColor = Color.White, AutoSize = false, Height = 28 };
            lblDns = new Label { Text = "32", AutoSize = true, Font = Theme.UiFont(9f, FontStyle.Bold), Margin = new Padding(4, 6, 0, 0), BackColor = Color.White };
            trkDns.ValueChanged += (s, e) => lblDns.Text = trkDns.Value.ToString();
            s2.Controls.Add(RowLabel("Name lookups in parallel")); s2.Controls.Add(trkDns); s2.Controls.Add(lblDns);
            tS.Controls.Add(s2);
            var s3 = Flow();
            numTimeout = new NumericUpDown { Minimum = 10, Maximum = 3600, Value = 120, Width = 80 };
            s3.Controls.Add(RowLabel("Timeout per DC (seconds)")); s3.Controls.Add(numTimeout);
            tS.Controls.Add(s3);
            chkResolve = Check("Resolve client IP addresses to names", true);
            tS.Controls.Add(chkResolve);
            tS.Controls.Add(Note("Reverse DNS (PTR) with a cache, then a forward check that the name points back to the address.", 560));
            cSpeed.Controls.Add(tS);

            // --- Logging and output
            var cOut = new Card("Logging and output") { Dock = DockStyle.Fill, Height = 230, Margin = new Padding(0, 0, 0, 12) };
            var tO = Table(1, 100);
            var o1 = Flow();
            cmbLevel = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 240 };
            cmbLevel.Items.AddRange(new object[] { "Info", "Verbose", "Debug (every query and timing)" });
            cmbLevel.SelectedIndex = 1;
            cmbLevel.SelectedIndexChanged += (s, e) => UpdateStatusBar();
            o1.Controls.Add(RowLabel("Log level")); o1.Controls.Add(cmbLevel);
            tO.Controls.Add(o1);
            chkRaw = Check("Save the raw event XML (for troubleshooting; can be large)", false);
            tO.Controls.Add(chkRaw);
            var o2 = new TableLayoutPanel { ColumnCount = 3, Dock = DockStyle.Fill, AutoSize = true, BackColor = Color.White, Margin = new Padding(0, 6, 0, 0) };
            o2.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            o2.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            o2.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            txtOut = new TextBox { Text = ScanSettings.DefaultOutputFolder(), Dock = DockStyle.Fill, Margin = new Padding(0, 4, 8, 0) };
            txtOut.TextChanged += (s, e) => UpdateStatusBar();
            var bBrowse = Theme.MakeButton("Browse...");
            bBrowse.Click += (s, e) =>
            {
                using (var d = new FolderBrowserDialog { Description = "Output folder", SelectedPath = txtOut.Text })
                    if (d.ShowDialog(this) == DialogResult.OK) txtOut.Text = d.SelectedPath;
            };
            o2.Controls.Add(RowLabel("Output folder"), 0, 0); o2.Controls.Add(txtOut, 1, 0); o2.Controls.Add(bBrowse, 2, 0);
            tO.Controls.Add(o2);
            var o3 = Flow();
            chkCsv = Check("CSV", true); chkXlsx = Check("Excel (.xlsx)", true);
            chkCsv.Font = chkXlsx.Font = Theme.UiFont(9f);
            o3.Controls.Add(RowLabel("Save when the scan ends")); o3.Controls.Add(chkCsv); o3.Controls.Add(chkXlsx);
            tO.Controls.Add(o3);
            cOut.Controls.Add(tO);

            // --- Progress (full width)
            cardProg = new Card("Scan progress") { Dock = DockStyle.Fill, Height = 260, Margin = new Padding(0, 0, 0, 12) };
            var tP = Table(1, 100);
            lblStage = new Label { Text = "Not started", AutoSize = true, ForeColor = Theme.Ink2, BackColor = Color.White, Margin = new Padding(0, 0, 0, 4) };
            prog = new ProgressBar { Dock = DockStyle.Fill, Height = 12, Style = ProgressBarStyle.Continuous, Margin = new Padding(0, 0, 0, 8) };
            gridProg = new DataGridView { Dock = DockStyle.Fill };
            Theme.StyleGrid(gridProg);
            gridProg.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            foreach (var c in new[] { "Domain controller", "Status", "Events", "Client binds", "Seconds", "Message" })
                gridProg.Columns.Add(new DataGridViewTextBoxColumn { Name = c, HeaderText = c, FillWeight = c == "Message" ? 60 : c == "Domain controller" ? 35 : 14 });
            tP.Controls.Add(lblStage); tP.Controls.Add(prog); tP.Controls.Add(gridProg);
            tP.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            tP.RowStyles.Add(new RowStyle(SizeType.Absolute, 20));
            tP.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            cardProg.Controls.Add(tP);

            var left = new TableLayoutPanel { ColumnCount = 1, Dock = DockStyle.Fill, AutoSize = true, BackColor = Theme.Window, Margin = new Padding(0) };
            left.Controls.Add(cDom); left.Controls.Add(cDcs);
            var right = new TableLayoutPanel { ColumnCount = 1, Dock = DockStyle.Fill, AutoSize = true, BackColor = Theme.Window, Margin = new Padding(0) };
            right.Controls.Add(cFetch); right.Controls.Add(cSpeed); right.Controls.Add(cOut);
            left.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            right.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            grid.Controls.Add(left, 0, 0);
            grid.Controls.Add(right, 1, 0);
            grid.Controls.Add(cardProg, 0, 1);
            grid.SetColumnSpan(cardProg, 2);
            page.Controls.Add(grid);
            UpdateStatusBar();
            return page;
        }

        static void SetCue(TextBox box, string cue)
        {
            box.HandleCreated += (s, e) => NativeMethods.SendMessage(box.Handle, 0x1501, (IntPtr)1, cue);
        }

        void UpdateSelLabel()
        {
            int sel = targets.Count(t => t.Selected);
            lblSel.Text = sel + " of " + targets.Count + " selected";
        }

        void SetAllTargets(bool on)
        {
            foreach (var t in targets) t.Selected = on;
            suppressDomainEvents = true;
            for (int i = 0; i < clbDomains.Items.Count; i++) clbDomains.SetItemChecked(i, on);
            suppressDomainEvents = false;
            RefreshTargetGrid();
        }

        void DomainItemCheck(object sender, ItemCheckEventArgs e)
        {
            if (suppressDomainEvents) return;
            string dom = DomainOfItem(clbDomains.Items[e.Index]);
            bool on = e.NewValue == CheckState.Checked;
            foreach (var t in targets.Where(x => string.Equals(x.Domain, dom, StringComparison.OrdinalIgnoreCase))) t.Selected = on;
            BeginInvoke(new Action(RefreshTargetGrid));
        }

        static string DomainOfItem(object item)
        {
            string s = Convert.ToString(item);
            int i = s.IndexOf("   (");
            return i > 0 ? s.Substring(0, i) : s;
        }

        void RefreshTargetGrid()
        {
            gridTargets.Rows.Clear();
            foreach (var t in targets.OrderBy(x => x.Domain).ThenBy(x => x.Name))
            {
                int r = gridTargets.Rows.Add(t.Selected, t.Name, t.Domain, t.Site, t.OS);
                gridTargets.Rows[r].Tag = t;
            }
            UpdateSelLabel();
        }

        void RefreshDomainList(string currentDomain)
        {
            suppressDomainEvents = true;
            var checkedNow = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var t in targets) if (t.Selected) checkedNow.Add(t.Domain);
            clbDomains.Items.Clear();
            foreach (var g in targets.GroupBy(t => t.Domain, StringComparer.OrdinalIgnoreCase).OrderBy(g => g.Key))
            {
                string label = g.Key + "   (" + g.Count() + " DC" + (g.Count() == 1 ? "" : "s") + (g.Any(x => x.Manual) ? ", added by you" : "") + ")";
                int i = clbDomains.Items.Add(label);
                clbDomains.SetItemChecked(i, checkedNow.Contains(g.Key));
            }
            suppressDomainEvents = false;
        }

        void Discover()
        {
            if (running) return;
            SetHeaderState("Discovering", Theme.Amber);
            stLeft.Text = "Discovering the forest, its domains and domain controllers...";
            Task.Factory.StartNew(() =>
            {
                string forest = Discovery.CurrentForest(log);
                string current = "";
                try { using (var d = System.DirectoryServices.ActiveDirectory.Domain.GetCurrentDomain()) current = d.Name; } catch { }
                var domains = Discovery.ForestDomains(log);
                var found = new List<DcTarget>();
                Parallel.ForEach(domains, new ParallelOptions { MaxDegreeOfParallelism = 8 }, dom =>
                {
                    var list = Discovery.DomainControllers(dom, log);
                    lock (found) found.AddRange(list);
                });
                log.Info("Discovery: forest '" + (forest == "" ? "(none)" : forest) + "', " + domains.Count + " domain(s), " + found.Count + " domain controller(s)");
                BeginInvoke(new Action(() =>
                {
                    foreach (var t in found)
                    {
                        if (targets.Any(x => string.Equals(x.Name, t.Name, StringComparison.OrdinalIgnoreCase))) continue;
                        t.Selected = current == "" ? true : string.Equals(t.Domain, current, StringComparison.OrdinalIgnoreCase);
                        targets.Add(t);
                    }
                    lblForest.Text = forest == "" ? "Forest: not found - add a domain below" : "Forest: " + forest + (current != "" ? "   \u00B7   your domain: " + current : "");
                    RefreshDomainList(current);
                    RefreshTargetGrid();
                    SetHeaderState("Ready", Color.FromArgb(127, 224, 166));
                    stLeft.Text = targets.Count + " domain controller(s) found. Choose the ones to scan and press Start scan.";
                }));
            });
        }

        void AddDomain()
        {
            string v = txtAdd.Text.Trim();
            if (v == "") { MessageBox.Show(this, "Type a domain name or a domain controller name first.", Branding.Title, MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
            txtAdd.Enabled = false;
            stLeft.Text = "Looking up " + v + "...";
            Task.Factory.StartNew(() =>
            {
                var list = Discovery.DomainControllers(v, log);
                BeginInvoke(new Action(() =>
                {
                    txtAdd.Enabled = true;
                    if (list.Count == 0)
                    {
                        stLeft.Text = "Nothing found for " + v + " - see the Log tab.";
                        MessageBox.Show(this, "'" + v + "' could not be found as a domain or as a domain controller.\r\nCheck the name and DNS, and see the Log tab for details.", Branding.Title, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }
                    int added = 0;
                    foreach (var t in list)
                    {
                        if (targets.Any(x => string.Equals(x.Name, t.Name, StringComparison.OrdinalIgnoreCase))) continue;
                        t.Selected = true; t.Manual = true; targets.Add(t); added++;
                    }
                    txtAdd.Text = "";
                    RefreshDomainList("");
                    RefreshTargetGrid();
                    stLeft.Text = "Added " + added + " domain controller(s) from " + v + ".";
                }));
            });
        }

        void TestAccess()
        {
            var sel = targets.Where(t => t.Selected).ToList();
            if (sel.Count == 0 || running) return;
            ResetProgressGrid(sel);
            lblStage.Text = "Testing access to " + sel.Count + " domain controller(s)...";
            int par = trkDc.Value;
            Task.Factory.StartNew(() =>
            {
                Parallel.ForEach(sel, new ParallelOptions { MaxDegreeOfParallelism = par }, t =>
                {
                    var sw = Stopwatch.StartNew();
                    string st, msg;
                    try
                    {
                        using (var session = new EventLogSession(t.Name))
                        {
                            var q = new EventLogQuery("Directory Service", PathType.LogName, "*[System[(EventID=2889)]]") { Session = session, ReverseDirection = true };
                            using (var reader = new EventLogReader(q))
                            using (var rec = reader.ReadEvent())
                            {
                                st = "OK";
                                msg = rec == null ? "Log readable, but no event 2889 at all - set \"16 LDAP Interface Events\" = 2 on this DC to record unprotected binds."
                                                  : "Log readable. Newest 2889: " + rec.TimeCreated;
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        st = "Failed";
                        msg = ex is UnauthorizedAccessException || ex.Message.IndexOf("Access is denied", StringComparison.OrdinalIgnoreCase) >= 0
                            ? "Access denied - add the account to Event Log Readers." : ex.Message;
                    }
                    log.Info("[" + t.Short + "] test: " + st + " - " + msg);
                    double secs = sw.Elapsed.TotalSeconds;
                    BeginInvoke(new Action(() => SetProgressRow(t, st, "", "", secs.ToString("0.0"), msg)));
                });
                BeginInvoke(new Action(() => lblStage.Text = "Access test finished - see the Message column."));
            });
        }

        void ResetProgressGrid(List<DcTarget> list)
        {
            gridProg.Rows.Clear();
            progRow.Clear();
            foreach (var t in list) progRow[t] = gridProg.Rows.Add(t.Name, "Queued", "", "", "", "");
            int h = Math.Min(560, 150 + list.Count * 28);
            cardProg.Height = Math.Max(220, h);
        }

        void SetProgressRow(DcTarget t, string st, string ev, string cl, string secs, string msg)
        {
            int r;
            if (!progRow.TryGetValue(t, out r)) return;
            var row = gridProg.Rows[r];
            row.Cells[1].Value = st; row.Cells[2].Value = ev; row.Cells[3].Value = cl; row.Cells[4].Value = secs; row.Cells[5].Value = msg;
            var c = row.Cells[1].Style;
            c.ForeColor = st == "OK" ? Theme.Green : st == "Querying" ? Theme.Blue : st == "Queued" ? Theme.Ink3 : Theme.Red;
            c.Font = Theme.UiFont(9f, FontStyle.Bold);
        }

        // ------------------------------------------------------------ scan
        ScanSettings ReadSettings()
        {
            var s = new ScanSettings();
            s.Targets = targets.Where(t => t.Selected).ToList();
            s.Days = new[] { 1, 7, 30, 90, 0 }[Math.Max(0, cmbRange.SelectedIndex)];
            s.MaxEventsPerDc = (int)numMax.Value;
            s.Ev2889 = chk2889.Checked; s.EvSummary = chkSummary.Checked; s.EvPosture = chkPosture.Checked; s.EvCbt = chkCbt.Checked;
            s.ParallelDcs = trkDc.Value; s.ParallelDns = trkDns.Value; s.TimeoutSec = (int)numTimeout.Value;
            s.ResolveNames = chkResolve.Checked;
            s.Level = cmbLevel.SelectedIndex == 0 ? LogLevel.Info : cmbLevel.SelectedIndex == 2 ? LogLevel.Debug : LogLevel.Verbose;
            s.SaveRawXml = chkRaw.Checked;
            s.OutputFolder = Environment.ExpandEnvironmentVariables(txtOut.Text.Trim());
            s.Csv = chkCsv.Checked; s.Xlsx = chkXlsx.Checked;
            return s;
        }

        void StartOrStop()
        {
            if (running)
            {
                if (cts != null) cts.Cancel();
                btnStart.Enabled = false;
                btnStart.Text = "Stopping...";
                return;
            }
            var s = ReadSettings();
            if (s.Targets.Count == 0) { MessageBox.Show(this, "Select at least one domain controller on the Scan setup tab.", Branding.Title, MessageBoxButtons.OK, MessageBoxIcon.Information); ShowPage(0); return; }
            if (s.EventIds().Count == 0) { MessageBox.Show(this, "Select at least one group of events to fetch.", Branding.Title, MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
            try { Directory.CreateDirectory(s.OutputFolder); }
            catch (Exception ex) { MessageBox.Show(this, "The output folder cannot be created:\r\n" + ex.Message, Branding.Title, MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }

            running = true;
            cts = new CancellationTokenSource();
            btnStart.Text = "\u25A0  Stop scan";
            btnExport.Enabled = false;
            PlaceHeaderButtons();
            SetHeaderState("Scanning", Theme.Amber);
            log.Level = s.Level;
            string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
            log.OpenFile(Path.Combine(s.OutputFolder, Branding.Name + "_" + stamp + ".log"));
            lblLogPath.Text = log.FilePath;
            ResetProgressGrid(s.Targets);
            prog.Value = 0;
            ShowPage(0);
            stLeft.Text = "Scanning " + s.Targets.Count + " domain controller(s)...";
            var col = new Collector(s, log);
            lastCollector = col;
            col.DcChanged += d => BeginInvoke(new Action(() => SetProgressRow(d.Target, d.Status, d.Status == "Querying" || d.Status == "Queued" ? "" : d.Events.ToString("N0"),
                d.Status == "Querying" || d.Status == "Queued" ? "" : d.ClientEvents.ToString("N0"), d.Seconds > 0 ? d.Seconds.ToString("0.0") : "", d.Status == "OK" ? (d.Truncated ? "Stopped at the per-DC limit" : "") : d.Error)));
            col.Stage += (text, done, total) => BeginInvoke(new Action(() =>
            {
                lblStage.Text = text + ": " + done + " of " + total;
                prog.Maximum = Math.Max(1, total);
                prog.Value = Math.Min(prog.Maximum, done);
            }));
            var token = cts.Token;
            Task.Factory.StartNew(() =>
            {
                ScanResult r = null;
                Exception err = null;
                try { r = col.Run(token); } catch (Exception ex) { err = ex; log.Error("Scan failed: " + ex); }
                BeginInvoke(new Action(() => ScanFinished(r, err, s)));
            }, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
        }

        void ScanFinished(ScanResult r, Exception err, ScanSettings s)
        {
            running = false;
            btnStart.Enabled = true;
            btnStart.Text = "\u25B6  Start scan";
            PlaceHeaderButtons();
            if (r == null)
            {
                SetHeaderState("Scan failed", Theme.Red);
                stLeft.Text = "The scan failed: " + (err != null ? err.Message : "unknown error") + " - see the Log tab.";
                return;
            }
            result = r;
            r.LogFile = log.FilePath;
            if (s.SaveRawXml && lastCollector != null && lastCollector.RawXml.Count > 0)
            {
                try { r.RawFile = Exporter.WriteRawXml(lastCollector.RawXml, r, s.OutputFolder); log.Info("Raw event XML: " + r.RawFile); }
                catch (Exception ex) { log.Warn("Raw XML not written: " + ex.Message); }
            }
            if (s.Csv || s.Xlsx) DoExport(s.Csv, s.Xlsx, s.OutputFolder, true);
            btnExport.Enabled = true;
            int failed = r.Dcs.Count(d => d.Status != "OK");
            SetHeaderState(r.Cancelled ? "Scan stopped" : failed > 0 ? "Done - " + failed + " DC(s) not OK" : "Scan complete", r.Cancelled || failed > 0 ? Theme.Amber : Color.FromArgb(127, 224, 166));
            stLeft.Text = (r.Cancelled ? "Stopped: " : "Scan complete: ") + r.Dcs.Count + " DCs, " + r.Events.Count.ToString("N0") + " events, " + r.Clients.Count + " clients in " + r.Seconds.ToString("0.0") + " s";
            lblAboutRun.Text = r.Started.ToString("yyyy-MM-dd HH:mm:ss") + " by " + r.RunBy + " on " + r.Machine + " - " + r.DomainsText();
            LoadResult(r);
            ShowPage(1);
        }

        void DoExport(bool csv, bool xlsx, string folder, bool auto = false)
        {
            if (result == null) return;
            folder = string.IsNullOrEmpty(folder) ? Environment.ExpandEnvironmentVariables(txtOut.Text.Trim()) : folder;
            var written = new List<string>();
            try
            {
                if (csv) written.AddRange(Exporter.WriteCsv(result, folder));
                if (xlsx) written.Add(Exporter.WriteXlsx(result, folder));
                foreach (var f in written) log.Info("Saved " + f);
                if (!auto) MessageBox.Show(this, "Saved " + written.Count + " file(s) to:\r\n" + folder, Branding.Title, MessageBoxButtons.OK, MessageBoxIcon.Information);
                stLeft.Text = "Saved " + written.Count + " file(s) to " + folder;
            }
            catch (Exception ex)
            {
                log.Error("Export failed: " + ex.Message);
                MessageBox.Show(this, "Export failed:\r\n" + ex.Message, Branding.Title, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        static void OpenFolder(string folder)
        {
            try
            {
                folder = Environment.ExpandEnvironmentVariables(folder);
                Directory.CreateDirectory(folder);
                Process.Start("explorer.exe", "\"" + folder + "\"");
            }
            catch { }
        }

        // ------------------------------------------------------------ Dashboard
        Panel BuildDashboard()
        {
            var page = new Panel { AutoScroll = true, BackColor = Theme.Window };
            dashBody = new Panel { Dock = DockStyle.Top, Height = 660, BackColor = Theme.Window };
            var tk = new TableLayoutPanel { ColumnCount = 6, Dock = DockStyle.Top, Height = 108, BackColor = Theme.Window };
            for (int i = 0; i < 6; i++) tk.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 16.66f));
            kpi = new[]
            {
                new KpiTile("Unprotected binds (2889)", Theme.Red), new KpiTile("Clients", Theme.Amber), new KpiTile("Accounts", Theme.Violet),
                new KpiTile("Passwords in clear text", Theme.Red), new KpiTile("Rejected binds (2888)", Theme.Blue), new KpiTile("Domain controllers", Theme.Green)
            };
            for (int i = 0; i < 6; i++) { kpi[i].Dock = DockStyle.Fill; kpi[i].Margin = new Padding(0, 0, i == 5 ? 0 : 12, 12); tk.Controls.Add(kpi[i], i, 0); }

            var t2 = new TableLayoutPanel { ColumnCount = 2, Dock = DockStyle.Top, Height = 312, BackColor = Theme.Window };
            t2.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 58));
            t2.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 42));
            dayBars = new DayBars { Dock = DockStyle.Fill };
            donut = new Donut { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, 12) };
            t2.Controls.Add(dayBars, 0, 0); t2.Controls.Add(donut, 1, 0);

            var t3 = new TableLayoutPanel { ColumnCount = 3, Dock = DockStyle.Top, Height = 230, BackColor = Theme.Window };
            for (int i = 0; i < 3; i++) t3.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.3f));
            topClients = new BarList("Top clients  (host name / IP)", Theme.Brand) { Dock = DockStyle.Fill };
            topAccounts = new BarList("Top accounts", Theme.Violet) { Dock = DockStyle.Fill };
            perDc = new BarList("Client binds per domain controller", Theme.Blue) { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, 12) };
            t3.Controls.Add(topClients, 0, 0); t3.Controls.Add(topAccounts, 1, 0); t3.Controls.Add(perDc, 2, 0);

            dashBody.Controls.Add(t3); dashBody.Controls.Add(t2); dashBody.Controls.Add(tk);
            lblDashEmpty = new Label
            {
                Text = "No data yet.\r\n\r\nChoose the domain controllers on the Scan setup tab and press Start scan.",
                Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter, ForeColor = Theme.Ink3, Font = Theme.UiFont(11f)
            };
            page.Controls.Add(dashBody);
            page.Controls.Add(lblDashEmpty);
            dashBody.Visible = false;
            return page;
        }

        // ------------------------------------------------------------ Clients / Events / DCs
        Panel TablePage(out DataGridView grid, Control top)
        {
            var page = new Panel { BackColor = Theme.Window };
            grid = new DataGridView { Dock = DockStyle.Fill };
            Theme.StyleGrid(grid);
            var holder = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, Padding = new Padding(1), BorderStyle = BorderStyle.FixedSingle };
            holder.Controls.Add(grid);
            page.Controls.Add(holder);
            if (top != null) { top.Dock = DockStyle.Top; page.Controls.Add(top); }
            return page;
        }

        Panel BuildClients()
        {
            var top = new FlowLayoutPanel { Height = 40, BackColor = Theme.Window, WrapContents = false };
            txtClientFilter = new TextBox { Width = 300, Margin = new Padding(0, 6, 8, 0) };
            SetCue(txtClientFilter, "Filter by IP, name or account");
            cmbKind = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 230, Margin = new Padding(0, 6, 8, 0) };
            cmbKind.Items.AddRange(new object[] { "All types", BindKind.Simple, BindKind.Sasl, BindKind.CbtFail });
            cmbKind.SelectedIndex = 0;
            lblClientsInfo = new Label { AutoSize = true, ForeColor = Theme.Ink3, Margin = new Padding(4, 10, 0, 0), Text = "One row per client address, with its resolved host name and source ports. Double-click a row to see its events." };
            top.Controls.AddRange(new Control[] { txtClientFilter, cmbKind, lblClientsInfo });
            var page = TablePage(out gridClients, top);
            dtClients = new DataTable("Clients");
            foreach (var c in new[] { "Client IP", "Resolved name", "Accounts", "Type of bind" }) dtClients.Columns.Add(c, typeof(string));
            dtClients.Columns.Add("Binds", typeof(int));
            dtClients.Columns.Add("Simple", typeof(int));
            dtClients.Columns.Add("SASL unsigned", typeof(int));
            dtClients.Columns.Add("Ports", typeof(int));
            dtClients.Columns.Add("Client ports", typeof(string));
            dtClients.Columns.Add("Seen on DCs", typeof(string));
            dtClients.Columns.Add("First seen", typeof(DateTime));
            dtClients.Columns.Add("Last seen", typeof(DateTime));
            gridClients.DataSource = dtClients;
            gridClients.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.AllCells;
            gridClients.CellFormatting += KindFormatting;
            gridClients.DataBindingComplete += (s, e) => FormatDateColumns(gridClients);
            txtClientFilter.TextChanged += (s, e) => FilterClients();
            cmbKind.SelectedIndexChanged += (s, e) => FilterClients();
            gridClients.CellDoubleClick += (s, e) =>
            {
                if (e.RowIndex < 0) return;
                string ip = Convert.ToString(gridClients.Rows[e.RowIndex].Cells["Client IP"].Value);
                txtEventFilter.Text = ip;
                ShowPage(3);
            };
            return page;
        }

        Panel BuildEvents()
        {
            var top = new FlowLayoutPanel { Height = 40, BackColor = Theme.Window, WrapContents = false };
            txtEventFilter = new TextBox { Width = 300, Margin = new Padding(0, 6, 8, 0) };
            SetCue(txtEventFilter, "Filter events (IP, host name, account, DC, detail)");
            cmbEventId = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 230, Margin = new Padding(0, 6, 8, 0) };
            cmbEventId.Items.AddRange(new object[] { "All event IDs", "2889", "2887 / 2888", "2886 / 3041", "3039 / 3040 / 3074 / 3075" });
            cmbEventId.SelectedIndex = 0;
            lblEventsInfo = new Label { AutoSize = true, ForeColor = Theme.Ink3, Margin = new Padding(4, 10, 0, 0) };
            top.Controls.AddRange(new Control[] { txtEventFilter, cmbEventId, lblEventsInfo });
            var page = TablePage(out gridEvents, top);
            dtEvents = new DataTable("Events");
            dtEvents.Columns.Add("Time", typeof(DateTime));
            dtEvents.Columns.Add("Domain controller", typeof(string));
            dtEvents.Columns.Add("Event", typeof(int));
            foreach (var c in new[] { "Client IP", "Client name", "Client port", "Account", "Binding type", "Type of bind", "Detail" }) dtEvents.Columns.Add(c, typeof(string));
            gridEvents.DataSource = dtEvents;
            gridEvents.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None;
            gridEvents.CellFormatting += KindFormatting;
            gridEvents.DataBindingComplete += (s, e) => { FormatDateColumns(gridEvents); SizeColumns(gridEvents); };
            txtEventFilter.TextChanged += (s, e) => FilterEvents();
            cmbEventId.SelectedIndexChanged += (s, e) => FilterEvents();
            return page;
        }

        Panel BuildDcs()
        {
            var note = new Label
            {
                Dock = DockStyle.Bottom, Height = 64, ForeColor = Theme.Ink2, BackColor = Theme.Window, Padding = new Padding(2, 10, 2, 0),
                Text = "LDAP signing and channel binding come from the DC's own events: 2886 (written at start-up) means it does not require signing, 2887 means it allowed unprotected binds, " +
                       "2888 means it rejected them; 3041 means channel binding is not enforced. The newest of these decides the value shown. If a DC failed, the reason is in the Status and Error columns."
            };
            var page = TablePage(out gridDcs, null);
            page.Controls.Add(note);
            dtDcs = new DataTable("DomainControllers");
            foreach (var c in new[] { "Domain controller", "Domain", "Site", "Status" }) dtDcs.Columns.Add(c, typeof(string));
            dtDcs.Columns.Add("Events", typeof(int));
            dtDcs.Columns.Add("Client binds", typeof(int));
            dtDcs.Columns.Add("Seconds", typeof(double));
            foreach (var c in new[] { "LDAP signing", "Channel binding", "Allowed 24h (2887)", "Rejected 24h (2888)", "LDAPS without CBT 24h (3040)", "CBT failures (3039)", "Error" }) dtDcs.Columns.Add(c, typeof(string));
            gridDcs.DataSource = dtDcs;
            gridDcs.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.AllCells;
            gridDcs.DataBindingComplete += (s, e) => FormatDateColumns(gridDcs);
            gridDcs.CellFormatting += (s, e) =>
            {
                if (e.RowIndex < 0) return;
                string col = gridDcs.Columns[e.ColumnIndex].Name, v = Convert.ToString(e.Value);
                if (col == "Status") { e.CellStyle.ForeColor = v == "OK" ? Theme.Green : Theme.Red; e.CellStyle.Font = Theme.UiFont(9f, FontStyle.Bold); }
                if (col == "LDAP signing") e.CellStyle.ForeColor = v.StartsWith("Required") ? Theme.Green : v.StartsWith("Not") ? Theme.Red : Theme.Ink3;
                if (col == "Channel binding") e.CellStyle.ForeColor = v.StartsWith("Not") ? Theme.AmberInk : v.StartsWith("Unknown") ? Theme.Ink3 : Theme.Blue;
            };
            return page;
        }

        void KindFormatting(object sender, DataGridViewCellFormattingEventArgs e)
        {
            var g = (DataGridView)sender;
            if (e.RowIndex < 0 || e.ColumnIndex < 0) return;
            if (g.Columns[e.ColumnIndex].Name != "Type of bind") return;
            string v = Convert.ToString(e.Value);
            e.CellStyle.Font = Theme.UiFont(9f, FontStyle.Bold);
            e.CellStyle.ForeColor = v == BindKind.Simple ? Theme.Red : v == BindKind.Sasl ? Theme.AmberInk : v.StartsWith("LDAPS") ? Theme.Blue : Theme.Ink2;
        }

        static void FormatDateColumns(DataGridView g)
        {
            foreach (DataGridViewColumn c in g.Columns)
                if (c.ValueType == typeof(DateTime)) c.DefaultCellStyle.Format = "yyyy-MM-dd HH:mm:ss";
            foreach (DataGridViewColumn c in g.Columns)
                if (c.ValueType == typeof(int) || c.ValueType == typeof(double)) { c.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight; c.DefaultCellStyle.Format = c.ValueType == typeof(double) ? "0.0" : c.Name == "Event" ? "0" : "N0"; }
        }

        static void SizeColumns(DataGridView g)
        {
            var widths = new Dictionary<string, int> { { "Time", 150 }, { "Domain controller", 130 }, { "Event", 60 }, { "Client IP", 130 }, { "Client name", 230 }, { "Client port", 80 }, { "Account", 200 }, { "Binding type", 90 }, { "Type of bind", 230 }, { "Detail", 520 } };
            foreach (DataGridViewColumn c in g.Columns) { int w; if (widths.TryGetValue(c.Name, out w)) c.Width = w; }
        }

        static string Esc(string s) { return (s ?? "").Replace("'", "''").Replace("[", "[[]").Replace("*", "[*]").Replace("%", "[%]"); }

        void FilterClients()
        {
            var parts = new List<string>();
            string q = Esc(txtClientFilter.Text.Trim());
            if (q != "") parts.Add("([Client IP] LIKE '%" + q + "%' OR [Resolved name] LIKE '%" + q + "%' OR [Accounts] LIKE '%" + q + "%')");
            if (cmbKind.SelectedIndex > 0) parts.Add("[Type of bind] = '" + Esc(Convert.ToString(cmbKind.SelectedItem)) + "'");
            try { dtClients.DefaultView.RowFilter = string.Join(" AND ", parts); } catch { }
        }

        void FilterEvents()
        {
            var parts = new List<string>();
            string q = Esc(txtEventFilter.Text.Trim());
            if (q != "") parts.Add("([Client IP] LIKE '%" + q + "%' OR [Client name] LIKE '%" + q + "%' OR [Account] LIKE '%" + q + "%' OR [Domain controller] LIKE '%" + q + "%' OR [Detail] LIKE '%" + q + "%')");
            switch (cmbEventId.SelectedIndex)
            {
                case 1: parts.Add("[Event] = 2889"); break;
                case 2: parts.Add("[Event] IN (2887, 2888)"); break;
                case 3: parts.Add("[Event] IN (2886, 3041)"); break;
                case 4: parts.Add("[Event] IN (3039, 3040, 3074, 3075)"); break;
            }
            try { dtEvents.DefaultView.RowFilter = string.Join(" AND ", parts); } catch { }
            if (lblEventsInfo != null && dtEvents != null) lblEventsInfo.Text = dtEvents.DefaultView.Count.ToString("N0") + " of " + dtEvents.Rows.Count.ToString("N0") + " events shown - the export always contains all of them.";
        }

        // ------------------------------------------------------------ load a result into the views
        public void LoadResult(ScanResult r)
        {
            result = r;
            dtClients.BeginLoadData(); dtClients.Clear();
            foreach (var c in r.Clients)
                dtClients.Rows.Add(c.Ip, c.Name == "" ? (r.Settings.ResolveNames ? "(no PTR record)" : "(not resolved)") : c.Name + (c.NameVerified ? "" : "  (unverified)"), string.Join("; ", c.Accounts.OrderBy(x => x)), c.MainKind,
                    c.Count, c.SimpleCount, c.SaslCount, c.Ports.Count, Exporter.PortList(c), string.Join(", ", c.Dcs.OrderBy(x => x)), c.First, c.Last);
            dtClients.EndLoadData();
            dtEvents.BeginLoadData(); dtEvents.Clear();
            foreach (var e in r.Events)
                dtEvents.Rows.Add(e.Time, e.Dc, e.EventId, e.ClientIp, e.IsClientEvent && e.ClientIp != "" ? (e.ClientName != "" ? e.ClientName : (r.Settings.ResolveNames ? "(no PTR record)" : "(not resolved)")) : "", e.ClientPort, e.Account, e.BindingRaw, e.Kind, e.Detail);
            dtEvents.EndLoadData();
            dtDcs.BeginLoadData(); dtDcs.Clear();
            Func<long, string> n = v => v < 0 ? "" : v.ToString("N0");
            foreach (var d in r.Dcs)
                dtDcs.Rows.Add(d.Target.Name, d.Target.Domain, d.Target.Site, d.Status, d.Events, d.ClientEvents, Math.Round(d.Seconds, 1), d.Signing, d.ChannelBinding,
                    d.AllowedSimple < 0 && d.AllowedSasl < 0 ? "" : n(d.AllowedSimple) + " simple / " + n(d.AllowedSasl) + " SASL",
                    d.RejectedSimple < 0 && d.RejectedSasl < 0 ? "" : n(d.RejectedSimple) + " simple / " + n(d.RejectedSasl) + " SASL",
                    n(d.UnprotectedLdaps), d.CbtFailures.ToString(), d.Error);
            dtDcs.EndLoadData();
            FilterClients(); FilterEvents();
            tabs.SetBadge(2, r.Clients.Count.ToString("N0"));
            tabs.SetBadge(3, r.Events.Count.ToString("N0"));
            tabs.SetBadge(4, r.Dcs.Count.ToString());
            FillDashboard(r);
        }

        void FillDashboard(ScanResult r)
        {
            var client = r.Events.Where(e => e.IsClientEvent).ToList();
            int b2889 = r.Count(2889);
            int simple = client.Count(e => e.Kind == BindKind.Simple), sasl = client.Count(e => e.Kind == BindKind.Sasl), other = client.Count - simple - sasl;
            int accounts = r.Clients.SelectMany(c => c.Accounts).Distinct(StringComparer.OrdinalIgnoreCase).Count();
            int clearClients = r.Clients.Count(c => c.SimpleCount > 0);
            long rejected = r.Dcs.Where(d => d.Rejected24h > 0).Sum(d => d.Rejected24h);
            int ok = r.Dcs.Count(d => d.Status == "OK");
            Set(kpi[0], b2889.ToString("N0"), r.Settings.RangeText() + ", " + r.Dcs.Count + " DC(s)");
            Set(kpi[1], r.Clients.Count.ToString("N0"), "unique client addresses");
            Set(kpi[2], accounts.ToString("N0"), "accounts used in these binds");
            Set(kpi[3], clearClients.ToString("N0"), "clients using simple binds");
            Set(kpi[4], rejected.ToString("N0"), "newest 24-hour summaries");
            Set(kpi[5], ok + " / " + r.Dcs.Count, "queried OK in " + r.Seconds.ToString("0.0") + " s");

            dayBars.Days.Clear(); dayBars.Simple.Clear(); dayBars.Sasl.Clear(); dayBars.Other.Clear();
            if (client.Count > 0)
            {
                DateTime first = client.Min(e => e.Time).Date, last = client.Max(e => e.Time).Date;
                if ((last - first).TotalDays > 90) first = last.AddDays(-90);
                for (var d = first; d <= last; d = d.AddDays(1))
                {
                    var day = client.Where(e => e.Time.Date == d).ToList();
                    dayBars.Days.Add(d);
                    dayBars.Simple.Add(day.Count(e => e.Kind == BindKind.Simple));
                    dayBars.Sasl.Add(day.Count(e => e.Kind == BindKind.Sasl));
                    dayBars.Other.Add(day.Count(e => e.Kind != BindKind.Simple && e.Kind != BindKind.Sasl));
                }
            }
            donut.Parts.Clear();
            donut.Parts.Add(Tuple.Create(BindKind.Simple, simple, Theme.Red, "The password crossed the network readable."));
            donut.Parts.Add(Tuple.Create(BindKind.Sasl, sasl, Theme.Amber, "No password sent, but the session can be changed or relayed."));
            if (other > 0) donut.Parts.Add(Tuple.Create("Channel binding / other", other, Theme.Blue, "LDAPS binds without a valid channel binding token, or type not logged."));
            var top = r.Clients.Take(8).ToList();
            topClients.Items = top.Select(c => Tuple.Create(c.Name == "" ? "(no name)" : c.Name.Split('.')[0], c.Count)).ToList();
            topClients.Subs = top.Select(c => c.Ip).ToList();
            topAccounts.Items = client.GroupBy(e => e.Account == "" ? "(none)" : e.Account, StringComparer.OrdinalIgnoreCase).Select(g => Tuple.Create(g.Key, g.Count())).OrderByDescending(t => t.Item2).Take(8).ToList();
            perDc.Items = r.Dcs.Select(d => Tuple.Create(d.Target.Short, d.ClientEvents)).OrderByDescending(t => t.Item2).Take(8).ToList();
            lblDashEmpty.Visible = false;
            dashBody.Visible = true;
            foreach (Control c in new Control[] { dayBars, donut, topClients, topAccounts, perDc }) c.Invalidate();
        }

        static void Set(KpiTile k, string v, string sub) { k.Value = v; k.Sub = sub; k.Invalidate(); }

        // ------------------------------------------------------------ Log
        Panel BuildLog()
        {
            var page = new Panel { BackColor = Theme.Window };
            var top = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 40, BackColor = Theme.Window, WrapContents = false };
            top.Controls.Add(new Label { Text = "Show", AutoSize = true, Margin = new Padding(0, 10, 6, 0) });
            cmbLogView = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 120, Margin = new Padding(0, 6, 10, 0) };
            cmbLogView.Items.AddRange(new object[] { "Info", "Verbose", "Debug" });
            cmbLogView.SelectedIndex = 2;
            cmbLogView.SelectedIndexChanged += (s, e) => RenderLog();
            var bCopy = Theme.MakeButton("Copy");
            bCopy.Click += (s, e) => { try { Clipboard.SetText(string.Join("\r\n", log.Lines.Select(l => l.ToString()))); } catch { } };
            var bOpen = Theme.MakeButton("Open folder");
            bOpen.Click += (s, e) => OpenFolder(string.IsNullOrEmpty(log.FilePath) ? txtOut.Text : Path.GetDirectoryName(log.FilePath));
            lblLogPath = new Label { AutoSize = true, ForeColor = Theme.Ink3, Margin = new Padding(10, 10, 0, 0), Text = "The log file is written to the output folder when a scan starts." };
            top.Controls.AddRange(new Control[] { cmbLogView, bCopy, bOpen, lblLogPath });
            rtbLog = new RichTextBox { Dock = DockStyle.Fill, ReadOnly = true, BackColor = Theme.LogBack, ForeColor = Color.FromArgb(207, 227, 239), BorderStyle = BorderStyle.None, Font = Theme.Mono(9f), WordWrap = false, DetectUrls = false };
            var holder = new Panel { Dock = DockStyle.Fill, BackColor = Theme.LogBack, Padding = new Padding(10) };
            holder.Controls.Add(rtbLog);
            page.Controls.Add(holder);
            page.Controls.Add(top);
            return page;
        }

        LogLevel ViewLevel() { return cmbLogView.SelectedIndex == 0 ? LogLevel.Info : cmbLogView.SelectedIndex == 1 ? LogLevel.Verbose : LogLevel.Debug; }

        static Color LevelColor(LogLevel l)
        {
            switch (l)
            {
                case LogLevel.Error: return Color.FromArgb(255, 138, 128);
                case LogLevel.Warn: return Color.FromArgb(255, 204, 102);
                case LogLevel.Info: return Color.FromArgb(207, 227, 239);
                case LogLevel.Verbose: return Color.FromArgb(143, 179, 201);
                default: return Color.FromArgb(127, 143, 160);
            }
        }

        void AppendLog(LogLine l)
        {
            if (l.Level > ViewLevel()) return;
            rtbLog.SelectionStart = rtbLog.TextLength;
            rtbLog.SelectionColor = LevelColor(l.Level);
            rtbLog.AppendText(l.ToString() + "\n");
        }

        void DrainLog()
        {
            if (pendingLog.IsEmpty) return;
            bool visible = pages[5] != null && pages[5].Visible;
            LogLine l;
            int n = 0;
            if (visible) rtbLog.SuspendLayout();
            while (pendingLog.TryDequeue(out l)) { if (visible) AppendLog(l); n++; }
            if (visible) { rtbLog.ResumeLayout(); rtbLog.SelectionStart = rtbLog.TextLength; rtbLog.ScrollToCaret(); }
        }

        void RenderLog()
        {
            if (rtbLog == null) return;
            LogLine dummy;
            while (pendingLog.TryDequeue(out dummy)) { }
            rtbLog.Clear();
            List<LogLine> copy;
            lock (log.Lines) copy = log.Lines.Skip(Math.Max(0, log.Lines.Count - 20000)).ToList();
            foreach (var l in copy) AppendLog(l);
            rtbLog.SelectionStart = rtbLog.TextLength;
            rtbLog.ScrollToCaret();
        }

        // ------------------------------------------------------------ About
        Panel BuildAbout()
        {
            var page = new Panel { AutoScroll = true, BackColor = Theme.Window };
            var t = new TableLayoutPanel { ColumnCount = 2, Dock = DockStyle.Top, AutoSize = true, BackColor = Theme.Window };
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 56));
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 44));

            var cLeft = new Card("") { Dock = DockStyle.Fill, Height = 560, Margin = new Padding(0, 0, 12, 12), Padding = new Padding(18, 16, 18, 14) };
            var l = new TableLayoutPanel { ColumnCount = 1, Dock = DockStyle.Fill, BackColor = Color.White };
            var head = new FlowLayoutPanel { AutoSize = true, BackColor = Color.White, WrapContents = false, Margin = new Padding(0, 0, 0, 10) };
            var pic = new PictureBox { Image = Theme.Logo(56), Size = new Size(56, 56), Margin = new Padding(0, 0, 12, 0) };
            var titles = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, BackColor = Color.White, WrapContents = false };
            titles.Controls.Add(Theme.MakeLabel(Branding.Title + " " + Branding.Version, Theme.Ink, 14f, FontStyle.Bold));
            titles.Controls.Add(Theme.MakeLabel(Branding.Classification + "  \u00B7  build " + Branding.BuildDate, Theme.Ink2, 9f));
            head.Controls.Add(pic); head.Controls.Add(titles);
            l.Controls.Add(head);
            Action<string> h3 = s => l.Controls.Add(new Label { Text = s, AutoSize = true, Font = Theme.UiFont(10f, FontStyle.Bold), ForeColor = Theme.Ink, BackColor = Color.White, Margin = new Padding(0, 8, 0, 4) });
            Action<string> para = s => l.Controls.Add(new Label { Text = s, AutoSize = true, MaximumSize = new Size(680, 0), ForeColor = Theme.Ink, BackColor = Color.White, Margin = new Padding(0, 0, 0, 4) });
            h3("What this tool does");
            para(Branding.Summary);
            h3("How it works");
            foreach (var s in Branding.HowItWorks) para("\u2022  " + s);
            h3("Requirements and permissions");
            para(Branding.Requirements);
            cLeft.Controls.Add(l);

            var cRight = new Card("Details") { Dock = DockStyle.Fill, Height = 400, Margin = new Padding(0, 0, 0, 12) };
            var kv = new TableLayoutPanel { ColumnCount = 2, Dock = DockStyle.Fill, BackColor = Color.White };
            kv.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 130));
            kv.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            Action<string, Control> row = (k, v) =>
            {
                kv.Controls.Add(new Label { Text = k, AutoSize = true, ForeColor = Theme.Ink2, BackColor = Color.White, Margin = new Padding(0, 4, 0, 4) });
                v.Margin = new Padding(0, 4, 0, 4);
                kv.Controls.Add(v);
            };
            Func<string, Label> val = s => new Label { Text = s, AutoSize = true, MaximumSize = new Size(380, 0), ForeColor = Theme.Ink, BackColor = Color.White };
            Func<string, string, LinkLabel> link = (s, target) =>
            {
                var ll = new LinkLabel { Text = s, AutoSize = true, LinkColor = Theme.Brand, BackColor = Color.White };
                ll.LinkClicked += (o, e) => { try { Process.Start(target); } catch { } };
                return ll;
            };
            row("Tool", val(Branding.Binary));
            row("Version", val(Branding.Version + " (build " + Branding.BuildDate + ")"));
            row("Author", val(Branding.Author));
            row("Team", val(Branding.Team));
            row("Website", link(Branding.Website, Branding.Website));
            row("Project", link(Branding.Project.Replace("https://", ""), Branding.Project));
            row("Contact", link(Branding.Email, "mailto:" + Branding.Email + "?subject=" + Uri.EscapeDataString(Branding.Title + " " + Branding.Version)));
            row("License", val(Branding.License));
            lblAboutRun = val("No scan yet");
            row("This run", lblAboutRun);
            var copy = new Label { Text = Branding.Copyright, AutoSize = true, MaximumSize = new Size(500, 0), ForeColor = Theme.Ink2, BackColor = Color.White, Margin = new Padding(0, 12, 0, 0) };
            kv.Controls.Add(copy);
            kv.SetColumnSpan(copy, 2);
            cRight.Controls.Add(kv);

            var cNotes = new Card("Release notes") { Dock = DockStyle.Fill, Height = 150, Margin = new Padding(0, 0, 0, 12) };
            var notes = new TableLayoutPanel { ColumnCount = 3, Dock = DockStyle.Fill, BackColor = Color.White };
            notes.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 56));
            notes.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 90));
            notes.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            foreach (var rn in Branding.ReleaseNotes)
            {
                notes.Controls.Add(Theme.MakeLabel(rn[0], Theme.Ink, 9f, FontStyle.Bold));
                notes.Controls.Add(Theme.MakeLabel(rn[1], Theme.Ink2));
                notes.Controls.Add(new Label { Text = rn[2], AutoSize = true, MaximumSize = new Size(380, 0), ForeColor = Theme.Ink, BackColor = Color.White });
            }
            cNotes.Controls.Add(notes);

            var right = new TableLayoutPanel { ColumnCount = 1, Dock = DockStyle.Fill, AutoSize = true, BackColor = Theme.Window, Margin = new Padding(0) };
            right.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            right.Controls.Add(cRight); right.Controls.Add(cNotes);
            t.Controls.Add(cLeft, 0, 0);
            t.Controls.Add(right, 1, 0);
            page.Controls.Add(t);
            return page;
        }

        // ------------------------------------------------------------ demo and screenshots
        public void LoadDemo()
        {
            log.Level = LogLevel.Debug;
            // Demo screens show lab identities only, never the real account, computer or folder.
            cDom.Hint = "Signed in as TECH\\ldap-auditor - no elevation needed";
            txtOut.Text = @"C:\Users\ldap-auditor\Desktop\ADLdapEventAnalyzer";
            var r = Demo.Make();
            foreach (var d in r.Dcs) { d.Target.Selected = true; targets.Add(d.Target); }
            targets.Add(new DcTarget { Name = "MYDC1.mylab.local", Domain = "mylab.local", Site = "Default-First-Site-Name", OS = "Windows Server 2022 Datacenter", Selected = false });
            targets.Add(new DcTarget { Name = "MYDC2.mylab.local", Domain = "mylab.local", Site = "Branch-Site", OS = "Windows Server 2019 Datacenter", Selected = false });
            lblForest.Text = "Forest: mylab.local   \u00B7   your domain: tech.mylab.local   (demo data)";
            RefreshDomainList("tech.mylab.local");
            RefreshTargetGrid();
            foreach (var l in Demo.LogLines()) log.Write(l.Level, l.Text);
            ResetProgressGrid(r.Dcs.Select(d => d.Target).ToList());
            foreach (var d in r.Dcs) SetProgressRow(d.Target, d.Status, d.Events.ToString("N0"), d.ClientEvents.ToString("N0"), d.Seconds.ToString("0.0"), d.Error);
            lblStage.Text = "Querying domain controllers: 3 of 3";
            prog.Maximum = 3; prog.Value = 3;
            result = r;
            lblAboutRun.Text = r.Started.ToString("yyyy-MM-dd HH:mm:ss") + " by " + r.RunBy + " on " + r.Machine + " - " + r.DomainsText() + " (demo data)";
            LoadResult(r);
            btnExport.Enabled = true;
            SetHeaderState("Demo data", Color.FromArgb(127, 224, 166));
            stLeft.Text = "Demo data: " + r.Dcs.Count + " DCs, " + r.Events.Count.ToString("N0") + " events, " + r.Clients.Count + " clients";
            ShowPage(1);
        }

        public void SaveScreenshots(string folder)
        {
            Directory.CreateDirectory(folder);
            TopMost = true;
            string[] names = { "setup", "dashboard", "clients", "events", "dcs", "log", "about" };
            for (int i = 0; i < names.Length; i++)
            {
                ShowPage(i);
                Application.DoEvents();
                Refresh();
                System.Threading.Thread.Sleep(250);
                Application.DoEvents();
                Rectangle area = Bounds;
                NativeMethods.RECT rc;
                if (NativeMethods.DwmGetWindowAttribute(Handle, 9, out rc, System.Runtime.InteropServices.Marshal.SizeOf(typeof(NativeMethods.RECT))) == 0)
                    area = Rectangle.FromLTRB(rc.Left, rc.Top, rc.Right, rc.Bottom);   // visible frame, without the invisible resize border
                using (var bmp = new Bitmap(area.Width, area.Height))
                {
                    using (var g = Graphics.FromImage(bmp)) g.CopyFromScreen(area.Location, Point.Empty, area.Size);
                    bmp.Save(Path.Combine(folder, "lea-" + (i + 1) + "-" + names[i] + ".png"), System.Drawing.Imaging.ImageFormat.Png);
                }
            }
        }
    }

    static class NativeMethods
    {
        [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
        public static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, string lParam);
        [System.Runtime.InteropServices.DllImport("kernel32.dll")]
        public static extern bool AttachConsole(int pid);
        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        public struct RECT { public int Left, Top, Right, Bottom; }
        [System.Runtime.InteropServices.DllImport("dwmapi.dll")]
        public static extern int DwmGetWindowAttribute(IntPtr hwnd, int attr, out RECT rect, int size);
    }
}
