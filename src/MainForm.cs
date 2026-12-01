using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace PZHost
{
    partial class MainForm : Form
    {
        public static MainForm I;

        Panel content;
        FlowLayoutPanel navFlow;
        List<NavItem> navs = new List<NavItem>();
        List<Control> pages = new List<Control>();
        Control pgDash, pgConsole, pgMods, pgUpdate, pgSettings, pgSandbox, pgPlayers, pgWorld, pgBackup, pgMaint, pgLang;

        TextBox console, miniConsole, tbCmd, tbUser, tbArg;
        Label lblStatus, lblBusy, lblMade;
        Label lblDot, lblBig, lblUp, lblSetup, lblCap, lblAddr, lblNote;
        Label stServer, stMods, stWorld, stBackup;
        Button btnToggle;
        Toggle tgSep;
        KVEditor iniEd, sbEd;
        WorkshopPanel wp;
        UpdatePanel upd;
        PlayersPanel pp;
        System.Windows.Forms.Timer timer;

        Process proc;
        bool redirected;
        string lastAdmin;
        bool busy;
        string radminIp = "";
        string localIp = "";
        string publicIp = "";
        string gatewayIp = "";
        DateTime startedAt = DateTime.MinValue;
        int tickCount;

        public MainForm()
        {
            I = this;
            Text = App.Name;
            Size = new Size(1320, 820);
            MinimumSize = new Size(1180, 720);
            StartPosition = FormStartPosition.CenterScreen;
            Font = Theme.Base;
            BackColor = Theme.Bg;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            content = new Panel();
            content.Dock = DockStyle.Fill;

            Panel side = new Panel();
            side.Dock = DockStyle.Left;
            side.Width = 250;
            side.BackColor = Theme.Side;
            side.Tag = "keep";
            navFlow = new FlowLayoutPanel();
            navFlow.Dock = DockStyle.Fill;
            navFlow.FlowDirection = FlowDirection.TopDown;
            navFlow.WrapContents = false;
            navFlow.BackColor = Theme.Side;
            navFlow.Padding = new Padding(0, 6, 0, 0);
            navFlow.Tag = "keep";
            Brand brand = new Brand();
            brand.Dock = DockStyle.Top;
            brand.Tag = "keep";
            side.Controls.Add(navFlow);
            side.Controls.Add(brand);

            Panel bar = new Panel();
            bar.Dock = DockStyle.Bottom;
            bar.Height = 32;
            bar.BackColor = Theme.Side;
            bar.Tag = "keep";
            lblStatus = new Label();
            lblStatus.AutoSize = true;
            lblStatus.Location = new Point(14, 7);
            lblStatus.Font = new Font("Segoe UI Semibold", 9f);
            lblStatus.BackColor = Theme.Side;
            lblStatus.Tag = "keep";
            lblBusy = new Label();
            lblBusy.AutoSize = true;
            lblBusy.Location = new Point(280, 7);
            lblBusy.ForeColor = Theme.Muted;
            lblBusy.BackColor = Theme.Side;
            lblBusy.Tag = "keep";
            lblMade = new Label();
            lblMade.Text = "Made by BunnyFiz";
            lblMade.AutoSize = true;
            lblMade.Font = new Font("Segoe UI Semibold", 9f);
            lblMade.ForeColor = Theme.Accent;
            lblMade.BackColor = Theme.Side;
            lblMade.Tag = "keep";
            lblMade.Location = new Point(1000, 7);
            bar.Controls.Add(lblStatus);
            bar.Controls.Add(lblBusy);
            bar.Controls.Add(lblMade);
            bar.Resize += delegate { lblMade.Left = bar.Width - lblMade.Width - 18; };

            Controls.Add(content);
            Controls.Add(side);
            Controls.Add(bar);

            pgDash = AddPage("\uE80F", L.T("Ana Sayfa", "Home"), L.T("Sunucunu tek tıkla başlat, arkadaşlarına davet gönder", "Start your server in one click and invite your friends"), BuildDashboard());
            pgConsole = AddPage("\uE756", L.T("Konsol", "Console"), L.T("Canlı sunucu çıktısı ve komutlar", "Live server output and commands"), BuildConsolePage());
            wp = new WorkshopPanel();
            pgMods = AddPage("\uE719", L.T("Modlar", "Mods"), L.T("Steam Workshop'tan ara, tek tıkla sunucuna ekle", "Search the Steam Workshop and add mods in one click"), wp);
            upd = new UpdatePanel();
            pgUpdate = AddPage("\uE895", L.T("Mod Güncelleme", "Mod Updates"), L.T("Modların güncel olup olmadığını denetle ve güncelle", "Check whether your mods are up to date and update them"), upd);
            pgSettings = AddPage("\uE713", L.T("Sunucu Ayarları", "Server Settings"), L.T("Temel ayarlar, bağlantı türü ve gelişmiş ayarlar", "Basic settings, connection type and advanced settings"), BuildSettingsPage());
            sbEd = new KVEditor(L.T("Oyun kuralları (SandboxVars.lua): zombi sayısı, hız, loot, hava vb. Bazı ayarlar yalnızca yeni dünyada ya da yeni bölgelerde etkili olur.", "Game rules (SandboxVars.lua): zombie count, speed, loot, weather, etc. Some settings only affect a new world or newly explored areas."), LoadSandbox, SaveSandbox);
            pgSandbox = AddPage("\uE7FC", L.T("Oyun Kuralları", "Game Rules"), L.T("Zombi, loot ve dünya kuralları", "Zombie, loot and world rules"), sbEd);
            pp = new PlayersPanel();
            pgPlayers = AddPage("\uE716", L.T("Oyuncular", "Players"), L.T("Karakter yedekleri, aktarım ve yetkiler", "Character backups, transfers and access levels"), pp);
            pgWorld = AddPage("\uE707", L.T("Dünya", "World"), L.T("Dünyayı, karakterleri ve hesapları sıfırla", "Reset the world, characters and accounts"), BuildWorldPage());
            pgBackup = AddPage("\uE74E", L.T("Yedekler", "Backups"), L.T("Yedek al, geri yükle", "Create and restore backups"), BuildBackupPage());
            pgMaint = AddPage("\uE90F", L.T("Bakım", "Maintenance"), L.T("Klasörler, RAM, güncelleme, güvenlik duvarı ve temizlik", "Folders, RAM, updates, firewall and cleanup"), BuildMaintPage());
            pgLang = AddPage("\uE774", L.T("Diller", "Languages"), L.T("Uygulama dilini seç", "Choose the application language"), BuildLangPage());

            Theme.Apply(this);
            lblStatus.ForeColor = Theme.Muted;
            foreach (TextBox t in new TextBox[] { console, miniConsole })
            {
                t.BackColor = Color.FromArgb(12, 13, 17);
                t.ForeColor = Color.FromArgb(190, 205, 215);
                t.Font = Theme.Mono;
                t.BorderStyle = BorderStyle.None;
            }

            conTimer = new System.Windows.Forms.Timer();
            conTimer.Interval = 100;
            conTimer.Tick += delegate { FlushConsole(); };
            conTimer.Start();

            timer = new System.Windows.Forms.Timer();
            timer.Interval = 1500;
            timer.Tick += delegate { Tick(); };
            timer.Start();

            FormClosing += delegate(object s, FormClosingEventArgs e)
            {
                if (Running)
                {
                    UI.Warn(L.T("Sunucu bu programdan çalışıyor. Önce sunucuyu durdur, sonra programı kapat.", "The server is running from this program. Stop the server first, then close the program."));
                    e.Cancel = true;
                }
            };

            Shown += delegate
            {
                if (!Cfg.Exists) { AutoDetect(true); Cfg.Save(); }
                RefreshIps();
                FetchPublicIp();
                ShowPage(pgDash);
                Tick();
                if (!File.Exists(P.StartBat()))
                    AppendConsole("[PZ-Host] " + L.T("Uyarı: sunucu klasörü bulunamadı: ", "Warning: server folder not found: ") + Cfg.ServerDir + "\n");
            };
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            try { int v = 1; Native.DwmSetWindowAttribute(Handle, 20, ref v, 4); } catch { }
        }

        Control AddPage(string icon, string title, string subtitle, Control body)
        {
            Panel p = new Panel();
            p.Dock = DockStyle.Fill;
            p.Visible = false;
            UI.Buffer(p);
            p.Padding = new Padding(26, 18, 26, 12);

            FlowLayoutPanel hdr = UI.Col();
            Label t = new Label();
            t.Text = title;
            t.Font = Theme.H1;
            t.AutoSize = true;
            Label s = UI.Muted(subtitle, 900);
            s.Margin = new Padding(4, 0, 0, 8);
            hdr.Controls.Add(t);
            hdr.Controls.Add(s);

            p.Controls.Add(UI.Stack(new Control[] { hdr, body }, 1));
            content.Controls.Add(p);
            pages.Add(p);

            NavItem n = new NavItem(icon, title);
            Control page = p;
            n.Click += delegate { ShowPage(page); };
            navs.Add(n);
            navFlow.Controls.Add(n);
            return p;
        }

        void ShowPage(Control p)
        {
            content.SuspendLayout();
            p.Visible = true;
            for (int i = 0; i < pages.Count; i++)
            {
                if (pages[i] != p) pages[i].Visible = false;
                navs[i].Selected = (pages[i] == p);
                navs[i].Invalidate();
            }
            content.ResumeLayout(true);
            OnPage(p);
        }

        public void ShowConsole() { ShowPage(pgConsole); }

        void OnPage(Control p)
        {
            if (p == pgDash) { UpdateDash(true); PollPlayers(); }
            else if (p == pgMods) wp.EnsureLoaded();
            else if (p == pgUpdate) upd.EnsureLoaded();
            else if (p == pgSettings) { LoadSimple(); UpdateConn(); }
            else if (p == pgSandbox) sbEd.EnsureLoaded();
            else if (p == pgPlayers) { pp.EnsureLoaded(); PollPlayers(); }
            else if (p == pgWorld) RefreshWorlds();
            else if (p == pgBackup) RefreshBackups();
            else if (p == pgMaint) { LoadCfgToBoxes(); ReadRam(); }
        }

        public bool Running { get { return proc != null && !proc.HasExited; } }

        public bool JavaRunning()
        {
            string dir = Cfg.ServerDir.TrimEnd('\\');
            foreach (Process p in Process.GetProcessesByName("java"))
            {
                try { if (p.MainModule.FileName.StartsWith(dir, StringComparison.OrdinalIgnoreCase)) return true; } catch { }
            }
            return false;
        }

        volatile bool javaCache;
        volatile bool javaPolling;

        // online players
        readonly object plLock = new object();
        long pollUntilTicks;
        DateTime lastPoll = DateTime.MinValue;
        volatile bool serverReady;
        bool onlineKnown;
        int onlineCount;
        int plExpect = -1;
        List<string> plTmp;
        readonly StringBuilder pollPart = new StringBuilder();

        public void PollPlayers()
        {
            if (!Running || !redirected) return;
            if (!(serverReady || (DateTime.Now - startedAt).TotalMinutes > 5)) return;
            if ((DateTime.Now - lastPoll).TotalSeconds < 3) return;
            lastPoll = DateTime.Now;
            lock (plLock) { pollUntilTicks = DateTime.Now.AddSeconds(4).Ticks; }
            try { proc.StandardInput.WriteLine("players"); }
            catch (Exception ex) { AppLog.W("PollPlayers", ex); }
        }

        void SetOnline(List<string> l, bool known)
        {
            onlineKnown = known;
            onlineCount = l.Count;
            if (pp != null) pp.SetOnline(l, known);
        }

        void PushOnline(List<string> l)
        {
            List<string> copy = new List<string>(l);
            try { BeginInvoke(new Action(delegate() { SetOnline(copy, true); })); } catch { }
        }

        bool ParsePlayers(string line)
        {
            string t = line.Trim();
            System.Text.RegularExpressions.Match mm = System.Text.RegularExpressions.Regex.Match(t, @"Players connected\s*\((\d+)\)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            if (mm.Success)
            {
                plExpect = int.Parse(mm.Groups[1].Value);
                plTmp = new List<string>();
                if (plExpect == 0) PushOnline(plTmp);
                return true;
            }
            if (plExpect > 0 && plTmp != null && t.StartsWith("-"))
            {
                plTmp.Add(t.Substring(1).Trim());
                if (plTmp.Count >= plExpect) { PushOnline(plTmp); plExpect = -1; }
                return true;
            }
            if (plExpect > 0 && t.Length > 0)
            {
                if (plTmp != null) PushOnline(plTmp);
                plExpect = -1;
            }
            return false;
        }

        string PollFilter(string s)
        {
            bool inWin;
            lock (plLock) { inWin = DateTime.Now.Ticks < pollUntilTicks; }
            if (!inWin)
            {
                if (pollPart.Length == 0) return s;
                string r0 = pollPart.ToString() + s;
                pollPart.Length = 0;
                return r0;
            }
            pollPart.Append(s);
            string all = pollPart.ToString();
            int cut = all.LastIndexOf('\n');
            if (cut < 0) return "";
            pollPart.Length = 0;
            pollPart.Append(all.Substring(cut + 1));
            string[] lines = all.Substring(0, cut).Split('\n');
            StringBuilder keep = new StringBuilder();
            foreach (string ln in lines)
            {
                if (ParsePlayers(ln)) continue;
                keep.Append(ln).Append('\n');
            }
            return keep.ToString();
        }

        void PollJava()
        {
            if (javaPolling) return;
            javaPolling = true;
            ThreadPool.QueueUserWorkItem(delegate(object o)
            {
                bool r = false;
                try { r = JavaRunning(); } catch { }
                javaCache = r;
                javaPolling = false;
            });
        }

        void Tick()
        {
            tickCount++;
            bool run = Running;
            if (!run) PollJava();
            if (!run && onlineKnown) SetOnline(new List<string>(), false);
            if (run && redirected && tickCount % 20 == 0 && (pgDash.Visible || pgPlayers.Visible)) PollPlayers();
            bool ext = !run && javaCache;
            string st;
            Color col;
            if (run) { st = L.T("ÇALIŞIYOR", "RUNNING"); col = Theme.Green; }
            else if (ext) { st = L.T("ÇALIŞIYOR (başka pencereden)", "RUNNING (external)"); col = Theme.Orange; }
            else { st = L.T("KAPALI", "STOPPED"); col = Theme.Red; }
            lblStatus.Text = L.T("Sunucu: ", "Server: ") + st;
            lblStatus.ForeColor = col;
            if (lblDot == null) return;
            lblDot.ForeColor = col;
            lblBig.Text = run ? L.T("Sunucu çalışıyor", "Server is running") : (ext ? L.T("Sunucu çalışıyor (başka pencere)", "Server is running (external)") : L.T("Sunucu kapalı", "Server is stopped"));
            if (run && startedAt != DateTime.MinValue) lblUp.Text = L.T("Çalışma süresi: ", "Uptime: ") + (DateTime.Now - startedAt).ToString("hh\\:mm\\:ss") + (onlineKnown ? "   |   " + L.T("Çevrimiçi: ", "Online: ") + onlineCount : "");
            else if (ext) lblUp.Text = L.T("Bu program dışında başlatılmış.", "Started outside this program.");
            else lblUp.Text = L.T("Başlatmak için aşağıdaki düğmeye bas.", "Press the button below to start.");
            if (run) { Theme.Kind(btnToggle, "danger"); btnToggle.Text = redirected ? L.T("Sunucuyu Durdur", "Stop Server") : L.T("Zorla Kapat", "Force Stop"); }
            else if (ext) { Theme.Kind(btnToggle, "danger"); btnToggle.Text = L.T("Zorla Kapat", "Force Stop"); }
            else { Theme.Kind(btnToggle, "success"); btnToggle.Text = L.T("Sunucuyu Başlat", "Start Server"); }
            btnToggle.Enabled = !busy;
            lblSetup.Visible = !File.Exists(P.StartBat());
            if (pgDash.Visible && tickCount % 10 == 0) UpdateDash(false);
            SchedTick();
        }

        public void Note(string s)
        {
            lblBusy.Text = s;
            AppendConsole("[PZ-Host] " + s + "\n");
        }

        readonly StringBuilder conBuf = new StringBuilder();
        System.Windows.Forms.Timer conTimer;

        public void AppendConsole(string s)
        {
            if (console == null || s == null) return;
            lock (conBuf)
            {
                conBuf.Append(s);
                if (conBuf.Length > 200000) conBuf.Remove(0, conBuf.Length - 100000);
            }
        }

        void FlushConsole()
        {
            if (console == null) return;
            string s;
            lock (conBuf)
            {
                if (conBuf.Length == 0) return;
                s = conBuf.ToString();
                conBuf.Length = 0;
            }
            s = s.Replace("\r\n", "\n").Replace("\r", "\n").Replace("\n", "\r\n");
            if (console.TextLength > 300000) console.Text = console.Text.Substring(console.TextLength - 150000);
            console.AppendText(s);
            if (miniConsole.TextLength > 20000) miniConsole.Text = miniConsole.Text.Substring(miniConsole.TextLength - 10000);
            miniConsole.AppendText(s);
        }

        public bool BeginOp(bool needStopped)
        {
            if (busy || schedBusy)
            {
                UI.Info(L.T("Başka bir işlem sürüyor, bitmesini bekle.", "Another operation is in progress. Please wait."));
                return false;
            }
            if (needStopped && (Running || JavaRunning()))
            {
                UI.Warn(L.T("Sunucu açıkken bu işlem yapılamaz. Önce sunucuyu durdur (Ana Sayfa).", "This cannot be done while the server is running. Stop the server first (Home)."));
                return false;
            }
            return true;
        }

        public void SetBusy(bool b, string label)
        {
            busy = b;
            lblBusy.Text = b ? label : "";
            UseWaitCursor = b;
            Tick();
        }

        public void RunBusy(string label, Action work, Action done)
        {
            SetBusy(true, label);
            Thread t = new Thread(delegate()
            {
                string err = null;
                try { work(); } catch (Exception ex) { err = ex.Message; AppLog.W(label, ex); }
                try
                {
                    BeginInvoke(new Action(delegate()
                    {
                        SetBusy(false, "");
                        if (err != null)
                        {
                            AppendConsole("[PZ-Host] " + L.T("HATA: ", "ERROR: ") + err + "\n");
                            MessageBox.Show(err, L.T("İşlem başarısız", "Operation failed"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                        }
                        if (done != null) done();
                    }));
                }
                catch { }
            });
            t.IsBackground = true;
            t.Start();
        }

        void RefreshIps()
        {
            string local = "";
            string radmin = "";
            string gw = "";
            try
            {
                foreach (NetworkInterface ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != OperationalStatus.Up) continue;
                    if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                    IPInterfaceProperties ipp = ni.GetIPProperties();
                    foreach (UnicastIPAddressInformation ua in ipp.UnicastAddresses)
                    {
                        if (ua.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                        string ip = ua.Address.ToString();
                        if (ip.StartsWith("169.254.")) continue;
                        if (ip.StartsWith("26.")) radmin += (radmin.Length > 0 ? ", " : "") + ip;
                        else
                        {
                            local += (local.Length > 0 ? ", " : "") + ip;
                            foreach (GatewayIPAddressInformation g in ipp.GatewayAddresses)
                            {
                                if (g.Address.AddressFamily == AddressFamily.InterNetwork && g.Address.ToString() != "0.0.0.0" && gw.Length == 0) gw = g.Address.ToString();
                            }
                        }
                    }
                }
            }
            catch { }
            radminIp = radmin;
            localIp = local;
            gatewayIp = gw;
            UpdateDash(false);
            UpdateConn();
        }

        void FetchPublicIp()
        {
            ThreadPool.QueueUserWorkItem(delegate(object o)
            {
                try
                {
                    string ip = Steam.PublicIp();
                    BeginInvoke(new Action(delegate() { publicIp = ip; UpdateDash(false); UpdateConn(); }));
                }
                catch { }
            });
        }

        string ConnHost()
        {
            if (Cfg.CgNat) return radminIp.Length > 0 ? radminIp.Split(',')[0].Trim() : "";
            if (publicIp.Length > 0) return publicIp;
            return localIp.Length > 0 ? localIp.Split(',')[0].Trim() : "";
        }

        string ServerPassword()
        {
            try
            {
                string v;
                IniFile ini = IniFile.Load(P.Ini());
                if (ini.TryGet("Password", out v)) return v;
            }
            catch { }
            return "";
        }

        void CopyAddress()
        {
            string h = ConnHost();
            if (h.Length == 0)
            {
                UI.Info(Cfg.CgNat ? L.T("Radmin IP'si bulunamadı. Radmin VPN'in açık ve bir ağa bağlı olduğundan emin ol.", "Radmin IP not found. Make sure Radmin VPN is running and connected to a network.") : L.T("Adres bulunamadı. İnternet bağlantını kontrol et.", "Address not found. Check your internet connection."));
                return;
            }
            try { Clipboard.SetText(h + ":16261"); } catch { }
            Note(L.T("Panoya kopyalandı: ", "Copied to clipboard: ") + h + ":16261");
        }

        void CopyInvite()
        {
            string h = ConnHost();
            string pass = ServerPassword();
            StringBuilder sb = new StringBuilder();
            sb.AppendLine(L.T("Project Zomboid sunucuma katıl!", "Join my Project Zomboid server!"));
            sb.AppendLine();
            int n = 1;
            if (Cfg.CgNat)
            {
                sb.AppendLine(n++ + L.T(") Radmin VPN'i kur ve ağa katıl:", ") Install Radmin VPN and join the network:"));
                sb.AppendLine("   " + L.T("Ağ adı: ", "Network name: ") + (Cfg.RadminNet.Length > 0 ? Cfg.RadminNet : L.T("[Radmin ağ adı]", "[Radmin network name]")));
                sb.AppendLine("   " + L.T("Şifre: ", "Password: ") + (Cfg.RadminPass.Length > 0 ? Cfg.RadminPass : L.T("[Radmin şifresi]", "[Radmin password]")));
            }
            sb.AppendLine(n++ + L.T(") Oyunu aç: Join > Add Server", ") Open the game: Join > Add Server"));
            sb.AppendLine("   IP: " + (h.Length > 0 ? h : L.T("[sunucu IP'si]", "[server IP]")) + "   Port: 16261");
            sb.AppendLine("   " + L.T("Sunucu şifresi: ", "Server password: ") + (pass.Length > 0 ? pass : L.T("(şifresiz)", "(none)")));
            sb.AppendLine(n + L.T(") Modlar bağlanırken indirilir; indirmezse Steam Workshop'tan abone ol.", ") Mods download while connecting; if not, subscribe on the Steam Workshop."));
            try { Clipboard.SetText(sb.ToString()); } catch { }
            Note(L.T("Davet metni panoya kopyalandı.", "Invite text copied to the clipboard."));
        }

        Control BuildDashboard()
        {
            lblDot = new Label();
            lblDot.Text = "\u25CF";
            lblDot.Font = new Font("Segoe UI", 30f);
            lblDot.AutoSize = true;
            lblDot.Tag = "keep";
            lblDot.BackColor = Color.Transparent;
            lblBig = new Label();
            lblBig.Font = Theme.H1;
            lblBig.AutoSize = true;
            lblBig.Margin = new Padding(0, 14, 0, 0);
            FlowLayoutPanel head = UI.Row();
            head.Controls.Add(lblDot);
            head.Controls.Add(lblBig);
            lblUp = UI.Muted("", 420);
            lblUp.Margin = new Padding(8, 0, 0, 10);
            btnToggle = UI.Btn(L.T("Sunucuyu Başlat", "Start Server"), "success", delegate { ToggleServer(); });
            btnToggle.AutoSize = false;
            btnToggle.Size = new Size(280, 56);
            btnToggle.Font = Theme.H2;
            btnToggle.Margin = new Padding(6, 4, 3, 6);
            lblSetup = UI.Txt(L.T("Sunucu klasörü bulunamadı. 'Bakım' sayfasından sunucu klasörünü ayarla.", "Server folder not found. Set it on the 'Maintenance' page."), 420);
            lblSetup.ForeColor = Theme.Orange;
            lblSetup.Visible = false;
            Card st = UI.MakeCard(null, head, lblUp, btnToggle, lblSetup);

            lblCap = UI.Muted("", 420);
            lblAddr = new Label();
            lblAddr.Font = new Font("Consolas", 18f, FontStyle.Bold);
            lblAddr.ForeColor = Theme.Accent;
            lblAddr.AutoSize = true;
            lblNote = UI.Muted("", 440);
            FlowLayoutPanel cb = UI.Row();
            cb.Controls.Add(UI.Btn(L.T("Davet metnini kopyala", "Copy invite text"), "primary", delegate { CopyInvite(); }));
            cb.Controls.Add(UI.Btn(L.T("Adresi kopyala", "Copy address"), delegate { CopyAddress(); }));
            cb.Controls.Add(UI.Btn(L.T("Yenile", "Refresh"), delegate { RefreshIps(); FetchPublicIp(); }));
            Card cn = UI.MakeCard(null, lblCap, lblAddr, lblNote, cb);

            stServer = new Label(); stMods = new Label(); stWorld = new Label(); stBackup = new Label();
            Card c1 = Tile(L.T("Sunucu adı", "Server name"), stServer);
            Card c2 = Tile(L.T("Mod sayısı", "Mods"), stMods);
            Card c3 = Tile(L.T("Dünya boyutu", "World size"), stWorld);
            Card c4 = Tile(L.T("Son yedek", "Last backup"), stBackup);

            FlowLayoutPanel qa = UI.Row();
            qa.Controls.Add(UI.Btn(L.T("Yedek al", "Back up now"), "primary", delegate { BackupNow("yedek"); }));
            qa.Controls.Add(UI.Btn(L.T("Mod ekle", "Add mods"), delegate { ShowPage(pgMods); }));
            qa.Controls.Add(UI.Btn(L.T("Mod güncelle", "Update mods"), delegate { ShowPage(pgUpdate); }));
            qa.Controls.Add(UI.Btn(L.T("Ayarlar", "Settings"), delegate { ShowPage(pgSettings); }));
            qa.Controls.Add(UI.Btn(L.T("Sunucuyu güncelle", "Update server"), delegate { UpdateServer(); }));
            qa.Controls.Add(UI.Btn(L.T("Sunucu klasörünü aç", "Open server folder"), delegate { OpenFolder(Cfg.ServerDir); }));
            Card qc = UI.MakeCard(L.T("Hızlı işlemler", "Quick actions"), qa);
            qc.Dock = DockStyle.Fill;

            miniConsole = new TextBox();
            miniConsole.Multiline = true;
            miniConsole.ReadOnly = true;
            miniConsole.ScrollBars = ScrollBars.Vertical;
            miniConsole.Dock = DockStyle.Fill;
            miniConsole.Tag = "keep";
            Card mc = new Card();
            mc.Dock = DockStyle.Fill;
            mc.Padding = new Padding(10);
            mc.Controls.Add(miniConsole);

            TableLayoutPanel root = new TableLayoutPanel();
            root.Dock = DockStyle.Fill;
            root.ColumnCount = 1;
            root.RowCount = 4;
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.Controls.Add(UI.Cols(new Control[] { st, cn }), 0, 0);
            root.Controls.Add(UI.Cols(new Control[] { c1, c2, c3, c4 }), 0, 1);
            root.Controls.Add(qc, 0, 2);
            root.Controls.Add(mc, 0, 3);
            return root;
        }

        static Card Tile(string caption, Label value)
        {
            Label c = UI.Muted(caption, 220);
            value.Font = Theme.H2;
            value.AutoSize = true;
            value.MaximumSize = new Size(220, 0);
            return UI.MakeCard(null, c, value);
        }

        volatile bool dashBusy;

        void UpdateDash(bool heavy)
        {
            if (stServer == null) return;
            stServer.Text = Cfg.ServerName;
            stMods.Text = Workshop.ReadIds().Count + L.T(" Workshop öğesi", " Workshop items");
            string h = ConnHost();
            lblCap.Text = Cfg.CgNat ? L.T("Arkadaşların bu Radmin adresine bağlanır", "Friends connect to this Radmin address") : L.T("Arkadaşların bu internet adresine bağlanır", "Friends connect to this internet address");
            lblAddr.Text = (h.Length > 0 ? h : "-") + ":16261";
            string pass = ServerPassword();
            string note;
            if (Cfg.CgNat) note = radminIp.Length > 0 ? L.T("Radmin VPN bağlı. ", "Radmin VPN connected. ") : L.T("Radmin VPN açık değil ya da bir ağa bağlı değil. ", "Radmin VPN is not running or not connected to a network. ");
            else note = L.T("Doğrudan bağlantı: modemde port yönlendirme gerekir (Sunucu Ayarları > Bağlantı). ", "Direct connection: port forwarding is required (Server Settings > Connection). ");
            lblNote.Text = note + L.T("Sunucu şifresi: ", "Server password: ") + (pass.Length > 0 ? pass : L.T("(yok)", "(none)"));
            if (!heavy) return;
            if (dashBusy) return;
            dashBusy = true;
            List<string> wdirs = P.WorldDirs();
            string bdir = Cfg.BackupDir;
            ThreadPool.QueueUserWorkItem(delegate(object o)
            {
                long sz = 0;
                foreach (string d in wdirs) sz += U.DirSize(d);
                string last = L.T("yok", "none");
                try
                {
                    if (Directory.Exists(bdir))
                    {
                        DateTime best = DateTime.MinValue;
                        foreach (string f in Directory.GetFiles(bdir, "*.zip"))
                        {
                            DateTime t = File.GetLastWriteTime(f);
                            if (t > best) best = t;
                        }
                        if (best > DateTime.MinValue) last = best.ToString("dd.MM.yyyy HH:mm");
                    }
                }
                catch { }
                try
                {
                    BeginInvoke(new Action(delegate()
                    {
                        stWorld.Text = sz > 0 ? U.Size(sz) : L.T("dünya yok", "no world");
                        stBackup.Text = last;
                        dashBusy = false;
                    }));
                }
                catch { dashBusy = false; }
            });
        }

        void ToggleServer()
        {
            if (Running) { if (redirected) StopServer(); else ForceStop(); }
            else if (JavaRunning()) ForceStop();
            else StartServer();
        }

        Control BuildConsolePage()
        {
            console = new TextBox();
            console.Multiline = true;
            console.ReadOnly = true;
            console.ScrollBars = ScrollBars.Vertical;
            console.WordWrap = true;
            console.Tag = "keep";
            console.Dock = DockStyle.Fill;
            Card cc = new Card();
            cc.Dock = DockStyle.Fill;
            cc.Padding = new Padding(10);
            cc.Controls.Add(console);

            FlowLayoutPanel r1 = UI.Row();
            r1.Controls.Add(UI.Btn(L.T("Sunucuyu Durdur", "Stop Server"), "danger", delegate { StopServer(); }));
            r1.Controls.Add(UI.Btn(L.T("Zorla Kapat", "Force Stop"), "danger", delegate { ForceStop(); }));
            tgSep = UI.Tog(L.T("Ayrı konsol penceresinde aç (komut gönderilemez)", "Open in a separate console window (no commands)"), Cfg.SeparateWindow);
            tgSep.CheckedChanged += delegate { Cfg.SeparateWindow = tgSep.Checked; Cfg.Save(); };
            r1.Controls.Add(tgSep);
            r1.Controls.Add(UI.Btn(L.T("Konsolu temizle", "Clear console"), delegate { console.Clear(); miniConsole.Clear(); }));

            FlowLayoutPanel r2 = UI.Row();
            r2.Controls.Add(UI.Lbl(L.T("Komut:", "Command:")));
            tbCmd = UI.Tb(480);
            tbCmd.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; SendFromBox(); }
            };
            r2.Controls.Add(tbCmd);
            r2.Controls.Add(UI.Btn(L.T("Gönder", "Send"), "primary", delegate { SendFromBox(); }));
            r2.Controls.Add(UI.Btn(L.T("Dünyayı kaydet", "Save world"), delegate { SendCommand("save"); }));
            r2.Controls.Add(UI.Btn(L.T("Oyuncular", "Players"), delegate { SendCommand("players"); }));
            r2.Controls.Add(UI.Btn(L.T("Ayarları yeniden yükle", "Reload options"), delegate { SendCommand("reloadoptions"); }));

            FlowLayoutPanel r3 = UI.Row();
            r3.Controls.Add(UI.Lbl(L.T("Oyuncu adı:", "Player:")));
            tbUser = UI.Tb(130);
            r3.Controls.Add(tbUser);
            r3.Controls.Add(UI.Lbl(L.T("Şifre / yetki / mesaj:", "Password / level / message:")));
            tbArg = UI.Tb(170);
            r3.Controls.Add(tbArg);
            r3.Controls.Add(UI.Btn(L.T("Hesap oluştur", "Create account"), delegate { CmdAddUser(); }));
            r3.Controls.Add(UI.Btn(L.T("Hesabı sil", "Remove account"), delegate { CmdUser("removeuserfromwhitelist \"{0}\""); }));
            r3.Controls.Add(UI.Btn(L.T("At", "Kick"), delegate { CmdUser("kickuser \"{0}\""); }));
            r3.Controls.Add(UI.Btn(L.T("Banla", "Ban"), delegate { CmdUser("banuser \"{0}\""); }));
            r3.Controls.Add(UI.Btn(L.T("Yetki ver", "Set level"), delegate { CmdAccess(); }));
            r3.Controls.Add(UI.Btn(L.T("Mesaj yayınla", "Broadcast"), delegate { CmdMsg(); }));
            Label hint = UI.Muted(L.T("Yetki: admin, moderator, overseer, gm, observer, none. Komutlar sunucu bu programdan başlatıldıysa çalışır. Sunucu kapalıyken yetki vermek için 'Oyuncular' sayfasını kullan.", "Levels: admin, moderator, overseer, gm, observer, none. Commands work when the server was started from this program. To grant access while the server is stopped use the 'Players' page."), 950);

            return UI.Stack(new Control[] { r1, cc, r2, r3, hint }, 1);
        }

        void SendFromBox()
        {
            string c = tbCmd.Text.Trim();
            if (c.Length == 0) return;
            if (SendCommand(c)) tbCmd.Text = "";
        }

        void CmdUser(string fmt)
        {
            string u = tbUser.Text.Trim();
            if (u.Length == 0) { UI.Info(L.T("Önce 'Oyuncu adı' kutusuna bir kullanıcı adı yaz.", "Type a username in the 'Player' box first.")); return; }
            SendCommand(string.Format(fmt, u));
        }

        void CmdAddUser()
        {
            string u = tbUser.Text.Trim();
            string p = tbArg.Text.Trim();
            if (u.Length == 0 || p.Length == 0) { UI.Info(L.T("Oyuncu adı ve şifre kutularını doldur.", "Fill in the player and password boxes.")); return; }
            SendCommand(string.Format("adduser \"{0}\" \"{1}\"", u, p));
        }

        void CmdAccess()
        {
            string u = tbUser.Text.Trim();
            string a = tbArg.Text.Trim();
            if (u.Length == 0 || a.Length == 0) { UI.Info(L.T("Oyuncu adı ve yetki yaz.", "Enter a player and an access level.")); return; }
            SendCommand(string.Format("setaccesslevel \"{0}\" \"{1}\"", u, a));
        }

        void CmdMsg()
        {
            string m = tbArg.Text.Trim();
            if (m.Length == 0) { UI.Info(L.T("Yayınlanacak mesajı yaz.", "Type the message to broadcast.")); return; }
            SendCommand(string.Format("servermsg \"{0}\"", m));
        }

        void PrepareBat(string src, string dst)
        {
            string[] lines = File.ReadAllLines(src, Encoding.Default);
            List<string> o = new List<string>();
            foreach (string l in lines)
            {
                string t = l.Trim().ToLowerInvariant();
                if (t == "pause" || t == "@pause") continue;
                o.Add(l);
            }
            File.WriteAllLines(dst, o.ToArray(), Encoding.Default);
        }

        void StartServer()
        {
            if (Running) return;
            if (!BeginOp(true)) return;
            if (!File.Exists(P.StartBat()))
            {
                UI.Info(L.T("StartServer64.bat bulunamadı:\n", "StartServer64.bat not found:\n") + P.StartBat() + L.T("\n\n'Bakım' sayfasından sunucu klasörünü ayarla.", "\n\nSet the server folder on the 'Maintenance' page."));
                return;
            }
            if (Cfg.AutoUpdateMods && File.Exists(Cfg.SteamCmd))
            {
                RunBusy(L.T("Modlar denetleniyor...", "Checking mods..."), delegate() { AutoUpdateModsNow(); }, delegate() { StartCore(); });
                return;
            }
            StartCore();
        }

        void AutoUpdateModsNow()
        {
            try
            {
                List<string> ids = Workshop.ReadIds();
                if (ids.Count == 0) return;
                Dictionary<string, WsInfo> d = Steam.Details(ids);
                List<string> need = Workshop.Outdated(ids, d, Workshop.LocalTimes());
                if (need.Count == 0) { AppendConsole("[PZ-Host] " + L.T("Tüm modlar güncel.", "All mods are up to date.") + "\n"); return; }
                AppendConsole("[PZ-Host] " + need.Count + L.T(" mod güncelleniyor...", " mod(s) updating...") + "\n");
                Workshop.Download(need);
            }
            catch (Exception ex)
            {
                AppendConsole("[PZ-Host] " + L.T("Mod denetimi atlandı: ", "Mod check skipped: ") + ex.Message + "\n");
            }
        }

        void StartCore()
        {
            string tmp = Path.Combine(Cfg.ServerDir, "StartServer64_PZHost.bat");
            try { PrepareBat(P.StartBat(), tmp); }
            catch (Exception ex) { UI.Warn(L.T("Başlatma dosyası hazırlanamadı:\n", "Could not prepare the launch file:\n") + ex.Message); return; }

            ProcessStartInfo psi = new ProcessStartInfo();
            psi.WorkingDirectory = Cfg.ServerDir;
            redirected = !Cfg.SeparateWindow;
            if (redirected)
            {
                psi.FileName = "cmd.exe";
                psi.Arguments = "/c \"\"" + tmp + "\" -servername " + Cfg.ServerName + "\"";
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.RedirectStandardInput = true;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;
            }
            else
            {
                psi.FileName = tmp;
                psi.Arguments = "-servername " + Cfg.ServerName;
                psi.UseShellExecute = true;
            }

            lastAdmin = null;
            serverReady = false;
            try
            {
                proc = new Process();
                proc.StartInfo = psi;
                proc.EnableRaisingEvents = true;
                proc.Exited += delegate
                {
                    try
                    {
                        BeginInvoke(new Action(delegate()
                        {
                            AppendConsole("\n[PZ-Host] " + L.T("Sunucu işlemi kapandı.", "Server process exited.") + "\n");
                            Tick();
                        }));
                    }
                    catch { }
                };
                proc.Start();
                startedAt = DateTime.Now;
            }
            catch (Exception ex)
            {
                proc = null;
                AppLog.W("StartServer", ex);
                UI.Warn(L.T("Sunucu başlatılamadı:\n", "Could not start the server:\n") + ex.Message);
                return;
            }

            AppendConsole("\n[PZ-Host] " + L.T("Sunucu başlatılıyor: ", "Starting server: ") + Cfg.ServerName + " ...\n");
            if (redirected)
            {
                proc.StandardInput.AutoFlush = true;
                StreamReader so = proc.StandardOutput;
                StreamReader se = proc.StandardError;
                Thread t1 = new Thread(delegate() { Pump(so, true); });
                t1.IsBackground = true;
                t1.Start();
                Thread t2 = new Thread(delegate() { Pump(se, false); });
                t2.IsBackground = true;
                t2.Start();
            }
            else
            {
                AppendConsole("[PZ-Host] " + L.T("Sunucu ayrı bir konsol penceresinde açıldı.", "The server opened in a separate console window.") + "\n");
            }
            Tick();
        }

        void Pump(StreamReader r, bool detect)
        {
            char[] buf = new char[4096];
            StringBuilder tail = new StringBuilder();
            while (true)
            {
                int n = 0;
                try { n = r.Read(buf, 0, buf.Length); } catch { break; }
                if (n <= 0) break;
                string s = new string(buf, 0, n);
                if (detect) s = PollFilter(s);
                AppendConsole(s);
                if (!detect) continue;
                tail.Append(s);
                if (!serverReady && tail.ToString().ToUpperInvariant().Contains("SERVER STARTED")) serverReady = true;
                if (tail.Length > 400) tail.Remove(0, tail.Length - 400);
                string t = tail.ToString().TrimEnd();
                if (t.EndsWith(":") && t.ToLowerInvariant().Contains("password"))
                {
                    tail.Length = 0;
                    try { BeginInvoke(new Action(HandlePasswordPrompt)); } catch { }
                }
            }
        }

        void HandlePasswordPrompt()
        {
            if (!Running || !redirected) return;
            if (lastAdmin == null)
            {
                string p = Dlg.Prompt(L.T("Sunucu admin şifresi", "Server admin password"),
                    L.T("Sunucu ilk kez açılıyor ve bir admin şifresi istiyor. Bir şifre belirle (not et!). Vazgeçersen Konsol sayfasındaki komut kutusuna kendin yazabilirsin:", "The server is starting for the first time and asks for an admin password. Choose one (write it down!). If you cancel you can type it in the command box on the Console page:"),
                    "", false, true);
                if (p == null || p.Length == 0) return;
                lastAdmin = p;
            }
            try { proc.StandardInput.WriteLine(lastAdmin); } catch { }
        }

        public bool SendCommand(string cmd)
        {
            if (!Running || !redirected)
            {
                UI.Info(L.T("Komut göndermek için sunucunun bu programdan (ayrı pencere kapalıyken) başlatılmış olması gerekir.", "To send commands the server must have been started from this program (with the separate window option off)."));
                return false;
            }
            try
            {
                proc.StandardInput.WriteLine(cmd);
                AppendConsole("> " + cmd + "\n");
                return true;
            }
            catch (Exception ex)
            {
                UI.Warn(L.T("Komut gönderilemedi: ", "Could not send the command: ") + ex.Message);
                return false;
            }
        }

        void StopServer()
        {
            if (!Running) return;
            if (SendCommand("quit")) AppendConsole("[PZ-Host] " + L.T("'quit' gönderildi. Dünya kaydedilip kapanıyor, bekle...", "'quit' sent. Saving the world and shutting down, please wait...") + "\n");
        }

        void ForceStop()
        {
            if (!UI.Confirm(L.T("Sunucu zorla kapatılırsa son kaydedilmemiş ilerleme kaybolabilir. Devam edilsin mi?", "Forcing the server to stop may lose unsaved progress. Continue?"))) return;
            try
            {
                if (Running)
                {
                    ProcessStartInfo k = new ProcessStartInfo("taskkill", "/PID " + proc.Id + " /T /F");
                    k.CreateNoWindow = true;
                    k.UseShellExecute = false;
                    Process.Start(k);
                }
            }
            catch { }
            string dir = Cfg.ServerDir.TrimEnd('\\');
            foreach (Process p in Process.GetProcessesByName("java"))
            {
                try { if (p.MainModule.FileName.StartsWith(dir, StringComparison.OrdinalIgnoreCase)) p.Kill(); } catch { }
            }
            AppendConsole("[PZ-Host] " + L.T("Zorla kapatma komutu gönderildi.", "Force stop requested.") + "\n");
        }

        public void RunStreaming(string exe, string args)
        {
            ProcessStartInfo psi = new ProcessStartInfo(exe, args);
            psi.UseShellExecute = false;
            psi.CreateNoWindow = true;
            psi.RedirectStandardOutput = true;
            psi.RedirectStandardError = true;
            psi.WorkingDirectory = Path.GetDirectoryName(exe);
            using (Process p = Process.Start(psi))
            {
                StreamReader se = p.StandardError;
                Thread t = new Thread(delegate() { Pump(se, false); });
                t.IsBackground = true;
                t.Start();
                Pump(p.StandardOutput, false);
                p.WaitForExit();
            }
        }

        public void BackupFile(string path)
        {
            try
            {
                if (!File.Exists(path)) return;
                string d = Path.Combine(Cfg.BackupDir, "Settings");
                Directory.CreateDirectory(d);
                File.Copy(path, Path.Combine(d, Path.GetFileName(path) + "_" + U.Stamp() + ".bak"), true);
            }
            catch { }
        }

        void OpenFolder(string path)
        {
            try
            {
                if (!Directory.Exists(path)) Directory.CreateDirectory(path);
                Process.Start("explorer.exe", "\"" + path + "\"");
            }
            catch (Exception ex) { UI.Info(L.T("Klasör açılamadı: ", "Could not open the folder: ") + ex.Message); }
        }
    }
}
