using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace PZHost
{
    static class Theme
    {
        public static Color Bg = Color.FromArgb(20, 22, 28);
        public static Color Side = Color.FromArgb(14, 16, 21);
        public static Color CardC = Color.FromArgb(29, 32, 41);
        public static Color Input = Color.FromArgb(40, 44, 56);
        public static Color Border = Color.FromArgb(52, 58, 72);
        public static Color Text = Color.FromArgb(230, 233, 239);
        public static Color Muted = Color.FromArgb(150, 158, 175);
        public static Color Accent = Color.FromArgb(255, 140, 50);
        public static Color AccentDim = Color.FromArgb(78, 52, 30);
        public static Color Green = Color.FromArgb(34, 197, 94);
        public static Color Red = Color.FromArgb(239, 68, 68);
        public static Color Orange = Color.FromArgb(245, 158, 11);

        public static Font Base = new Font("Segoe UI", 10f);
        public static Font Small = new Font("Segoe UI", 9f);
        public static Font H1 = new Font("Segoe UI Semibold", 20f);
        public static Font H2 = new Font("Segoe UI Semibold", 12f);
        public static Font BrandFont = new Font("Segoe UI Semibold", 14f);
        public static Font Icon = new Font("Segoe MDL2 Assets", 14f);
        public static Font Mono = new Font("Consolas", 10f);

        public static void Round(Control c, int r)
        {
            if (c.Width < 2 || c.Height < 2) return;
            try
            {
                Region old = c.Region;
                c.Region = Region.FromHrgn(Native.CreateRoundRectRgn(0, 0, c.Width + 1, c.Height + 1, r, r));
                if (old != null) old.Dispose();
            }
            catch { }
        }

        static void OnRound(object s, EventArgs e) { Round((Control)s, 10); }

        public static void Kind(Button b, string kind)
        {
            b.Tag = kind;
            Color bg = Input, fg = Text, hv = Color.FromArgb(56, 62, 80);
            if (kind == "primary") { bg = Accent; fg = Color.FromArgb(20, 14, 8); hv = Color.FromArgb(255, 165, 90); }
            else if (kind == "success") { bg = Color.FromArgb(22, 163, 74); fg = Color.White; hv = Green; }
            else if (kind == "danger") { bg = Color.FromArgb(200, 48, 62); fg = Color.White; hv = Red; }
            else if (kind == "warn") { bg = Color.FromArgb(217, 119, 6); fg = Color.White; hv = Orange; }
            b.BackColor = bg;
            b.ForeColor = fg;
            b.FlatAppearance.MouseOverBackColor = hv;
            b.FlatAppearance.MouseDownBackColor = hv;
        }

        static void OnHandle(object s, EventArgs e)
        {
            try { Native.SetWindowTheme(((Control)s).Handle, "DarkMode_Explorer", null); } catch { }
        }

        public static void DarkScroll(Control c)
        {
            try
            {
                c.HandleCreated -= OnHandle;
                c.HandleCreated += OnHandle;
                if (c.IsHandleCreated) Native.SetWindowTheme(c.Handle, "DarkMode_Explorer", null);
            }
            catch { }
        }

        public static void Apply(Control c)
        {
            if ((c.Tag as string) != "keep") StyleOne(c);
            foreach (Control ch in c.Controls) Apply(ch);
        }

        static void StyleOne(Control c)
        {
            string tag = c.Tag as string;
            Button b = c as Button;
            if (b != null)
            {
                b.FlatStyle = FlatStyle.Flat;
                b.FlatAppearance.BorderSize = 0;
                b.Cursor = Cursors.Hand;
                b.UseVisualStyleBackColor = false;
                if (b.AutoSize) b.MinimumSize = new Size(0, 34);
                Kind(b, tag == null ? "ghost" : tag);
                b.SizeChanged -= OnRound;
                b.SizeChanged += OnRound;
                Round(b, 10);
                return;
            }
            Label l = c as Label;
            if (l != null)
            {
                l.BackColor = Color.Transparent;
                if (tag == "muted") l.ForeColor = Muted;
                else if (l.ForeColor == SystemColors.ControlText) l.ForeColor = Text;
                return;
            }
            if (c is Toggle) return;
            TextBox tb = c as TextBox;
            if (tb != null) { tb.BackColor = Input; tb.ForeColor = Text; tb.BorderStyle = BorderStyle.FixedSingle; DarkScroll(tb); return; }
            ComboBox co = c as ComboBox;
            if (co != null) { co.FlatStyle = FlatStyle.Flat; co.BackColor = Input; co.ForeColor = Text; return; }
            NumericUpDown nu = c as NumericUpDown;
            if (nu != null) { nu.BackColor = Input; nu.ForeColor = Text; nu.BorderStyle = BorderStyle.FixedSingle; return; }
            ListBox lb = c as ListBox;
            if (lb != null) { lb.BackColor = Input; lb.ForeColor = Text; lb.BorderStyle = BorderStyle.None; DarkScroll(lb); return; }
            ListView lv = c as ListView;
            if (lv != null) { StyleListView(lv); return; }
            DataGridView g = c as DataGridView;
            if (g != null) { StyleGrid(g); return; }
            Card card = c as Card;
            if (card != null) { card.BackColor = card.Fill; return; }
            if (c is Panel || c is FlowLayoutPanel || c is TableLayoutPanel || c is UserControl)
            {
                c.BackColor = Color.Transparent;
                ScrollableControl sc = c as ScrollableControl;
                if (sc != null && sc.AutoScroll) DarkScroll(c);
            }
        }

        static void StyleGrid(DataGridView g)
        {
            g.EnableHeadersVisualStyles = false;
            g.BorderStyle = BorderStyle.None;
            g.BackgroundColor = CardC;
            g.GridColor = Border;
            g.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            g.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
            g.ColumnHeadersDefaultCellStyle.BackColor = Side;
            g.ColumnHeadersDefaultCellStyle.ForeColor = Muted;
            g.ColumnHeadersDefaultCellStyle.SelectionBackColor = Side;
            g.ColumnHeadersHeight = 34;
            g.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
            g.DefaultCellStyle.BackColor = CardC;
            g.DefaultCellStyle.ForeColor = Text;
            g.DefaultCellStyle.SelectionBackColor = AccentDim;
            g.DefaultCellStyle.SelectionForeColor = Color.White;
            g.DefaultCellStyle.Padding = new Padding(4, 2, 4, 2);
            g.RowTemplate.Height = 28;
            DarkScroll(g);
        }

        static void StyleListView(ListView lv)
        {
            lv.BackColor = CardC;
            lv.ForeColor = Text;
            lv.BorderStyle = BorderStyle.None;
            lv.OwnerDraw = true;
            lv.FullRowSelect = true;
            lv.HideSelection = false;
            lv.DrawColumnHeader += delegate(object s, DrawListViewColumnHeaderEventArgs e)
            {
                using (SolidBrush br = new SolidBrush(Side)) e.Graphics.FillRectangle(br, e.Bounds);
                Rectangle r = new Rectangle(e.Bounds.X + 8, e.Bounds.Y, e.Bounds.Width - 10, e.Bounds.Height);
                TextRenderer.DrawText(e.Graphics, e.Header.Text, Base, r, Muted, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
            };
            lv.DrawItem += delegate(object s, DrawListViewItemEventArgs e) { };
            lv.DrawSubItem += delegate(object s, DrawListViewSubItemEventArgs e)
            {
                Color bg = e.Item.Selected ? AccentDim : ((e.ItemIndex % 2 == 0) ? CardC : Color.FromArgb(33, 37, 47));
                using (SolidBrush br = new SolidBrush(bg)) e.Graphics.FillRectangle(br, e.Bounds);
                Rectangle r = new Rectangle(e.Bounds.X + 8, e.Bounds.Y, e.Bounds.Width - 10, e.Bounds.Height);
                TextRenderer.DrawText(e.Graphics, e.SubItem.Text, Base, r, e.Item.Selected ? Color.White : Text, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
            };
            DarkScroll(lv);
        }
    }

    class Card : Panel
    {
        public Color Fill = Theme.CardC;

        public Card()
        {
            BackColor = Theme.CardC;
            Padding = new Padding(16);
            Margin = new Padding(6);
            DoubleBuffered = true;
        }

        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            Theme.Round(this, 16);
        }
    }

    class NavItem : Control
    {
        public string Icon;
        public string Caption;
        public bool Selected;
        bool hover;

        public NavItem(string icon, string caption)
        {
            Icon = icon;
            Caption = caption;
            Size = new Size(250, 42);
            Margin = new Padding(0, 1, 0, 1);
            Cursor = Cursors.Hand;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Color bg = Selected ? Theme.AccentDim : (hover ? Color.FromArgb(26, 29, 38) : Theme.Side);
            using (SolidBrush b = new SolidBrush(bg)) g.FillRectangle(b, ClientRectangle);
            if (Selected) using (SolidBrush a = new SolidBrush(Theme.Accent)) g.FillRectangle(a, 0, 8, 4, Height - 16);
            Color fg = Selected ? Color.White : Theme.Text;
            TextRenderer.DrawText(g, Icon, Theme.Icon, new Rectangle(12, 0, 36, Height), Selected ? Theme.Accent : Theme.Muted, TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter);
            TextRenderer.DrawText(g, Caption, Theme.Base, new Rectangle(54, 0, Width - 58, Height), fg, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
        }
    }

    class Toggle : Control
    {
        bool on;
        public event EventHandler CheckedChanged;
        static Font tiny = new Font("Segoe UI", 7f, FontStyle.Bold);

        public Toggle()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor | ControlStyles.Selectable, true);
            BackColor = Color.Transparent;
            Cursor = Cursors.Hand;
            Height = 30;
            Width = 120;
            Margin = new Padding(3, 4, 3, 4);
        }

        public bool Checked
        {
            get { return on; }
            set
            {
                if (on == value) return;
                on = value;
                Invalidate();
                if (CheckedChanged != null) CheckedChanged(this, EventArgs.Empty);
            }
        }

        protected override void OnTextChanged(EventArgs e)
        {
            base.OnTextChanged(e);
            Width = TextRenderer.MeasureText(Text, Theme.Base).Width + 72;
            Invalidate();
        }

        protected override void OnClick(EventArgs e) { base.OnClick(e); Checked = !on; }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Space) Checked = !on;
            base.OnKeyDown(e);
        }

        static GraphicsPath Pill(Rectangle r)
        {
            GraphicsPath p = new GraphicsPath();
            int d = r.Height;
            p.AddArc(r.X, r.Y, d, d, 90, 180);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 180);
            p.CloseFigure();
            return p;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle r = new Rectangle(0, (Height - 24) / 2, 46, 24);
            using (GraphicsPath gp = Pill(r))
            using (SolidBrush b = new SolidBrush(on ? Theme.Green : Color.FromArgb(72, 78, 96))) g.FillPath(b, gp);
            int k = 18;
            int kx = on ? r.Right - k - 3 : r.X + 3;
            using (SolidBrush w = new SolidBrush(Color.White)) g.FillEllipse(w, kx, r.Y + 3, k, k);
            Rectangle tr = on ? new Rectangle(r.X + 4, r.Y, 22, r.Height) : new Rectangle(r.Right - 26, r.Y, 22, r.Height);
            TextRenderer.DrawText(g, on ? "ON" : "OFF", tiny, tr, Color.FromArgb(235, 240, 245), TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPadding);
            TextRenderer.DrawText(g, Text, Theme.Base, new Rectangle(56, 0, Width - 56, Height), Theme.Text, TextFormatFlags.VerticalCenter | TextFormatFlags.Left);
        }
    }

    class Brand : Control
    {
        Image logo;

        public Brand()
        {
            logo = Res.Logo();
            Height = 128;
            BackColor = Theme.Side;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            using (SolidBrush b = new SolidBrush(Theme.Side)) g.FillRectangle(b, ClientRectangle);
            if (logo != null) g.DrawImage(logo, new Rectangle(14, 18, 92, 92));
            TextFormatFlags f = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding;
            int x = 114;
            TextRenderer.DrawText(g, "Project Zomboid", Theme.Small, new Rectangle(x, 24, Width - x - 4, 22), Theme.Text, f);
            TextRenderer.DrawText(g, L.T("Sunucu Yöneticisi", "Server Manager"), Theme.Small, new Rectangle(x, 44, Width - x - 4, 22), Theme.Muted, f);
            TextRenderer.DrawText(g, "Sledgehammer", Theme.BrandFont, new Rectangle(x, 68, Width - x - 2, 34), Theme.Accent, f);
        }
    }

    static class UI
    {
        public static void Buffer(Control c)
        {
            try
            {
                typeof(Control).GetProperty("DoubleBuffered", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(c, true, null);
            }
            catch { }
        }

        public static Button Btn(string text, EventHandler h) { return Btn(text, "ghost", h); }

        public static Button Btn(string text, string kind, EventHandler h)
        {
            Button b = new Button();
            b.Text = text;
            b.AutoSize = true;
            b.Padding = new Padding(8, 2, 8, 2);
            b.Margin = new Padding(3);
            b.Tag = kind;
            if (h != null) b.Click += h;
            return b;
        }

        public static FlowLayoutPanel Row()
        {
            FlowLayoutPanel f = new FlowLayoutPanel();
            f.AutoSize = true;
            f.WrapContents = true;
            f.Padding = new Padding(0, 2, 0, 2);
            return f;
        }

        public static FlowLayoutPanel Col()
        {
            FlowLayoutPanel f = new FlowLayoutPanel();
            f.FlowDirection = FlowDirection.TopDown;
            f.WrapContents = false;
            f.AutoSize = true;
            return f;
        }

        public static Label Lbl(string t)
        {
            Label l = new Label();
            l.Text = t;
            l.AutoSize = true;
            l.Margin = new Padding(3, 9, 6, 3);
            return l;
        }

        public static Label Txt(string t, int maxW)
        {
            Label l = new Label();
            l.Text = t;
            l.AutoSize = true;
            l.MaximumSize = new Size(maxW, 0);
            l.Margin = new Padding(3, 3, 3, 6);
            return l;
        }

        public static Label Muted(string t, int maxW)
        {
            Label l = Txt(t, maxW);
            l.Tag = "muted";
            return l;
        }

        public static Label Head(string t)
        {
            Label l = new Label();
            l.Text = t;
            l.Font = Theme.H2;
            l.AutoSize = true;
            l.Margin = new Padding(3, 0, 3, 6);
            return l;
        }

        public static TextBox Tb(int w)
        {
            TextBox t = new TextBox();
            t.Width = w;
            t.Margin = new Padding(3, 6, 3, 3);
            return t;
        }

        public static Toggle Tog(string text, bool on)
        {
            Toggle t = new Toggle();
            t.Text = text;
            t.Checked = on;
            return t;
        }

        public static TableLayoutPanel Stack(Control[] parts, int fill)
        {
            TableLayoutPanel t = new TableLayoutPanel();
            t.Dock = DockStyle.Fill;
            t.ColumnCount = 1;
            t.RowCount = parts.Length;
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            for (int i = 0; i < parts.Length; i++)
            {
                if (i == fill) t.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
                else t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                parts[i].Dock = DockStyle.Fill;
                t.Controls.Add(parts[i], 0, i);
            }
            return t;
        }

        public static TableLayoutPanel Cols(Control[] cells)
        {
            TableLayoutPanel t = new TableLayoutPanel();
            t.Dock = DockStyle.Fill;
            t.AutoSize = true;
            t.ColumnCount = cells.Length;
            t.RowCount = 1;
            t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            for (int i = 0; i < cells.Length; i++)
            {
                t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / cells.Length));
                cells[i].Dock = DockStyle.Fill;
                t.Controls.Add(cells[i], i, 0);
            }
            return t;
        }

        public static Card MakeCard(string title, params Control[] rows)
        {
            Card c = new Card();
            c.AutoSize = true;
            c.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            FlowLayoutPanel f = Col();
            if (title != null) f.Controls.Add(Head(title));
            foreach (Control r in rows) f.Controls.Add(r);
            c.Controls.Add(f);
            return c;
        }

        public static FlowLayoutPanel Segment(string[] names, Control[] panels, int start)
        {
            FlowLayoutPanel f = Row();
            Button[] bs = new Button[names.Length];
            Action<int> sel = delegate(int k)
            {
                for (int j = 0; j < bs.Length; j++)
                {
                    Theme.Kind(bs[j], j == k ? "primary" : "ghost");
                    panels[j].Visible = (j == k);
                }
            };
            for (int i = 0; i < names.Length; i++)
            {
                int idx = i;
                bs[i] = Btn(names[i], delegate { sel(idx); });
                f.Controls.Add(bs[i]);
            }
            sel(start);
            return f;
        }

        public static bool Confirm(string text)
        {
            return MessageBox.Show(text, L.T("Onay", "Confirm"), MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) == DialogResult.Yes;
        }

        public static void Info(string text)
        {
            MessageBox.Show(text, App.Name, MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        public static void Warn(string text)
        {
            MessageBox.Show(text, App.Name, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    static class Dlg
    {
        public static string Prompt(string title, string label, string def, bool multiline, bool password)
        {
            Form f = new Form();
            f.Text = title;
            f.StartPosition = FormStartPosition.CenterScreen;
            f.FormBorderStyle = FormBorderStyle.FixedDialog;
            f.MaximizeBox = false;
            f.MinimizeBox = false;
            f.BackColor = Theme.Bg;
            f.Font = Theme.Base;
            f.ClientSize = new Size(600, multiline ? 360 : 170);

            Label l = new Label();
            l.Text = label;
            l.AutoSize = false;
            l.SetBounds(16, 12, 568, 64);

            TextBox tb = new TextBox();
            tb.Text = def;
            tb.Multiline = multiline;
            if (multiline) tb.ScrollBars = ScrollBars.Vertical;
            tb.UseSystemPasswordChar = password;
            tb.SetBounds(16, 80, 568, multiline ? 210 : 26);

            Button ok = UI.Btn(L.T("Tamam", "OK"), "primary", null);
            ok.AutoSize = false;
            ok.DialogResult = DialogResult.OK;
            ok.SetBounds(394, f.ClientSize.Height - 48, 90, 34);
            Button cancel = UI.Btn(L.T("Vazgeç", "Cancel"), null);
            cancel.AutoSize = false;
            cancel.DialogResult = DialogResult.Cancel;
            cancel.SetBounds(494, f.ClientSize.Height - 48, 90, 34);

            f.Controls.Add(l);
            f.Controls.Add(tb);
            f.Controls.Add(ok);
            f.Controls.Add(cancel);
            if (!multiline) f.AcceptButton = ok;
            f.CancelButton = cancel;
            Theme.Apply(f);

            string result = null;
            if (f.ShowDialog() == DialogResult.OK) result = tb.Text;
            f.Dispose();
            return result;
        }
    }
}
