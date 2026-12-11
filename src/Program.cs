// Bark Park - program start.

using System;
using System.Windows.Forms;

[assembly: System.Reflection.AssemblyTitle("Bark Park")]
[assembly: System.Reflection.AssemblyProduct("Bark Park")]
[assembly: System.Reflection.AssemblyVersion("2.1.0.0")]
[assembly: System.Reflection.AssemblyFileVersion("2.1.0.0")]

namespace BarkPark
{
    static class Program
    {
        /// <summary>Set by a second copy of Bark Park, to ask the first to show its window.</summary>
        internal static System.Threading.EventWaitHandle ShowSignal;
        static System.Threading.Mutex _only;

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        static extern bool SetProcessDPIAware();

        [STAThread]
        static void Main()
        {
            // Only one Bark Park at a time: a second start just shows the first one's window.
            bool first;
            _only = new System.Threading.Mutex(true, @"Local\BarkParkOnlyOne", out first);
            ShowSignal = new System.Threading.EventWaitHandle(false, System.Threading.EventResetMode.AutoReset, @"Local\BarkParkShowWindow");
            if (!first) { ShowSignal.Set(); return; }
            try { if (Environment.OSVersion.Platform == PlatformID.Win32NT) SetProcessDPIAware(); } catch { }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.ThreadException += (s, e) =>
            {
                try
                {
                    var folder = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Bark Park");
                    System.IO.Directory.CreateDirectory(folder);
                    System.IO.File.AppendAllText(System.IO.Path.Combine(folder, "errors.txt"), DateTime.Now + "\r\n" + e.Exception + "\r\n\r\n");
                }
                catch (Exception) { }
                MessageBox.Show(S.Crash(e.Exception.Message), S.AppName);
            };
            // No main window is given to Run, so nothing is shown unless Bark Park asks for it.
            var form = new MainForm();
            form.Prepare();
            Application.Run(new ApplicationContext());
        }
    }
}
