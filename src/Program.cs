// Bark Park - program start.

using System;
using System.Windows.Forms;

[assembly: System.Reflection.AssemblyTitle("Bark Park")]
[assembly: System.Reflection.AssemblyProduct("Bark Park")]
[assembly: System.Reflection.AssemblyVersion("1.7.0.0")]
[assembly: System.Reflection.AssemblyFileVersion("1.7.0.0")]

namespace BarkPark
{
    static class Program
    {
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        static extern bool SetProcessDPIAware();

        [STAThread]
        static void Main()
        {
            try { if (Environment.OSVersion.Platform == PlatformID.Win32NT) SetProcessDPIAware(); } catch { }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.ThreadException += (s, e) => MessageBox.Show(S.Crash(e.Exception.Message), S.AppName);
            Application.Run(new MainForm());
        }
    }
}
