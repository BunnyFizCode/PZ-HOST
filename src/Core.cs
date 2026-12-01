using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Security.Cryptography;

[assembly: AssemblyTitle("PZ-Host Sledgehammer")]
[assembly: AssemblyProduct("PZ-Host Sledgehammer")]
[assembly: AssemblyCompany("BunnyFiz")]
[assembly: AssemblyCopyright("Made by BunnyFiz")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]

namespace PZHost
{
    static class App
    {
        public const string Name = "PZ-Host Sledgehammer";
        public const string Version = "1.0.0";
        public const string Author = "BunnyFiz";
    }

    static class L
    {
        public static bool En;
        public static string T(string tr, string en) { return En ? en : tr; }
    }

    static class Native
    {
        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
        public static extern int SetWindowTheme(IntPtr h, string a, string b);

        [DllImport("dwmapi.dll")]
        public static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int v, int size);

        [DllImport("gdi32.dll")]
        public static extern IntPtr CreateRoundRectRgn(int a, int b, int c, int d, int e, int f);

        [StructLayout(LayoutKind.Sequential)]
        public struct MemStat
        {
            public uint Length;
            public uint Load;
            public ulong TotalPhys;
            public ulong AvailPhys;
            public ulong TotalPage;
            public ulong AvailPage;
            public ulong TotalVirtual;
            public ulong AvailVirtual;
            public ulong AvailExt;
        }

        [DllImport("kernel32.dll")]
        public static extern bool GlobalMemoryStatusEx(ref MemStat m);

        public static double TotalRamGb()
        {
            try
            {
                MemStat m = new MemStat();
                m.Length = (uint)Marshal.SizeOf(typeof(MemStat));
                if (GlobalMemoryStatusEx(ref m)) return m.TotalPhys / 1073741824.0;
            }
            catch { }
            return 0;
        }
    }

    static class AppLog
    {
        static readonly object gate = new object();

        public static void W(string msg)
        {
            try
            {
                lock (gate)
                {
                    string p = Path.Combine(Cfg.AppDir, "app.log");
                    FileInfo fi = new FileInfo(p);
                    if (fi.Exists && fi.Length > 1048576)
                    {
                        string o = p + ".old";
                        if (File.Exists(o)) File.Delete(o);
                        File.Move(p, o);
                    }
                    File.AppendAllText(p, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + msg + "\r\n", new UTF8Encoding(false));
                }
            }
            catch { }
        }

        public static void W(string where, Exception ex)
        {
            W(where + ": " + ex.GetType().Name + ": " + ex.Message + (ex.StackTrace != null ? "\r\n" + ex.StackTrace : ""));
        }
    }

    static class Cfg
    {
        public static string AppDir;
        public static string ServerDir = @"C:\pzserver";
        public static string ZomboidDir;
        public static string ServerName = "servertest";
        public static string BackupDir;
        public static string SteamCmd = @"C:\steamcmd\steamcmd.exe";
        public static string Beta = "";
        public static string RadminNet = "";
        public static string RadminPass = "";
        public static bool CgNat = true;
        public static bool AutoUpdateMods = false;
        public static bool SeparateWindow = false;
        public static int BackupEveryMin = 0;
        public static int BackupKeep = 10;

        public static bool SafeToken(string s)
        {
            return s != null && System.Text.RegularExpressions.Regex.IsMatch(s, @"^[A-Za-z0-9_.\-]{1,64}$");
        }

        static string Protect(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            try { return "dpapi:" + Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(s), null, DataProtectionScope.CurrentUser)); }
            catch { return s; }
        }

        static string Unprotect(string s)
        {
            if (s == null || !s.StartsWith("dpapi:")) return s ?? "";
            try { return Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(s.Substring(6)), null, DataProtectionScope.CurrentUser)); }
            catch { return ""; }
        }

        public static string SettingsPath { get { return Path.Combine(AppDir, "settings.ini"); } }
        public static string MapPath { get { return Path.Combine(AppDir, "modmap.txt"); } }
        public static bool Exists { get { return File.Exists(SettingsPath); } }

        static Cfg()
        {
            AppDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), App.Name);
            try { Directory.CreateDirectory(AppDir); } catch { }
            ZomboidDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Zomboid");
            BackupDir = Path.Combine(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), App.Name), "Backups");
            L.En = !string.Equals(CultureInfo.CurrentUICulture.TwoLetterISOLanguageName, "tr", StringComparison.OrdinalIgnoreCase);
        }

        public static void Load()
        {
            try
            {
                if (!File.Exists(SettingsPath)) return;
                foreach (string line in File.ReadAllLines(SettingsPath, Encoding.UTF8))
                {
                    int i = line.IndexOf('=');
                    if (i <= 0) continue;
                    string k = line.Substring(0, i).Trim();
                    string v = line.Substring(i + 1).Trim();
                    switch (k)
                    {
                        case "Language": L.En = (v == "en"); break;
                        case "ServerDir": if (v.Length > 0) ServerDir = v; break;
                        case "ZomboidDir": if (v.Length > 0) ZomboidDir = v; break;
                        case "ServerName": if (SafeToken(v)) ServerName = v; break;
                        case "BackupDir": if (v.Length > 0) BackupDir = v; break;
                        case "SteamCmd": if (v.Length > 0) SteamCmd = v; break;
                        case "Beta": if (v.Length == 0 || SafeToken(v)) Beta = v; break;
                        case "RadminNet": RadminNet = v; break;
                        case "RadminPass": RadminPass = Unprotect(v); break;
                        case "CgNat": CgNat = (v == "1"); break;
                        case "AutoUpdateMods": AutoUpdateMods = (v == "1"); break;
                        case "SeparateWindow": SeparateWindow = (v == "1"); break;
                        case "BackupEveryMin": { int x; if (int.TryParse(v, out x) && x >= 0 && x <= 1440) BackupEveryMin = x; break; }
                        case "BackupKeep": { int y; if (int.TryParse(v, out y) && y >= 1 && y <= 500) BackupKeep = y; break; }
                    }
                }
            }
            catch (Exception ex) { AppLog.W("Cfg.Load", ex); }
        }

        public static void Save()
        {
            try
            {
                List<string> o = new List<string>();
                o.Add("Language=" + (L.En ? "en" : "tr"));
                o.Add("ServerDir=" + ServerDir);
                o.Add("ZomboidDir=" + ZomboidDir);
                o.Add("ServerName=" + ServerName);
                o.Add("BackupDir=" + BackupDir);
                o.Add("SteamCmd=" + SteamCmd);
                o.Add("Beta=" + Beta);
                o.Add("RadminNet=" + RadminNet);
                o.Add("RadminPass=" + Protect(RadminPass));
                o.Add("CgNat=" + (CgNat ? "1" : "0"));
                o.Add("AutoUpdateMods=" + (AutoUpdateMods ? "1" : "0"));
                o.Add("SeparateWindow=" + (SeparateWindow ? "1" : "0"));
                o.Add("BackupEveryMin=" + BackupEveryMin);
                o.Add("BackupKeep=" + BackupKeep);
                File.WriteAllLines(SettingsPath, o.ToArray(), new UTF8Encoding(false));
            }
            catch (Exception ex) { AppLog.W("Cfg.Save", ex); }
        }
    }

    static class P
    {
        public static string Ini() { return Path.Combine(Cfg.ZomboidDir, "Server\\" + Cfg.ServerName + ".ini"); }
        public static string Sandbox() { return Path.Combine(Cfg.ZomboidDir, "Server\\" + Cfg.ServerName + "_SandboxVars.lua"); }
        public static string WorldRoot() { return Path.Combine(Cfg.ZomboidDir, "Saves\\Multiplayer"); }
        public static string World() { return Path.Combine(WorldRoot(), Cfg.ServerName); }
        public static string DbDir() { return Path.Combine(Cfg.ZomboidDir, "db"); }
        public static string PlayersDb() { return Path.Combine(World(), "players.db"); }
        public static string AccountDb() { return Path.Combine(DbDir(), Cfg.ServerName + ".db"); }
        public static string StartBat() { return Path.Combine(Cfg.ServerDir, "StartServer64.bat"); }

        public static List<string> WorldDirs()
        {
            List<string> l = new List<string>();
            string a = World();
            string b = Path.Combine(WorldRoot(), Cfg.ServerName + "_player");
            if (Directory.Exists(a)) l.Add(a);
            if (Directory.Exists(b)) l.Add(b);
            return l;
        }

        public static List<string> AccountFiles()
        {
            List<string> l = new List<string>();
            if (!Directory.Exists(DbDir())) return l;
            foreach (string f in Directory.GetFiles(DbDir(), Cfg.ServerName + ".db*"))
            {
                string n = Path.GetFileName(f);
                if (n == Cfg.ServerName + ".db" || n.StartsWith(Cfg.ServerName + ".db-")) l.Add(f);
            }
            return l;
        }

        public static List<string> ServerCfgFiles()
        {
            List<string> l = new List<string>();
            string d = Path.Combine(Cfg.ZomboidDir, "Server");
            if (!Directory.Exists(d)) return l;
            foreach (string f in Directory.GetFiles(d, Cfg.ServerName + "*"))
            {
                string n = Path.GetFileName(f);
                if (n == Cfg.ServerName + ".ini" || n.StartsWith(Cfg.ServerName + "_")) l.Add(f);
            }
            return l;
        }

        public static List<string> PlayerDbFiles()
        {
            List<string> l = new List<string>();
            if (!Directory.Exists(World())) return l;
            foreach (string f in Directory.GetFiles(World(), "players.db*")) l.Add(f);
            return l;
        }
    }

    static class U
    {
        public static string Size(long b)
        {
            if (b < 1024) return b + " B";
            if (b < 1024L * 1024) return (b / 1024.0).ToString("0.#") + " KB";
            if (b < 1024L * 1024 * 1024) return (b / 1048576.0).ToString("0.#") + " MB";
            return (b / 1073741824.0).ToString("0.##") + " GB";
        }

        public static long DirSize(string dir)
        {
            long t = 0;
            try
            {
                foreach (string f in Directory.GetFiles(dir, "*", SearchOption.AllDirectories))
                {
                    try { t += new FileInfo(f).Length; } catch { }
                }
            }
            catch { }
            return t;
        }

        public static void EmptyDir(string dir)
        {
            foreach (string f in Directory.GetFiles(dir)) { File.SetAttributes(f, FileAttributes.Normal); File.Delete(f); }
            foreach (string d in Directory.GetDirectories(dir)) Directory.Delete(d, true);
        }

        public static void DeleteDirSafe(string dir) { if (Directory.Exists(dir)) Directory.Delete(dir, true); }

        public static void DeleteFileSafe(string f)
        {
            if (File.Exists(f)) { File.SetAttributes(f, FileAttributes.Normal); File.Delete(f); }
        }

        public static string Stamp() { return DateTime.Now.ToString("yyyyMMdd_HHmmss"); }

        public static string UnixDate(long secs)
        {
            if (secs <= 0) return "";
            return new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddSeconds(secs).ToLocalTime().ToString("dd.MM.yyyy");
        }

        public static string Safe(string s)
        {
            foreach (char c in Path.GetInvalidFileNameChars()) s = s.Replace(c, '_');
            return s;
        }
    }

    static class Res
    {
        public static Image Logo()
        {
            try
            {
                using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("PZHost.Logo.png"))
                {
                    if (s == null) return null;
                    using (Image im = Image.FromStream(s)) return new Bitmap(im);
                }
            }
            catch { return null; }
        }
    }
}
