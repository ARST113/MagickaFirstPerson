// Equivalent to Launch-Preview.ps1, for app launch APIs without WorkingDirectory.
// Starts only the existing isolated Magicka executable; no shell or input injection.
using System;
using System.Diagnostics;
using System.IO;
class LaunchUserSession
{
    [STAThread]
    static void Main()
    {
        const string root = @"D:\SteamLibrary\steamapps\common\Magicka\FirstPersonMod";
        string log = Path.Combine(root, @"research\codex_game_test_20261109\user_session_launch.log");
        try
        {
            string run = Path.Combine(root, @"dist\rooms_integration_20261109_codex_r2\game_test");
            ProcessStartInfo start = new ProcessStartInfo(Path.Combine(run, "Magicka.exe"), "-window");
            start.WorkingDirectory = run;
            start.UseShellExecute = false;
            start.EnvironmentVariables["SteamAppId"] = "42910";
            start.EnvironmentVariables["SteamGameId"] = "42910";
            File.AppendAllText(log, DateTime.UtcNow.ToString("o") + " start; cwd=" + run +
                "; launcher_session=" + Process.GetCurrentProcess().SessionId + Environment.NewLine);
            using (Process game = Process.Start(start))
            {
                File.AppendAllText(log, "game_pid=" + game.Id + "; game_session=" + game.SessionId + Environment.NewLine);
                game.WaitForExit();
                File.AppendAllText(log, DateTime.UtcNow.ToString("o") + " exit=" + game.ExitCode + Environment.NewLine);
            }
        }
        catch (Exception error) { File.AppendAllText(log, error.ToString() + Environment.NewLine); }
    }
}
