using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using Microsoft.Win32;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Windows.Forms;

enum Kind { BepInEx, MelonLoader, UE4SS, Asi, Files }

class Mod
{
    public string Tag, Name, OnDir, OffDir, Store;
    public bool On;
    public override string ToString() { return Tag == null ? Name : "[" + Tag + "] " + Name; }
}

class EyeLoader : Form
{
    const string BepVer = "5.4.23.5", Gh = "https://github.com/";
    static readonly string[] PakExt = { ".pak", ".utoc", ".ucas", ".sig" };
    static readonly string[] UeBuiltIn = { "shared", "ActorDumperMod", "BPML_GenericFunctions", "BPModLoaderMod", "CheatManagerEnablerMod",
        "ConsoleCommandsMod", "ConsoleEnablerMod", "Keybinds", "LineTraceMod", "SplitScreenMod", "jsbLuaProfilerMod" };

    readonly string home = AppDomain.CurrentDomain.BaseDirectory;
    readonly Color card = Color.FromArgb(35, 30, 36);
    readonly Color red = Color.FromArgb(214, 36, 48);
    string exe, target, bin, project;   // bin: куда ставится загрузчик, project: папка проекта Unreal
    bool loading;
    List<Kind> shown = new List<Kind>();
    CheckedListBox list;
    ComboBox combo;
    Label status;

    [STAThread]
    static void Main() { Application.EnableVisualStyles(); Application.Run(new EyeLoader()); }

    EyeLoader()
    {
        Text = "Eye Loader"; ClientSize = new Size(840, 520);
        FormBorderStyle = FormBorderStyle.FixedSingle; MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Color.FromArgb(24, 20, 25); ForeColor = Color.FromArgb(238, 234, 236);
        Font = new Font("Segoe UI", 10);
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        Directory.CreateDirectory(Path.Combine(home, "MyMods"));

        var side = new ReactivePanel { Dock = DockStyle.Left, Width = 250, BackColor = Color.FromArgb(22, 12, 17) };
        var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("eye.ico");
        if (stream != null)
            using (stream) using (var ico = new Icon(stream, 64, 64))
                side.Controls.Add(new PictureBox { Image = ico.ToBitmap(), SizeMode = PictureBoxSizeMode.Zoom, Location = new Point(16, 16), Size = new Size(56, 56) });
        side.Controls.Add(new Label { Text = "Eye Loader", Font = new Font("Segoe UI Semibold", 18), AutoSize = true, Location = new Point(80, 26) });

        Btn(side, "Выбрать программу", 84, PickGame).BackColor = red;
        Btn(side, "Выбрать игру Steam", 422, SteamGames);
        side.Controls.Add(new Label { Text = "Загрузчик", AutoSize = true, Location = new Point(18, 134), ForeColor = Color.Silver });
        combo = new ComboBox { Location = new Point(20, 156), Width = 210, DropDownStyle = ComboBoxStyle.DropDownList };
        combo.SelectedIndexChanged += (s, e) => { if (!loading) RefreshList(); };
        side.Controls.Add(combo);
        Btn(side, "Установить загрузчик", 192, Install);
        Btn(side, "Добавить моды из папки", 244, PickFolder);
        Btn(side, "Скачать по ссылке", 288, DownloadLink);
        Btn(side, "Удалить мод", 332, DeleteMod);
        Btn(side, "Найти моды в интернете", 376, SearchMods);
        Btn(side, "Запустить", 462, Play);

        side.Controls.Add(new PixelCredit { Location = new Point(20, 500), Size = new Size(200, 18) });

        status = new Label { Text = "Выбери .exe программы или игры", Location = new Point(270, 16), Size = new Size(550, 56), Font = new Font("Segoe UI Semibold", 12) };
        list = new CheckedListBox { Location = new Point(270, 80), Size = new Size(550, 374), BackColor = card, ForeColor = ForeColor, BorderStyle = BorderStyle.None, Font = new Font("Segoe UI", 12), IntegralHeight = false };
        list.ItemCheck += Toggle;
        var hint = new Label { Text = "Перетащи сюда файл мода, .zip или папку. Галочка включает мод.\nСтавь моды только из источников, которым доверяешь.", Location = new Point(270, 464), Size = new Size(550, 48), ForeColor = Color.Gray };
        Controls.AddRange(new Control[] { side, status, list, hint });

        foreach (Control c in new Control[] { this, list })
        {
            c.AllowDrop = true;
            c.DragEnter += (s, e) => e.Effect = DragDropEffects.Copy;
            c.DragDrop += (s, e) => { var f = e.Data.GetData(DataFormats.FileDrop) as string[]; if (f != null) Run(() => AddMods(f)); };
        }
    }

    Button Btn(Control host, string text, int y, Action act)
    {
        var b = new GlowButton { Text = text, Location = new Point(20, y), Size = new Size(210, 38), FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(43, 24, 31), Cursor = Cursors.Hand };
        b.Tag = text.Contains("Steam") ? "▶" : text.Contains("моды") ? "▦" : text.Contains("ссылке") ? "↓" : text.Contains("Удалить") ? "−" : text.Contains("Запустить") ? "▶" : text.Contains("Установить") ? "+" : "◇";
        b.FlatAppearance.BorderSize = 0;
        b.FlatAppearance.MouseOverBackColor = Color.FromArgb(95, 55, 67);
        b.FlatAppearance.MouseDownBackColor = red;
        b.MouseEnter += (s, e) => { b.ForeColor = Color.White; };
        b.MouseLeave += (s, e) => { b.ForeColor = ForeColor; };
        b.Click += (s, e) => Run(act);
        host.Controls.Add(b);
        return b;
    }

    void Run(Action act)
    {
        try { Cursor = Cursors.WaitCursor; act(); }
        catch (UnauthorizedAccessException) { Say("Нет доступа. Закрой программу или запусти Eye Loader от имени администратора."); }
        catch (Exception ex) { Say("Ошибка: " + ex.Message); }
        finally { Cursor = Cursors.Default; RefreshList(); }
    }

    void Say(string t) { MessageBox.Show(t, Text); }
    bool Ask(string t) { return MessageBox.Show(t, Text, MessageBoxButtons.YesNo) == DialogResult.Yes; }
    static bool Ends(string s, string end) { return s.EndsWith(end, StringComparison.OrdinalIgnoreCase); }
    static string Title(Kind k) { return k == Kind.UE4SS ? "UE4SS и pak-моды" : k == Kind.Asi ? "ASI Loader" : k == Kind.Files ? "Без загрузчика" : k.ToString(); }

    string Dir { get { return Path.GetDirectoryName(exe); } }
    string In(string rel) { return Path.Combine(bin, rel); }
    Kind Current { get { return shown[combo.SelectedIndex]; } }
    bool Unity { get { return Directory.Exists(Path.Combine(Dir, Path.GetFileNameWithoutExtension(exe) + "_Data")); } }
    bool Il2Cpp { get { return File.Exists(Path.Combine(Dir, "GameAssembly.dll")); } }
    string UeMods { get { return In(File.Exists(In("UE4SS.dll")) ? "Mods" : @"ue4ss\Mods"); } }
    string Paks { get { return Path.Combine(project, @"Content\Paks\~mods"); } }
    string PaksOff { get { return Path.Combine(project, @"Content\Paks_disabled"); } }
    string Stores { get { return Path.Combine(Dir, "_EyeLoader"); } }

    bool AntiCheat
    {
        get
        {
            var dirs = new List<string> { Dir, bin };
            if (project != null) dirs.Add(Directory.GetParent(project).FullName);
            return dirs.Any(d => new[] { "EasyAntiCheat", "EasyAntiCheat_EOS", "BattlEye" }.Any(n => Directory.Exists(Path.Combine(d, n)))
                || File.Exists(Path.Combine(d, "start_protected_game.exe")) || Directory.GetFiles(d, "*_BE.exe").Length > 0);
        }
    }

    bool Ready()
    {
        if (exe == null || combo.SelectedIndex < 0) Say("Сначала выбери программу.");
        else if (AntiCheat) Say("Здесь стоит античит. Моды не ставлю: можно получить бан.");
        else return true;
        return false;
    }

    bool Installed(Kind k)
    {
        if (k == Kind.BepInEx) return Directory.Exists(In(@"BepInEx\core"));
        if (k == Kind.MelonLoader) return Directory.Exists(In("MelonLoader"));
        if (k == Kind.UE4SS) return File.Exists(In(@"ue4ss\UE4SS.dll")) || File.Exists(In("UE4SS.dll"));
        if (k == Kind.Asi) return File.Exists(In("eyeloader_asi.txt"));
        return true;
    }

    void Need(Kind k) { if (!Installed(k)) throw new Exception("сначала нажми «Установить загрузчик»."); }

    void SteamGames()
    {
        var root = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) as string;
        if (String.IsNullOrEmpty(root)) root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Steam");
        var libs = new List<string> { root };
        var vdf = Path.Combine(root, @"steamapps\libraryfolders.vdf");
        if (File.Exists(vdf))
        {
            var content = File.ReadAllText(vdf);
            foreach (Match m in Regex.Matches(content, @"""path""\s*""([^""]+)"""))
                libs.Add(m.Groups[1].Value.Replace(@"\\", @"\"));
        }
        using (var f = new Form { Text = "Игры Steam", Size = new Size(480, 440), StartPosition = FormStartPosition.CenterParent, BackColor = card, ForeColor = ForeColor })
        {
            var games = new ListBox { Dock = DockStyle.Fill, BackColor = card, ForeColor = ForeColor, BorderStyle = BorderStyle.None };
            var ids = new List<string>();
            var folders = new List<string>();
            var covers = new List<Image>();
            games.DrawMode = DrawMode.OwnerDrawFixed; games.ItemHeight = 48;
            games.DrawItem += (sender, e) => {
                if (e.Index < 0 || e.Index >= games.Items.Count) return;
                bool selected = (e.State & DrawItemState.Selected) != 0;
                using (var bg = new SolidBrush(selected ? red : card)) e.Graphics.FillRectangle(bg, e.Bounds);
                var r = new Rectangle(e.Bounds.X + 8, e.Bounds.Y + 5, 58, 38);
                if (e.Index < covers.Count && covers[e.Index] != null) e.Graphics.DrawImage(covers[e.Index], r);
                else TextRenderer.DrawText(e.Graphics, "▶", Font, r, Color.Silver, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                TextRenderer.DrawText(e.Graphics, games.Items[e.Index].ToString(), Font, new Rectangle(r.Right + 10, e.Bounds.Y, e.Bounds.Width - 86, e.Bounds.Height), Color.White, TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            };
            foreach (var lib in libs.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                var dir = Path.Combine(lib, "steamapps");
                if (!Directory.Exists(dir)) continue;
                foreach (var file in Directory.GetFiles(dir, "appmanifest_*.acf"))
                {
                    var data = File.ReadAllText(file);
                    var name = Regex.Match(data, "\"name\"\\s*\"([^\"]+)\"");
                    var id = Regex.Match(Path.GetFileName(file), @"appmanifest_(\d+)\.acf");
                    if (!name.Success || !id.Success) continue;
                    games.Items.Add(name.Groups[1].Value); ids.Add(id.Groups[1].Value);
                    Image cover = null;
                    try {
                        string cache = Path.Combine(root, "appcache", "librarycache");
                        string[] paths = { Path.Combine(cache, id.Groups[1].Value + "_header.jpg"), Path.Combine(cache, id.Groups[1].Value, "header.jpg") };
                        string path = paths.FirstOrDefault(File.Exists);
                        if (path != null) using (var img = Image.FromFile(path)) cover = new Bitmap(img);
                    } catch { }
                    covers.Add(cover);
                    var install = Regex.Match(data, "\"installdir\"\\s*\"([^\"]+)\"");
                    folders.Add(install.Success ? Path.Combine(dir, "common", install.Groups[1].Value) : "");
                }
            }
            var launch = new GlowButton { Dock = DockStyle.Bottom, Height = 42, Text = "Выбрать игру для модов", FlatStyle = FlatStyle.Flat, BackColor = red, ForeColor = Color.White };
            launch.Click += (s, e) => { if (games.SelectedIndex < 0) return;
                string folder = folders[games.SelectedIndex];
                using (var d = new OpenFileDialog { Filter = "Игра (*.exe)|*.exe", Title = "Выбери EXE игры для установки модов" }) {
                    if (Directory.Exists(folder)) d.InitialDirectory = folder;
                    if (d.ShowDialog(f) != DialogResult.OK) return;
                    exe = d.FileName;
                }
                Detect(); loading = true;
                shown = new List<Kind>();
                if (Unity) shown.AddRange(new[] { Kind.BepInEx, Kind.Files });
                else if (project != null) shown.AddRange(new[] { Kind.UE4SS, Kind.Asi, Kind.Files });
                else shown.AddRange(new[] { Kind.Files, Kind.Asi });
                combo.Items.Clear(); foreach (var k in shown) combo.Items.Add(Title(k));
                int have = shown.FindIndex(k => k != Kind.Files && Installed(k));
                combo.SelectedIndex = have < 0 ? 0 : have; loading = false;
                f.Close(); };
            games.DoubleClick += (s, e) => launch.PerformClick();
            f.Controls.Add(games); f.Controls.Add(launch);
            if (games.Items.Count == 0) { Say("Игры Steam не найдены."); return; }
            try { f.ShowDialog(this); } finally { foreach (var img in covers) if (img != null) img.Dispose(); }
        }
    }

    void PickGame()
    {
        using (var d = new OpenFileDialog { Filter = "Программа или игра (*.exe)|*.exe" })
        {
            if (d.ShowDialog() != DialogResult.OK) return;
            exe = d.FileName;
        }
        Detect();
        loading = true;
        shown = new List<Kind>();
        if (Unity) shown.AddRange(new[] { Kind.BepInEx, Kind.Files });
        else if (project != null) shown.AddRange(new[] { Kind.UE4SS, Kind.Asi, Kind.Files });
        else shown.AddRange(new[] { Kind.Files, Kind.Asi });
        combo.Items.Clear();
        foreach (var k in shown) combo.Items.Add(Title(k));
        int have = shown.FindIndex(k => k != Kind.Files && Installed(k));
        combo.SelectedIndex = have < 0 ? 0 : have;
        loading = false;
    }

    // У Unreal настоящий exe лежит в <Проект>\Binaries\Win64
    void Detect()
    {
        target = exe; project = null; bin = Dir;
        var self = new DirectoryInfo(Dir);
        if ((Ends(self.Name, "Win64") || Ends(self.Name, "WinGDK")) && self.Parent != null && self.Parent.Parent != null
            && Directory.Exists(Path.Combine(self.Parent.Parent.FullName, @"Content\Paks")))
        { project = self.Parent.Parent.FullName; return; }
        try
        {
            foreach (var d in Directory.GetDirectories(Dir))
                foreach (var sub in new[] { @"Binaries\Win64", @"Binaries\WinGDK" })
                {
                    string b = Path.Combine(d, sub);
                    if (Ends(d, "Engine") || !Directory.Exists(Path.Combine(d, @"Content\Paks")) || !Directory.Exists(b)) continue;
                    var exes = Directory.GetFiles(b, "*.exe");
                    if (exes.Length == 0) continue;
                    project = d; bin = b;
                    target = exes.FirstOrDefault(f => Ends(f, "-Shipping.exe")) ?? exes[0];
                    return;
                }
        }
        catch (UnauthorizedAccessException) { }
    }

    bool Is64()
    {
        using (var r = new BinaryReader(File.OpenRead(target)))
        {
            r.BaseStream.Position = 0x3C;
            r.BaseStream.Position = r.ReadInt32() + 4;
            return r.ReadUInt16() == 0x8664;
        }
    }

    static WebClient Web()
    {
        ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072;
        var w = new WebClient();
        w.Headers["User-Agent"] = "EyeLoader";
        return w;
    }

    string Download(string url)
    {
        status.Text = "Скачиваю…"; status.Refresh();
        string dir = Path.Combine(Path.GetTempPath(), "EyeLoader");
        Directory.CreateDirectory(dir);
        string file = Path.Combine(dir, Path.GetFileName(new Uri(url).LocalPath));
        using (var w = Web()) w.DownloadFile(url, file);
        return file;
    }

    static string LatestUE4SS()
    {
        string json;
        using (var w = Web()) json = w.DownloadString("https://api.github.com/repos/UE4SS-RE/RE-UE4SS/releases/tags/experimental-latest");
        var url = Regex.Matches(json, "https://[^\"]+/UE4SS_v[^\"/]+\\.zip").Cast<Match>().Select(m => m.Value)
            .OrderByDescending(u => { int n; int.TryParse(Regex.Match(u, @"-(\d+)-g").Groups[1].Value, out n); return n; }).FirstOrDefault();
        if (url == null) throw new Exception("не нашёл архив UE4SS.");
        return url;
    }

    void Install()
    {
        if (!Ready()) return;
        Kind k = Current;
        if (k == Kind.Files) { Say("Этому режиму загрузчик не нужен, просто добавляй моды."); return; }
        if ((k == Kind.BepInEx && Installed(Kind.MelonLoader) || k == Kind.MelonLoader && Installed(Kind.BepInEx))
            && !Ask("Уже стоит другой загрузчик, вместе они могут ломать игру. Всё равно поставить?")) return;
        string arch = Is64() ? "x64" : "x86";
        if (k == Kind.BepInEx)
        {
            string local = Path.Combine(home, Il2Cpp ? "BepInEx6.zip" : "BepInEx.zip");
            string url = Gh + "BepInEx/BepInEx/releases/download/" + (Il2Cpp
                ? "v6.0.0-pre.2/BepInEx-Unity.IL2CPP-win-" + arch + "-6.0.0-pre.2.zip"
                : "v" + BepVer + "/BepInEx_win_" + arch + "_" + BepVer + ".zip");
            Unzip(File.Exists(local) ? local : Download(url), bin);
            Directory.CreateDirectory(In(@"BepInEx\plugins"));
        }
        else if (k == Kind.MelonLoader) Unzip(Download(Gh + "LavaGang/MelonLoader/releases/latest/download/MelonLoader." + arch + ".zip"), bin);
        else if (k == Kind.UE4SS) Unzip(Download(LatestUE4SS()), bin);
        else
        {
            string dll = In("dinput8.dll");
            if (File.Exists(dll) && !Installed(k))
            {
                if (!Ask("Здесь уже есть dinput8.dll. Заменить? Старый сохраню как dinput8.dll.bak.")) return;
                if (!File.Exists(dll + ".bak")) File.Copy(dll, dll + ".bak");
            }
            Unzip(Download(Gh + "ThirteenAG/Ultimate-ASI-Loader/releases/download/" + (arch == "x64" ? "x64-latest/dinput8-x64.zip" : "Win32-latest/dinput8-Win32.zip")), bin);
            File.WriteAllText(In("eyeloader_asi.txt"), "");
        }
        Say(Title(k) + ": установлено." + (k == Kind.MelonLoader && Il2Cpp ? "\nДля этой игры нужен .NET 6 Desktop Runtime." : ""));
    }

    static void Unzip(string zip, string dest)
    {
        string safe = Path.GetFullPath(dest).TrimEnd('\\') + "\\";
        using (var a = ZipFile.OpenRead(zip))
            foreach (var e in a.Entries)
            {
                string p = Path.GetFullPath(Path.Combine(dest, e.FullName));
                if (!p.StartsWith(safe, StringComparison.OrdinalIgnoreCase)) continue;
                if (e.Name == "") { Directory.CreateDirectory(p); continue; }
                Directory.CreateDirectory(Path.GetDirectoryName(p));
                e.ExtractToFile(p, true);
            }
    }

    static void ExtractFlat(string zip, string dest, params string[] exts)
    {
        Directory.CreateDirectory(dest);
        using (var a = ZipFile.OpenRead(zip))
            foreach (var e in a.Entries)
                if (e.Name != "" && exts.Any(x => Ends(e.Name, x))) e.ExtractToFile(Path.Combine(dest, e.Name), true);
    }

    static void CopyDir(string from, string to)
    {
        Directory.CreateDirectory(to);
        foreach (var f in Directory.GetFiles(from)) File.Copy(f, Path.Combine(to, Path.GetFileName(f)), true);
        foreach (var d in Directory.GetDirectories(from)) CopyDir(d, Path.Combine(to, Path.GetFileName(d)));
    }

    static void Erase(string p) { if (Directory.Exists(p)) Directory.Delete(p, true); else if (File.Exists(p)) File.Delete(p); }
    static void MoveAny(string a, string b) { if (Directory.Exists(a)) Directory.Move(a, b); else File.Move(a, b); }
    static string Slot(string on, string off, string name) { Erase(Path.Combine(off, name)); Directory.CreateDirectory(on); return Path.Combine(on, name); }

    void PickFolder()
    {
        if (!Ready()) return;
        using (var d = new FolderBrowserDialog { Description = "Папка с модами", SelectedPath = Path.Combine(home, "MyMods") })
            if (d.ShowDialog() == DialogResult.OK) AddMods(Directory.GetFileSystemEntries(d.SelectedPath));
    }

    void DownloadLink()
    {
        if (!Ready()) return;
        string url = Clipboard.GetText().Trim();
        Uri u;
        if (!Uri.TryCreate(url, UriKind.Absolute, out u) || u.Scheme != "https"
            || !new[] { ".zip", ".dll", ".asi", ".pak" }.Contains(Path.GetExtension(u.LocalPath).ToLower()))
        { Say("Скопируй прямую https-ссылку на .zip, .dll, .asi или .pak и нажми ещё раз."); return; }
        if (Ask("Скачать и установить?\n\n" + url + "\n\nМод может выполнить любой код на компьютере. Продолжай, только если доверяешь источнику."))
            AddMods(new[] { Download(url) });
    }

    void AddMods(string[] items)
    {
        if (!Ready()) return;
        Kind k = Current;
        var skipped = items.Where(src => !AddOne(k, src)).Select(Path.GetFileName).ToList();
        if (skipped.Count > 0) Say("Не подошло для режима «" + Title(k) + "»:\n" + string.Join("\n", skipped) + "\n\n.rar и .7z сначала распакуй.");
    }

    bool AddOne(Kind k, string src)
    {
        bool dir = Directory.Exists(src);
        string name = Path.GetFileName(src), stem = Path.GetFileNameWithoutExtension(src), ext = Path.GetExtension(src).ToLower();
        if (!dir && (ext == ".rar" || ext == ".7z")) return false;
        bool zip = !dir && ext == ".zip";
        var entries = new string[0];
        if (zip) using (var a = ZipFile.OpenRead(src)) entries = a.Entries.Select(e => e.FullName.Replace('\\', '/')).ToArray();
        Func<string, bool> has = prefix => entries.Any(e => e.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));

        if (k == Kind.Files) AddFiles(src);
        else if (k == Kind.BepInEx)
        {
            Need(k);
            string on = In(@"BepInEx\plugins"), off = In(@"BepInEx\disabled");
            if (dir) CopyDir(src, Slot(on, off, name));
            else if (ext == ".dll") File.Copy(src, Slot(on, off, name), true);
            else if (zip) Unzip(src, has("BepInEx/") ? bin : Slot(on, off, stem));
            else return false;
        }
        else if (k == Kind.MelonLoader)
        {
            Need(k);
            string on = In("Mods"), off = In("Mods_disabled");
            if (dir) foreach (var f in Directory.GetFiles(src, "*.dll", SearchOption.AllDirectories)) File.Copy(f, Slot(on, off, Path.GetFileName(f)), true);
            else if (ext == ".dll") File.Copy(src, Slot(on, off, name), true);
            else if (zip && (has("Mods/") || has("Plugins/") || has("UserLibs/"))) Unzip(src, bin);
            else if (zip) ExtractFlat(src, on, ".dll");
            else return false;
        }
        else if (k == Kind.Asi)
        {
            string on = In("plugins"), off = In("plugins_disabled");
            if (dir) CopyDir(src, on);
            else if (ext == ".asi") File.Copy(src, Slot(on, off, name), true);
            else if (zip) Unzip(src, has("plugins/") || has("scripts/") ? bin : on);
            else return false;
        }
        else if (!dir && PakExt.Contains(ext)) File.Copy(src, Slot(Paks, PaksOff, name), true);
        else if (zip && entries.Any(e => Ends(e, ".pak"))) ExtractFlat(src, Paks, PakExt);
        else if (zip && entries.Any(e => ("/" + e).Contains("/Scripts/") || ("/" + e).Contains("/dlls/")))
        {
            Need(k);
            bool bare = has("Scripts/") || has("dlls/");
            Unzip(src, bare ? Slot(UeMods, UeMods + "_disabled", stem) : UeMods);
            foreach (var m in bare ? new[] { stem } : entries.Where(e => e.Contains("/")).Select(e => e.Split('/')[0]).Distinct().ToArray())
            { Erase(Path.Combine(UeMods + "_disabled", m)); File.WriteAllText(Path.Combine(UeMods, m, "enabled.txt"), ""); }
        }
        else if (dir && (Directory.Exists(Path.Combine(src, "Scripts")) || Directory.Exists(Path.Combine(src, "dlls"))))
        {
            Need(k);
            CopyDir(src, Slot(UeMods, UeMods + "_disabled", name));
            File.WriteAllText(Path.Combine(UeMods, name, "enabled.txt"), "");
        }
        else if (dir)
        {
            var paks = Directory.GetFiles(src, "*", SearchOption.AllDirectories).Where(f => PakExt.Any(x => Ends(f, x))).ToList();
            foreach (var f in paks) File.Copy(f, Slot(Paks, PaksOff, Path.GetFileName(f)), true);
            return paks.Count > 0;
        }
        else return false;
        return true;
    }

    // Режим для любой программы: файлы копируются в её папку, заменённые оригиналы сохраняются
    void AddFiles(string src)
    {
        bool dir = Directory.Exists(src), zip = !dir && Ends(src, ".zip");
        string mod = Path.Combine(Stores, zip ? Path.GetFileNameWithoutExtension(src) : Path.GetFileName(src));
        string files = Path.Combine(mod, "files");
        if (Directory.Exists(mod)) { Unapply(mod); Directory.Delete(mod, true); }
        Directory.CreateDirectory(files);
        if (dir) CopyDir(src, files);
        else if (zip) Unzip(src, files);
        else File.Copy(src, Path.Combine(files, Path.GetFileName(src)), true);
        Apply(mod);
    }

    void Apply(string mod)
    {
        string files = Path.Combine(mod, "files"), log = Path.Combine(mod, "applied.txt");
        if (File.Exists(log)) return;
        var rels = Directory.GetFiles(files, "*", SearchOption.AllDirectories).Select(f => f.Substring(files.Length + 1)).ToList();
        foreach (var other in Directory.GetDirectories(Stores))
        {
            string o = Path.Combine(other, "applied.txt");
            if (!File.Exists(o)) continue;
            var taken = new HashSet<string>(File.ReadAllLines(o).Select(l => l.Substring(2)), StringComparer.OrdinalIgnoreCase);
            var clash = rels.FirstOrDefault(r => taken.Contains(r));
            if (clash != null) throw new Exception("конфликт с «" + Path.GetFileName(other) + "»: оба меняют " + clash + ". Сначала выключи его.");
        }
        File.WriteAllText(log, "");
        try
        {
            foreach (var rel in rels)
            {
                string dest = Path.Combine(Dir, rel), bak = Path.Combine(mod, "backup", rel);
                bool old = File.Exists(dest);
                if (old) { Directory.CreateDirectory(Path.GetDirectoryName(bak)); File.Copy(dest, bak, true); }
                Directory.CreateDirectory(Path.GetDirectoryName(dest));
                File.AppendAllText(log, (old ? "R|" : "N|") + rel + "\r\n");
                File.Copy(Path.Combine(files, rel), dest, true);
            }
        }
        catch { Unapply(mod); throw; }
    }

    void Unapply(string mod)
    {
        string log = Path.Combine(mod, "applied.txt");
        if (!File.Exists(log)) return;
        foreach (var line in File.ReadAllLines(log))
        {
            string rel = line.Substring(2), dest = Path.Combine(Dir, rel);
            if (line[0] == 'R') File.Copy(Path.Combine(mod, "backup", rel), dest, true);
            else if (File.Exists(dest)) File.Delete(dest);
        }
        File.Delete(log);
    }

    void Scan(string tag, string onDir, string offDir, Func<string, bool> show)
    {
        foreach (bool on in new[] { true, false })
        {
            string dir = on ? onDir : offDir;
            if (!Directory.Exists(dir)) continue;
            foreach (var p in Directory.GetFileSystemEntries(dir).Where(show))
                list.Items.Add(new Mod { Tag = tag, Name = Path.GetFileName(p), OnDir = onDir, OffDir = offDir, On = on }, on);
        }
    }

    void RefreshList()
    {
        if (exe == null || combo.SelectedIndex < 0) return;
        loading = true;
        try
        {
            list.Items.Clear();
            Kind k = Current;
            string engine = Unity ? (Il2Cpp ? "Unity IL2CPP" : "Unity Mono") : project != null ? "Unreal Engine" : "обычная программа";
            status.Text = Path.GetFileNameWithoutExtension(exe) + " (" + engine + ")\n"
                + (k == Kind.Files ? "Моды копируются прямо в папку программы" : Title(k) + (Installed(k) ? ": установлен" : ": не установлен"))
                + (AntiCheat ? ". Есть античит" : "");
            if (k == Kind.BepInEx) Scan(null, In(@"BepInEx\plugins"), In(@"BepInEx\disabled"), p => true);
            else if (k == Kind.MelonLoader) Scan(null, In("Mods"), In("Mods_disabled"), p => true);
            else if (k == Kind.Asi)
            {
                Scan(null, In("plugins"), In("plugins_disabled"), p => Ends(p, ".asi"));
                Scan("scripts", In("scripts"), In("scripts_disabled"), p => Ends(p, ".asi"));
            }
            else if (k == Kind.UE4SS)
            {
                Scan("Lua", UeMods, UeMods + "_disabled", p => Directory.Exists(p) && !UeBuiltIn.Contains(Path.GetFileName(p)));
                Scan("Pak", Paks, PaksOff, p => Ends(p, ".pak"));
            }
            else if (Directory.Exists(Stores))
                foreach (var m in Directory.GetDirectories(Stores))
                {
                    bool on = File.Exists(Path.Combine(m, "applied.txt"));
                    list.Items.Add(new Mod { Name = Path.GetFileName(m), Store = m, On = on }, on);
                }
        }
        catch (Exception ex) { status.Text = "Ошибка: " + ex.Message; }
        finally { loading = false; }
    }

    void Toggle(object sender, ItemCheckEventArgs e)
    {
        if (loading) return;
        var m = (Mod)list.Items[e.Index];
        bool on = e.NewValue == CheckState.Checked;
        BeginInvoke((Action)(() => Run(() =>
        {
            if (on && !Ready()) return;
            if (m.Store != null) { if (on) Apply(m.Store); else Unapply(m.Store); return; }
            string from = on ? m.OffDir : m.OnDir, to = on ? m.OnDir : m.OffDir;
            Directory.CreateDirectory(to);
            foreach (var n in Parts(from, m.Name)) MoveAny(Path.Combine(from, n), Path.Combine(to, n));
        })));
    }

    // pak-мод переносится и удаляется вместе с .utoc, .ucas и .sig
    static List<string> Parts(string dir, string name)
    {
        if (!Ends(name, ".pak")) return new List<string> { name };
        return PakExt.Select(x => Path.GetFileNameWithoutExtension(name) + x).Where(n => File.Exists(Path.Combine(dir, n))).ToList();
    }

    void DeleteMod()
    {
        var m = list.SelectedItem as Mod;
        if (m == null) { Say("Выбери мод в списке."); return; }
        if (!Ask("Удалить " + m.Name + "?")) return;
        if (m.Store != null) { Unapply(m.Store); Directory.Delete(m.Store, true); return; }
        string dir = m.On ? m.OnDir : m.OffDir;
        foreach (var n in Parts(dir, m.Name)) Erase(Path.Combine(dir, n));
    }

    void SearchMods()
    {
        string q = (exe == null ? "" : Path.GetFileNameWithoutExtension(exe) + " ") + "mods";
        Process.Start("https://www.google.com/search?q=" + Uri.EscapeDataString(q));
    }

    void Play()
    {
        if (exe == null) Say("Сначала выбери программу.");
        else Process.Start(new ProcessStartInfo(exe) { WorkingDirectory = Dir });
    }
}

// Lightweight animated, rounded action buttons.
class GlowButton : Button
{
    readonly System.Windows.Forms.Timer anim = new System.Windows.Forms.Timer();
    float level, goal, pulse;
    bool down;
    public GlowButton() {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        anim.Interval = 16;
        anim.Tick += (s,e) => { level += (goal-level)*0.32f; pulse = Math.Max(0, pulse - 0.075f); if (Math.Abs(goal-level)<0.015f) { level=goal; if (pulse == 0) anim.Stop(); } Invalidate(); };
    }
    void Aim(float v) { goal=v; anim.Start(); }
    protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); Aim(1); }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); down=false; Aim(0); }
    protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); down=true; pulse=1; anim.Start(); Invalidate(); }
    protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); down=false; Invalidate(); }
    protected override void OnPaint(PaintEventArgs e) {
        var g=e.Graphics; g.SmoothingMode=SmoothingMode.AntiAlias;
        g.Clear(Parent == null ? BackColor : Parent.BackColor);
        var r=new Rectangle(1,1,Width-3,Height-3); if (down) r.Inflate(-2,-2);
        if (r.Width<12 || r.Height<12) return;
        int d=12; using(var p=new GraphicsPath()) {
            p.AddArc(r.Left,r.Top,d,d,180,90); p.AddArc(r.Right-d,r.Top,d,d,270,90); p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90); p.AddArc(r.Left,r.Bottom-d,d,d,90,90); p.CloseFigure();
            Color c=Color.FromArgb(Math.Min(255,BackColor.R+(int)(level*22)),Math.Min(255,BackColor.G+(int)(level*12)),Math.Min(255,BackColor.B+(int)(level*18)));
            using(var b=new LinearGradientBrush(r, Color.FromArgb(Math.Min(255,c.R+12),Math.Min(255,c.G+7),Math.Min(255,c.B+8)), c, 90f)) g.FillPath(b,p);
            using(var accent=new SolidBrush(Color.FromArgb(100+(int)(level*100),255,64,78))) g.FillRectangle(accent,r.Left+5,r.Top+10,2,Math.Max(1,r.Height-20));
            if (pulse > 0) { using(var b=new SolidBrush(Color.FromArgb((int)(pulse*95), 255, 65, 75))) g.FillPath(b,p); }
            using(var pen=new Pen(Color.FromArgb(70+(int)(level*75),220,130,150))) g.DrawPath(pen,p);
        }
        string glyph=Tag as string;
        if (!String.IsNullOrEmpty(glyph)) {
            TextRenderer.DrawText(g,glyph,Font,new Rectangle(10,0,24,Height),Color.FromArgb(255,165,180),TextFormatFlags.VerticalCenter|TextFormatFlags.HorizontalCenter);
            TextRenderer.DrawText(g,Text,Font,new Rectangle(40,0,Width-46,Height),ForeColor,TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis);
        } else TextRenderer.DrawText(g,Text,Font,ClientRectangle,ForeColor,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
    }
    protected override void Dispose(bool disposing) { if(disposing) anim.Dispose(); base.Dispose(disposing); }
}

// Cursor-reactive red/black ambient lighting, clipped to the sidebar.
class ReactivePanel : Panel
{
    readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();
    PointF light;
    public ReactivePanel() {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        light = new PointF(80, 120);
        timer.Interval = 33;
        timer.Tick += (s,e) => {
            if (!Visible || !IsHandleCreated) return;
            Point p = PointToClient(Cursor.Position);
            float x = Math.Max(0, Math.Min(Width, p.X));
            float y = Math.Max(0, Math.Min(Height, p.Y));
            if (Math.Abs(x-light.X)+Math.Abs(y-light.Y) < 0.5f) return;
            light = new PointF(light.X+(x-light.X)*0.18f, light.Y+(y-light.Y)*0.18f);
            Invalidate();
        };
        timer.Start();
    }
    protected override void OnPaintBackground(PaintEventArgs e) { }
    protected override void OnPaint(PaintEventArgs e) {
        var g=e.Graphics; g.Clear(Color.FromArgb(16, 10, 15));
        if (Width < 2 || Height < 2) return;
        g.SmoothingMode=SmoothingMode.AntiAlias;
        float radius=240;
        using(var path=new GraphicsPath()) {
            path.AddEllipse(light.X-radius, light.Y-radius, radius*2, radius*2);
            using(var brush=new PathGradientBrush(path)) {
                brush.CenterPoint=light; brush.CenterColor=Color.FromArgb(112, 23, 35);
                brush.SurroundColors=new Color[] { Color.FromArgb(16, 10, 15) };
                g.FillPath(brush,path);
            }
        }
        using(var pen=new Pen(Color.FromArgb(100, 30, 43))) g.DrawLine(pen,Width-1,0,Width-1,Height);
        base.OnPaint(e);
    }
    protected override void Dispose(bool disposing) { if(disposing) timer.Dispose(); base.Dispose(disposing); }
}

class PixelCredit : Control
{
    public PixelCredit() { SetStyle(ControlStyles.SupportsTransparentBackColor | ControlStyles.UserPaint, true); BackColor = Color.Transparent; }
    protected override void OnPaint(PaintEventArgs e) {
        e.Graphics.TextRenderingHint = System.Drawing.Text.TextRenderingHint.SingleBitPerPixelGridFit;
        using (var f = new Font("Courier New", 10, FontStyle.Bold))
        using (var b = new SolidBrush(Color.FromArgb(245, 91, 108)))
            e.Graphics.DrawString("by 3eyekill", f, b, 0, 0);
    }
}
