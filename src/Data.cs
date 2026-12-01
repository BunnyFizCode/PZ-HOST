using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace PZHost
{
    class IniFile
    {
        public static Regex KeyRx = new Regex(@"^([A-Za-z0-9_\.]+)=(.*)$");
        public string FilePath;
        public List<string> Lines = new List<string>();
        string nl = "\r\n";

        public static IniFile Load(string path)
        {
            IniFile f = new IniFile();
            f.FilePath = path;
            string text = File.ReadAllText(path, Encoding.UTF8);
            f.nl = text.Contains("\r\n") ? "\r\n" : "\n";
            f.Lines.AddRange(text.Replace("\r\n", "\n").Split('\n'));
            return f;
        }

        public int IndexOfKey(string key)
        {
            for (int i = 0; i < Lines.Count; i++)
            {
                Match m = KeyRx.Match(Lines[i]);
                if (m.Success && m.Groups[1].Value == key) return i;
            }
            return -1;
        }

        public bool TryGet(string key, out string val)
        {
            int i = IndexOfKey(key);
            if (i < 0) { val = ""; return false; }
            val = KeyRx.Match(Lines[i]).Groups[2].Value;
            return true;
        }

        public void Set(string key, string val)
        {
            int i = IndexOfKey(key);
            if (i >= 0) { Lines[i] = key + "=" + val; return; }
            int pos = Lines.Count;
            if (pos > 0 && Lines[pos - 1] == "") pos--;
            Lines.Insert(pos, key + "=" + val);
        }

        public void Save()
        {
            File.WriteAllText(FilePath, string.Join(nl, Lines.ToArray()), new UTF8Encoding(false));
        }
    }

    class KV
    {
        public string Key;
        public string Value;
        public string Orig;
        public string Desc;
    }

    class SbEntry
    {
        public string Path;
        public int Line;
        public string Value;
        public string Desc;
    }

    class Sql : IDisposable
    {
        const string D = "winsqlite3.dll";

        [DllImport(D, CallingConvention = CallingConvention.Cdecl)]
        static extern int sqlite3_open_v2(byte[] file, out IntPtr db, int flags, IntPtr vfs);
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)]
        static extern int sqlite3_close(IntPtr db);
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)]
        static extern int sqlite3_busy_timeout(IntPtr db, int ms);
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)]
        static extern int sqlite3_exec(IntPtr db, byte[] sql, IntPtr cb, IntPtr arg, IntPtr err);
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)]
        static extern int sqlite3_prepare_v2(IntPtr db, byte[] sql, int n, out IntPtr stmt, IntPtr tail);
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)]
        static extern int sqlite3_step(IntPtr stmt);
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)]
        static extern int sqlite3_finalize(IntPtr stmt);
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)]
        static extern int sqlite3_column_count(IntPtr stmt);
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)]
        static extern IntPtr sqlite3_column_name(IntPtr stmt, int i);
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)]
        static extern int sqlite3_column_type(IntPtr stmt, int i);
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)]
        static extern IntPtr sqlite3_column_text(IntPtr stmt, int i);
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)]
        static extern IntPtr sqlite3_errmsg(IntPtr db);

        IntPtr db;

        public static bool Available
        {
            get { return File.Exists(Path.Combine(Environment.SystemDirectory, "winsqlite3.dll")); }
        }

        public static string Q(string s) { return "'" + s.Replace("'", "''") + "'"; }

        static byte[] Z(string s) { return Encoding.UTF8.GetBytes(s + "\0"); }

        static string Utf8(IntPtr p)
        {
            if (p == IntPtr.Zero) return null;
            int len = 0;
            while (Marshal.ReadByte(p, len) != 0) len++;
            byte[] b = new byte[len];
            Marshal.Copy(p, b, 0, len);
            return Encoding.UTF8.GetString(b);
        }

        public static Sql Open(string path, int mode)
        {
            if (!Available) throw new Exception(L.T("Bu özellik için Windows 10 (1809 veya üzeri) gerekir (winsqlite3.dll bulunamadı).", "This feature needs Windows 10 (1809 or newer) (winsqlite3.dll not found)."));
            IntPtr h;
            int flags = mode == 0 ? 1 : (mode == 1 ? 2 : 6);
            int rc = sqlite3_open_v2(Z(path), out h, flags, IntPtr.Zero);
            if (rc != 0)
            {
                string m = h != IntPtr.Zero ? Utf8(sqlite3_errmsg(h)) : "code " + rc;
                if (h != IntPtr.Zero) sqlite3_close(h);
                throw new Exception("SQLite: " + m);
            }
            sqlite3_busy_timeout(h, 3000);
            Sql s = new Sql();
            s.db = h;
            return s;
        }

        public void Exec(string sql)
        {
            if (sqlite3_exec(db, Z(sql), IntPtr.Zero, IntPtr.Zero, IntPtr.Zero) != 0)
                throw new Exception("SQLite: " + Utf8(sqlite3_errmsg(db)));
        }

        public List<Dictionary<string, string>> Query(string sql)
        {
            List<Dictionary<string, string>> rows = new List<Dictionary<string, string>>();
            IntPtr st;
            if (sqlite3_prepare_v2(db, Z(sql), -1, out st, IntPtr.Zero) != 0)
                throw new Exception("SQLite: " + Utf8(sqlite3_errmsg(db)));
            try
            {
                int n = sqlite3_column_count(st);
                string[] names = new string[n];
                for (int i = 0; i < n; i++) names[i] = Utf8(sqlite3_column_name(st, i));
                while (true)
                {
                    int rc = sqlite3_step(st);
                    if (rc == 100)
                    {
                        Dictionary<string, string> r = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                        for (int i = 0; i < n; i++)
                        {
                            int t = sqlite3_column_type(st, i);
                            if (t == 5) r[names[i]] = null;
                            else if (t == 4) r[names[i]] = "(blob)";
                            else r[names[i]] = Utf8(sqlite3_column_text(st, i));
                        }
                        rows.Add(r);
                    }
                    else if (rc == 101) break;
                    else throw new Exception("SQLite: " + Utf8(sqlite3_errmsg(db)));
                }
            }
            finally { sqlite3_finalize(st); }
            return rows;
        }

        public List<string> Columns(string schema, string table)
        {
            List<string> l = new List<string>();
            foreach (Dictionary<string, string> r in Query("PRAGMA " + schema + ".table_info(" + table + ")")) l.Add(r["name"]);
            return l;
        }

        public bool HasTable(string schema, string table)
        {
            return Query("SELECT name FROM " + schema + ".sqlite_master WHERE type='table' AND name=" + Q(table)).Count > 0;
        }

        public void Dispose()
        {
            if (db != IntPtr.Zero) { sqlite3_close(db); db = IntPtr.Zero; }
        }
    }

    static class PlayerData
    {
        public static string CharDir()
        {
            return Path.Combine(Path.Combine(Cfg.BackupDir, "Characters"), Cfg.ServerName);
        }

        public static string G(Dictionary<string, string> r, string k)
        {
            string v;
            return r.TryGetValue(k, out v) && v != null ? v : "";
        }

        public static List<Dictionary<string, string>> Chars(string db)
        {
            using (Sql s = Sql.Open(db, 0)) return s.Query("SELECT * FROM networkPlayers");
        }

        public static List<Dictionary<string, string>> Accounts()
        {
            using (Sql s = Sql.Open(P.AccountDb(), 0)) return s.Query("SELECT * FROM whitelist");
        }

        public static string Backup(string user, bool withAcc)
        {
            string dir = CharDir();
            Directory.CreateDirectory(dir);
            string file = Path.Combine(dir, U.Safe(user) + "_" + U.Stamp() + ".pzchar");
            using (Sql b = Sql.Open(file, 2))
            {
                b.Exec("ATTACH DATABASE " + Sql.Q(P.PlayersDb()) + " AS s");
                b.Exec("CREATE TABLE networkPlayers AS SELECT * FROM s.networkPlayers WHERE username = " + Sql.Q(user));
                b.Exec("DETACH DATABASE s");
                if (withAcc && File.Exists(P.AccountDb()))
                {
                    b.Exec("ATTACH DATABASE " + Sql.Q(P.AccountDb()) + " AS a");
                    try { b.Exec("CREATE TABLE whitelist AS SELECT * FROM a.whitelist WHERE username = " + Sql.Q(user)); } catch { }
                    b.Exec("DETACH DATABASE a");
                }
            }
            return file;
        }

        public static void Transfer(string destDb, string srcDb, string table, List<string> only)
        {
            using (Sql d = Sql.Open(destDb, 1))
            {
                d.Exec("ATTACH DATABASE " + Sql.Q(srcDb) + " AS b");
                try
                {
                    List<string> dc = d.Columns("main", table);
                    List<string> sc = d.Columns("b", table);
                    if (dc.Count == 0 || sc.Count == 0) throw new Exception(L.T("Tablo bulunamadı: ", "Table not found: ") + table);
                    List<string> common = new List<string>();
                    foreach (string c in sc)
                    {
                        if (!string.Equals(c, "id", StringComparison.OrdinalIgnoreCase) && dc.Contains(c, StringComparer.OrdinalIgnoreCase)) common.Add(c);
                    }
                    string filter = "";
                    if (only != null)
                    {
                        List<string> q = new List<string>();
                        foreach (string u in only) q.Add(Sql.Q(u));
                        filter = " WHERE username IN (" + string.Join(",", q.ToArray()) + ")";
                    }
                    string world = Cfg.ServerName;
                    if (common.Contains("world", StringComparer.OrdinalIgnoreCase))
                    {
                        List<Dictionary<string, string>> w = d.Query("SELECT world FROM main." + table + " LIMIT 1");
                        if (w.Count > 0 && !string.IsNullOrEmpty(G(w[0], "world"))) world = G(w[0], "world");
                    }
                    StringBuilder cols = new StringBuilder();
                    StringBuilder sel = new StringBuilder();
                    foreach (string c in common)
                    {
                        if (cols.Length > 0) { cols.Append(","); sel.Append(","); }
                        cols.Append(c);
                        sel.Append(string.Equals(c, "world", StringComparison.OrdinalIgnoreCase) ? Sql.Q(world) : c);
                    }
                    d.Exec("BEGIN");
                    try
                    {
                        d.Exec("DELETE FROM main." + table + " WHERE username IN (SELECT username FROM b." + table + filter + ")");
                        d.Exec("INSERT INTO main." + table + " (" + cols + ") SELECT " + sel + " FROM b." + table + filter);
                        d.Exec("COMMIT");
                    }
                    catch
                    {
                        try { d.Exec("ROLLBACK"); } catch { }
                        throw;
                    }
                }
                finally
                {
                    try { d.Exec("DETACH DATABASE b"); } catch { }
                }
            }
        }

        public static void Restore(string file)
        {
            bool hasAcc;
            using (Sql s = Sql.Open(file, 0))
            {
                if (!s.HasTable("main", "networkPlayers")) throw new Exception(L.T("Bu dosya geçerli bir karakter yedeği değil.", "This is not a valid character backup."));
                hasAcc = s.HasTable("main", "whitelist");
            }
            if (!File.Exists(P.PlayersDb())) throw new Exception(L.T("Bu sunucunun dünyası henüz oluşturulmamış. Sunucuyu bir kez başlatıp kapat.", "This server's world does not exist yet. Start the server once and stop it."));
            Transfer(P.PlayersDb(), file, "networkPlayers", null);
            if (hasAcc && File.Exists(P.AccountDb())) Transfer(P.AccountDb(), file, "whitelist", null);
        }

        public static void Import(string srcPlayersDb, List<string> users, bool withAcc)
        {
            if (!File.Exists(P.PlayersDb())) throw new Exception(L.T("Bu sunucunun dünyası henüz oluşturulmamış. Sunucuyu bir kez başlatıp kapat.", "This server's world does not exist yet. Start the server once and stop it."));
            Transfer(P.PlayersDb(), srcPlayersDb, "networkPlayers", users);
            if (withAcc && File.Exists(P.AccountDb()))
            {
                string root = srcPlayersDb;
                for (int i = 0; i < 4 && root != null; i++) root = Path.GetDirectoryName(root);
                if (root != null)
                {
                    string src = Path.Combine(Path.Combine(root, "db"), Path.GetFileName(Path.GetDirectoryName(srcPlayersDb)) + ".db");
                    if (File.Exists(src)) Transfer(P.AccountDb(), src, "whitelist", users);
                }
            }
        }

        public static void Delete(string user)
        {
            using (Sql s = Sql.Open(P.PlayersDb(), 1))
                s.Exec("DELETE FROM networkPlayers WHERE username = " + Sql.Q(user));
        }

        public static void SetLevel(string user, string level)
        {
            using (Sql s = Sql.Open(P.AccountDb(), 1))
            {
                List<string> cols = s.Columns("main", "whitelist");
                if (s.Query("SELECT 1 AS x FROM whitelist WHERE lower(username) = lower(" + Sql.Q(user) + ")").Count == 0)
                    throw new Exception(L.T("Bu kullanıcı adıyla bir hesap yok. Oyuncu sunucuya en az bir kez bağlanmış olmalı.", "No account with this username. The player must have joined the server at least once."));
                List<string> set = new List<string>();
                if (cols.Contains("accesslevel", StringComparer.OrdinalIgnoreCase))
                {
                    string val = "''";
                    if (level != null) val = Sql.Q(level);
                    else
                    {
                        foreach (Dictionary<string, string> r in s.Query("SELECT accesslevel FROM whitelist"))
                        {
                            if (r["accesslevel"] == null) { val = "NULL"; break; }
                        }
                    }
                    set.Add("accesslevel = " + val);
                }
                if (cols.Contains("admin", StringComparer.OrdinalIgnoreCase)) set.Add("admin = " + (level == "admin" ? "1" : "0"));
                if (set.Count == 0) throw new Exception(L.T("Hesap tablosunda yetki sütunu bulunamadı.", "No access level column found in the account table."));
                s.Exec("UPDATE whitelist SET " + string.Join(", ", set.ToArray()) + " WHERE lower(username) = lower(" + Sql.Q(user) + ")");
            }
        }
    }

    class WsInfo
    {
        public string Id = "", Title = "", Desc = "", Preview = "";
        public long Size, Updated;
        public bool Ok;
        public List<string> Children = new List<string>();
        public List<string> Tags = new List<string>();
    }

    class WsHit
    {
        public string Id, Title, Img;
    }

    class TimedClient : WebClient
    {
        protected override WebRequest GetWebRequest(Uri address)
        {
            WebRequest r = base.GetWebRequest(address);
            r.Timeout = 25000;
            return r;
        }
    }

    static class Steam
    {
        public static WebClient NewClient()
        {
            WebClient wc = new TimedClient();
            wc.Encoding = Encoding.UTF8;
            wc.Headers[HttpRequestHeader.UserAgent] = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) PZHostSledgehammer";
            wc.Headers[HttpRequestHeader.AcceptLanguage] = "en-US,en;q=0.8";
            return wc;
        }

        static Dictionary<string, object> Dict(object o) { return o as Dictionary<string, object>; }

        static object Val(Dictionary<string, object> d, string k)
        {
            object v;
            if (d != null && d.TryGetValue(k, out v)) return v;
            return null;
        }

        static string Str(Dictionary<string, object> d, string k)
        {
            object v = Val(d, k);
            return v == null ? "" : Convert.ToString(v);
        }

        static long Num(Dictionary<string, object> d, string k)
        {
            long n;
            return long.TryParse(Str(d, k), out n) ? n : 0;
        }

        static List<object> Arr(object o)
        {
            List<object> l = new List<object>();
            System.Collections.IEnumerable en = o as System.Collections.IEnumerable;
            if (en == null || o is string) return l;
            foreach (object x in en) l.Add(x);
            return l;
        }

        public static Dictionary<string, WsInfo> Details(List<string> ids)
        {
            Dictionary<string, WsInfo> res = new Dictionary<string, WsInfo>();
            for (int off = 0; off < ids.Count; off += 40)
            {
                List<string> part = ids.GetRange(off, Math.Min(40, ids.Count - off));
                NameValueCollection nv = new NameValueCollection();
                nv.Add("itemcount", part.Count.ToString());
                for (int i = 0; i < part.Count; i++) nv.Add("publishedfileids[" + i + "]", part[i]);
                string json;
                using (WebClient wc = NewClient())
                {
                    byte[] b = wc.UploadValues("https://api.steampowered.com/ISteamRemoteStorage/GetPublishedFileDetails/v1/", "POST", nv);
                    json = Encoding.UTF8.GetString(b);
                }
                JavaScriptSerializer js = new JavaScriptSerializer();
                js.MaxJsonLength = int.MaxValue;
                Dictionary<string, object> root = Dict(js.DeserializeObject(json));
                Dictionary<string, object> resp = Dict(Val(root, "response"));
                foreach (object o in Arr(Val(resp, "publishedfiledetails")))
                {
                    Dictionary<string, object> d = Dict(o);
                    if (d == null) continue;
                    WsInfo w = new WsInfo();
                    w.Id = Str(d, "publishedfileid");
                    w.Ok = Str(d, "result") == "1";
                    w.Title = Str(d, "title");
                    w.Desc = Str(d, "description");
                    w.Preview = Str(d, "preview_url");
                    w.Size = Num(d, "file_size");
                    w.Updated = Num(d, "time_updated");
                    foreach (object t in Arr(Val(d, "tags")))
                    {
                        string tg = Str(Dict(t), "tag");
                        if (tg.Length > 0) w.Tags.Add(tg);
                    }
                    foreach (object c in Arr(Val(d, "children")))
                    {
                        string cid = Str(Dict(c), "publishedfileid");
                        if (cid.Length > 0) w.Children.Add(cid);
                    }
                    if (w.Id.Length > 0) res[w.Id] = w;
                }
            }
            return res;
        }

        public static List<WsHit> Search(string q, string tag, int page)
        {
            string url = "https://steamcommunity.com/workshop/browse/?appid=108600&section=readytouseitems&childpublishedfileid=0&numperpage=30&p=" + page;
            if (q.Length > 0) url += "&searchtext=" + Uri.EscapeDataString(q) + "&browsesort=textsearch&actualsort=textsearch";
            else url += "&browsesort=trend&actualsort=trend&days=-1";
            if (tag.Length > 0) url += "&requiredtags%5B0%5D=" + Uri.EscapeDataString(tag);
            string html;
            using (WebClient wc = NewClient()) html = wc.DownloadString(url);

            List<WsHit> hits = new List<WsHit>();
            HashSet<string> seen = new HashSet<string>();
            string[] segs = Regex.Split(html, "class=\"workshopItem\\s*\"");
            for (int i = 1; i < segs.Length; i++)
            {
                string s = segs[i];
                Match mi = Regex.Match(s, "data-publishedfileid=\"(\\d+)\"");
                if (!mi.Success) mi = Regex.Match(s, "filedetails/\\?id=(\\d+)");
                if (!mi.Success) continue;
                string id = mi.Groups[1].Value;
                if (!seen.Add(id)) continue;
                Match mt = Regex.Match(s, "workshopItemTitle[^>]*>\\s*(?:<[^>]+>\\s*)*([^<]+)");
                Match mm = Regex.Match(s, "workshopItemPreviewImage[^>]*src=\"([^\"]+)\"");
                WsHit h = new WsHit();
                h.Id = id;
                h.Title = mt.Success ? WebUtility.HtmlDecode(mt.Groups[1].Value.Trim()) : id;
                h.Img = mm.Success ? WebUtility.HtmlDecode(mm.Groups[1].Value) : "";
                hits.Add(h);
            }
            return hits;
        }

        public static string ContentDir(string wsId)
        {
            return Path.Combine(Cfg.ServerDir, "steamapps\\workshop\\content\\108600\\" + wsId);
        }

        public static List<string> ModIdsFromDisk(string wsId)
        {
            List<string> ids = new List<string>();
            try
            {
                string dir = ContentDir(wsId);
                if (!Directory.Exists(dir)) return ids;
                foreach (string f in Directory.GetFiles(dir, "mod.info", SearchOption.AllDirectories))
                {
                    foreach (string line in File.ReadAllLines(f))
                    {
                        Match m = Regex.Match(line, @"^\s*id\s*=\s*(.+?)\s*$", RegexOptions.IgnoreCase);
                        if (m.Success)
                        {
                            string v = m.Groups[1].Value;
                            if (!ids.Contains(v)) ids.Add(v);
                            break;
                        }
                    }
                }
            }
            catch { }
            return ids;
        }

        public static List<string> ModIdsFromDescription(string desc)
        {
            List<string> ids = new List<string>();
            if (desc == null) return ids;
            foreach (Match m in Regex.Matches(desc, @"Mod\s*ID\s*[:=]\s*([^\r\n\[<]+)", RegexOptions.IgnoreCase))
            {
                foreach (string p in m.Groups[1].Value.Split(';'))
                {
                    string v = p.Trim().Trim('.', ' ');
                    if (v.Length > 0 && v.Length < 80 && !ids.Contains(v)) ids.Add(v);
                }
            }
            return ids;
        }

        public static string StripBb(string s)
        {
            if (s == null) return "";
            s = Regex.Replace(s, @"\[/?[^\]\r\n]{1,60}\]", "");
            s = s.Replace("\r\n", "\n").Replace("\r", "\n").Replace("\n", "\r\n");
            if (s.Length > 2500) s = s.Substring(0, 2500) + " ...";
            return s.Trim();
        }

        static readonly Dictionary<string, byte[]> imgCache = new Dictionary<string, byte[]>();

        public static Image LoadImage(string url)
        {
            if (url == null || !url.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) throw new Exception("blocked");
            byte[] cached;
            lock (imgCache) { imgCache.TryGetValue(url, out cached); }
            if (cached != null)
            {
                using (MemoryStream cms = new MemoryStream(cached))
                using (Image cim = Image.FromStream(cms)) return new Bitmap(cim);
            }
            using (WebClient wc = NewClient())
            {
                MemoryStream ms = new MemoryStream();
                using (Stream rs = wc.OpenRead(url))
                {
                    byte[] buf = new byte[16384];
                    int n;
                    while ((n = rs.Read(buf, 0, buf.Length)) > 0)
                    {
                        ms.Write(buf, 0, n);
                        if (ms.Length > 8 * 1024 * 1024) { ms.Dispose(); throw new Exception("too large"); }
                    }
                }
                lock (imgCache)
                {
                    if (imgCache.Count >= 64) imgCache.Clear();
                    imgCache[url] = ms.ToArray();
                }
                ms.Position = 0;
                using (ms)
                using (Image im = Image.FromStream(ms))
                {
                    return new Bitmap(im);
                }
            }
        }

        public static string PublicIp()
        {
            using (WebClient wc = NewClient()) return wc.DownloadString("https://api.ipify.org").Trim();
        }
    }

    static class Workshop
    {
        public static List<string> ReadIds()
        {
            List<string> l = new List<string>();
            try
            {
                string v;
                IniFile ini = IniFile.Load(P.Ini());
                if (ini.TryGet("WorkshopItems", out v))
                {
                    foreach (string p in v.Split(';'))
                    {
                        string s = p.Trim();
                        if (s.Length > 0 && !l.Contains(s)) l.Add(s);
                    }
                }
            }
            catch { }
            return l;
        }

        public static Dictionary<string, long> LocalTimes()
        {
            Dictionary<string, long> res = new Dictionary<string, long>();
            try
            {
                string f = Path.Combine(Cfg.ServerDir, "steamapps\\workshop\\appworkshop_108600.acf");
                if (!File.Exists(f)) return res;
                string t = File.ReadAllText(f);
                int a = t.IndexOf("\"WorkshopItemsInstalled\"", StringComparison.Ordinal);
                if (a < 0) return res;
                int b = t.IndexOf("\"WorkshopItemDetails\"", a, StringComparison.Ordinal);
                string sec = b > a ? t.Substring(a, b - a) : t.Substring(a);
                foreach (Match m in Regex.Matches(sec, "\"(\\d{5,})\"\\s*\\{([^{}]*)\\}"))
                {
                    Match tm = Regex.Match(m.Groups[2].Value, "\"timeupdated\"\\s*\"(\\d+)\"");
                    if (tm.Success) res[m.Groups[1].Value] = long.Parse(tm.Groups[1].Value);
                }
            }
            catch { }
            return res;
        }

        public static List<string> Outdated(List<string> ids, Dictionary<string, WsInfo> details, Dictionary<string, long> local)
        {
            List<string> need = new List<string>();
            foreach (string id in ids)
            {
                WsInfo w;
                if (!details.TryGetValue(id, out w) || !w.Ok) continue;
                long l;
                if (!local.TryGetValue(id, out l) || w.Updated > l) need.Add(id);
            }
            return need;
        }

        public static void Download(List<string> ids)
        {
            if (ids.Count == 0) return;
            StringBuilder a = new StringBuilder("+force_install_dir \"" + Cfg.ServerDir + "\" +login anonymous");
            foreach (string id in ids) a.Append(" +workshop_download_item 108600 " + id);
            a.Append(" +quit");
            MainForm.I.RunStreaming(Cfg.SteamCmd, a.ToString());
        }
    }
}
