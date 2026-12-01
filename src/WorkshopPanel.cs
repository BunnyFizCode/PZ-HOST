using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;

namespace PZHost
{
    class WorkshopPanel : UserControl
    {
        List<string> mods = new List<string>();
        List<string> works = new List<string>();
        Dictionary<string, WsInfo> cache = new Dictionary<string, WsInfo>();
        Dictionary<string, List<string>> modMap = new Dictionary<string, List<string>>();
        Queue<string> queue = new Queue<string>();
        bool flowRunning, loaded, dirty, dialogOpen;
        string lastClip = "";
        int searchPage = 1;

        ListView lvItems;
        TextBox tbLink, tbSearch, tbFilter;
        ComboBox cbBuild;
        Toggle tgClip;
        FlowLayoutPanel results;
        Label lblInfo, lblSearch, lblDirty;
        System.Windows.Forms.Timer clipTimer;

        public WorkshopPanel()
        {
            Dock = DockStyle.Fill;
            LoadMap();

            Card top = new Card();
            top.AutoSize = true;
            top.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            top.Dock = DockStyle.Fill;
            FlowLayoutPanel tr = UI.Row();
            tr.Controls.Add(UI.Lbl(L.T("Workshop linki veya ID:", "Workshop link or ID:")));
            tbLink = UI.Tb(380);
            tbLink.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; StartAdd(tbLink.Text); tbLink.Text = ""; }
            };
            tr.Controls.Add(tbLink);
            tr.Controls.Add(UI.Btn(L.T("Modu ekle", "Add mod"), "primary", delegate { StartAdd(tbLink.Text); tbLink.Text = ""; }));
            tr.Controls.Add(UI.Btn(L.T("Steam Workshop'u aç", "Open Steam Workshop"), delegate { OpenUrl("https://steamcommunity.com/app/108600/workshop/"); }));
            tgClip = UI.Tog(L.T("Kopyalanan Workshop linkini otomatik yakala", "Auto-detect copied Workshop links"), false);
            tgClip.CheckedChanged += delegate { lastClip = ReadClip(); };
            tr.Controls.Add(tgClip);
            top.Controls.Add(tr);

            Card left = new Card();
            left.Dock = DockStyle.Fill;
            Label lh = UI.Head(L.T("Steam Workshop'ta ara", "Search the Steam Workshop"));
            FlowLayoutPanel sr = UI.Row();
            tbSearch = UI.Tb(200);
            tbSearch.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; DoSearch(1); }
            };
            cbBuild = new ComboBox();
            cbBuild.DropDownStyle = ComboBoxStyle.DropDownList;
            cbBuild.Items.AddRange(new object[] { L.T("Tüm sürümler", "All versions"), "Build 41", "Build 42" });
            cbBuild.SelectedIndex = 0;
            cbBuild.Margin = new Padding(3, 6, 3, 3);
            cbBuild.Width = 120;
            sr.Controls.Add(tbSearch);
            sr.Controls.Add(cbBuild);
            sr.Controls.Add(UI.Btn(L.T("Ara", "Search"), "primary", delegate { DoSearch(1); }));
            sr.Controls.Add(UI.Btn(L.T("Popüler", "Popular"), delegate { tbSearch.Text = ""; DoSearch(1); }));
            sr.Controls.Add(UI.Btn("<", delegate { if (searchPage > 1) DoSearch(searchPage - 1); }));
            sr.Controls.Add(UI.Btn(">", delegate { DoSearch(searchPage + 1); }));
            lblSearch = UI.Muted(L.T("Bir şey yaz ve 'Ara'ya bas ya da 'Popüler'e bas.", "Type something and press 'Search', or press 'Popular'."), 520);
            results = new FlowLayoutPanel();
            results.AutoScroll = true;
            results.Dock = DockStyle.Fill;
            results.WrapContents = true;
            left.Controls.Add(UI.Stack(new Control[] { lh, sr, lblSearch, results }, 3));

            Card right = new Card();
            right.Dock = DockStyle.Fill;
            Label rh = UI.Head(L.T("Sunucudaki modlar", "Mods on the server"));
            FlowLayoutPanel fr = UI.Row();
            fr.Controls.Add(UI.Lbl(L.T("Ara:", "Search:")));
            tbFilter = UI.Tb(300);
            tbFilter.TextChanged += delegate { RefreshFriendly(); };
            fr.Controls.Add(tbFilter);
            lvItems = new ListView();
            lvItems.View = View.Details;
            lvItems.FullRowSelect = true;
            lvItems.MultiSelect = true;
            lvItems.Columns.Add(L.T("Mod", "Mod"), 200);
            lvItems.Columns.Add("Workshop ID", 100);
            lvItems.Columns.Add("Mod ID", 140);
            lvItems.Columns.Add(L.T("Güncelleme", "Updated"), 90);
            lblInfo = UI.Muted("", 560);
            lblDirty = UI.Txt(L.T("Kaydedilmemiş değişiklik var (sunucu açıkken dosyaya yazılamaz).", "There are unsaved changes (cannot write while the server is running)."), 560);
            lblDirty.ForeColor = Theme.Orange;
            lblDirty.Visible = false;
            FlowLayoutPanel rb = UI.Row();
            rb.Controls.Add(UI.Btn(L.T("Seçiliyi sil", "Remove selected"), "danger", delegate { RemoveSelected(); }));
            rb.Controls.Add(UI.Btn(L.T("Kaydet", "Save"), "primary", delegate { SaveClick(); }));
            rb.Controls.Add(UI.Btn(L.T("Yenile", "Reload"), delegate { Reload(); }));
            rb.Controls.Add(UI.Btn(L.T("Ham liste", "Raw list"), delegate { OpenAdvanced(); }));
            right.Controls.Add(UI.Stack(new Control[] { rh, fr, lvItems, lblInfo, lblDirty, rb }, 2));

            TableLayoutPanel t = new TableLayoutPanel();
            t.Dock = DockStyle.Fill;
            t.ColumnCount = 2;
            t.RowCount = 2;
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 55));
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 45));
            t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            t.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            t.Controls.Add(top, 0, 0);
            t.SetColumnSpan(top, 2);
            t.Controls.Add(left, 0, 1);
            t.Controls.Add(right, 1, 1);
            Controls.Add(t);

            clipTimer = new System.Windows.Forms.Timer();
            clipTimer.Interval = 1000;
            clipTimer.Tick += delegate { ClipTick(); };
            clipTimer.Start();
        }

        static void OpenUrl(string u)
        {
            try { if (u.StartsWith("https://") || u.StartsWith("http://")) Process.Start(u); } catch { }
        }

        static string ReadClip()
        {
            try { if (Clipboard.ContainsText()) return Clipboard.GetText(); } catch { }
            return "";
        }

        void ClipTick()
        {
            if (!tgClip.Checked || !Visible || flowRunning || dialogOpen || Form.ActiveForm == null) return;
            string t = ReadClip();
            if (t.Length == 0 || t == lastClip) return;
            lastClip = t;
            if (Regex.IsMatch(t, @"steamcommunity\.com/(sharedfiles|workshop)/filedetails/\?id=\d+")) StartAdd(t);
        }

        public void EnsureLoaded()
        {
            if (!loaded) { loaded = true; Reload(); }
        }

        public void Reload()
        {
            try
            {
                IniFile ini = IniFile.Load(P.Ini());
                mods = ReadList(ini, "Mods");
                works = ReadList(ini, "WorkshopItems");
                dirty = false;
                lblDirty.Visible = false;
            }
            catch (Exception ex)
            {
                UI.Warn(L.T("Ayar dosyası okunamadı:\n", "Could not read the settings file:\n") + ex.Message);
            }
            RefreshFriendly();
            FetchTitles();
        }

        static List<string> ReadList(IniFile ini, string key)
        {
            List<string> l = new List<string>();
            string v;
            if (ini.TryGet(key, out v))
            {
                foreach (string p in v.Split(';'))
                {
                    string s = p.Trim();
                    if (s.Length > 0) l.Add(s);
                }
            }
            return l;
        }

        void LoadMap()
        {
            try
            {
                if (!File.Exists(Cfg.MapPath)) return;
                foreach (string line in File.ReadAllLines(Cfg.MapPath, Encoding.UTF8))
                {
                    int i = line.IndexOf('=');
                    if (i <= 0) continue;
                    List<string> l = new List<string>();
                    foreach (string p in line.Substring(i + 1).Split(';'))
                    {
                        string s = p.Trim();
                        if (s.Length > 0) l.Add(s);
                    }
                    modMap[line.Substring(0, i).Trim()] = l;
                }
            }
            catch { }
        }

        void SaveMap()
        {
            try
            {
                List<string> o = new List<string>();
                foreach (KeyValuePair<string, List<string>> kv in modMap) o.Add(kv.Key + "=" + string.Join(";", kv.Value.ToArray()));
                File.WriteAllLines(Cfg.MapPath, o.ToArray(), new UTF8Encoding(false));
            }
            catch { }
        }

        List<string> ModsOf(string wid)
        {
            List<string> disk = Steam.ModIdsFromDisk(wid);
            if (disk.Count > 0) { modMap[wid] = disk; return disk; }
            List<string> l;
            if (modMap.TryGetValue(wid, out l)) return l;
            return new List<string>();
        }

        List<string> Orphans()
        {
            HashSet<string> claimed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string w in works) foreach (string m in ModsOf(w)) claimed.Add(m);
            List<string> o = new List<string>();
            foreach (string m in mods) if (!claimed.Contains(m)) o.Add(m);
            return o;
        }

        static bool Hit(string q, params string[] fields)
        {
            if (q.Length == 0) return true;
            foreach (string f in fields) if (f != null && f.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return false;
        }

        void RefreshFriendly()
        {
            string q = tbFilter.Text.Trim();
            lvItems.BeginUpdate();
            lvItems.Items.Clear();
            int shown = 0;
            foreach (string id in works)
            {
                WsInfo wi;
                cache.TryGetValue(id, out wi);
                string title = wi != null && wi.Title.Length > 0 ? wi.Title : L.T("(yükleniyor...)", "(loading...)");
                string mid = string.Join(", ", ModsOf(id).ToArray());
                if (!Hit(q, title, id, mid)) continue;
                ListViewItem it = new ListViewItem(title);
                it.SubItems.Add(id);
                it.SubItems.Add(mid);
                it.SubItems.Add(wi != null ? U.UnixDate(wi.Updated) : "");
                it.Tag = id;
                lvItems.Items.Add(it);
                shown++;
            }
            int orph = 0;
            foreach (string m in Orphans())
            {
                orph++;
                if (!Hit(q, m)) continue;
                ListViewItem it2 = new ListViewItem(L.T("(Workshop bağlantısı bilinmiyor)", "(unknown Workshop item)"));
                it2.SubItems.Add("-");
                it2.SubItems.Add(m);
                it2.SubItems.Add("");
                it2.Tag = "mod:" + m;
                lvItems.Items.Add(it2);
                shown++;
            }
            lvItems.EndUpdate();
            lblInfo.Text = works.Count + L.T(" Workshop öğesi, ", " Workshop items, ") + mods.Count + L.T(" mod ID'si.", " mod IDs.")
                + (q.Length > 0 ? L.T(" Gösterilen: ", " Shown: ") + shown + "." : "")
                + (orph > 0 ? L.T(" Bağlantısız satırlar yerel mod ya da henüz indirilmemiş olabilir.", " Unlinked rows may be local mods or not downloaded yet.") : "");
            lblDirty.Visible = dirty;
        }

        void FetchTitles()
        {
            List<string> need = new List<string>();
            foreach (string id in works) if (!cache.ContainsKey(id)) need.Add(id);
            if (need.Count == 0) return;
            ThreadPool.QueueUserWorkItem(delegate(object o)
            {
                try
                {
                    Dictionary<string, WsInfo> d = Steam.Details(need);
                    BeginInvoke(new Action(delegate()
                    {
                        foreach (KeyValuePair<string, WsInfo> kv in d) cache[kv.Key] = kv.Value;
                        RefreshFriendly();
                    }));
                }
                catch { }
            });
        }

        void AutoSave()
        {
            if (MainForm.I.Running || MainForm.I.JavaRunning())
            {
                dirty = true;
                lblDirty.Visible = true;
                MainForm.I.Note(L.T("Liste güncellendi; sunucu açık olduğu için dosyaya yazılmadı. Sunucuyu durdurup 'Kaydet'e bas.", "List updated; not written because the server is running. Stop the server and press 'Save'."));
                return;
            }
            WriteIni();
        }

        void SaveClick()
        {
            if (!MainForm.I.BeginOp(true)) return;
            WriteIni();
        }

        void WriteIni()
        {
            try
            {
                string path = P.Ini();
                IniFile ini = IniFile.Load(path);
                ini.Set("Mods", string.Join(";", mods.ToArray()));
                ini.Set("WorkshopItems", string.Join(";", works.ToArray()));
                MainForm.I.BackupFile(path);
                ini.Save();
                dirty = false;
                lblDirty.Visible = false;
                MainForm.I.Note(L.T("Mod listesi kaydedildi: ", "Mod list saved: ") + works.Count + " Workshop, " + mods.Count + " mod.");
            }
            catch (Exception ex)
            {
                UI.Warn(L.T("Kaydedilemedi:\n", "Could not save:\n") + ex.Message);
            }
        }

        void OpenAdvanced()
        {
            List<string> nm, nw;
            if (AdvancedForm.Edit(FindForm(), mods, works, out nm, out nw))
            {
                mods = nm;
                works = nw;
                dirty = true;
                AutoSave();
                RefreshFriendly();
                FetchTitles();
            }
        }

        void RemoveSelected()
        {
            if (lvItems.SelectedItems.Count == 0) { UI.Info(L.T("Önce listeden silinecek modları seç.", "Select the mods to remove first.")); return; }
            List<string> rmWork = new List<string>();
            List<string> rmMods = new List<string>();
            foreach (ListViewItem it in lvItems.SelectedItems)
            {
                string tag = (string)it.Tag;
                if (tag.StartsWith("mod:")) rmMods.Add(tag.Substring(4));
                else rmWork.Add(tag);
            }
            HashSet<string> keep = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string w in works) if (!rmWork.Contains(w)) foreach (string m in ModsOf(w)) keep.Add(m);
            foreach (string w in rmWork) foreach (string m in ModsOf(w)) if (!keep.Contains(m)) rmMods.Add(m);
            if (!UI.Confirm(L.T("Listeden çıkarılacak:\n\nWorkshop öğesi: ", "To be removed:\n\nWorkshop items: ") + rmWork.Count + L.T("\nMod ID: ", "\nMod IDs: ") + rmMods.Count + L.T("\n\nDevam edilsin mi?", "\n\nContinue?"))) return;
            works.RemoveAll(delegate(string w) { return rmWork.Contains(w); });
            mods.RemoveAll(delegate(string m) { return rmMods.Contains(m, StringComparer.OrdinalIgnoreCase); });
            AutoSave();
            RefreshFriendly();
        }

        void DoSearch(int page)
        {
            searchPage = page < 1 ? 1 : page;
            lblSearch.Text = L.T("Steam'de aranıyor...", "Searching Steam...");
            string q = tbSearch.Text.Trim();
            string tag = cbBuild.SelectedIndex == 1 ? "Build 41" : (cbBuild.SelectedIndex == 2 ? "Build 42" : "");
            int pg = searchPage;
            ThreadPool.QueueUserWorkItem(delegate(object o)
            {
                List<WsHit> hits = null;
                string err = null;
                try { hits = Steam.Search(q, tag, pg); } catch (Exception ex) { err = ex.Message; }
                try { BeginInvoke(new Action(delegate() { ShowResults(hits, err); })); } catch { }
            });
        }

        void ShowResults(List<WsHit> hits, string err)
        {
            foreach (Control c in new List<Control>(results.Controls.Cast<Control>())) { results.Controls.Remove(c); c.Dispose(); }
            if (err != null) { lblSearch.Text = L.T("Steam'e ulaşılamadı: ", "Could not reach Steam: ") + err; return; }
            if (hits == null || hits.Count == 0)
            {
                lblSearch.Text = L.T("Sonuç bulunamadı. Mod linkini yukarıdaki kutuya yapıştırarak da ekleyebilirsin.", "No results. You can also paste a mod link into the box above.");
                return;
            }
            lblSearch.Text = L.T("Sayfa ", "Page ") + searchPage + " - " + hits.Count + L.T(" sonuç.", " results.");
            results.SuspendLayout();
            foreach (WsHit h in hits) results.Controls.Add(MakeHitCard(h));
            results.ResumeLayout();
            Theme.Apply(results);
        }

        Control MakeHitCard(WsHit h)
        {
            Card c = new Card();
            c.Fill = Theme.Input;
            c.BackColor = Theme.Input;
            c.Size = new Size(178, 232);
            c.Padding = new Padding(0);
            PictureBox pb = new PictureBox();
            pb.SetBounds(8, 8, 162, 96);
            pb.SizeMode = PictureBoxSizeMode.Zoom;
            pb.BackColor = Theme.Bg;
            Label t = new Label();
            t.Text = h.Title;
            t.AutoSize = false;
            t.AutoEllipsis = true;
            t.SetBounds(8, 110, 162, 50);
            bool added = works.Contains(h.Id);
            Button add = UI.Btn(added ? L.T("Ekli", "Added") : L.T("Ekle", "Add"), added ? "ghost" : "primary", null);
            add.AutoSize = false;
            add.Enabled = !added;
            add.SetBounds(8, 188, 92, 34);
            string hid = h.Id;
            add.Click += delegate { StartAdd(hid); };
            Button open = UI.Btn(L.T("Aç", "Open"), delegate { OpenUrl("https://steamcommunity.com/sharedfiles/filedetails/?id=" + hid); });
            open.AutoSize = false;
            open.SetBounds(106, 188, 64, 34);
            c.Controls.Add(pb);
            c.Controls.Add(t);
            c.Controls.Add(add);
            c.Controls.Add(open);
            string img = h.Img;
            if (img.Length > 0)
            {
                ThreadPool.QueueUserWorkItem(delegate(object o)
                {
                    try
                    {
                        Image im = Steam.LoadImage(img);
                        BeginInvoke(new Action(delegate() { if (!pb.IsDisposed) pb.Image = im; }));
                    }
                    catch { }
                });
            }
            return c;
        }

        public void StartAdd(string text)
        {
            List<string> ids = new List<string>();
            foreach (Match m1 in Regex.Matches(text, @"id=(\d+)")) ids.Add(m1.Groups[1].Value);
            if (ids.Count == 0)
            {
                foreach (Match m2 in Regex.Matches(text, @"\b\d{6,}\b")) ids.Add(m2.Value);
            }
            if (ids.Count == 0) { UI.Info(L.T("Geçerli bir Workshop linki ya da ID bulunamadı.", "No valid Workshop link or ID found.")); return; }
            if (!flowRunning && !MainForm.I.BeginOp(false)) return;
            foreach (string id in ids) if (!queue.Contains(id)) queue.Enqueue(id);
            if (!flowRunning)
            {
                flowRunning = true;
                Next();
            }
        }

        void Next()
        {
            if (queue.Count == 0)
            {
                flowRunning = false;
                MainForm.I.SetBusy(false, "");
                return;
            }
            string id = queue.Dequeue();
            if (works.Contains(id)) { MainForm.I.Note(L.T("Bu mod zaten ekli: ", "Already added: ") + id); Next(); return; }
            MainForm.I.SetBusy(true, L.T("Steam'den mod bilgisi alınıyor (", "Getting mod info from Steam (") + id + ")...");
            Thread t = new Thread(delegate()
            {
                WsInfo info = null;
                Dictionary<string, WsInfo> kids = new Dictionary<string, WsInfo>();
                string err = null;
                try
                {
                    Dictionary<string, WsInfo> d = Steam.Details(new List<string>(new string[] { id }));
                    d.TryGetValue(id, out info);
                    if (info != null && info.Ok && info.Children.Count > 0) kids = Steam.Details(info.Children);
                }
                catch (Exception ex) { err = ex.Message; }
                try { BeginInvoke(new Action(delegate() { AfterInfo(id, info, kids, err); })); } catch { }
            });
            t.IsBackground = true;
            t.Start();
        }

        void AfterInfo(string id, WsInfo info, Dictionary<string, WsInfo> kids, string err)
        {
            MainForm.I.SetBusy(false, "");
            if (info == null || !info.Ok)
            {
                string why = err != null ? L.T("Steam'e ulaşılamadı: ", "Could not reach Steam: ") + err : L.T("Bu ID için Steam'de öğe bulunamadı (gizli ya da silinmiş olabilir).", "No Steam item found for this ID (it may be private or deleted).");
                if (MessageBox.Show(why + L.T("\n\nYine de bu Workshop ID'sini ekleyip Mod ID'sini kendin yazmak ister misin?", "\n\nAdd this Workshop ID anyway and type the Mod ID yourself?"), App.Name, MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes)
                {
                    List<string> one = new List<string>();
                    one.Add(id);
                    AfterResolve(one, new Dictionary<string, List<string>>(), null);
                    return;
                }
                Next();
                return;
            }
            cache[id] = info;
            foreach (KeyValuePair<string, WsInfo> kv in kids) cache[kv.Key] = kv.Value;
            dialogOpen = true;
            bool deps;
            bool ok = WorkshopCard.ShowCard(FindForm(), info, kids, out deps);
            dialogOpen = false;
            if (!ok) { Next(); return; }
            List<string> order = new List<string>();
            if (deps)
            {
                foreach (string c in info.Children) if (!works.Contains(c) && !order.Contains(c)) order.Add(c);
            }
            order.Add(id);
            Resolve(order);
        }

        void Resolve(List<string> order)
        {
            MainForm.I.SetBusy(true, L.T("Mod ID'leri bulunuyor / Steam'den indiriliyor... (ilerleme için Konsol sayfasına bak)", "Finding mod IDs / downloading from Steam... (see the Console page for progress)"));
            Dictionary<string, WsInfo> snap = new Dictionary<string, WsInfo>(cache);
            Thread t = new Thread(delegate()
            {
                Dictionary<string, List<string>> found = new Dictionary<string, List<string>>();
                string err = null;
                try
                {
                    foreach (string wid in order)
                    {
                        WsInfo wi;
                        snap.TryGetValue(wid, out wi);
                        found[wid] = ResolveMods(wid, wi);
                    }
                }
                catch (Exception ex) { err = ex.Message; }
                try { BeginInvoke(new Action(delegate() { AfterResolve(order, found, err); })); } catch { }
            });
            t.IsBackground = true;
            t.Start();
        }

        static List<string> ResolveMods(string wid, WsInfo wi)
        {
            List<string> ids = Steam.ModIdsFromDisk(wid);
            if (ids.Count > 0) return ids;
            if (File.Exists(Cfg.SteamCmd))
            {
                try
                {
                    MainForm.I.AppendConsole("[PZ-Host] " + L.T("Mod Steam'den indiriliyor: ", "Downloading mod from Steam: ") + wid + "\n");
                    Workshop.Download(new List<string>(new string[] { wid }));
                }
                catch { }
                ids = Steam.ModIdsFromDisk(wid);
                if (ids.Count > 0) return ids;
            }
            if (wi != null) ids = Steam.ModIdsFromDescription(wi.Desc);
            return ids;
        }

        void AfterResolve(List<string> order, Dictionary<string, List<string>> found, string err)
        {
            MainForm.I.SetBusy(false, "");
            if (err != null)
            {
                UI.Warn(L.T("Mod ID'leri bulunamadı: ", "Could not determine mod IDs: ") + err);
                Next();
                return;
            }
            StringBuilder names = new StringBuilder();
            foreach (string wid in order)
            {
                List<string> mids = found.ContainsKey(wid) ? found[wid] : new List<string>();
                WsInfo wi;
                cache.TryGetValue(wid, out wi);
                string title = wi != null && wi.Title.Length > 0 ? wi.Title : wid;
                if (mids.Count == 0)
                {
                    string typed = Dlg.Prompt(L.T("Mod ID gerekli", "Mod ID required"),
                        "\"" + title + "\" " + L.T("için Mod ID'si otomatik bulunamadı. Mod sayfasındaki 'Mod ID' satırına bak ve buraya yaz (birden fazlaysa ';' ile ayır). Boş bırakırsan yalnızca Workshop ID eklenir:",
                        "- the Mod ID could not be found automatically. Look for the 'Mod ID' line on the mod page and type it here (separate several with ';'). Leave empty to add only the Workshop ID:"),
                        "", false, false);
                    if (typed != null)
                    {
                        foreach (string p in typed.Split(';'))
                        {
                            string s = p.Trim();
                            if (s.Length > 0) mids.Add(s);
                        }
                    }
                }
                modMap[wid] = mids;
                if (!works.Contains(wid)) works.Add(wid);
                foreach (string m in mids) if (!mods.Contains(m, StringComparer.OrdinalIgnoreCase)) mods.Add(m);
                if (names.Length > 0) names.Append(", ");
                names.Append(title);
            }
            SaveMap();
            dirty = true;
            AutoSave();
            RefreshFriendly();
            MainForm.I.Note(L.T("Eklendi: ", "Added: ") + names);
            Next();
        }
    }

    class UpdatePanel : UserControl
    {
        ListView lv;
        Label lblInfo;
        Toggle tgAuto;
        Dictionary<string, WsInfo> info = new Dictionary<string, WsInfo>();
        HashSet<string> outdated = new HashSet<string>();
        bool loaded;

        public UpdatePanel()
        {
            Dock = DockStyle.Fill;
            Label help = UI.Muted(L.T("Sunucu modları kendiliğinden güncellemiyorsa buradan güncelleyebilirsin. Güncelleme için SteamCMD gerekir (yolu 'Bakım ve Yollar' sayfasında).", "If the server does not update mods by itself, you can update them here. SteamCMD is required (set its path on the 'Maintenance' page)."), 950);

            tgAuto = UI.Tog(L.T("Sunucu açılırken modları otomatik güncelle", "Update mods automatically when the server starts"), Cfg.AutoUpdateMods);
            tgAuto.CheckedChanged += delegate { Cfg.AutoUpdateMods = tgAuto.Checked; Cfg.Save(); };

            lv = new ListView();
            lv.View = View.Details;
            lv.MultiSelect = true;
            lv.Columns.Add(L.T("Mod", "Mod"), 330);
            lv.Columns.Add("Workshop ID", 110);
            lv.Columns.Add(L.T("İndirilen sürüm", "Installed"), 120);
            lv.Columns.Add(L.T("Steam sürümü", "On Steam"), 120);
            lv.Columns.Add(L.T("Durum", "Status"), 160);
            Card card = new Card();
            card.Dock = DockStyle.Fill;
            card.Padding = new Padding(8);
            lv.Dock = DockStyle.Fill;
            card.Controls.Add(lv);

            lblInfo = UI.Muted("", 950);

            FlowLayoutPanel r = UI.Row();
            r.Controls.Add(UI.Btn(L.T("Güncellemeleri denetle", "Check for updates"), "primary", delegate { Check(); }));
            r.Controls.Add(UI.Btn(L.T("Seçilenleri güncelle", "Update selected"), delegate { Update(false); }));
            r.Controls.Add(UI.Btn(L.T("Güncellemesi olanların hepsini güncelle", "Update all outdated"), "success", delegate { Update(true); }));
            r.Controls.Add(UI.Btn(L.T("Seçilenleri yeniden indir", "Re-download selected"), "warn", delegate { Redownload(); }));

            Controls.Add(UI.Stack(new Control[] { help, tgAuto, card, lblInfo, r }, 2));
        }

        public void EnsureLoaded()
        {
            if (!loaded) { loaded = true; Check(); }
        }

        public void Check()
        {
            List<string> ids = Workshop.ReadIds();
            if (ids.Count == 0)
            {
                lv.Items.Clear();
                lblInfo.Text = L.T("Sunucuda Workshop modu yok.", "There are no Workshop mods on the server.");
                return;
            }
            if (!MainForm.I.BeginOp(false)) return;
            Dictionary<string, WsInfo> d = null;
            MainForm.I.RunBusy(L.T("Steam'den sürüm bilgisi alınıyor...", "Getting version info from Steam..."),
                delegate() { d = Steam.Details(ids); },
                delegate() { info = d; Fill(ids); });
        }

        void Fill(List<string> ids)
        {
            Dictionary<string, long> local = Workshop.LocalTimes();
            outdated.Clear();
            lv.Items.Clear();
            int need = 0;
            foreach (string id in ids)
            {
                WsInfo w;
                info.TryGetValue(id, out w);
                long l;
                bool has = local.TryGetValue(id, out l);
                string status;
                if (w == null || !w.Ok) status = L.T("Bilinmiyor", "Unknown");
                else if (!has) { status = L.T("İndirilmemiş", "Not downloaded"); outdated.Add(id); need++; }
                else if (w.Updated > l) { status = L.T("Güncelleme var", "Update available"); outdated.Add(id); need++; }
                else status = L.T("Güncel", "Up to date");
                ListViewItem it = new ListViewItem(w != null && w.Title.Length > 0 ? w.Title : id);
                it.SubItems.Add(id);
                it.SubItems.Add(has ? U.UnixDate(l) : "-");
                it.SubItems.Add(w != null ? U.UnixDate(w.Updated) : "-");
                it.SubItems.Add(status);
                it.Tag = id;
                lv.Items.Add(it);
            }
            lblInfo.Text = ids.Count + L.T(" mod denetlendi, ", " mods checked, ") + need + L.T(" tanesi güncellenmeli.", " need updating.");
        }

        List<string> Selected()
        {
            List<string> l = new List<string>();
            foreach (ListViewItem it in lv.SelectedItems) l.Add((string)it.Tag);
            return l;
        }

        bool CheckReady()
        {
            if (!File.Exists(Cfg.SteamCmd))
            {
                UI.Info(L.T("steamcmd.exe bulunamadı. 'Bakım ve Yollar' sayfasında SteamCMD yolunu ayarla.", "steamcmd.exe not found. Set the SteamCMD path on the 'Maintenance' page."));
                return false;
            }
            return MainForm.I.BeginOp(true);
        }

        void Update(bool all)
        {
            List<string> ids = new List<string>();
            if (all) ids.AddRange(outdated);
            else foreach (string id in Selected()) if (outdated.Contains(id)) ids.Add(id);
            if (ids.Count == 0) { UI.Info(all ? L.T("Güncellenecek mod yok.", "There is nothing to update.") : L.T("Seçili modlar zaten güncel. Önce güncellemesi olan modları seç.", "The selected mods are already up to date. Select mods that have updates.")); return; }
            Run(ids);
        }

        void Redownload()
        {
            List<string> ids = Selected();
            if (ids.Count == 0) { UI.Info(L.T("Önce listeden mod seç.", "Select mods from the list first.")); return; }
            Run(ids);
        }

        void Run(List<string> ids)
        {
            if (!CheckReady()) return;
            if (!UI.Confirm(ids.Count + L.T(" mod Steam'den indirilecek / güncellenecek. Devam edilsin mi?", " mod(s) will be downloaded / updated from Steam. Continue?"))) return;
            MainForm.I.ShowConsole();
            List<string> all = Workshop.ReadIds();
            MainForm.I.RunBusy(L.T("Modlar güncelleniyor (SteamCMD)...", "Updating mods (SteamCMD)..."),
                delegate() { Workshop.Download(ids); },
                delegate() { MainForm.I.Note(L.T("Güncelleme bitti. Sonucu 'Güncellemeleri denetle' ile doğrulayabilirsin.", "Update finished. Verify with 'Check for updates'.")); Fill(all); });
        }
    }
}
