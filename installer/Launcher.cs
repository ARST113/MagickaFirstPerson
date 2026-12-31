using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyTitle("Magicka FPS")]
[assembly: AssemblyDescription("Запуск Magicka от первого лица")]
[assembly: AssemblyProduct("Magicka FPS")]
[assembly: AssemblyInformationalVersion("@BUILD@")]

internal static class Launcher
{
    // Build-Launcher.ps1 supplies the version for the optional second copy of
    // this executable at the top level of FirstPersonMod.
    private const string Release = "@BUILD@";
    private const string GameHash = "C3A4C4A41D457B02F110AF9E9BD41E5D782D0F02943A18EF662F143F99096D32";
    private const string EngineHash = "D1C6DCE40E16D7B0B45C2BA2A4B501C9220BF57D67AC5E1ED2BEBA375CF436C1";
    private const string Title = "Magicka FPS";

    [STAThread]
    private static int Main(string[] args)
    {
        bool check = Array.Exists(args, delegate(string a) { return a == "--check"; });
        bool classic = false;
        try
        {
            foreach (string arg in args)
            {
                if (arg == "--classic-controls") classic = true;
                else if (arg != "--check")
                    throw new ArgumentException("Поддерживаются только --check и --classic-controls.");
            }

            // Serialize repeat clicks during the gap between validation and
            // process creation. Never close an existing instance.
            bool created;
            using (Mutex gate = new Mutex(false, @"Local\MagickaFPS.Start", out created))
            {
                if (!created || AlreadyRunning())
                    throw new InvalidOperationException("Magicka уже запущена. Закройте игру перед повторным запуском.");
                string game = ResolveGameDirectory();
                bool fullscreen;
                Size client = ReadDisplay(game, out fullscreen);
                if (check) return 0;
                SetLogicalCoordinates();
                Rectangle work = Screen.PrimaryScreen.WorkingArea;
                ProcessStartInfo start = new ProcessStartInfo(Path.Combine(game, "Magicka.exe"),
                    fullscreen ? "" : "-window");
                start.WorkingDirectory = game;
                start.UseShellExecute = false;
                start.EnvironmentVariables["SteamAppId"] = "42910";
                start.EnvironmentVariables["SteamGameId"] = "42910";
                if (classic) start.EnvironmentVariables.Remove("MAGICKA_SPELL_CHAIN");
                else start.EnvironmentVariables["MAGICKA_SPELL_CHAIN"] = "1";
                using (Process child = Process.Start(start))
                {
                    if (child == null)
                        throw new InvalidOperationException("Не удалось запустить Magicka. Откройте Steam и повторите попытку.");
                    PlaceGame(child, work, client, fullscreen);
                }
            }
            return 0;
        }
        catch (Exception ex)
        {
            if (!check) MessageBox.Show(ex.Message, Title, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return 1;
        }
    }

    private static bool AlreadyRunning()
    {
        Process[] existing = Process.GetProcessesByName("Magicka");
        foreach (Process game in existing) game.Dispose();
        return existing.Length != 0;
    }

    private static void Require(string path, bool directory, bool allowJunction)
    {
        bool found = directory ? Directory.Exists(path) : File.Exists(path);
        if (!found || (!allowJunction && (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0))
            throw new InvalidOperationException("Не удалось найти компонент отдельной копии игры.\n\n" +
                path + "\n\nПовторите установку с помощью Magicka-FPS-Setup.exe.");
    }

    private static void Verify(string path, string expected)
    {
        using (SHA256 algorithm = SHA256.Create())
        using (FileStream stream = File.OpenRead(path))
        {
            string hash = BitConverter.ToString(algorithm.ComputeHash(stream)).Replace("-", "");
            if (hash != expected)
                throw new InvalidOperationException("Файл " + Path.GetFileName(path) +
                    " не соответствует сборке " + Release + ". Повторите установку мода.");
        }
    }

    private static string ResolveGameDirectory()
    {
        string root = AppDomain.CurrentDomain.BaseDirectory;
        string game = Path.Combine(root, "game_test");
        if (!Directory.Exists(game))
            game = Path.Combine(root, "dist", "fps_" + Release.ToLowerInvariant(), "game_test");
        Require(game, true, false);
        Require(Path.Combine(game, "SaveData"), true, false);
        Require(Path.Combine(game, "Content"), true, true);
        Require(Path.Combine(game, "Cursors"), true, true);
        foreach (string name in new string[] { "Magicka.exe", "PolygonHead.dll", "MagickaFirstPerson.dll",
            "MagickaFirstPerson.ini", "Magicka.exe.config", "steam_api.dll", "XNAnimation.dll" })
            Require(Path.Combine(game, name), false, false);
        Verify(Path.Combine(game, "Magicka.exe"), GameHash);
        Verify(Path.Combine(game, "PolygonHead.dll"), EngineHash);
        return game;
    }

    // Only the display header of the staged profile is read. A new copy
    // without settings can use the game's own first-run defaults.
    private static Size ReadDisplay(string game, out bool fullscreen)
    {
        fullscreen = false;
        string path = Path.Combine(game, "SaveData", "Settings.sav");
        if (!File.Exists(path)) return Size.Empty;
        Require(path, false, false);
        using (BinaryReader input = new BinaryReader(File.OpenRead(path)))
        {
            if (input.ReadString() != "1.10.4.2" || input.ReadBytes(15).Length != 15 ||
                input.BaseStream.Length - input.BaseStream.Position < 7)
                throw new InvalidDataException("Проверьте версию Settings.sav в папке мода. Нужна Magicka 1.10.4.2.");
            int width = input.ReadInt16(), height = input.ReadInt16(), refresh = input.ReadInt16();
            fullscreen = input.ReadBoolean();
            if (width <= 0 || height <= 0 || refresh <= 0)
                throw new InvalidDataException("Проверьте разрешение и частоту экрана в настройках Magicka.");
            return new Size(width, height);
        }
    }

    // XNA chooses its adapter early, while the WinForms HWND is still
    // hidden. Use the same logical coordinates as this legacy game.
    [DllImport("user32.dll")] private static extern bool SetProcessDpiAwarenessContext(IntPtr context);
    private static void SetLogicalCoordinates()
    {
        try { SetProcessDpiAwarenessContext(new IntPtr(-1)); }
        catch (EntryPointNotFoundException) { } // Framework apps already default to DPI unaware.
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect
    {
        internal int Left, Top, Right, Bottom;
        internal int Width { get { return Right - Left; } }
        internal int Height { get { return Bottom - Top; } }
    }
    private delegate bool WindowVisitor(IntPtr hwnd, IntPtr context);
    [DllImport("user32.dll")] private static extern bool EnumWindows(WindowVisitor visitor, IntPtr context);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);
    [DllImport("user32.dll")] private static extern IntPtr GetWindow(IntPtr hwnd, uint command);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassName(IntPtr hwnd, StringBuilder name, int capacity);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hwnd, out Rect bounds);
    [DllImport("user32.dll")] private static extern bool GetClientRect(IntPtr hwnd, out Rect client);
    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int w, int h, uint flags);

    private static IntPtr GameWindow(int id)
    {
        IntPtr result = IntPtr.Zero;
        long largest = -1;
        EnumWindows(delegate(IntPtr handle, IntPtr unused)
        {
            uint owner;
            GetWindowThreadProcessId(handle, out owner);
            if (owner != id || GetWindow(handle, 4) != IntPtr.Zero) return true; // GW_OWNER
            StringBuilder name = new StringBuilder(128);
            GetClassName(handle, name, name.Capacity);
            Rect r;
            if (name.ToString().StartsWith("WindowsForms10.Window", StringComparison.Ordinal) &&
                GetWindowRect(handle, out r) && (long)r.Width * r.Height > largest)
            {
                result = handle;
                largest = (long)r.Width * r.Height;
            }
            return true;
        }, IntPtr.Zero);
        return result;
    }

    private static void PlaceGame(Process child, Rectangle work, Size client, bool fullscreen)
    {
        Stopwatch timer = Stopwatch.StartNew();
        IntPtr hwnd = IntPtr.Zero;
        while (!child.HasExited && timer.ElapsedMilliseconds < 20000)
        {
            hwnd = GameWindow(child.Id);
            if (hwnd != IntPtr.Zero) break;
            Thread.Sleep(3);
        }
        if (hwnd == IntPtr.Zero && !child.HasExited)
            throw new InvalidOperationException("Окно Magicka ещё не появилось. Проверьте Steam и дождитесь загрузки игры.");
        timer.Restart();
        bool first = true;
        while (!child.HasExited && timer.ElapsedMilliseconds < 3500)
        {
            uint owner;
            Rect outer, inner;
            GetWindowThreadProcessId(hwnd, out owner);
            if (owner != child.Id)
            {
                hwnd = GameWindow(child.Id);
                first = true;
            }
            else if (GetWindowRect(hwnd, out outer) && GetClientRect(hwnd, out inner))
            {
                bool resize = !fullscreen && !client.IsEmpty;
                int width = resize ? client.Width + Math.Max(0, outer.Width - inner.Width) : outer.Width;
                int height = resize ? client.Height + Math.Max(0, outer.Height - inner.Height) : outer.Height;
                if ((first && !fullscreen) || !Screen.FromHandle(hwnd).Primary ||
                    (resize && (inner.Width != client.Width || inner.Height != client.Height)))
                {
                    int x = work.Left + Math.Max(0, (work.Width - width) / 2);
                    int y = work.Top + Math.Max(0, (work.Height - height) / 2);
                    // SWP_NOZORDER | SWP_NOACTIVATE | SWP_NOOWNERZORDER
                    first = !SetWindowPos(hwnd, IntPtr.Zero, x, y, width, height, 0x0214);
                }
            }
            Thread.Sleep(75);
        }
        if (child.HasExited)
            throw new InvalidOperationException("Magicka закрылась при запуске. Проверьте, что Steam открыт и обычная игра работает.");
    }
}
