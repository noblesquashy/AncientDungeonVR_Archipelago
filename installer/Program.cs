using System;
using System.Net;
using System.Windows.Forms;

namespace ADVRSetup
{
    static class Program
    {
        [STAThread]
        static void Main()
        {
            // GitHub (the MelonLoader download) only speaks TLS 1.2+.
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            var args = Environment.GetCommandLineArgs();
            // Development: "--snapshot <folder>" draws both tabs into PNGs (the form paints itself, nothing is
            // read from the screen) and exits.
            if (args.Length >= 3 && args[1] == "--snapshot") { MainForm.Snapshot(args[2]); return; }
            // Development: "--selftest <folder with an Ancient_Dungeon.exe>" runs every install step on that folder
            // and writes selftest.log next to it. Never point it at a real game folder.
            if (args.Length >= 3 && args[1] == "--selftest") { SelfTest(args[2]); return; }
            Application.Run(new MainForm());
        }

        static void SelfTest(string dir)
        {
            var log = new System.Collections.Generic.List<string>();
            void L(string t) { lock (log) log.Add("LOG: " + t); }
            void S(string label)
            {
                var st = Game.Read(dir);
                lock (log) log.Add($"{label} -> MelonLoader={st.MelonLoader} on={st.LoaderOn} off={st.LoaderOff} plugin={st.Plugin}");
            }
            try
            {
                S("empty");
                Game.InstallMelonLoader(dir, _ => { }, L).Wait();
                Game.InstallPlugin(dir, L); S("installed");
                Game.SetMode(dir, false, L); S("vanilla");
                Game.InstallMelonLoader(dir, _ => { }, L).Wait(); S("MelonLoader reinstalled while vanilla");
                Game.SetMode(dir, true, L); S("archipelago");
                Game.RemovePlugin(dir, L); S("removed");
            }
            catch (Exception e) { log.Add("ERROR: " + e); }
            System.IO.File.WriteAllLines(System.IO.Path.Combine(System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(dir)), "selftest.log"), log);
        }
    }
}
