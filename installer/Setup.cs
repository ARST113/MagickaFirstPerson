using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

[assembly: AssemblyTitle("Magicka FPS • Установка")]
[assembly: AssemblyProduct("Magicka FPS")]

internal static class Setup
{
    const string Launcher = "Magicka-FPS.exe";
    static string release;
    static readonly Dictionary<string,string> files = new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
    static readonly string[] dependencies = {
        "BouncyCastle_GameSparks.dll", "GameSparks.Api.dll", "GameSparks.dll", "Interop.UPNPLib.dll",
        "JigLibX.dll", "Magicka.exe.config", "PdxConnect.dll", "pops_api.dll", "PopsApiWrapper.dll",
        "steam_api.dll", "SteamWrapper.dll", "XInputHelper.dll", "XNAnimation.dll"
    };

    static ZipArchive Payload()
    {
        return new ZipArchive(Assembly.GetExecutingAssembly().GetManifestResourceStream("Payload"), ZipArchiveMode.Read);
    }

    static void LoadManifest()
    {
        using (var zip = Payload())
        using (var r = new StreamReader(zip.GetEntry("release.txt").Open()))
        {
            release = r.ReadLine();
            if (!Regex.IsMatch(release, @"^R\d{2,4}[a-z]$")) throw new InvalidDataException("Неверная версия сборки.");
            string line;
            while ((line = r.ReadLine()) != null)
            {
                string name = line.Substring(65);
                if (!Regex.IsMatch(name, @"^(?:tools/|game_test/(?:FirstPersonEnclosures/)?)?[a-zA-Z0-9._-]+$") ||
                    name.Contains("..") || line[64] != ' ') throw new InvalidDataException("Ошибка в списке файлов.");
                files.Add(name,line.Substring(0,64));
            }
        }
    }

    static string Hash(string path)
    {
        using (var h = SHA256.Create())
        using (var input = File.OpenRead(path))
            return BitConverter.ToString(h.ComputeHash(input)).Replace("-","");
    }

    static void Verify(string path, string expected)
    {
        if (!File.Exists(path) || Hash(path) != expected)
            throw new InvalidDataException("Не удалось проверить копию файла.\n" + path);
    }

    static string Dist(string game) { return Path.Combine(game, "FirstPersonMod", "dist"); }
    static string Target(string game) { return Path.Combine(Dist(game), "fps_" + release.ToLowerInvariant()); }

    static void VerifySource(string game)
    {
        if (File.Exists(Path.Combine(game,"MagickaFirstPerson.dll")))
            throw new IOException("Выбрана уже изменённая копия Magicka FPS. Выберите папку Magicka в Steam.");
        foreach (string file in new[]{"Magicka.exe","PolygonHead.dll"})
            if (!File.Exists(Path.Combine(game,file)))
                throw new FileNotFoundException("Не найден " + file + ". Выберите папку игры через Steam.\n" + game);
        foreach (string file in dependencies)
            if (!File.Exists(Path.Combine(game,file))) throw new FileNotFoundException("В папке игры отсутствует " + file);
        foreach (string folder in new[]{"Content","Cursors"})
            if (!Directory.Exists(Path.Combine(game,folder))) throw new DirectoryNotFoundException("Отсутствует папка " + folder);
    }

    static void PlainFolder(string dir)
    {
        if ((File.GetAttributes(dir) & FileAttributes.ReparsePoint) != 0)
            throw new IOException("Ожидалась обычная папка. Проверьте путь\n" + dir);
    }

    static void VerifyInstalled(string dir)
    {
        PlainFolder(dir);
        string gt = Path.Combine(dir,"game_test");
        PlainFolder(gt);
        foreach (string name in new[]{"Magicka.exe","PolygonHead.dll"})
            if (!File.Exists(Path.Combine(gt,name))) throw new FileNotFoundException("В копии нет файла " + name);
        foreach (var f in files)
        {
            if (f.Key.StartsWith("tools/")) continue;
            string p = Path.Combine(dir,f.Key);
            if (f.Key.EndsWith(".ini") && File.Exists(p)) continue; // user preferences
            Verify(p,f.Value);
        }
        foreach (string f in dependencies)
            if (!File.Exists(Path.Combine(gt,f))) throw new FileNotFoundException("В копии нет файла " + f);
        foreach (string folder in new[]{"Content","Cursors","SaveData","cache"})
            if (!Directory.Exists(Path.Combine(gt,folder))) throw new DirectoryNotFoundException("В копии нет папки " + folder);
        PlainFolder(Path.Combine(gt,"SaveData"));
        if (File.ReadAllText(Path.Combine(gt,"steam_appid.txt")).Trim()!="42910")
            throw new InvalidDataException("Неверный номер игры.");
    }

    static string Discover()
    {
        foreach(string start in new[]{AppDomain.CurrentDomain.BaseDirectory,Environment.CurrentDirectory})
        {
            for (var p = new DirectoryInfo(start); p != null; p = p.Parent)
                if (File.Exists(Path.Combine(p.FullName,"Magicka.exe")) &&
                    File.Exists(Path.Combine(p.FullName,"PolygonHead.dll")) &&
                    Directory.Exists(Path.Combine(p.FullName,"Content")) &&
                    !File.Exists(Path.Combine(p.FullName,"MagickaFirstPerson.dll")))
                    return p.FullName;
        }
        var roots = new List<string>();
        roots.Add(Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam","SteamPath",null) as string);
        roots.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),"Steam"));
        foreach (var home in roots.ToArray())
        {
            if (String.IsNullOrEmpty(home)) continue;
            string vdf = Path.Combine(home,"steamapps","libraryfolders.vdf");
            if (!File.Exists(vdf)) continue;
            foreach (string line in File.ReadLines(vdf))
            {
                Match m = Regex.Match(line,"\"path\"\\s*\"([^\"]+)\"",RegexOptions.IgnoreCase);
                if (m.Success) roots.Add(m.Groups[1].Value.Replace(@"\\",@"\"));
            }
        }
        foreach (var root in roots)
        {
            if (String.IsNullOrEmpty(root)) continue;
            string path = Path.Combine(root,"steamapps","common","Magicka");
            if (File.Exists(Path.Combine(path,"Magicka.exe"))) return Path.GetFullPath(path);
        }
        return "";
    }

    static string Saves(string game)
    {
        string dist = Dist(game), previous = "";
        if (Directory.Exists(dist))
        {
            string target = Path.GetFileName(Target(game));
            foreach(string d in Directory.EnumerateDirectories(dist,"fps_r29*"))
            {
                string name = Path.GetFileName(d);
                if (Regex.IsMatch(name,@"^fps_r29[a-z]$") && String.CompareOrdinal(name,target)<0 &&
                    String.CompareOrdinal(name,previous)>0 && File.Exists(Path.Combine(d,@"game_test\SaveData\campaign.sav")))
                    previous = name;
            }
        }
        if (previous != "") return Path.Combine(dist,previous,@"game_test\SaveData");
        string active = Path.Combine(dist,@"fps_r27e\game_test\SaveData");
        if (File.Exists(Path.Combine(active,"campaign.sav"))) return active;
        return Path.Combine(game,"SaveData");
    }

    // Create an NTFS directory junction without running a shell or interpolating a user path.
    [DllImport("kernel32.dll", CharSet=CharSet.Unicode, SetLastError=true)]
    static extern SafeFileHandle CreateFile(string path, uint access, uint share, IntPtr security, uint mode, uint flags, IntPtr template);
    [DllImport("kernel32.dll", SetLastError=true)]
    static extern bool DeviceIoControl(SafeFileHandle h, uint code, byte[] input, uint size, IntPtr output,
        uint outputSize, out uint returned, IntPtr overlapped);

    static void Junction(string link, string target)
    {
        Directory.CreateDirectory(link);
        byte[] nt = Encoding.Unicode.GetBytes(@"\??\" + Path.GetFullPath(target));
        byte[] label = Encoding.Unicode.GetBytes(Path.GetFullPath(target));
        using (var data = new MemoryStream())
        using (var w = new BinaryWriter(data))
        using (var handle = CreateFile(link,0x40000000,7,IntPtr.Zero,3,0x02200000,IntPtr.Zero))
        {
            if (handle.IsInvalid) throw new Win32Exception(Marshal.GetLastWin32Error());
            w.Write(0xA0000003u);
            w.Write((ushort)(12 + nt.Length + label.Length));
            w.Write((ushort)0);
            w.Write((ushort)0);
            w.Write((ushort)nt.Length);
            w.Write((ushort)(nt.Length+2));
            w.Write((ushort)label.Length);
            w.Write(nt); w.Write((ushort)0);
            w.Write(label); w.Write((ushort)0);
            uint returned;
            if (!DeviceIoControl(handle,0x900A4,data.ToArray(),(uint)data.Length,IntPtr.Zero,0,out returned,IntPtr.Zero))
                throw new Win32Exception(Marshal.GetLastWin32Error(),"Не удалось создать ссылку. Проверьте доступ и файловую систему NTFS.");
        }
    }

    static void CopyDiagnostics(string src, string dst)
    {
        PlainFolder(src);
        Directory.CreateDirectory(dst);
        foreach (var item in new DirectoryInfo(src).EnumerateFileSystemInfos())
        {
            if ((item.Attributes & FileAttributes.ReparsePoint) != 0)
                throw new IOException("Ссылка в папке диагностики Community Patch.\n" + item.FullName);
            string target = Path.Combine(dst,item.Name);
            if (item is DirectoryInfo) CopyDiagnostics(item.FullName,target);
            else File.Copy(item.FullName,target);
        }
    }

    static void CopyCommunityPatch(string game, string gt)
    {
        const string diagnostics = "Magicka.GcDiagnostics.dll";
        string src = Path.Combine(game,"CommunityPatch");
        string dst = Path.Combine(gt,"CommunityPatch");
        if (File.Exists(Path.Combine(game,diagnostics)))
            File.Copy(Path.Combine(game,diagnostics),Path.Combine(gt,diagnostics));
        if (!Directory.Exists(src)) return;
        PlainFolder(src);
        string settings = Path.Combine(src,"patch-settings.ini");
        if (File.Exists(settings))
        {
            Directory.CreateDirectory(dst);
            // An in-place Community Patch update would replace both FPS assemblies.
            // Keep the user's other choices, including telemetry preferences.
            string text = File.ReadAllText(settings);
            string local = Regex.Replace(text,@"(?im)^([ \t]*auto_update[ \t]*=[ \t]*)(true|1|yes)\b","$1false");
            string output = Path.Combine(dst,"patch-settings.ini");
            if (text == local) File.Copy(settings,output);
            else File.WriteAllText(output,local,new UTF8Encoding(false));
        }
        string tools = Path.Combine(src,"GcDiagnostics");
        if (Directory.Exists(tools)) CopyDiagnostics(tools,Path.Combine(dst,"GcDiagnostics"));
    }

    static void Patch(string tool, string source, string gt, string name)
    {
        string output = Path.Combine(gt,name);
        var p = new ProcessStartInfo(tool, "\"" + Path.Combine(source,name) + "\" \"" +
            Path.Combine(gt,"MagickaFirstPerson.dll") + "\" \"" + output + "\"");
        p.WorkingDirectory = Path.GetDirectoryName(tool);
        p.UseShellExecute = false;
        p.CreateNoWindow = true;
        p.RedirectStandardOutput = true;
        p.RedirectStandardError = true;
        using (var child = Process.Start(p))
        {
            child.BeginOutputReadLine();
            string error = child.StandardError.ReadToEnd();
            child.WaitForExit();
            if (child.ExitCode != 0)
                throw new InvalidOperationException("Не удалось встроить FPS в " + name +
                    ". Структура файла несовместима или нужна дополнительная библиотека.\n" + error);
        }
    }

    static void Extract(string work, string candidate)
    {
        using (var zip = Payload())
        {
            foreach(var pair in files)
            {
                string output = Path.Combine(pair.Key.StartsWith("tools/") ? work : candidate,pair.Key);
                Directory.CreateDirectory(Path.GetDirectoryName(output));
                using (var stream = zip.GetEntry(pair.Key).Open())
                using (var copy = new FileStream(output,FileMode.CreateNew,FileAccess.Write))
                    stream.CopyTo(copy);
                Verify(output,pair.Value);
            }
        }
    }

    // Delete only our own transient files. Do not follow directory junctions.
    static void ClearWork(DirectoryInfo dir)
    {
        if ((dir.Attributes & FileAttributes.ReparsePoint) == 0)
        {
            foreach (var f in dir.GetFiles()) f.Delete();
            foreach (var child in dir.GetDirectories()) ClearWork(child);
        }
        dir.Delete(false);
    }

    static void Shortcut(string destination)
    {
        string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        string path = Path.Combine(desktop,"Magicka FPS.lnk");
        string launch = Path.Combine(destination,Launcher);
        dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell",true));
        if (File.Exists(path))
        {
            string old = shell.CreateShortcut(path).TargetPath;
            if (!String.Equals(old,launch,StringComparison.OrdinalIgnoreCase) &&
                !Regex.IsMatch(old,@"\\FirstPersonMod\\dist\\fps_r[0-9]+[a-z]\\Magicka-FPS\.exe$",RegexOptions.IgnoreCase))
                path = Path.Combine(desktop,"Magicka FPS (" + release + ").lnk");
            if (File.Exists(path) && !String.Equals((string)shell.CreateShortcut(path).TargetPath,launch,StringComparison.OrdinalIgnoreCase)
                && path.EndsWith(").lnk")) throw new IOException("Оба имени ярлыка уже заняты.");
        }
        dynamic link = shell.CreateShortcut(path);
        link.TargetPath = launch;
        link.WorkingDirectory = destination;
        link.Arguments = "";
        link.IconLocation = launch + ",0";
        link.Description = "Magicka FPS " + release + " • F2 меняет управление, V переключает камеру";
        link.Save();
        Console.WriteLine("SHORTCUT=" + path);
    }

    static void Install(string game, bool desktop, Action<string> progress)
    {
        progress("Ищу файлы Magicka…");
        VerifySource(game);
        string dist = Dist(game), final = Target(game);
        foreach (string dir in new[]{Path.GetDirectoryName(dist),dist})
        {
            Directory.CreateDirectory(dir);
            PlainFolder(dir);
        }
        if (Directory.Exists(final))
        {
            progress("Проверяю установленную копию…");
            try { VerifyInstalled(final); }
            catch(Exception e)
            {
                throw new IOException("Существующая папка отличается от этой сборки. Её файлы оставлены на месте.\n" +
                    final + "\n" + e.Message);
            }
            Console.WriteLine("PRESERVED=" + final);
        }
        else
        {
            string source = Saves(game);
            foreach (Process gameProcess in Process.GetProcessesByName("Magicka"))
            using (gameProcess)
            {
                string open = Path.GetDirectoryName(gameProcess.MainModule.FileName);
                if (String.Equals(Path.Combine(open,"SaveData"),source,StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("Сохраните игру, закройте Magicka и повторите установку.");
            }
            string work = Path.Combine(dist,"Setup-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(work);
            try
            {
                string candidate = Path.Combine(work,"new");
                string gt = Path.Combine(candidate,"game_test");
                progress("Распаковываю мод и проверяю файлы…");
                Extract(work,candidate);
                foreach (string file in dependencies) File.Copy(Path.Combine(game,file), Path.Combine(gt,file));
                File.WriteAllText(Path.Combine(gt,"steam_appid.txt"),"42910",Encoding.ASCII);
                Directory.CreateDirectory(Path.Combine(gt,"cache"));
                progress("Готовлю отдельную копию игры…");
                CopyCommunityPatch(game,gt);
                Patch(Path.Combine(work,@"tools\PatchMagicka.exe"),game,gt,"Magicka.exe");
                Patch(Path.Combine(work,@"tools\PatchPolygonHead.exe"),game,gt,"PolygonHead.dll");
                string save = Path.Combine(gt,"SaveData");
                Directory.CreateDirectory(save);
                if (Directory.Exists(source))
                {
                    progress("Копирую сохранения в отдельную папку…");
                    PlainFolder(source);
                    foreach (string file in Directory.GetFiles(source))
                    {
                        if ((File.GetAttributes(file) & FileAttributes.ReparsePoint)!=0)
                            throw new IOException("В папке сохранений обнаружена ссылка.");
                        string copy = Path.Combine(save,Path.GetFileName(file));
                        File.Copy(file,copy);
                        Verify(copy,Hash(file));
                    }
                    Console.WriteLine("SAVES=" + source);
                }
                Junction(Path.Combine(gt,"Content"),Path.Combine(game,"Content"));
                Junction(Path.Combine(gt,"Cursors"),Path.Combine(game,"Cursors"));
                progress("Проверяю новую копию…");
                VerifyInstalled(candidate);
                VerifySource(game);
                Directory.Move(candidate,final);
            }
            finally
            {
                try { ClearWork(new DirectoryInfo(work)); }
                catch (Exception e) { Console.Error.WriteLine("Cleanup " + work + " " + e.Message); }
            }
        }
        if (desktop)
        {
            progress("Создаю ярлык на рабочем столе…");
            try { Shortcut(final); }
            catch (Exception e) { throw new IOException("Игра установлена, но ярлык создать не удалось.\n" + Path.Combine(final,Launcher) + "\n" + e.Message); }
        }
        Console.WriteLine("INSTALLED=" + final);
    }

    [STAThread]
    static int Main(string[] args)
    {
        bool install = Array.IndexOf(args,"--install-only") >= 0;
        bool check = Array.IndexOf(args,"--check-only") >= 0;
        bool quiet = install || check;
        try
        {
            if (quiet)
            {
                var utf8 = new UTF8Encoding(false);
                Console.SetOut(new StreamWriter(Console.OpenStandardOutput(),utf8) { AutoFlush=true });
                Console.SetError(new StreamWriter(Console.OpenStandardError(),utf8) { AutoFlush=true });
            }
            LoadManifest();
            bool desktop = true;
            string game = null;
            for (int i=0; i<args.Length; ++i)
            {
                if (args[i]=="--game-dir" && i+1<args.Length) game = Path.GetFullPath(args[++i]);
                else if (args[i]=="--no-shortcut") desktop = false;
                else if (args[i]!="--install-only" && args[i]!="--check-only") throw new ArgumentException("Неизвестный параметр " + args[i]);
            }
            if (quiet)
            {
                if ((install && check) || String.IsNullOrEmpty(game)) throw new ArgumentException("Укажите --game-dir и один режим запуска.");
                if (check)
                {
                    VerifySource(game);
                    VerifyInstalled(Target(game));
                    Console.WriteLine("CHECKED=" + Target(game));
                }
                else Install(game,desktop,Console.WriteLine);
                return 0;
            }
            if (game==null)
            {
                try { game = Discover(); } catch { game = ""; }
            }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new SetupForm(game,desktop));
            return 0;
        }
        catch (Exception e)
        {
            if (quiet) Console.Error.WriteLine(e.Message);
            else MessageBox.Show(e.Message,"Magicka FPS",MessageBoxButtons.OK,MessageBoxIcon.Error);
            return 1;
        }
    }

    sealed class SetupForm : Form
    {
        readonly TextBox path = new TextBox();
        readonly CheckBox desktop = new CheckBox();
        readonly Button browse = new Button(), action = new Button();
        readonly Label status;
        readonly ProgressBar busy = new ProgressBar();
        readonly Color gold = Color.FromArgb(251,202,109);
        readonly Color dark = Color.FromArgb(26,23,36);
        bool inProgress;
        string ready;

        Label TextBlock(string caption, int y, int h, int pt, Color color, bool bold)
        {
            var label = new Label { Text=caption, ForeColor=color, UseMnemonic=false,
                Font=new Font("Segoe UI",pt,bold ? FontStyle.Bold : FontStyle.Regular) };
            label.SetBounds(28,y,608,h);
            Controls.Add(label);
            return label;
        }

        public SetupForm(string initial, bool addShortcut)
        {
            Text = "Magicka FPS   /   " + release;
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            Font = new Font("Segoe UI",10);
            ForeColor = Color.WhiteSmoke;
            BackColor = dark;
            AutoScaleDimensions = new SizeF(96,96);
            AutoScaleMode = AutoScaleMode.Dpi;
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            ClientSize = new Size(666,436);
            TextBlock("MAGICKA     /     " + release,22,25,11,gold,true);
            TextBlock("Установка Magicka FPS",49,51,23,Color.White,true);
            TextBlock("Мод создаст отдельную копию игры и перенесёт в неё копию сохранений.\nОригинал Magicka и предыдущие версии мода останутся на месте.",108,56,10,ForeColor,false);
            TextBlock("Папка игры с Magicka.exe (Steam или Community Patch)",175,25,10,gold,true);
            path.SetBounds(32,208,484,29);
            path.Text = initial;
            path.Select(initial.Length,0);
            browse.SetBounds(526,203,107,35);
            browse.Text = "Обзор…";
            browse.FlatStyle = FlatStyle.Flat;
            browse.ForeColor = gold;
            browse.Click += delegate {
                if (ready != null)
                {
                    try { Process.Start(new ProcessStartInfo(ready) { UseShellExecute=true }); }
                    catch (Exception ex) { MessageBox.Show(this,ready + "\n" + ex.Message,Text); }
                    return;
                }
                using (var dlg = new FolderBrowserDialog { Description="Выберите папку Magicka в Steam",ShowNewFolderButton=false,SelectedPath=path.Text })
                    if (dlg.ShowDialog(this)==DialogResult.OK) path.Text = dlg.SelectedPath;
            };
            desktop.SetBounds(32,246,592,29);
            desktop.Checked = addShortcut;
            desktop.Text = "Создать ярлык «Magicka FPS» на рабочем столе";
            status = TextBlock("V переключает камеру. F2 включает и выключает цепочки заклинаний.",291,47,10,ForeColor,false);
            busy.SetBounds(32,340,600,6);
            busy.Style = ProgressBarStyle.Marquee;
            busy.Visible = false;
            action.SetBounds(32,362,600,48);
            action.Text = "Установить";
            action.Font = new Font("Segoe UI",12,FontStyle.Bold);
            action.FlatStyle = FlatStyle.Flat;
            action.FlatAppearance.BorderSize = 0;
            action.BackColor = gold;
            action.ForeColor = dark;
            action.Click += Run;
            Controls.AddRange(new Control[]{path,browse,desktop,busy,action});
            AcceptButton = action;
            FormClosing += delegate(object sender, FormClosingEventArgs e) { e.Cancel = inProgress; };
        }

        void Run(object sender, EventArgs args)
        {
            try
            {
                if (ready!=null)
                {
                    Process.Start(new ProcessStartInfo(Path.Combine(ready,Launcher)) { WorkingDirectory=ready,UseShellExecute=false });
                    Close();
                    return;
                }
                if (String.IsNullOrWhiteSpace(path.Text)) throw new ArgumentException("Выберите папку с Magicka.exe.");
                string game = Path.GetFullPath(path.Text.Trim().Trim('"'));
                bool shortcut = desktop.Checked;
                path.Enabled = browse.Enabled = desktop.Enabled = action.Enabled = false;
                inProgress = busy.Visible = true;
                var worker = new BackgroundWorker();
                worker.WorkerReportsProgress = true;
                worker.DoWork += delegate { Install(game,shortcut,delegate(string s){ worker.ReportProgress(0,s); }); };
                worker.ProgressChanged += delegate(object o, ProgressChangedEventArgs e){ status.Text=(string)e.UserState; };
                worker.RunWorkerCompleted += delegate(object o, RunWorkerCompletedEventArgs e)
                {
                    inProgress = busy.Visible = false;
                    action.Enabled = true;
                    if (e.Error != null)
                    {
                        path.Enabled = browse.Enabled = desktop.Enabled = true;
                        status.Text = "Проверьте выбранную папку, затем повторите попытку.";
                        MessageBox.Show(this,e.Error.Message,Text,MessageBoxButtons.OK,MessageBoxIcon.Warning);
                        return;
                    }
                    ready = Target(game);
                    browse.Text = "Папка мода";
                    browse.Enabled = true;
                    status.Text = "Готово. Запустите Steam, затем нажмите «Играть». В игре откройте подсказки клавишей F1.";
                    status.ForeColor = gold;
                    action.Text = "Играть";
                    action.Focus();
                };
                worker.RunWorkerAsync();
            }
            catch(Exception e) { MessageBox.Show(this,e.Message,Text,MessageBoxButtons.OK,MessageBoxIcon.Warning); }
        }
    }
}
