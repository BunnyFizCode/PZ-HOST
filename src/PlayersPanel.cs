using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Windows.Forms;

namespace PZHost
{
    class PlayersPanel : UserControl
    {
        ListView lvChars, lvAcc;
        Toggle tgAcc;
        TextBox tbUser;
        ComboBox cbLevel;
        Label lblChars, lblAcc;
        bool loaded;

        public PlayersPanel()
        {
            Dock = DockStyle.Fill;
            Control chars = BuildChars();
            Control acc = BuildAcc();
            Control online = BuildOnline();
            Panel holder = new Panel();
            holder.Dock = DockStyle.Fill;
            chars.Dock = DockStyle.Fill;
            acc.Dock = DockStyle.Fill;
            online.Dock = DockStyle.Fill;
            holder.Controls.Add(chars);
            holder.Controls.Add(acc);
            holder.Controls.Add(online);
            FlowLayoutPanel seg = UI.Segment(new string[] { L.T("Karakterler", "Characters"), L.T("Yetkiler", "Access levels"), L.T("Çevrimiçi", "Online") }, new Control[] { chars, acc, online }, 0);
            Controls.Add(UI.Stack(new Control[] { seg, holder }, 1));
        }

        ListView lvOn;
        Label lblOn;

        Control BuildOnline()
        {
            lvOn = new ListView();
            lvOn.View = View.Details;
            lvOn.Columns.Add(L.T("Çevrimiçi oyuncu", "Online player"), 320);
            Card oc = new Card();
            oc.Padding = new Padding(8);
            lvOn.Dock = DockStyle.Fill;
            oc.Controls.Add(lvOn);
            lblOn = UI.Muted(L.T("Bilgi yok (sunucu kapalı, ayrı pencerede ya da henüz açılmadı).", "No data (server stopped, running in a separate window, or still starting)."), 950);
            FlowLayoutPanel r = UI.Row();
            r.Controls.Add(UI.Btn(L.T("Yenile", "Refresh"), delegate { MainForm.I.PollPlayers(); }));
            return UI.Stack(new Control[] { lblOn, oc, r }, 1);
        }

        public void SetOnline(List<string> names, bool known)
        {
            if (lvOn == null) return;
            lvOn.Items.Clear();
            if (!known)
            {
                lblOn.Text = L.T("Bilgi yok (sunucu kapalı, ayrı pencerede ya da henüz açılmadı).", "No data (server stopped, running in a separate window, or still starting).");
                return;
            }
            foreach (string n in names) lvOn.Items.Add(n);
            lblOn.Text = names.Count + L.T(" oyuncu çevrimiçi.", " player(s) online.");
        }

        public void EnsureLoaded()
        {
            if (!loaded) { loaded = true; }
            LoadChars();
            LoadAcc();
        }

        Control BuildChars()
        {
            lvChars = new ListView();
            lvChars.View = View.Details;
            lvChars.MultiSelect = true;
            lvChars.Columns.Add(L.T("Kullanıcı", "Username"), 170);
            lvChars.Columns.Add(L.T("Karakter", "Character"), 190);
            lvChars.Columns.Add("SteamID", 170);
            lvChars.Columns.Add(L.T("Konum", "Position"), 190);
            lvChars.Columns.Add(L.T("Durum", "State"), 100);
            Card cc = new Card();
            cc.Padding = new Padding(8);
            lvChars.Dock = DockStyle.Fill;
            cc.Controls.Add(lvChars);

            lblChars = UI.Muted("", 950);
            tgAcc = UI.Tog(L.T("Yedeğe hesap bilgilerini (şifre / yetki) de dahil et", "Include account data (password / access) in backups"), true);

            FlowLayoutPanel r1 = UI.Row();
            r1.Controls.Add(UI.Btn(L.T("Seçili karakterleri yedekle", "Back up selected"), "primary", delegate { BackupSelected(); }));
            r1.Controls.Add(UI.Btn(L.T("Hepsini ayrı ayrı yedekle", "Back up all separately"), delegate { BackupAll(); }));
            r1.Controls.Add(UI.Btn(L.T("Yedekten geri yükle...", "Restore from backup..."), "success", delegate { RestoreFile(); }));
            r1.Controls.Add(UI.Btn(L.T("Başka bir dünyadan aktar...", "Import from another world..."), "warn", delegate { ImportFrom(); }));
            FlowLayoutPanel r2 = UI.Row();
            r2.Controls.Add(UI.Btn(L.T("Seçili karakteri sil", "Delete selected"), "danger", delegate { DeleteSelected(); }));
            r2.Controls.Add(UI.Btn(L.T("Yedek klasörünü aç", "Open backup folder"), delegate { OpenDir(); }));
            r2.Controls.Add(UI.Btn(L.T("Yenile", "Refresh"), delegate { LoadChars(); }));

            return UI.Stack(new Control[] { lblChars, cc, tgAcc, r1, r2 }, 1);
        }

        Control BuildAcc()
        {
            lvAcc = new ListView();
            lvAcc.View = View.Details;
            lvAcc.MultiSelect = false;
            lvAcc.Columns.Add(L.T("Kullanıcı", "Username"), 240);
            lvAcc.Columns.Add(L.T("Yetki", "Access level"), 170);
            lvAcc.Columns.Add(L.T("Son bağlantı", "Last connection"), 220);
            lvAcc.SelectedIndexChanged += delegate
            {
                if (lvAcc.SelectedItems.Count > 0) tbUser.Text = (string)lvAcc.SelectedItems[0].Tag;
            };
            Card cc = new Card();
            cc.Padding = new Padding(8);
            lvAcc.Dock = DockStyle.Fill;
            cc.Controls.Add(lvAcc);

            lblAcc = UI.Muted("", 950);

            tbUser = UI.Tb(200);
            cbLevel = new ComboBox();
            cbLevel.DropDownStyle = ComboBoxStyle.DropDownList;
            cbLevel.Items.AddRange(new object[] { "admin", "moderator", "overseer", "gm", "observer" });
            cbLevel.SelectedIndex = 0;
            cbLevel.Margin = new Padding(3, 6, 3, 3);
            FlowLayoutPanel r = UI.Row();
            r.Controls.Add(UI.Lbl(L.T("Kullanıcı adı:", "Username:")));
            r.Controls.Add(tbUser);
            r.Controls.Add(UI.Lbl(L.T("Yetki:", "Level:")));
            r.Controls.Add(cbLevel);
            r.Controls.Add(UI.Btn(L.T("Yetki ver", "Grant"), "success", delegate { Grant(false); }));
            r.Controls.Add(UI.Btn(L.T("Yetkiyi geri al", "Revoke"), "warn", delegate { Grant(true); }));
            r.Controls.Add(UI.Btn(L.T("Yenile", "Refresh"), delegate { LoadAcc(); }));

            Label help = UI.Muted(L.T(
                "admin: tam yetki. moderator: oyuncu atma / banlama. overseer: moderatörün üstü. gm: oyun yöneticisi araçları. observer: izleyici. Hesap, oyuncu sunucuya en az bir kez bağlanmış ya da 'Hesap oluştur' ile eklenmiş olmalıdır. Sunucu kapalıyken çalışır.",
                "admin: full control. moderator: kick / ban. overseer: above moderator. gm: game master tools. observer: spectator. The account must exist (the player joined at least once or was added with 'Create account'). Works while the server is stopped."), 950);

            return UI.Stack(new Control[] { lblAcc, cc, r, help }, 1);
        }

        static string Pos(Dictionary<string, string> r)
        {
            try
            {
                double x = double.Parse(PlayerData.G(r, "x"), CultureInfo.InvariantCulture);
                double y = double.Parse(PlayerData.G(r, "y"), CultureInfo.InvariantCulture);
                return "x: " + (int)x + ", y: " + (int)y;
            }
            catch { return ""; }
        }

        public void LoadChars()
        {
            lvChars.Items.Clear();
            string db = P.PlayersDb();
            if (!File.Exists(db))
            {
                lblChars.Text = L.T("Bu sunucunun karakter veritabanı yok (dünya henüz oluşmamış olabilir): ", "No character database for this server yet (the world may not exist): ") + db;
                return;
            }
            lblChars.Text = L.T("Yükleniyor...", "Loading...");
            System.Threading.ThreadPool.QueueUserWorkItem(delegate(object o)
            {
                List<Dictionary<string, string>> rows = null;
                string err = null;
                try { rows = PlayerData.Chars(db); } catch (Exception ex) { err = ex.Message; }
                try { BeginInvoke(new Action(delegate() { FillChars(rows, err); })); } catch { }
            });
        }

        void FillChars(List<Dictionary<string, string>> rows, string err)
        {
            lvChars.Items.Clear();
            if (err != null)
            {
                lblChars.Text = L.T("Karakterler okunamadı (sunucu açık olabilir): ", "Could not read characters (the server may be running): ") + err;
                return;
            }
            foreach (Dictionary<string, string> r in rows)
            {
                string user = PlayerData.G(r, "username");
                ListViewItem it = new ListViewItem(user);
                it.SubItems.Add(PlayerData.G(r, "name"));
                it.SubItems.Add(PlayerData.G(r, "steamid"));
                it.SubItems.Add(Pos(r));
                it.SubItems.Add(PlayerData.G(r, "isdead") == "1" ? L.T("Ölü", "Dead") : L.T("Hayatta", "Alive"));
                it.Tag = user;
                lvChars.Items.Add(it);
            }
            lblChars.Text = lvChars.Items.Count + L.T(" karakter bulundu. Yedek klasörü: ", " characters found. Backup folder: ") + PlayerData.CharDir();
        }

        public void LoadAcc()
        {
            lvAcc.Items.Clear();
            if (!File.Exists(P.AccountDb()))
            {
                lblAcc.Text = L.T("Bu sunucunun hesap veritabanı yok: ", "No account database for this server: ") + P.AccountDb();
                return;
            }
            lblAcc.Text = L.T("Yükleniyor...", "Loading...");
            System.Threading.ThreadPool.QueueUserWorkItem(delegate(object o)
            {
                List<Dictionary<string, string>> rows = null;
                string err = null;
                try { rows = PlayerData.Accounts(); } catch (Exception ex) { err = ex.Message; }
                try { BeginInvoke(new Action(delegate() { FillAcc(rows, err); })); } catch { }
            });
        }

        void FillAcc(List<Dictionary<string, string>> rows, string err)
        {
            lvAcc.Items.Clear();
            if (err != null)
            {
                lblAcc.Text = L.T("Hesaplar okunamadı (sunucu açık olabilir): ", "Could not read accounts (the server may be running): ") + err;
                return;
            }
            foreach (Dictionary<string, string> r in rows)
            {
                string user = PlayerData.G(r, "username");
                string lvl = PlayerData.G(r, "accesslevel");
                if (lvl.Length == 0 && PlayerData.G(r, "admin") == "1") lvl = "admin";
                if (lvl.Length == 0) lvl = "-";
                ListViewItem it = new ListViewItem(user);
                it.SubItems.Add(lvl);
                it.SubItems.Add(PlayerData.G(r, "lastConnection"));
                it.Tag = user;
                lvAcc.Items.Add(it);
            }
            lblAcc.Text = lvAcc.Items.Count + L.T(" hesap bulundu.", " accounts found.");
        }

        void BackupSelected()
        {
            if (lvChars.SelectedItems.Count == 0) { UI.Info(L.T("Önce listeden karakter seç.", "Select characters from the list first.")); return; }
            if (!MainForm.I.BeginOp(true)) return;
            int n = 0;
            try
            {
                foreach (ListViewItem it in lvChars.SelectedItems) { PlayerData.Backup((string)it.Tag, tgAcc.Checked); n++; }
                MainForm.I.Note(n + L.T(" karakter yedeklendi: ", " character(s) backed up: ") + PlayerData.CharDir());
            }
            catch (Exception ex) { UI.Warn(ex.Message); }
        }

        void BackupAll()
        {
            if (lvChars.Items.Count == 0) { UI.Info(L.T("Yedeklenecek karakter yok.", "There are no characters to back up.")); return; }
            if (!MainForm.I.BeginOp(true)) return;
            int n = 0;
            try
            {
                foreach (ListViewItem it in lvChars.Items) { PlayerData.Backup((string)it.Tag, tgAcc.Checked); n++; }
                MainForm.I.Note(n + L.T(" karakter ayrı ayrı yedeklendi: ", " characters backed up separately: ") + PlayerData.CharDir());
            }
            catch (Exception ex) { UI.Warn(ex.Message); }
        }

        void RestoreFile()
        {
            if (!MainForm.I.BeginOp(true)) return;
            OpenFileDialog d = new OpenFileDialog();
            d.Filter = L.T("Karakter yedeği (*.pzchar)|*.pzchar|Tüm dosyalar|*.*", "Character backup (*.pzchar)|*.pzchar|All files|*.*");
            if (Directory.Exists(PlayerData.CharDir())) d.InitialDirectory = PlayerData.CharDir();
            if (d.ShowDialog() != DialogResult.OK) return;
            if (!UI.Confirm(L.T("Bu yedekteki karakter geri yüklenecek. Aynı kullanıcı adına ait mevcut karakter DEĞİŞTİRİLİR.\n\nDevam edilsin mi?", "The character in this backup will be restored. An existing character with the same username will be REPLACED.\n\nContinue?"))) return;
            try
            {
                PlayerData.Restore(d.FileName);
                MainForm.I.Note(L.T("Karakter geri yüklendi: ", "Character restored: ") + Path.GetFileName(d.FileName));
                LoadChars();
                LoadAcc();
            }
            catch (Exception ex) { UI.Warn(ex.Message); }
        }

        void ImportFrom()
        {
            if (!MainForm.I.BeginOp(true)) return;
            OpenFileDialog d = new OpenFileDialog();
            d.Filter = "players.db|players.db*|" + L.T("Tüm dosyalar", "All files") + "|*.*";
            d.Title = L.T("Başka bir dünyanın players.db dosyasını seç", "Select the players.db of another world");
            if (d.ShowDialog() != DialogResult.OK) return;
            try
            {
                List<Dictionary<string, string>> rows = PlayerData.Chars(d.FileName);
                if (rows.Count == 0) { UI.Info(L.T("Bu dosyada karakter yok.", "There are no characters in this file.")); return; }
                List<string> users;
                bool withAcc;
                if (!ImportForm.Pick(FindForm(), rows, true, out users, out withAcc)) return;
                if (!UI.Confirm(users.Count + L.T(" karakter bu sunucuya aktarılacak. Aynı kullanıcı adına sahip mevcut karakterler DEĞİŞTİRİLİR.\n\nDevam edilsin mi?", " character(s) will be imported into this server. Existing characters with the same username will be REPLACED.\n\nContinue?"))) return;
                PlayerData.Import(d.FileName, users, withAcc);
                MainForm.I.Note(users.Count + L.T(" karakter aktarıldı.", " character(s) imported."));
                LoadChars();
                LoadAcc();
            }
            catch (Exception ex) { UI.Warn(ex.Message); }
        }

        void DeleteSelected()
        {
            if (lvChars.SelectedItems.Count == 0) { UI.Info(L.T("Önce listeden karakter seç.", "Select characters from the list first.")); return; }
            if (!MainForm.I.BeginOp(true)) return;
            if (!UI.Confirm(L.T("Seçili karakter(ler) silinecek. Silmeden önce otomatik yedek alınır.\n\nDevam edilsin mi?", "The selected character(s) will be deleted. A backup is made first.\n\nContinue?"))) return;
            try
            {
                int n = 0;
                foreach (ListViewItem it in lvChars.SelectedItems)
                {
                    string u = (string)it.Tag;
                    PlayerData.Backup(u, true);
                    PlayerData.Delete(u);
                    n++;
                }
                MainForm.I.Note(n + L.T(" karakter silindi (yedekleri alındı).", " character(s) deleted (backups saved)."));
                LoadChars();
            }
            catch (Exception ex) { UI.Warn(ex.Message); }
        }

        void OpenDir()
        {
            try
            {
                Directory.CreateDirectory(PlayerData.CharDir());
                Process.Start("explorer.exe", "\"" + PlayerData.CharDir() + "\"");
            }
            catch { }
        }

        void Grant(bool revoke)
        {
            string u = tbUser.Text.Trim();
            if (u.Length == 0) { UI.Info(L.T("Bir kullanıcı adı yaz ya da listeden seç.", "Type a username or select one from the list.")); return; }
            if (!MainForm.I.BeginOp(true)) return;
            try
            {
                PlayerData.SetLevel(u, revoke ? null : (string)cbLevel.SelectedItem);
                MainForm.I.Note(revoke ? u + L.T(" kullanıcısının yetkisi geri alındı.", ": access level revoked.") : u + L.T(" kullanıcısına yetki verildi: ", ": access level granted: ") + cbLevel.SelectedItem);
                LoadAcc();
            }
            catch (Exception ex) { UI.Warn(ex.Message); }
        }
    }
}
