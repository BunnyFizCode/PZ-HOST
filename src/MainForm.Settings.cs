using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace PZHost
{
    partial class MainForm
    {
        Dictionary<string, Control> sField = new Dictionary<string, Control>();
        Dictionary<string, string> sLoaded = new Dictionary<string, string>();
        Label lblSimple, lblRadIp, lblDirectInfo;
        Toggle tgCg;
        TextBox tbRadNet, tbRadPass;
        Card cardRad, cardDirect;

        Control BuildSettingsPage()
        {
            Control basic = BuildBasic();
            Control conn = BuildConn();
            iniEd = new KVEditor(L.T("servertest.ini içindeki TÜM ayarlar. Değeri değiştir, 'Değişiklikleri kaydet'e bas. Sunucu kapalıyken kaydedilir; önce otomatik yedek alınır.", "ALL settings in servertest.ini. Edit a value and press 'Save changes'. Saved while the server is stopped; a backup is made first."), LoadIni, SaveIni);
            iniEd.VisibleChanged += delegate { if (iniEd.Visible) iniEd.EnsureLoaded(); };

            Panel holder = new Panel();
            holder.Dock = DockStyle.Fill;
            basic.Dock = DockStyle.Fill;
            conn.Dock = DockStyle.Fill;
            iniEd.Dock = DockStyle.Fill;
            holder.Controls.Add(basic);
            holder.Controls.Add(conn);
            holder.Controls.Add(iniEd);
            FlowLayoutPanel seg = UI.Segment(new string[] { L.T("Temel", "Basic"), L.T("Bağlantı", "Connection"), L.T("Gelişmiş (ini)", "Advanced (ini)") }, new Control[] { basic, conn, iniEd }, 0);
            return UI.Stack(new Control[] { seg, holder }, 1);
        }

        FlowLayoutPanel ScrollCol()
        {
            FlowLayoutPanel f = new FlowLayoutPanel();
            f.FlowDirection = FlowDirection.TopDown;
            f.WrapContents = false;
            f.AutoScroll = true;
            return f;
        }

        void AddRowTo(FlowLayoutPanel form, string label, Control c)
        {
            FlowLayoutPanel r = UI.Row();
            r.Controls.Add(FixedLbl(label, 330));
            r.Controls.Add(c);
            form.Controls.Add(r);
        }

        void AddText(FlowLayoutPanel form, string label, string key, int w)
        {
            TextBox t = UI.Tb(w);
            sField[key] = t;
            AddRowTo(form, label, t);
        }

        void AddNum(FlowLayoutPanel form, string label, string key, int min, int max)
        {
            NumericUpDown n = new NumericUpDown();
            n.Minimum = min;
            n.Maximum = max;
            n.Width = 90;
            n.Margin = new Padding(3, 6, 3, 3);
            sField[key] = n;
            AddRowTo(form, label, n);
        }

        void AddBool(FlowLayoutPanel flow, string label, string key)
        {
            Toggle t = UI.Tog(label, false);
            t.Width = 400;
            sField[key] = t;
            flow.Controls.Add(t);
        }

        Control BuildBasic()
        {
            lblSimple = UI.Muted("", 900);

            FlowLayoutPanel f1 = UI.Col();
            AddText(f1, L.T("Sunucu adı (listede görünen)", "Server name (shown in the list)"), "PublicName", 340);
            AddText(f1, L.T("Açıklama", "Description"), "PublicDescription", 340);
            AddText(f1, L.T("Sunucu şifresi (boş = şifresiz)", "Server password (empty = none)"), "Password", 220);
            AddNum(f1, L.T("En fazla oyuncu", "Max players"), "MaxPlayers", 1, 100);
            AddNum(f1, L.T("Otomatik kayıt (dakika, 0 = kapalı)", "Autosave (minutes, 0 = off)"), "SaveWorldEveryMinutes", 0, 240);
            Card c1 = new Card();
            c1.AutoSize = true;
            c1.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            c1.Controls.Add(f1);

            FlowLayoutPanel f2 = UI.Row();
            f2.MaximumSize = new System.Drawing.Size(880, 0);
            AddBool(f2, L.T("PvP (oyuncular birbirine zarar verir)", "PvP (players can hurt each other)"), "PVP");
            AddBool(f2, L.T("Kimse yokken zaman dursun", "Pause the world when empty"), "PauseEmpty");
            AddBool(f2, L.T("Genel sohbet açık", "Global chat enabled"), "GlobalChat");
            AddBool(f2, L.T("Güvenlik sistemi (PvP düğmesi)", "Safety system (PvP toggle)"), "SafetySystem");
            AddBool(f2, L.T("Uyumaya izin ver", "Allow sleeping"), "SleepAllowed");
            AddBool(f2, L.T("Türkçe karakterli kullanıcı adları", "Non-ASCII usernames"), "AllowNonAsciiUsername");
            AddBool(f2, L.T("Herkes hesap açabilsin (kapalı = whitelist)", "Anyone can create an account (off = whitelist)"), "Open");
            AddBool(f2, L.T("Herkese açık listede göster", "Show in the public server list"), "Public");
            Card c2 = UI.MakeCard(null, f2);

            FlowLayoutPanel btns = UI.Row();
            btns.Controls.Add(UI.Btn(L.T("Kaydet", "Save"), "primary", delegate { SaveSimple(); }));
            btns.Controls.Add(UI.Btn(L.T("Yenile", "Reload"), delegate { LoadSimple(); }));

            FlowLayoutPanel scroll = ScrollCol();
            scroll.Controls.Add(lblSimple);
            scroll.Controls.Add(c1);
            scroll.Controls.Add(c2);
            scroll.Controls.Add(btns);
            return scroll;
        }

        string RadminGuide()
        {
            return L.T(
"SUNUCU BİLGİSAYARINDA (SEN)\n" +
"1) radminvpn.com adresinden Radmin VPN'i indir ve kur (ücretsiz). Kurulum bitince bilgisayarı yeniden başlat.\n" +
"2) Radmin VPN'i aç. Üstteki 'Ağ' menüsünden 'Ağ oluştur'a bas.\n" +
"3) Bir ağ adı ve şifre belirle. Aynı bilgileri yukarıdaki kutulara da yaz; davet metninde kullanılır.\n" +
"4) Radmin penceresinde bilgisayar adının yanında 26.x.x.x şeklinde bir adres görünür. Sunucu adresin odur; bu program da otomatik gösterir.\n" +
"5) 'Bakım' sayfasındaki 'Güvenlik duvarı kurallarını ekle' düğmesine bas (bir kez yeterli).\n" +
"6) Sunucuyu başlat. Radmin VPN, sunucu açık kaldığı sürece açık olmalı.\n\n" +
"ARKADAŞLARIN\n" +
"1) Radmin VPN'i indirip kursunlar.\n" +
"2) 'Ağ' > 'Ağa katıl' ile senin verdiğin ağ adı ve şifreyi girsinler.\n" +
"3) Listede senin bilgisayarın görünmeli.\n" +
"4) Project Zomboid > Join > Add Server: IP = senin 26.x.x.x adresin, Port = 16261, şifre = sunucu şifresi.\n\n" +
"SORUN GİDERME\n" +
"- Bağlanamıyorlarsa Radmin'de senin bilgisayarına sağ tıklayıp 'Ping' denesinler. Ping yoksa sorun Radmin ağındadır.\n" +
"- Ping var ama oyun bağlanmıyorsa güvenlik duvarı kuralını ve sunucunun açık olduğunu kontrol et.\n" +
"- Sunucu bilgisayarın uyku moduna girmediğinden emin ol.",
"ON THE SERVER PC (YOU)\n" +
"1) Download and install Radmin VPN from radminvpn.com (free). Restart the PC when the installer finishes.\n" +
"2) Open Radmin VPN. In the top menu choose 'Network' > 'Create network'.\n" +
"3) Pick a network name and password. Type the same values in the boxes above; they are used in the invite text.\n" +
"4) In the Radmin window you will see an address like 26.x.x.x next to your computer name. That is your server address; this program shows it automatically.\n" +
"5) Press 'Add firewall rules' on the 'Maintenance' page (once is enough).\n" +
"6) Start the server. Radmin VPN must stay open as long as the server is running.\n\n" +
"YOUR FRIENDS\n" +
"1) Download and install Radmin VPN.\n" +
"2) 'Network' > 'Join network' and enter the network name and password you gave them.\n" +
"3) Your computer should appear in their list.\n" +
"4) Project Zomboid > Join > Add Server: IP = your 26.x.x.x address, Port = 16261, password = the server password.\n\n" +
"TROUBLESHOOTING\n" +
"- If they cannot connect, they should right-click your computer in Radmin and choose 'Ping'. No ping means the problem is the Radmin network.\n" +
"- Ping works but the game does not connect: check the firewall rule and that the server is running.\n" +
"- Make sure the server PC does not go to sleep.");
        }

        string DirectGuide()
        {
            return L.T(
"GEREKLİ PORTLAR (hepsi UDP)\n" +
"16261 (oyun)   16262 (oyun)   8766 (Steam)   8767 (Steam)\n\n" +
"ADIMLAR\n" +
"1) Sunucu bilgisayara sabit yerel IP ver (modemde 'Statik DHCP' ya da adres rezervasyonu).\n" +
"2) Modem arayüzüne gir (tarayıcıya modem adresini yaz) ve 'Port Yönlendirme / Sanal Sunucu / NAT' bölümünü bul.\n" +
"3) Yukarıdaki 4 UDP port için kural ekle: hedef IP = sunucu bilgisayarın yerel IP'si, başlangıç ve bitiş portu aynı, protokol UDP.\n" +
"4) 'Güvenlik duvarına kuralları ekle' düğmesine bas.\n" +
"5) Arkadaşların Project Zomboid > Join > Add Server: IP = genel IP'n, Port = 16261, şifre = sunucu şifresi.\n\n" +
"NOT\n" +
"- Bağlantıyı kendi evinden genel IP ile test etme; bir arkadaşının dışarıdan denemesi gerekir.\n" +
"- Genel IP'n değişebilir; değişirse arkadaşlara yeni adresi (Ana Sayfa) ver.\n" +
"- Port açınca da bağlanılamıyorsa CGNAT vardır: yukarıdaki kutuyu işaretleyip Radmin VPN kullan.",
"REQUIRED PORTS (all UDP)\n" +
"16261 (game)   16262 (game)   8766 (Steam)   8767 (Steam)\n\n" +
"STEPS\n" +
"1) Give the server PC a fixed local IP (use 'Static DHCP' or an address reservation on your router).\n" +
"2) Open the router page (type the router address in a browser) and find 'Port Forwarding / Virtual Server / NAT'.\n" +
"3) Add a rule for each of the 4 UDP ports above: target IP = the server PC's local IP, same start and end port, protocol UDP.\n" +
"4) Press 'Add firewall rules'.\n" +
"5) Friends: Project Zomboid > Join > Add Server: IP = your public IP, Port = 16261, password = the server password.\n\n" +
"NOTES\n" +
"- Do not test the connection from your own home using the public IP; ask a friend to try from outside.\n" +
"- Your public IP may change; give friends the new address (Home page) when it does.\n" +
"- If it still does not connect after forwarding, you are behind CGNAT: tick the box above and use Radmin VPN.");
        }

        Control BuildConn()
        {
            tgCg = UI.Tog(L.T("CGNAT var (Radmin VPN kullan)", "I am behind CGNAT (use Radmin VPN)"), Cfg.CgNat);
            Label why = UI.Muted(L.T(
                "İnternet sağlayıcın sana paylaşımlı (ortak) IP veriyorsa CGNAT vardır ve modemden port açmak işe yaramaz. Anlamak için modem arayüzündeki WAN IP'ne bak: 100.64.x.x - 100.127.x.x, 10.x.x.x ya da 192.168.x.x ile başlıyorsa ya da 'ip nedir' sitesinde gördüğün IP'den farklıysa CGNAT vardır. CGNAT yoksa kutuyu boş bırak ve doğrudan bağlantıyı kullan.",
                "If your internet provider gives you a shared IP you are behind CGNAT and opening router ports will not work. To check, look at the WAN IP in your router page: if it starts with 100.64.x.x - 100.127.x.x, 10.x.x.x or 192.168.x.x, or differs from what a 'what is my IP' site shows, you are behind CGNAT. If not, leave the box unticked and use a direct connection."), 880);
            Card cardType = UI.MakeCard(L.T("Bağlantı türü", "Connection type"), tgCg, why);

            tbRadNet = UI.Tb(220);
            tbRadNet.Text = Cfg.RadminNet;
            tbRadNet.TextChanged += delegate { Cfg.RadminNet = tbRadNet.Text.Trim(); Cfg.Save(); };
            tbRadPass = UI.Tb(220);
            tbRadPass.Text = Cfg.RadminPass;
            tbRadPass.TextChanged += delegate { Cfg.RadminPass = tbRadPass.Text.Trim(); Cfg.Save(); };
            FlowLayoutPanel rf = UI.Row();
            rf.Controls.Add(FixedLbl(L.T("Radmin ağ adı:", "Radmin network name:"), 170));
            rf.Controls.Add(tbRadNet);
            rf.Controls.Add(FixedLbl(L.T("Radmin şifresi:", "Radmin password:"), 130));
            rf.Controls.Add(tbRadPass);
            lblRadIp = UI.Txt("", 880);
            FlowLayoutPanel rb = UI.Row();
            rb.Controls.Add(UI.Btn(L.T("radminvpn.com'u aç", "Open radminvpn.com"), "primary", delegate { OpenUrl("https://www.radmin-vpn.com/"); }));
            rb.Controls.Add(UI.Btn(L.T("Radmin adresini kopyala", "Copy Radmin address"), delegate { CopyAddress(); }));
            rb.Controls.Add(UI.Btn(L.T("Davet metnini kopyala", "Copy invite text"), delegate { CopyInvite(); }));
            rb.Controls.Add(UI.Btn(L.T("IP'leri yenile", "Refresh IPs"), delegate { RefreshIps(); }));
            cardRad = UI.MakeCard("Radmin VPN", rf, lblRadIp, rb, UI.Txt(RadminGuide(), 880));

            lblDirectInfo = UI.Txt("", 880);
            FlowLayoutPanel db = UI.Row();
            db.Controls.Add(UI.Btn(L.T("Genel IP'mi bul", "Find my public IP"), "primary", delegate { FetchPublicIp(); }));
            db.Controls.Add(UI.Btn(L.T("Modem arayüzünü aç", "Open router page"), delegate { OpenRouter(); }));
            db.Controls.Add(UI.Btn(L.T("Güvenlik duvarına kuralları ekle", "Add firewall rules"), delegate { AddFirewall(); }));
            db.Controls.Add(UI.Btn(L.T("Adresi kopyala", "Copy address"), delegate { CopyAddress(); }));
            db.Controls.Add(UI.Btn(L.T("Davet metnini kopyala", "Copy invite text"), delegate { CopyInvite(); }));
            cardDirect = UI.MakeCard(L.T("Doğrudan bağlantı (port yönlendirme)", "Direct connection (port forwarding)"), lblDirectInfo, db, UI.Txt(DirectGuide(), 880));

            tgCg.CheckedChanged += delegate
            {
                Cfg.CgNat = tgCg.Checked;
                Cfg.Save();
                ApplyConnMode();
                UpdateDash(false);
            };
            ApplyConnMode();

            FlowLayoutPanel scroll = ScrollCol();
            scroll.Controls.Add(cardType);
            scroll.Controls.Add(cardRad);
            scroll.Controls.Add(cardDirect);
            return scroll;
        }

        void ApplyConnMode()
        {
            cardRad.Visible = Cfg.CgNat;
            cardDirect.Visible = !Cfg.CgNat;
        }

        void UpdateConn()
        {
            if (lblRadIp == null) return;
            lblRadIp.Text = L.T("Algılanan Radmin IP: ", "Detected Radmin IP: ") + (radminIp.Length > 0 ? radminIp : L.T("(Radmin açık değil ya da bir ağa bağlı değil)", "(Radmin is not running or not connected)"));
            lblDirectInfo.Text = L.T("Genel (internet) IP'n: ", "Your public IP: ") + (publicIp.Length > 0 ? publicIp : L.T("(henüz bulunmadı)", "(not found yet)"))
                + "\n" + L.T("Sunucu bilgisayarın yerel IP'si: ", "Server PC local IP: ") + (localIp.Length > 0 ? localIp : "-")
                + "\n" + L.T("Modem adresi: ", "Router address: ") + (gatewayIp.Length > 0 ? gatewayIp : "-");
        }

        void OpenUrl(string u)
        {
            try { if (u.StartsWith("https://") || u.StartsWith("http://")) Process.Start(u); } catch { }
        }

        void OpenRouter()
        {
            if (gatewayIp.Length == 0) { UI.Info(L.T("Modem adresi bulunamadı. 'IP'leri yenile'yi dene.", "Router address not found. Try refreshing the IPs.")); return; }
            OpenUrl("http://" + gatewayIp);
        }

        static string FieldValue(Control c)
        {
            Toggle tg = c as Toggle;
            if (tg != null) return tg.Checked ? "true" : "false";
            NumericUpDown nu = c as NumericUpDown;
            if (nu != null) return ((int)nu.Value).ToString();
            return c.Text;
        }

        static void SetFieldValue(Control c, string v)
        {
            Toggle tg = c as Toggle;
            if (tg != null) { tg.Checked = (v != null && v.Trim().ToLowerInvariant() == "true"); return; }
            NumericUpDown nu = c as NumericUpDown;
            if (nu != null)
            {
                int n;
                if (!int.TryParse(v, out n)) n = (int)nu.Minimum;
                if (n < nu.Minimum) n = (int)nu.Minimum;
                if (n > nu.Maximum) n = (int)nu.Maximum;
                nu.Value = n;
                return;
            }
            c.Text = v == null ? "" : v;
        }

        void LoadSimple()
        {
            try
            {
                IniFile ini = IniFile.Load(P.Ini());
                foreach (KeyValuePair<string, Control> kv in sField)
                {
                    string v;
                    bool has = ini.TryGet(kv.Key, out v);
                    SetFieldValue(kv.Value, has ? v : null);
                    sLoaded[kv.Key] = FieldValue(kv.Value);
                }
                lblSimple.Text = L.T("Değişiklikler sunucu kapalıyken kaydedilir ve sunucu bir sonraki açılışta uygulanır.", "Changes are saved while the server is stopped and applied the next time it starts.");
            }
            catch (Exception ex)
            {
                lblSimple.Text = L.T("Ayar dosyası okunamadı: ", "Could not read the settings file: ") + ex.Message + L.T("\nSunucuyu en az bir kez başlat (dosyalar ilk açılışta oluşur) ya da Bakım sayfasında yolları kontrol et.", "\nStart the server at least once (files are created on first start) or check the paths on the Maintenance page.");
            }
        }

        void SaveSimple()
        {
            if (!BeginOp(true)) return;
            try
            {
                string path = P.Ini();
                IniFile ini = IniFile.Load(path);
                int changed = 0;
                foreach (KeyValuePair<string, Control> kv in sField)
                {
                    string now = FieldValue(kv.Value);
                    string was;
                    if (sLoaded.TryGetValue(kv.Key, out was) && was == now) continue;
                    ini.Set(kv.Key, now);
                    changed++;
                }
                if (changed == 0) { Note(L.T("Değişiklik yok.", "No changes.")); return; }
                BackupFile(path);
                ini.Save();
                Note(changed + L.T(" ayar kaydedildi.", " setting(s) saved."));
                LoadSimple();
            }
            catch (Exception ex)
            {
                UI.Warn(L.T("Kaydedilemedi:\n", "Could not save:\n") + ex.Message);
            }
        }

        List<KV> LoadIni()
        {
            string path = P.Ini();
            if (!File.Exists(path))
                throw new Exception(L.T("Ayar dosyası bulunamadı:\n", "Settings file not found:\n") + path + L.T("\n\nSunucuyu en az bir kez başlat (dosyalar ilk açılışta oluşur) ya da 'Bakım' sayfasındaki klasör ve sunucu adını kontrol et.", "\n\nStart the server at least once (files are created on first start) or check the folder and server name on the 'Maintenance' page."));
            IniFile ini = IniFile.Load(path);
            List<KV> list = new List<KV>();
            List<string> comment = new List<string>();
            foreach (string line in ini.Lines)
            {
                string t = line.Trim();
                if (t.StartsWith("#")) { comment.Add(t.TrimStart('#', ' ')); continue; }
                Match m = IniFile.KeyRx.Match(line);
                if (m.Success)
                {
                    KV kv = new KV();
                    kv.Key = m.Groups[1].Value;
                    kv.Value = m.Groups[2].Value;
                    kv.Orig = kv.Value;
                    kv.Desc = string.Join(" ", comment.ToArray());
                    list.Add(kv);
                    comment.Clear();
                }
                else if (t.Length == 0) comment.Clear();
            }
            return list;
        }

        string SaveIni(List<KV> list)
        {
            if (!BeginOp(true)) return null;
            string path = P.Ini();
            IniFile ini = IniFile.Load(path);
            int changed = 0;
            foreach (KV kv in list)
            {
                if (kv.Value != kv.Orig) { ini.Set(kv.Key, kv.Value); changed++; }
            }
            if (changed == 0) return L.T("Değişiklik yok.", "No changes.");
            BackupFile(path);
            ini.Save();
            return changed + L.T(" ayar kaydedildi (servertest.ini).", " setting(s) saved (servertest.ini).");
        }

        static List<SbEntry> ParseSandbox(List<string> lines)
        {
            List<SbEntry> res = new List<SbEntry>();
            List<string> stack = new List<string>();
            List<string> comment = new List<string>();
            Regex open = new Regex(@"^\s*([A-Za-z0-9_]+)\s*=\s*\{\s*(--.*)?$");
            Regex close = new Regex(@"^\s*\}\s*,?\s*(--.*)?$");
            Regex kvr = new Regex(@"^(\s*)([A-Za-z0-9_]+)(\s*=\s*)(.*?)(,?)\s*$");
            for (int i = 0; i < lines.Count; i++)
            {
                string line = lines[i];
                string t = line.Trim();
                if (t.StartsWith("--")) { comment.Add(t.TrimStart('-', ' ')); continue; }
                if (t.Length == 0) { comment.Clear(); continue; }
                if (open.IsMatch(line))
                {
                    stack.Add(open.Match(line).Groups[1].Value);
                    comment.Clear();
                    continue;
                }
                if (close.IsMatch(line))
                {
                    if (stack.Count > 0) stack.RemoveAt(stack.Count - 1);
                    comment.Clear();
                    continue;
                }
                Match mk = kvr.Match(line);
                if (mk.Success)
                {
                    SbEntry e = new SbEntry();
                    string p = "";
                    for (int s = 1; s < stack.Count; s++) p += stack[s] + ".";
                    e.Path = p + mk.Groups[2].Value;
                    e.Line = i;
                    e.Value = mk.Groups[4].Value;
                    e.Desc = string.Join(" ", comment.ToArray());
                    res.Add(e);
                    comment.Clear();
                }
            }
            return res;
        }

        List<KV> LoadSandbox()
        {
            string path = P.Sandbox();
            if (!File.Exists(path))
                throw new Exception(L.T("Dosya bulunamadı:\n", "File not found:\n") + path + L.T("\n\nSunucuyu en az bir kez başlat ya da sunucu adını kontrol et.", "\n\nStart the server at least once or check the server name."));
            IniFile f = IniFile.Load(path);
            List<KV> list = new List<KV>();
            foreach (SbEntry e in ParseSandbox(f.Lines))
            {
                KV kv = new KV();
                kv.Key = e.Path;
                kv.Value = e.Value;
                kv.Orig = e.Value;
                kv.Desc = e.Desc;
                list.Add(kv);
            }
            return list;
        }

        string SaveSandbox(List<KV> list)
        {
            if (!BeginOp(true)) return null;
            string path = P.Sandbox();
            IniFile f = IniFile.Load(path);
            List<SbEntry> entries = ParseSandbox(f.Lines);
            Regex kvr = new Regex(@"^(\s*)([A-Za-z0-9_]+)(\s*=\s*)(.*?)(,?)\s*$");
            int changed = 0;
            foreach (KV kv in list)
            {
                if (kv.Value == kv.Orig) continue;
                foreach (SbEntry e in entries)
                {
                    if (e.Path != kv.Key) continue;
                    Match m = kvr.Match(f.Lines[e.Line]);
                    if (m.Success)
                    {
                        f.Lines[e.Line] = m.Groups[1].Value + m.Groups[2].Value + m.Groups[3].Value + kv.Value + m.Groups[5].Value;
                        changed++;
                    }
                    break;
                }
            }
            if (changed == 0) return L.T("Değişiklik yok.", "No changes.");
            BackupFile(path);
            f.Save();
            return changed + L.T(" oyun kuralı kaydedildi.", " game rule(s) saved.");
        }
    }
}
