using System;
using System.Net;
using System.Threading;
using System.Windows.Forms;

namespace PZHost
{
    static class Program
    {
        [STAThread]
        static void Main(string[] args)
        {
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += delegate(object sender, ThreadExceptionEventArgs ev)
            {
                AppLog.W("UI", ev.Exception);
                try { MessageBox.Show(L.T("Beklenmeyen bir hata oluştu ve günlüğe yazıldı:\n", "An unexpected error occurred and was written to the log:\n") + ev.Exception.Message, App.Name, MessageBoxButtons.OK, MessageBoxIcon.Warning); } catch { }
            };
            AppDomain.CurrentDomain.UnhandledException += delegate(object sender, UnhandledExceptionEventArgs ev)
            {
                Exception ex = ev.ExceptionObject as Exception;
                if (ex != null) AppLog.W("Fatal", ex);
            };
            try { ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072 | (SecurityProtocolType)768 | (SecurityProtocolType)192; } catch { }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Cfg.Load();

            bool restarted = args.Length > 0 && args[0] == "--restarted";
            Mutex guard = new Mutex(false, "Local\\PZHostSledgehammer");
            bool owned = false;
            try { owned = guard.WaitOne(restarted ? 8000 : 0); }
            catch (AbandonedMutexException) { owned = true; }
            if (!owned)
            {
                MessageBox.Show(L.T("Uygulama zaten çalışıyor.", "The application is already running."), App.Name, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            Application.Run(new MainForm());
            try { guard.ReleaseMutex(); } catch { }
        }
    }
}
