using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace PZHost
{
    partial class MainForm
    {
        ListView lvWorlds, lvBackups;
        Label lblWorldInfo, lblRam, lblRamSys, lblRamRec;
        Toggle tgBackupBefore, tgNewReset;
        TextBox tbServerDir, tbZomboidDir, tbServerName, tbBackupDir, tbSteam, tbBeta;
        ComboBox cbRam;

        static Label FixedLbl(string t, int w)
        {
            Label l = new Label();
            l.Text = t;
            l.AutoSize = false;
            l.Width = w;
            l.Height = 28;
            l.TextAlign = ContentAlignment.MiddleLeft;
            l.Margin = new Padding(3, 4, 3, 3);
            return l;
        }

        int AddDirToZip(ZipArchive za, string dir, string entryRoot)
        {
            int n = 0;
            foreach (string f in Directory.GetFiles(dir, "*", SearchOption.AllDirectories))
            {
                string rel = f.Substring(dir.Length).TrimStart('\\');
                if (AddFile(za, f, entryRoot + "/" + rel.Replace('\\', '/'))) n++;
            }
            return n;
        }

        bool AddFile(ZipArchive za, string file, string entry)
        {
            try
            {
                using (FileStream src = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    ZipArchiveEntry e = za.CreateEntry(entry, CompressionLevel.Fastest);
                    using (Stream dst = e.Open()) src.CopyTo(dst);
                }
                return true;
            }
            catch (IOException ex)
            {
                AppLog.W("Backup skipped " + file + ": " + ex.Message);
                return false;
            }
        }

        volatile bool schedBusy;
        DateTime lastSched = DateTime.MinValue;

        void SchedTick()
        {
            if (Cfg.BackupEveryMin <= 0 || schedBusy || busy || !Running || startedAt == DateTime.MinValue) return;
            if (lastSched < startedAt) lastSched = startedAt;
            if ((DateTime.Now - lastSched).TotalMinutes < Cfg.BackupEveryMin) return;
            lastSched = DateTime.Now;
            schedBusy = true;
            bool canSave = redirected;
            if (canSave) { try { proc.StandardInput.WriteLine("save"); } catch { } }
            int keep = Cfg.BackupKeep;
            string bdir = Cfg.BackupDir;
            string sname = Cfg.ServerName;
            System.Threading.ThreadPool.QueueUserWorkItem(delegate(object o)
            {
                string msg;
                try
                {
                    if (canSave) System.Threading.Thread.Sleep(4000);
                    long need = 0;
                    foreach (string wd in P.WorldDirs()) need += U.DirSize(wd);
                    try
                    {
                        DriveInfo di = new DriveInfo(Path.GetPathRoot(Path.GetFullPath(bdir)));
                        if (di.AvailableFreeSpace < need + 200L * 1024 * 1024)
                            throw new IOException(L.T("Diskte yeterli boş alan yok, otomatik yedek atlandı.", "Not enough free disk space, automatic backup skipped."));
                    }
                    catch (ArgumentException) { }
                    string z = CreateBackup("auto");
                    msg = z == null ? L.T("Otomatik yedek: yedeklenecek bir şey bulunamadı.", "Automatic backup: nothing to back up.")
                                    : L.T("Otomatik yedek alındı: ", "Automatic backup created: ") + Path.GetFileName(z);
                    PruneAuto(bdir, sname, keep);
                }
                catch (Exception ex)
                {
                    AppLog.W("AutoBackup", ex);
                    msg = L.T("Otomatik yedek başarısız: ", "Automatic backup failed: ") + ex.Message;
                }
                schedBusy = false;
                try { BeginInvoke(new Action(delegate() { Note(msg); })); } catch { }
            });
        }

        static void PruneAuto(string dir, string sname, int keep)
        {
            if (keep < 1 || !Directory.Exists(dir)) return;
            string[] fs = Directory.GetFiles(dir, "auto_" + sname + "_*.zip");
            Array.Sort(fs, delegate(string a, string b) { return File.GetLastWriteTime(b).CompareTo(File.GetLastWriteTime(a)); });
            for (int i = keep; i < fs.Length; i++)
            {
                try { File.Delete(fs[i]); } catch { }
            }
        }

        string CreateBackup(string prefix)
        {
            Directory.CreateDirectory(Cfg.BackupDir);
            string zipPath = Path.Combine(Cfg.BackupDir, prefix + "_" + Cfg.ServerName + "_" + U.Stamp() + ".zip");
            int count = 0;
            using (FileStream fs = new FileStream(zipPath, FileMode.Create))
            using (ZipArchive za = new ZipArchive(fs, ZipArchiveMode.Create))
            {
                foreach (string d in P.WorldDirs()) count += AddDirToZip(za, d, "Saves/Multiplayer/" + Path.GetFileName(d));
                foreach (string f in P.AccountFiles()) { if (AddFile(za, f, "db/" + Path.GetFileName(f))) count++; }
                foreach (string f in P.ServerCfgFiles()) { if (AddFile(za, f, "Server/" + Path.GetFileName(f))) count++; }
            }
            if (count == 0) { File.Delete(zipPath); return null; }
            return zipPath;
        }

        void RestoreBackup(string zip)
        {
            string root = Path.GetFullPath(Cfg.ZomboidDir).TrimEnd('\\') + "\\";
            using (ZipArchive za = ZipFile.OpenRead(zip))
            {
                HashSet<string> wipe = new HashSet<string>();
                bool hasDb = false;
                foreach (ZipArchiveEntry e in za.Entries)
                {
                    string n = e.FullName;
                    if (n.StartsWith("Saves/Multiplayer/"))
                    {
                        string[] p = n.Split('/');
                        if (p.Length > 3) wipe.Add(p[2]);
                    }
                    if (n.StartsWith("db/")) hasDb = true;
                }
                foreach (string d in wipe) U.DeleteDirSafe(Path.Combine(P.WorldRoot(), d));
                if (hasDb) foreach (string f in P.AccountFiles()) U.DeleteFileSafe(f);
                foreach (ZipArchiveEntry e in za.Entries)
                {
                    if (e.FullName.EndsWith("/")) continue;
                    string dest = Path.GetFullPath(Path.Combine(root, e.FullName.Replace('/', '\\')));
                    if (!dest.StartsWith(root, StringComparison.OrdinalIgnoreCase)) continue;
                    Directory.CreateDirectory(Path.GetDirectoryName(dest));
                    e.ExtractToFile(dest, true);
                }
            }
        }

        void BackupNow(string prefix)
        {
            if (!BeginOp(true)) return;
            if (prefix == "yedek") prefix = "backup";
            string pfx = prefix;
            RunBusy(L.T("Yedek alınıyor...", "Creating backup..."), delegate()
            {
                string z = CreateBackup(pfx);
                if (z == null) throw new Exception(L.T("Yedeklenecek bir şey bulunamadı (dünya / hesap / ayar dosyası yok).", "Nothing to back up (no world, account or settings files)."));
                AppendConsole("[PZ-Host] " + L.T("Yedek oluşturuldu: ", "Backup created: ") + z + "\n");
            }, delegate()
            {
                Note(L.T("Yedek alındı.", "Backup created."));
                RefreshBackups();
                UpdateDash(true);
            });
        }

        Control BuildBackupPage()
        {
            lvBackups = new ListView();
            lvBackups.View = View.Details;
            lvBackups.MultiSelect = false;
            lvBackups.Columns.Add(L.T("Yedek dosyası", "Backup file"), 560);
            lvBackups.Columns.Add(L.T("Boyut", "Size"), 100);
            lvBackups.Columns.Add(L.T("Tarih", "Date"), 160);
            Card lc = new Card();
            lc.Padding = new Padding(8);
            lvBackups.Dock = DockStyle.Fill;
            lc.Controls.Add(lvBackups);

            FlowLayoutPanel r = UI.Row();
            r.Controls.Add(UI.Btn(L.T("Şimdi tam yedek al", "Create full backup"), "primary", delegate { BackupNow("backup"); }));
            r.Controls.Add(UI.Btn(L.T("Seçili yedeği geri yükle", "Restore selected"), "warn", delegate { DoRestore(); }));
            r.Controls.Add(UI.Btn(L.T("Seçili yedeği sil", "Delete selected"), "danger", delegate { DeleteBackup(); }));
            r.Controls.Add(UI.Btn(L.T("Yedek klasörünü aç", "Open backup folder"), delegate { OpenFolder(Cfg.BackupDir); }));
            r.Controls.Add(UI.Btn(L.T("Yenile", "Refresh"), delegate { RefreshBackups(); }));
            int[] autoOpts = new int[] { 0, 15, 30, 60, 120, 240 };
            int[] keepOpts = new int[] { 3, 5, 10, 20, 50 };
            ComboBox cbAuto = new ComboBox();
            cbAuto.DropDownStyle = ComboBoxStyle.DropDownList;
            cbAuto.Width = 110;
            cbAuto.Margin = new Padding(3, 6, 3, 3);
            foreach (int am in autoOpts) cbAuto.Items.Add(am == 0 ? L.T("Kapalı", "Off") : am + L.T(" dk", " min"));
            int ai = Array.IndexOf(autoOpts, Cfg.BackupEveryMin);
            cbAuto.SelectedIndex = ai >= 0 ? ai : 0;
            cbAuto.SelectedIndexChanged += delegate { Cfg.BackupEveryMin = autoOpts[cbAuto.SelectedIndex]; Cfg.Save(); };
            ComboBox cbKeep = new ComboBox();
            cbKeep.DropDownStyle = ComboBoxStyle.DropDownList;
            cbKeep.Width = 80;
            cbKeep.Margin = new Padding(3, 6, 3, 3);
            foreach (int km in keepOpts) cbKeep.Items.Add(km.ToString());
            int ki = Array.IndexOf(keepOpts, Cfg.BackupKeep);
            cbKeep.SelectedIndex = ki >= 0 ? ki : 2;
            cbKeep.SelectedIndexChanged += delegate { Cfg.BackupKeep = keepOpts[cbKeep.SelectedIndex]; Cfg.Save(); };
            FlowLayoutPanel ar = UI.Row();
            ar.Controls.Add(UI.Lbl(L.T("Otomatik yedek (sunucu açıkken, bu programdan başlatıldıysa):", "Automatic backup (while running, if started from this program):")));
            ar.Controls.Add(cbAuto);
            ar.Controls.Add(UI.Lbl(L.T("Son şu kadarını tut:", "Keep last:")));
            ar.Controls.Add(cbKeep);
            Label info = UI.Muted(L.T("Yedekler zip dosyasıdır: dünya, hesap veritabanı ve ayar dosyaları. Geri yüklemeden önce mevcut durum otomatik yedeklenir. Tek tek oyuncu yedekleri için 'Oyuncular' sayfasını kullan.", "Backups are zip files with the world, account database and settings files. The current state is backed up automatically before a restore. For per-player backups use the 'Players' page."), 950);
            return UI.Stack(new Control[] { info, lc, r, ar }, 1);
        }

        void RefreshBackups()
        {
            lvBackups.Items.Clear();
            if (!Directory.Exists(Cfg.BackupDir)) return;
            List<FileInfo> files = new List<FileInfo>();
            foreach (string f in Directory.GetFiles(Cfg.BackupDir, "*.zip")) files.Add(new FileInfo(f));
            files.Sort(delegate(FileInfo a, FileInfo b) { return b.LastWriteTime.CompareTo(a.LastWriteTime); });
            foreach (FileInfo fi in files)
            {
                ListViewItem it = new ListViewItem(fi.Name);
                it.SubItems.Add(U.Size(fi.Length));
                it.SubItems.Add(fi.LastWriteTime.ToString("dd.MM.yyyy HH:mm"));
                it.Tag = fi.FullName;
                lvBackups.Items.Add(it);
            }
        }

        void DoRestore()
        {
            if (lvBackups.SelectedItems.Count == 0) { UI.Info(L.T("Önce listeden bir yedek seç.", "Select a backup from the list first.")); return; }
            if (!BeginOp(true)) return;
            string zip = (string)lvBackups.SelectedItems[0].Tag;
            if (!UI.Confirm(L.T("Bu yedek geri yüklenecek:\n", "This backup will be restored:\n") + Path.GetFileName(zip)
                + L.T("\n\nMevcut dünya / hesaplar / ayarlar (yedekte bulunanlar) bu yedekle DEĞİŞTİRİLİR. Önce mevcut durumun otomatik yedeği alınacak.\n\nDevam edilsin mi?", "\n\nThe current world / accounts / settings (whatever is in the backup) will be REPLACED. The current state is backed up first.\n\nContinue?"))) return;
            RunBusy(L.T("Yedek geri yükleniyor...", "Restoring backup..."), delegate()
            {
                CreateBackup("before_restore");
                RestoreBackup(zip);
            }, delegate()
            {
                Note(L.T("Yedek geri yüklendi: ", "Backup restored: ") + Path.GetFileName(zip));
                RefreshBackups();
                RefreshWorlds();
            });
        }

        void DeleteBackup()
        {
            if (lvBackups.SelectedItems.Count == 0) { UI.Info(L.T("Önce listeden bir yedek seç.", "Select a backup from the list first.")); return; }
            string zip = (string)lvBackups.SelectedItems[0].Tag;
            if (!UI.Confirm(L.T("Bu yedek dosyası kalıcı olarak silinecek:\n", "This backup file will be permanently deleted:\n") + Path.GetFileName(zip))) return;
            try { File.Delete(zip); } catch (Exception ex) { UI.Info(L.T("Silinemedi: ", "Could not delete: ") + ex.Message); }
            RefreshBackups();
        }

        Control BuildWorldPage()
        {
            lblWorldInfo = UI.Muted("", 950);

            lvWorlds = new ListView();
            lvWorlds.View = View.Details;
            lvWorlds.MultiSelect = false;
            lvWorlds.Columns.Add(L.T("Dünya klasörü (Saves\\Multiplayer)", "World folder (Saves\\Multiplayer)"), 320);
            lvWorlds.Columns.Add(L.T("Boyut", "Size"), 100);
            lvWorlds.Columns.Add(L.T("Son değişiklik", "Last modified"), 150);
            lvWorlds.Columns.Add(L.T("Not", "Note"), 200);
            Card lc = new Card();
            lc.Padding = new Padding(8);
            lvWorlds.Dock = DockStyle.Fill;
            lc.Controls.Add(lvWorlds);

            FlowLayoutPanel opts = UI.Row();
            tgBackupBefore = UI.Tog(L.T("Sıfırlamadan önce otomatik yedek al (önerilir)", "Back up automatically before resetting (recommended)"), true);
            tgNewReset = UI.Tog(L.T("ResetID'yi yenile (eski karakter önbelleğini geçersiz kılar)", "Renew ResetID (invalidates cached characters)"), true);
            tgBackupBefore.Width = 440;
            opts.Controls.Add(tgBackupBefore);
            opts.Controls.Add(tgNewReset);

            FlowLayoutPanel r1 = UI.Row();
            r1.Controls.Add(UI.Btn(L.T("Dünyayı sıfırla", "Reset world"), "warn", delegate { DoReset(true, false, false); }));
            r1.Controls.Add(UI.Btn(L.T("Sadece karakterleri sıfırla", "Reset characters only"), "warn", delegate { DoReset(false, true, false); }));
            r1.Controls.Add(UI.Btn(L.T("Sadece hesapları sıfırla", "Reset accounts only"), "warn", delegate { DoReset(false, false, true); }));
            r1.Controls.Add(UI.Btn(L.T("TAM SIFIRLA (dünya + hesaplar)", "FULL RESET (world + accounts)"), "danger", delegate { DoReset(true, true, true); }));

            FlowLayoutPanel r2 = UI.Row();
            r2.Controls.Add(UI.Btn(L.T("Şimdi yedek al", "Back up now"), "primary", delegate { BackupNow("backup"); }));
            r2.Controls.Add(UI.Btn(L.T("Seçili klasörü sil", "Delete selected folder"), delegate { DeleteSelectedWorld(); }));
            r2.Controls.Add(UI.Btn(L.T("Seçili klasörü aç", "Open selected folder"), delegate { OpenSelectedWorld(); }));
            r2.Controls.Add(UI.Btn(L.T("Saves klasörünü aç", "Open Saves folder"), delegate { OpenFolder(P.WorldRoot()); }));
            r2.Controls.Add(UI.Btn(L.T("Yenile", "Refresh"), delegate { RefreshWorlds(); }));

            return UI.Stack(new Control[] { lblWorldInfo, lc, opts, r1, r2 }, 1);
        }

        void RefreshWorlds()
        {
            lvWorlds.Items.Clear();
            List<ListViewItem> pend = new List<ListViewItem>();
            string root = P.WorldRoot();
            if (Directory.Exists(root))
            {
                foreach (string d in Directory.GetDirectories(root))
                {
                    string name = Path.GetFileName(d);
                    ListViewItem it = new ListViewItem(name);
                    it.SubItems.Add("...");
                    it.SubItems.Add(Directory.GetLastWriteTime(d).ToString("dd.MM.yyyy HH:mm"));
                    bool rel = (name == Cfg.ServerName || name == Cfg.ServerName + "_player");
                    it.SubItems.Add(rel ? L.T("Bu sunucuya ait", "Belongs to this server") : "");
                    it.Tag = d;
                    lvWorlds.Items.Add(it);
                    pend.Add(it);
                }
            }
            SizeWorlds(pend);
            lblWorldInfo.Text = L.T("Aktif sunucu: ", "Active server: ") + Cfg.ServerName
                + L.T("   |   Hesap veritabanı: ", "   |   Account database: ") + (P.AccountFiles().Count > 0 ? L.T("var", "yes") : L.T("yok", "no"))
                + L.T("   |   Karakter veritabanı: ", "   |   Character database: ") + (P.PlayerDbFiles().Count > 0 ? L.T("var", "yes") : L.T("yok", "no"))
                + L.T("\nSıfırlama sunucu KAPALIYKEN yapılır. Sunucu ayarların ve mod listen değişmez. Silinecekler onay penceresinde tek tek gösterilir.", "\nResetting is done while the server is STOPPED. Your server settings and mod list are not touched. Everything to be deleted is listed in the confirmation.");
        }

        void SizeWorlds(List<ListViewItem> items)
        {
            if (items.Count == 0) return;
            System.Threading.ThreadPool.QueueUserWorkItem(delegate(object o)
            {
                foreach (ListViewItem it in items)
                {
                    ListViewItem item = it;
                    string sz = U.Size(U.DirSize((string)item.Tag));
                    try { BeginInvoke(new Action(delegate() { if (item.ListView != null) item.SubItems[1].Text = sz; })); } catch { }
                }
            });
        }

        void DoReset(bool world, bool players, bool accounts)
        {
            if (!BeginOp(true)) return;
            List<string> dirs = new List<string>();
            List<string> files = new List<string>();
            if (world) dirs.AddRange(P.WorldDirs());
            else if (players) files.AddRange(P.PlayerDbFiles());
            if (accounts) files.AddRange(P.AccountFiles());
            if (dirs.Count == 0 && files.Count == 0)
            {
                UI.Info(L.T("Silinecek bir şey bulunamadı (dünya / karakter / hesap dosyaları zaten yok).", "Nothing to delete (world / character / account files do not exist)."));
                return;
            }
            StringBuilder sb = new StringBuilder();
            sb.AppendLine(L.T("Şunlar KALICI olarak silinecek:", "These will be PERMANENTLY deleted:"));
            foreach (string d in dirs) sb.AppendLine("  " + L.T("Klasör: ", "Folder: ") + d);
            foreach (string f in files) sb.AppendLine("  " + L.T("Dosya: ", "File: ") + f);
            sb.AppendLine();
            sb.AppendLine(L.T("Sunucu ayarların ve mod listen DEĞİŞMEZ.", "Your server settings and mod list are NOT changed."));
            sb.AppendLine(tgBackupBefore.Checked ? L.T("Silmeden önce yedek alınacak.", "A backup is made first.") : L.T("DİKKAT: Yedek alınmayacak!", "WARNING: no backup will be made!"));
            sb.AppendLine();
            sb.Append(L.T("Devam edilsin mi?", "Continue?"));
            if (!UI.Confirm(sb.ToString())) return;

            bool backup = tgBackupBefore.Checked;
            bool newReset = tgNewReset.Checked && (world || players);
            RunBusy(L.T("Sıfırlanıyor...", "Resetting..."), delegate()
            {
                if (backup) CreateBackup("before_reset");
                foreach (string d in dirs) U.DeleteDirSafe(d);
                foreach (string f in files) U.DeleteFileSafe(f);
                if (newReset) SetNewResetId();
            }, delegate()
            {
                Note(L.T("Sıfırlama tamamlandı.", "Reset completed.") + (newReset ? L.T(" ResetID yenilendi.", " ResetID renewed.") : ""));
                RefreshWorlds();
                RefreshBackups();
                UpdateDash(true);
            });
        }

        void SetNewResetId()
        {
            string path = P.Ini();
            if (!File.Exists(path)) return;
            IniFile ini = IniFile.Load(path);
            Random r = new Random();
            ini.Set("ResetID", r.Next(100000000, 999999999).ToString());
            BackupFile(path);
            ini.Save();
        }

        void DeleteSelectedWorld()
        {
            if (lvWorlds.SelectedItems.Count == 0) { UI.Info(L.T("Önce listeden bir dünya klasörü seç.", "Select a world folder from the list first.")); return; }
            if (!BeginOp(true)) return;
            string d = (string)lvWorlds.SelectedItems[0].Tag;
            if (!UI.Confirm(L.T("Bu klasör ve içindeki her şey KALICI olarak silinecek:\n", "This folder and everything in it will be PERMANENTLY deleted:\n") + d
                + "\n\n" + (tgBackupBefore.Checked ? L.T("Silmeden önce (aktif sunucu için) yedek alınacak.", "A backup (for the active server) is made first.") : L.T("Yedek alınmayacak!", "No backup will be made!"))
                + L.T("\n\nDevam edilsin mi?", "\n\nContinue?"))) return;
            bool backup = tgBackupBefore.Checked;
            RunBusy(L.T("Klasör siliniyor...", "Deleting folder..."), delegate()
            {
                if (backup) CreateBackup("before_delete");
                U.DeleteDirSafe(d);
            }, delegate()
            {
                Note(L.T("Klasör silindi: ", "Folder deleted: ") + d);
                RefreshWorlds();
                RefreshBackups();
            });
        }

        void OpenSelectedWorld()
        {
            if (lvWorlds.SelectedItems.Count == 0) { UI.Info(L.T("Önce listeden bir dünya klasörü seç.", "Select a world folder from the list first.")); return; }
            OpenFolder((string)lvWorlds.SelectedItems[0].Tag);
        }

        Control PathRow(string label, TextBox tb, int mode)
        {
            FlowLayoutPanel r = UI.Row();
            r.Controls.Add(FixedLbl(label, 220));
            r.Controls.Add(tb);
            r.Controls.Add(UI.Btn(L.T("Gözat...", "Browse..."), delegate
            {
                if (mode == 1)
                {
                    FolderBrowserDialog d = new FolderBrowserDialog();
                    if (Directory.Exists(tb.Text)) d.SelectedPath = tb.Text;
                    if (d.ShowDialog() == DialogResult.OK) tb.Text = d.SelectedPath;
                }
                else
                {
                    OpenFileDialog d2 = new OpenFileDialog();
                    d2.Filter = L.T("Program (*.exe)|*.exe|Tüm dosyalar|*.*", "Program (*.exe)|*.exe|All files|*.*");
                    if (d2.ShowDialog() == DialogResult.OK) tb.Text = d2.FileName;
                }
            }));
            return r;
        }

        Control BuildMaintPage()
        {
            FlowLayoutPanel page = ScrollCol();

            tbServerDir = UI.Tb(500);
            tbZomboidDir = UI.Tb(500);
            tbServerName = UI.Tb(200);
            tbBackupDir = UI.Tb(500);
            tbSteam = UI.Tb(500);
            tbBeta = UI.Tb(160);

            FlowLayoutPanel rn = UI.Row();
            rn.Controls.Add(FixedLbl(L.T("Sunucu adı:", "Server name:"), 220));
            rn.Controls.Add(tbServerName);
            rn.Controls.Add(FixedLbl(L.T("Beta dalı (boş = normal):", "Beta branch (empty = stable):"), 190));
            rn.Controls.Add(tbBeta);
            FlowLayoutPanel rb = UI.Row();
            rb.Controls.Add(UI.Btn(L.T("Kaydet", "Save"), "primary", delegate { ApplyCfgFromBoxes(); }));
            rb.Controls.Add(UI.Btn(L.T("Otomatik algıla", "Auto-detect"), delegate { AutoDetect(false); }));
            page.Controls.Add(UI.MakeCard(L.T("Yollar ve adlar", "Paths and names"),
                PathRow(L.T("Sunucu klasörü:", "Server folder:"), tbServerDir, 1),
                PathRow(L.T("Zomboid veri klasörü:", "Zomboid data folder:"), tbZomboidDir, 1),
                PathRow(L.T("Yedek klasörü:", "Backup folder:"), tbBackupDir, 1),
                PathRow("SteamCMD (steamcmd.exe):", tbSteam, 2),
                rn, rb));

            lblRam = UI.Txt("", 880);
            lblRamSys = UI.Muted("", 880);
            lblRamRec = UI.Txt("", 880);
            cbRam = new ComboBox();
            cbRam.DropDownStyle = ComboBoxStyle.DropDownList;
            for (int g = 1; g <= 16; g++) cbRam.Items.Add(g + " GB");
            cbRam.SelectedIndex = 3;
            cbRam.Width = 100;
            cbRam.Margin = new Padding(3, 6, 3, 3);
            FlowLayoutPanel rram = UI.Row();
            rram.Controls.Add(UI.Lbl(L.T("Sunucuya verilecek RAM:", "RAM for the server:")));
            rram.Controls.Add(cbRam);
            rram.Controls.Add(UI.Btn(L.T("Önerileni seç", "Select recommended"), delegate { cbRam.SelectedIndex = Recommend() - 1; }));
            rram.Controls.Add(UI.Btn(L.T("Uygula", "Apply"), "primary", delegate { ApplyRam(cbRam.SelectedIndex + 1); }));
            Label ramHelp = UI.Muted(L.T(
                "Bu değer Java'nın kullanabileceği en yüksek bellektir (-Xmx). Çok az RAM takılma ve çökmeye, gereğinden çok RAM ise Windows'un yavaşlamasına yol açar. Toplam RAM'in en fazla %75'ini ver, Windows'a en az 2 GB bırak. Öneri; oyuncu sayısı ve mod sayısına göre hesaplanır. Sunucu kapalıyken uygulanır.",
                "This is the maximum memory Java may use (-Xmx). Too little causes lag and crashes; too much can slow Windows down. Give at most 75% of your total RAM and leave at least 2 GB for Windows. The recommendation is based on player and mod counts. Applied while the server is stopped."), 880);
            page.Controls.Add(UI.MakeCard(L.T("Bellek (RAM)", "Memory (RAM)"), lblRam, lblRamSys, lblRamRec, rram, ramHelp));

            FlowLayoutPanel rnet = UI.Row();
            rnet.Controls.Add(UI.Btn(L.T("Güvenlik duvarına sunucu kurallarını ekle", "Add server firewall rules"), delegate { AddFirewall(); }));
            rnet.Controls.Add(UI.Btn(L.T("Sunucuyu güncelle / doğrula (SteamCMD)", "Update / verify server (SteamCMD)"), delegate { UpdateServer(); }));
            page.Controls.Add(UI.MakeCard(L.T("Ağ ve güncelleme", "Network and updates"), rnet));

            FlowLayoutPanel rc = UI.Row();
            rc.Controls.Add(UI.Btn(L.T("Log dosyalarını temizle", "Clear log files"), delegate { CleanFolder(Path.Combine(Cfg.ZomboidDir, "Logs"), L.T("Log dosyaları", "Log files")); }));
            rc.Controls.Add(UI.Btn(L.T("Oyunun kendi yedeklerini temizle", "Clear the game's own backups"), delegate { CleanFolder(Path.Combine(Cfg.ZomboidDir, "backups"), L.T("Oyunun yedekleri", "Game backups")); }));
            rc.Controls.Add(UI.Btn(L.T("Workshop mod önbelleğini temizle", "Clear Workshop mod cache"), delegate { CleanWorkshop(); }));
            page.Controls.Add(UI.MakeCard(L.T("Temizlik", "Cleanup"), rc));

            FlowLayoutPanel ro = UI.Row();
            ro.Controls.Add(UI.Btn(L.T("Sunucu klasörü", "Server folder"), delegate { OpenFolder(Cfg.ServerDir); }));
            ro.Controls.Add(UI.Btn(L.T("Zomboid klasörü", "Zomboid folder"), delegate { OpenFolder(Cfg.ZomboidDir); }));
            ro.Controls.Add(UI.Btn(L.T("Ayar klasörü", "Settings folder"), delegate { OpenFolder(Path.Combine(Cfg.ZomboidDir, "Server")); }));
            ro.Controls.Add(UI.Btn(L.T("Uygulama günlüğü", "App log"), delegate { OpenFolder(Cfg.AppDir); }));
            ro.Controls.Add(UI.Btn(L.T("Loglar", "Logs"), delegate { OpenFolder(Path.Combine(Cfg.ZomboidDir, "Logs")); }));
            ro.Controls.Add(UI.Btn(L.T("Uygulama verileri", "App data"), delegate { OpenFolder(Cfg.AppDir); }));
            page.Controls.Add(UI.MakeCard(L.T("Klasörleri aç", "Open folders"), ro));

            LoadCfgToBoxes();
            return page;
        }

        void LoadCfgToBoxes()
        {
            tbServerDir.Text = Cfg.ServerDir;
            tbZomboidDir.Text = Cfg.ZomboidDir;
            tbBackupDir.Text = Cfg.BackupDir;
            tbSteam.Text = Cfg.SteamCmd;
            tbServerName.Text = Cfg.ServerName;
            tbBeta.Text = Cfg.Beta;
        }

        void ApplyCfgFromBoxes()
        {
            if (!BeginOp(false)) return;
            Cfg.ServerDir = tbServerDir.Text.Trim();
            Cfg.ZomboidDir = tbZomboidDir.Text.Trim();
            Cfg.BackupDir = tbBackupDir.Text.Trim();
            Cfg.SteamCmd = tbSteam.Text.Trim();
            string sn = tbServerName.Text.Trim(), bt = tbBeta.Text.Trim();
            if (Cfg.SafeToken(sn)) Cfg.ServerName = sn;
            else UI.Warn(L.T("Sunucu adı yalnızca harf, rakam, _ - . içerebilir; eski değer korundu.", "Server name may only contain letters, digits, _ - . ; the previous value was kept."));
            if (bt.Length == 0 || Cfg.SafeToken(bt)) Cfg.Beta = bt;
            else UI.Warn(L.T("Beta dalı adı geçersiz; eski değer korundu.", "Invalid beta branch name; the previous value was kept."));
            Cfg.Save();
            if (iniEd != null) iniEd.Reload();
            if (sbEd != null) sbEd.Reload();
            if (wp != null) wp.Reload();
            UpdateDash(true);
            Note(L.T("Ayarlar kaydedildi.", "Settings saved."));
        }

        void AutoDetect(bool quiet)
        {
            string[] cands = new string[] {
                @"C:\pzserver", @"D:\pzserver", @"C:\PZServer", @"C:\steamcmd\pzserver",
                @"C:\steamcmd\steamapps\common\Project Zomboid Dedicated Server"
            };
            foreach (string c in cands)
            {
                if (File.Exists(Path.Combine(c, "StartServer64.bat"))) { Cfg.ServerDir = c; break; }
            }
            string sd = Path.Combine(Cfg.ZomboidDir, "Server");
            if (Directory.Exists(sd))
            {
                List<string> names = new List<string>();
                foreach (string f in Directory.GetFiles(sd, "*.ini")) names.Add(Path.GetFileNameWithoutExtension(f));
                if (names.Count > 0 && !names.Contains(Cfg.ServerName) && Cfg.SafeToken(names[0])) Cfg.ServerName = names[0];
            }
            foreach (string s in new string[] { @"C:\steamcmd\steamcmd.exe", @"D:\steamcmd\steamcmd.exe" })
            {
                if (File.Exists(s)) { Cfg.SteamCmd = s; break; }
            }
            if (quiet) return;
            Cfg.Save();
            LoadCfgToBoxes();
            UI.Info(L.T("Algılama bitti. Yollar kutulara yazıldı; doğru olduklarından emin ol.", "Detection finished. Paths were filled in; make sure they are correct."));
        }

        string[] RamFiles()
        {
            return new string[] { Path.Combine(Cfg.ServerDir, "StartServer64.bat"), Path.Combine(Cfg.ServerDir, "ProjectZomboid64.json") };
        }

        int Recommend()
        {
            int players = 8;
            int mods = Workshop.ReadIds().Count;
            try
            {
                IniFile ini = IniFile.Load(P.Ini());
                string v;
                int p;
                if (ini.TryGet("MaxPlayers", out v) && int.TryParse(v, out p) && p > 0) players = p;
            }
            catch { }
            int g = (int)Math.Ceiling(2 + players * 0.25 + mods * 0.08);
            double sys = Native.TotalRamGb();
            if (sys > 0)
            {
                int cap = (int)Math.Floor(sys * 0.75);
                if (cap < 1) cap = 1;
                if (g > cap) g = cap;
            }
            if (g < 1) g = 1;
            if (g > 16) g = 16;
            return g;
        }

        void ReadRam()
        {
            string res = "";
            int cur = 0;
            foreach (string f in RamFiles())
            {
                if (!File.Exists(f)) continue;
                try
                {
                    Match m = Regex.Match(File.ReadAllText(f, Encoding.Default), @"-Xmx(\d+)([gGmM])");
                    if (!m.Success) continue;
                    res += Path.GetFileName(f) + ": -Xmx" + m.Groups[1].Value + m.Groups[2].Value + "     ";
                    if (cur == 0 && char.ToLower(m.Groups[2].Value[0]) == 'g') cur = int.Parse(m.Groups[1].Value);
                }
                catch { }
            }
            lblRam.Text = L.T("Şu anki değer: ", "Current value: ") + (res.Length > 0 ? res : L.T("bulunamadı (sunucu klasörünü kontrol et)", "not found (check the server folder)"));
            double sys = Native.TotalRamGb();
            lblRamSys.Text = L.T("Bilgisayarındaki toplam RAM: ", "Total RAM in this computer: ") + (sys > 0 ? sys.ToString("0.#") + " GB" : "?");
            int rec = Recommend();
            lblRamRec.Text = L.T("Önerilen: ", "Recommended: ") + rec + " GB";
            if (cur >= 1 && cur <= 16) cbRam.SelectedIndex = cur - 1;
        }

        void ApplyRam(int gb)
        {
            if (!BeginOp(true)) return;
            double sys = Native.TotalRamGb();
            if (sys > 0 && gb > sys * 0.75 && !UI.Confirm(L.T("Seçtiğin değer toplam RAM'in %75'ini aşıyor ve Windows'u yavaşlatabilir. Yine de uygulansın mı?", "The selected value exceeds 75% of your total RAM and may slow Windows down. Apply anyway?"))) return;
            string val = gb + "g";
            int changed = 0;
            foreach (string f in RamFiles())
            {
                if (!File.Exists(f)) continue;
                try
                {
                    Encoding enc = f.EndsWith(".json", StringComparison.OrdinalIgnoreCase) ? (Encoding)new UTF8Encoding(false) : Encoding.Default;
                    string text = File.ReadAllText(f, enc);
                    if (!Regex.IsMatch(text, @"-Xmx\d+[gGmM]")) continue;
                    BackupFile(f);
                    text = Regex.Replace(text, @"-Xmx\d+[gGmM]", "-Xmx" + val);
                    text = Regex.Replace(text, @"-Xms\d+[gGmM]", "-Xms" + val);
                    File.WriteAllText(f, text, enc);
                    changed++;
                }
                catch (Exception ex) { UI.Warn(L.T("Yazılamadı: ", "Could not write: ") + f + "\n" + ex.Message); }
            }
            ReadRam();
            Note(changed > 0 ? L.T("RAM değeri güncellendi: ", "RAM updated: ") + gb + " GB (" + changed + L.T(" dosya).", " file(s)).") : L.T("-Xmx içeren bir dosya bulunamadı.", "No file containing -Xmx was found."));
        }

        void AddFirewall()
        {
            string cmd = "/c netsh advfirewall firewall delete rule name=\"PZ-Host UDP\" & "
                + "netsh advfirewall firewall delete rule name=\"PZ-Host TCP\" & "
                + "netsh advfirewall firewall add rule name=\"PZ-Host UDP\" dir=in action=allow protocol=UDP localport=16261-16300,8766-8767 & "
                + "netsh advfirewall firewall add rule name=\"PZ-Host TCP\" dir=in action=allow protocol=TCP localport=16261-16300 & "
                + "echo. & echo OK & pause";
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo("cmd.exe", cmd);
                psi.Verb = "runas";
                psi.UseShellExecute = true;
                Process.Start(psi);
                Note(L.T("Güvenlik duvarı komutu yönetici olarak çalıştırıldı.", "Firewall command was run as administrator."));
            }
            catch (Exception ex) { UI.Warn(L.T("Yönetici izni verilmedi ya da komut çalışmadı: ", "Administrator permission was denied or the command failed: ") + ex.Message); }
        }

        void UpdateServer()
        {
            if (!BeginOp(true)) return;
            if (!File.Exists(Cfg.SteamCmd))
            {
                UI.Info(L.T("steamcmd.exe bulunamadı:\n", "steamcmd.exe not found:\n") + Cfg.SteamCmd + L.T("\n\n'Bakım' sayfasında SteamCMD yolunu ayarla.", "\n\nSet the SteamCMD path on the 'Maintenance' page."));
                return;
            }
            string args = "+force_install_dir \"" + Cfg.ServerDir + "\" +login anonymous +app_update 380870"
                + (Cfg.Beta.Length > 0 ? " -beta " + Cfg.Beta : "") + " validate +quit";
            if (!UI.Confirm(L.T("SteamCMD ile sunucu dosyaları güncellenecek / doğrulanacak.\nKomut: steamcmd ", "Server files will be updated / verified with SteamCMD.\nCommand: steamcmd ") + args + L.T("\n\nDevam edilsin mi?", "\n\nContinue?"))) return;
            ShowConsole();
            RunBusy(L.T("Sunucu güncelleniyor (SteamCMD)...", "Updating server (SteamCMD)..."), delegate() { RunStreaming(Cfg.SteamCmd, args); },
                delegate() { Note(L.T("SteamCMD işlemi bitti. Konsol çıktısını kontrol et.", "SteamCMD finished. Check the console output.")); });
        }

        void CleanFolder(string dir, string label)
        {
            if (!BeginOp(true)) return;
            if (!Directory.Exists(dir)) { UI.Info(label + L.T(" klasörü bulunamadı:\n", " folder not found:\n") + dir); return; }
            long size = U.DirSize(dir);
            if (!UI.Confirm(L.T("Bu klasörün İÇİNDEKİ her şey silinecek:\n", "EVERYTHING inside this folder will be deleted:\n") + dir + L.T("\nBoyut: ", "\nSize: ") + U.Size(size) + L.T("\n\nDevam edilsin mi?", "\n\nContinue?"))) return;
            RunBusy(label + L.T(" temizleniyor...", " being cleared..."), delegate() { U.EmptyDir(dir); }, delegate() { Note(label + L.T(" temizlendi.", " cleared.")); });
        }

        void CleanWorkshop()
        {
            if (!BeginOp(true)) return;
            string dir = Path.Combine(Cfg.ServerDir, "steamapps\\workshop\\content\\108600");
            string acf = Path.Combine(Cfg.ServerDir, "steamapps\\workshop\\appworkshop_108600.acf");
            if (!Directory.Exists(dir) && !File.Exists(acf)) { UI.Info(L.T("Workshop önbelleği bulunamadı:\n", "Workshop cache not found:\n") + dir); return; }
            long size = Directory.Exists(dir) ? U.DirSize(dir) : 0;
            if (!UI.Confirm(L.T("İndirilmiş Workshop modları silinecek (sunucu bir sonraki açılışta hepsini yeniden indirir):\n", "Downloaded Workshop mods will be deleted (the server re-downloads them on next start):\n") + dir
                + L.T("\nBoyut: ", "\nSize: ") + U.Size(size) + L.T("\n\nDevam edilsin mi?", "\n\nContinue?"))) return;
            RunBusy(L.T("Workshop önbelleği temizleniyor...", "Clearing Workshop cache..."), delegate()
            {
                if (Directory.Exists(dir)) U.EmptyDir(dir);
                U.DeleteFileSafe(acf);
            }, delegate() { Note(L.T("Workshop önbelleği temizlendi.", "Workshop cache cleared.")); });
        }

        Control BuildLangPage()
        {
            Button tr = UI.Btn("Türkçe", L.En ? "ghost" : "primary", delegate { SetLang(false); });
            Button en = UI.Btn("English", L.En ? "primary" : "ghost", delegate { SetLang(true); });
            foreach (Button b in new Button[] { tr, en })
            {
                b.AutoSize = false;
                b.Size = new Size(220, 64);
                b.Font = Theme.H2;
                b.Margin = new Padding(3, 3, 12, 3);
            }
            FlowLayoutPanel row = UI.Row();
            row.Controls.Add(tr);
            row.Controls.Add(en);
            Card cl = UI.MakeCard(L.T("Dil seçimi", "Language"),
                UI.Muted(L.T("Dili değiştirince uygulama otomatik olarak yeniden başlatılır.", "The application restarts automatically when you change the language."), 700), row);

            PictureBox pb = new PictureBox();
            pb.Size = new Size(96, 96);
            pb.SizeMode = PictureBoxSizeMode.Zoom;
            pb.Image = Res.Logo();
            pb.Margin = new Padding(3, 3, 16, 3);
            Label name = new Label();
            name.Text = App.Name;
            name.Font = Theme.H2;
            name.AutoSize = true;
            Label ver = UI.Muted(L.T("Sürüm ", "Version ") + App.Version, 600);
            Label by = new Label();
            by.Text = "Made by " + App.Author;
            by.ForeColor = Theme.Accent;
            by.Font = Theme.H2;
            by.AutoSize = true;
            Label desc = UI.Muted(L.T("Project Zomboid dedicated sunucuları için kolay yönetim paneli: tek tıkla başlatma, Steam Workshop'tan mod ekleme, mod güncelleme, oyuncu yedekleri, yetkiler ve daha fazlası.", "An easy management panel for Project Zomboid dedicated servers: one-click start, Steam Workshop mods, mod updates, per-player backups, access levels and more."), 700);
            FlowLayoutPanel txt = UI.Col();
            txt.Controls.Add(name);
            txt.Controls.Add(ver);
            txt.Controls.Add(by);
            txt.Controls.Add(desc);
            FlowLayoutPanel abt = UI.Row();
            abt.WrapContents = false;
            abt.Controls.Add(pb);
            abt.Controls.Add(txt);
            Card ca = UI.MakeCard(L.T("Hakkında", "About"), abt);

            FlowLayoutPanel scroll = ScrollCol();
            scroll.Controls.Add(cl);
            scroll.Controls.Add(ca);
            return scroll;
        }

        void SetLang(bool en)
        {
            if (L.En == en) return;
            if (Running || busy)
            {
                UI.Warn(L.T("Sunucu çalışırken ya da bir işlem sürerken dil değiştirilemez.", "The language cannot be changed while the server is running or an operation is in progress."));
                return;
            }
            if (!UI.Confirm(L.T("Dil değiştirilecek ve uygulama yeniden başlatılacak. Devam edilsin mi?", "The language will change and the application will restart. Continue?"))) return;
            L.En = en;
            Cfg.Save();
            try { Process.Start(Application.ExecutablePath, "--restarted"); } catch { }
            Close();
        }
    }
}
