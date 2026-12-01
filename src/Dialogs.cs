using System;
using System.Collections.Generic;
using System.Drawing;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace PZHost
{
    class WorkshopCard : Form
    {
        Toggle tgDeps;
        PictureBox pb;

        public static bool ShowCard(IWin32Window owner, WsInfo info, Dictionary<string, WsInfo> kids, out bool deps)
        {
            WorkshopCard f = new WorkshopCard(info, kids);
            bool ok = f.ShowDialog(owner) == DialogResult.OK;
            deps = f.tgDeps != null && f.tgDeps.Checked;
            f.Dispose();
            return ok;
        }

        WorkshopCard(WsInfo info, Dictionary<string, WsInfo> kids)
        {
            Text = App.Name + " - " + L.T("Mod ekle", "Add mod");
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            BackColor = Theme.Bg;
            Font = Theme.Base;
            ClientSize = new Size(720, 610);

            pb = new PictureBox();
            pb.SetBounds(20, 20, 300, 170);
            pb.SizeMode = PictureBoxSizeMode.Zoom;
            pb.BackColor = Theme.CardC;

            Label title = new Label();
            title.Text = info.Title;
            title.Font = Theme.H2;
            title.AutoSize = false;
            title.SetBounds(336, 20, 364, 60);

            StringBuilder meta = new StringBuilder();
            meta.AppendLine("Workshop ID: " + info.Id);
            meta.AppendLine(L.T("Son güncelleme: ", "Last update: ") + U.UnixDate(info.Updated));
            meta.AppendLine(L.T("Boyut: ", "Size: ") + U.Size(info.Size));
            if (info.Tags.Count > 0) meta.AppendLine(L.T("Etiketler: ", "Tags: ") + string.Join(", ", info.Tags.ToArray()));
            Label ml = new Label();
            ml.Text = meta.ToString();
            ml.Tag = "muted";
            ml.AutoSize = false;
            ml.SetBounds(336, 86, 364, 104);

            TextBox desc = new TextBox();
            desc.Multiline = true;
            desc.ReadOnly = true;
            desc.ScrollBars = ScrollBars.Vertical;
            desc.Text = Steam.StripBb(info.Desc);
            desc.SetBounds(20, 204, 680, 190);

            if (kids.Count > 0)
            {
                StringBuilder ks = new StringBuilder(L.T("Gerekli modlar: ", "Required mods: "));
                bool first = true;
                foreach (KeyValuePair<string, WsInfo> kv in kids)
                {
                    if (!first) ks.Append(", ");
                    ks.Append(kv.Value.Title.Length > 0 ? kv.Value.Title : kv.Key);
                    first = false;
                }
                Label kl = new Label();
                kl.Text = ks.ToString();
                kl.AutoSize = false;
                kl.SetBounds(20, 404, 680, 50);
                Controls.Add(kl);
                tgDeps = UI.Tog(L.T("Gerekli modları da ekle (önerilir)", "Also add required mods (recommended)"), true);
                tgDeps.Location = new Point(20, 460);
                Controls.Add(tgDeps);
            }

            Button ok = UI.Btn(L.T("Listeye ekle", "Add to list"), "primary", null);
            ok.AutoSize = false;
            ok.DialogResult = DialogResult.OK;
            ok.SetBounds(470, 556, 130, 38);
            Button cancel = UI.Btn(L.T("Vazgeç", "Cancel"), null);
            cancel.AutoSize = false;
            cancel.DialogResult = DialogResult.Cancel;
            cancel.SetBounds(610, 556, 90, 38);

            Controls.Add(pb);
            Controls.Add(title);
            Controls.Add(ml);
            Controls.Add(desc);
            Controls.Add(ok);
            Controls.Add(cancel);
            AcceptButton = ok;
            CancelButton = cancel;
            Theme.Apply(this);

            string pv = info.Preview;
            if (pv.Length > 0)
            {
                ThreadPool.QueueUserWorkItem(delegate(object o)
                {
                    try
                    {
                        Image im = Steam.LoadImage(pv);
                        for (int w = 0; w < 30 && !IsHandleCreated; w++) Thread.Sleep(100);
                        BeginInvoke(new Action(delegate() { if (!IsDisposed) pb.Image = im; }));
                    }
                    catch { }
                });
            }
        }
    }

    class AdvancedForm : Form
    {
        ListBox lbMods = new ListBox();
        ListBox lbWork = new ListBox();
        public List<string> Mods = new List<string>();
        public List<string> Works = new List<string>();

        public static bool Edit(IWin32Window owner, List<string> mods, List<string> works, out List<string> outMods, out List<string> outWorks)
        {
            AdvancedForm f = new AdvancedForm(mods, works);
            bool ok = f.ShowDialog(owner) == DialogResult.OK;
            outMods = f.Mods;
            outWorks = f.Works;
            f.Dispose();
            return ok;
        }

        AdvancedForm(List<string> mods, List<string> works)
        {
            Text = L.T("Ham liste düzenleyici (gelişmiş)", "Raw list editor (advanced)");
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Theme.Bg;
            Font = Theme.Base;
            ClientSize = new Size(1000, 620);
            MinimizeBox = false;
            foreach (string m in mods) lbMods.Items.Add(m);
            foreach (string w in works) lbWork.Items.Add(w);
            lbMods.SelectionMode = SelectionMode.MultiExtended;
            lbWork.SelectionMode = SelectionMode.MultiExtended;

            TableLayoutPanel t = new TableLayoutPanel();
            t.Dock = DockStyle.Fill;
            t.Padding = new Padding(12);
            t.ColumnCount = 2;
            t.RowCount = 2;
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 60));
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 40));
            t.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            t.Controls.Add(Side(L.T("Mod ID'leri (Mods=) - yükleme sırası önemli", "Mod IDs (Mods=) - load order matters"), lbMods), 0, 0);
            t.Controls.Add(Side(L.T("Workshop ID'leri (WorkshopItems=)", "Workshop IDs (WorkshopItems=)"), lbWork), 1, 0);

            FlowLayoutPanel bottom = UI.Row();
            bottom.Controls.Add(UI.Btn(L.T("Tamam (uygula)", "OK (apply)"), "primary", delegate { Commit(); }));
            bottom.Controls.Add(UI.Btn(L.T("Vazgeç", "Cancel"), delegate { DialogResult = DialogResult.Cancel; Close(); }));
            t.Controls.Add(bottom, 0, 1);
            t.SetColumnSpan(bottom, 2);
            Controls.Add(t);
            Theme.Apply(this);
        }

        Control Side(string title, ListBox lb)
        {
            Label head = UI.Head(title);
            head.Padding = new Padding(2, 4, 2, 4);
            TextBox tb = UI.Tb(260);
            FlowLayoutPanel inp = UI.Row();
            inp.Controls.Add(UI.Lbl(L.T("Yeni:", "New:")));
            inp.Controls.Add(tb);
            inp.Controls.Add(UI.Btn(L.T("Ekle", "Add"), delegate { AddTo(lb, tb); }));
            FlowLayoutPanel btns = UI.Row();
            btns.Controls.Add(UI.Btn(L.T("Seçiliyi sil", "Delete selected"), delegate { RemoveSel(lb); }));
            btns.Controls.Add(UI.Btn(L.T("Yukarı", "Up"), delegate { Move(lb, -1); }));
            btns.Controls.Add(UI.Btn(L.T("Aşağı", "Down"), delegate { Move(lb, 1); }));
            btns.Controls.Add(UI.Btn(L.T("Toplu düzenle", "Bulk edit"), delegate { Bulk(lb); }));
            return UI.Stack(new Control[] { head, lb, inp, btns }, 1);
        }

        static List<string> ToList(ListBox lb)
        {
            List<string> l = new List<string>();
            foreach (object o in lb.Items) l.Add(o.ToString());
            return l;
        }

        static bool Has(ListBox lb, string s)
        {
            foreach (object o in lb.Items) if (string.Equals(o.ToString(), s, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        static void AddTo(ListBox lb, TextBox tb)
        {
            foreach (string p in tb.Text.Split(new char[] { ';', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string s = p.Trim();
                if (s.Length > 0 && !Has(lb, s)) lb.Items.Add(s);
            }
            tb.Text = "";
        }

        static void RemoveSel(ListBox lb)
        {
            List<int> idx = new List<int>();
            foreach (int i1 in lb.SelectedIndices) idx.Add(i1);
            idx.Sort();
            idx.Reverse();
            foreach (int i2 in idx) lb.Items.RemoveAt(i2);
        }

        static void Move(ListBox lb, int dir)
        {
            int i = lb.SelectedIndex;
            if (i < 0) return;
            int j = i + dir;
            if (j < 0 || j >= lb.Items.Count) return;
            object tmp = lb.Items[i];
            lb.Items[i] = lb.Items[j];
            lb.Items[j] = tmp;
            lb.ClearSelected();
            lb.SelectedIndex = j;
        }

        static void Bulk(ListBox lb)
        {
            string res = Dlg.Prompt(L.T("Toplu düzenle", "Bulk edit"), L.T("Liste ';' ile ayrılmıştır. Yapıştırabilir ya da düzenleyebilirsin:", "The list is separated by ';'. You can paste or edit it:"), string.Join(";", ToList(lb).ToArray()), true, false);
            if (res == null) return;
            lb.Items.Clear();
            foreach (string p in res.Split(new char[] { ';', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string s = p.Trim();
                if (s.Length > 0 && !Has(lb, s)) lb.Items.Add(s);
            }
        }

        void Commit()
        {
            Mods = ToList(lbMods);
            Works = ToList(lbWork);
            DialogResult = DialogResult.OK;
            Close();
        }
    }

    class ImportForm : Form
    {
        ListView lv;
        Toggle tgAcc;
        List<string> users = new List<string>();

        public static bool Pick(IWin32Window owner, List<Dictionary<string, string>> rows, bool accAvail, out List<string> picked, out bool withAcc)
        {
            ImportForm f = new ImportForm(rows, accAvail);
            bool ok = f.ShowDialog(owner) == DialogResult.OK;
            picked = f.users;
            withAcc = f.tgAcc != null && f.tgAcc.Checked;
            f.Dispose();
            return ok;
        }

        ImportForm(List<Dictionary<string, string>> rows, bool accAvail)
        {
            Text = L.T("Aktarılacak karakterleri seç", "Select characters to import");
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            BackColor = Theme.Bg;
            Font = Theme.Base;
            ClientSize = new Size(700, 500);

            Label info = UI.Muted(L.T("Birden fazla karakter için Ctrl / Shift ile seç.", "Use Ctrl / Shift to select several characters."), 660);
            info.SetBounds(16, 12, 668, 24);
            info.AutoSize = false;

            lv = new ListView();
            lv.View = View.Details;
            lv.MultiSelect = true;
            lv.Columns.Add(L.T("Kullanıcı", "Username"), 200);
            lv.Columns.Add(L.T("Karakter", "Character"), 220);
            lv.Columns.Add("SteamID", 220);
            foreach (Dictionary<string, string> r in rows)
            {
                ListViewItem it = new ListViewItem(PlayerData.G(r, "username"));
                it.SubItems.Add(PlayerData.G(r, "name"));
                it.SubItems.Add(PlayerData.G(r, "steamid"));
                it.Tag = PlayerData.G(r, "username");
                lv.Items.Add(it);
            }
            lv.SetBounds(16, 40, 668, 360);

            if (accAvail)
            {
                tgAcc = UI.Tog(L.T("Hesap bilgilerini (şifre / yetki) de aktar", "Also import account data (password / access)"), true);
                tgAcc.Location = new Point(16, 410);
                Controls.Add(tgAcc);
            }

            Button all = UI.Btn(L.T("Hepsini seç", "Select all"), delegate { foreach (ListViewItem it in lv.Items) it.Selected = true; });
            all.AutoSize = false;
            all.SetBounds(16, 450, 120, 34);
            Button ok = UI.Btn(L.T("Aktar", "Import"), "primary", delegate
            {
                users.Clear();
                foreach (ListViewItem it in lv.SelectedItems) users.Add((string)it.Tag);
                if (users.Count == 0) { UI.Info(L.T("Önce en az bir karakter seç.", "Select at least one character first.")); return; }
                DialogResult = DialogResult.OK;
                Close();
            });
            ok.AutoSize = false;
            ok.SetBounds(484, 450, 100, 34);
            Button cancel = UI.Btn(L.T("Vazgeç", "Cancel"), delegate { DialogResult = DialogResult.Cancel; Close(); });
            cancel.AutoSize = false;
            cancel.SetBounds(594, 450, 90, 34);

            Controls.Add(info);
            Controls.Add(lv);
            Controls.Add(all);
            Controls.Add(ok);
            Controls.Add(cancel);
            Theme.Apply(this);
        }
    }

    class KVEditor : UserControl
    {
        TextBox search;
        DataGridView grid;
        Func<List<KV>> loader;
        Func<List<KV>, string> saver;
        List<KV> items;
        bool loaded;

        public KVEditor(string help, Func<List<KV>> loader, Func<List<KV>, string> saver)
        {
            this.loader = loader;
            this.saver = saver;
            Dock = DockStyle.Fill;

            Label h = UI.Muted(help, 950);

            FlowLayoutPanel bar = UI.Row();
            bar.Controls.Add(UI.Lbl(L.T("Ara:", "Search:")));
            search = UI.Tb(260);
            search.TextChanged += delegate { ApplyFilter(); };
            bar.Controls.Add(search);
            bar.Controls.Add(UI.Btn(L.T("Yenile", "Reload"), delegate { Reload(); }));
            bar.Controls.Add(UI.Btn(L.T("Değişiklikleri kaydet", "Save changes"), "primary", delegate { Save(); }));

            grid = new DataGridView();
            grid.AllowUserToAddRows = false;
            grid.AllowUserToDeleteRows = false;
            grid.RowHeadersVisible = false;
            grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            DataGridViewTextBoxColumn c1 = new DataGridViewTextBoxColumn();
            c1.HeaderText = L.T("Ayar", "Setting");
            c1.ReadOnly = true;
            c1.FillWeight = 28;
            DataGridViewTextBoxColumn c2 = new DataGridViewTextBoxColumn();
            c2.HeaderText = L.T("Değer (düzenlenebilir)", "Value (editable)");
            c2.FillWeight = 36;
            DataGridViewTextBoxColumn c3 = new DataGridViewTextBoxColumn();
            c3.HeaderText = L.T("Açıklama", "Description");
            c3.ReadOnly = true;
            c3.FillWeight = 36;
            grid.Columns.AddRange(new DataGridViewColumn[] { c1, c2, c3 });
            grid.CellValueChanged += OnChanged;

            Controls.Add(UI.Stack(new Control[] { h, bar, grid }, 2));
        }

        void OnChanged(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex != 1) return;
            KV kv = grid.Rows[e.RowIndex].Tag as KV;
            if (kv == null) return;
            string v = Convert.ToString(grid.Rows[e.RowIndex].Cells[1].Value);
            grid.Rows[e.RowIndex].Cells[1].Style.BackColor = (v != kv.Orig) ? Color.FromArgb(80, 62, 22) : Theme.CardC;
        }

        public void EnsureLoaded()
        {
            if (!loaded) { loaded = true; Reload(); }
        }

        public void Reload()
        {
            try { items = loader(); }
            catch (Exception ex) { UI.Warn(ex.Message); return; }
            grid.Rows.Clear();
            foreach (KV kv in items)
            {
                int i = grid.Rows.Add(kv.Key, kv.Value, kv.Desc);
                grid.Rows[i].Tag = kv;
                grid.Rows[i].Cells[0].ToolTipText = kv.Desc;
                grid.Rows[i].Cells[1].ToolTipText = kv.Desc;
            }
            ApplyFilter();
        }

        void ApplyFilter()
        {
            string q = search.Text.Trim();
            try { grid.CurrentCell = null; } catch { }
            foreach (DataGridViewRow row in grid.Rows)
            {
                KV kv = row.Tag as KV;
                bool show = true;
                if (kv != null && q.Length > 0)
                {
                    show = kv.Key.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0
                        || (kv.Desc != null && kv.Desc.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0);
                }
                row.Visible = show;
            }
        }

        void Save()
        {
            if (items == null) return;
            try { grid.EndEdit(); } catch { }
            foreach (DataGridViewRow row in grid.Rows)
            {
                KV kv = row.Tag as KV;
                if (kv != null) kv.Value = Convert.ToString(row.Cells[1].Value);
            }
            string msg;
            try { msg = saver(items); }
            catch (Exception ex) { UI.Warn(ex.Message); return; }
            if (msg != null) { MainForm.I.Note(msg); Reload(); }
        }
    }
}
