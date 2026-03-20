using System;
using System.Linq;
using System.Windows.Forms;

namespace DSTCO
{
    static class Program
    {
        [STAThread]
        static int Main(string[] args)
        {
            // CLI mode — any arg starting with -- (except --minimized)
            if (args.Length > 0 && args[0].StartsWith("--") && args[0] != "--minimized")
            {
                AttachConsole(-1);
                var result = CliHandler.Run(args);
                FreeConsole();
                return result;
            }

            // GUI mode
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
            return 0;
        }

        [System.Runtime.InteropServices.DllImport("kernel32.dll")]
        private static extern bool AttachConsole(int dwProcessId);

        [System.Runtime.InteropServices.DllImport("kernel32.dll")]
        private static extern bool FreeConsole();

        [System.Runtime.InteropServices.DllImport("kernel32.dll")]
        private static extern bool AllocConsole();
    }
}
