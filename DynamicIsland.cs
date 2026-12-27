// Dynamic Island cho laptop Windows (WPF, .NET Framework 4.x, C# 5)
// Mở bằng shortcut "Dynamic Island" (DynamicIsland.ps1 biên dịch file này trong bộ nhớ rồi chạy).
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Media;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;
using Shapes = System.Windows.Shapes;
using WF = System.Windows.Forms;
using SD = System.Drawing;

namespace DynamicIsland
{
    static class Native
    {
        [DllImport("user32.dll")] public static extern int GetWindowLong(IntPtr h, int i);
        [DllImport("user32.dll")] public static extern int SetWindowLong(IntPtr h, int i, int v);
        [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
        [DllImport("user32.dll")] public static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
        [DllImport("user32.dll")] public static extern short GetKeyState(int vk);
        [DllImport("user32.dll")] public static extern short GetAsyncKeyState(int vk);
        [DllImport("shell32.dll")] public static extern int SHQueryUserNotificationState(out int state);
        [DllImport("user32.dll")] public static extern bool DestroyIcon(IntPtr h);
        [DllImport("user32.dll", SetLastError = true)] public static extern bool RegisterHotKey(IntPtr h, int id, uint mods, uint vk);

        public const int GWL_EXSTYLE = -20;
        public const int WS_EX_TOOLWINDOW = 0x80, WS_EX_NOACTIVATE = 0x08000000;
        public static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
        public const uint SWP_NOSIZE = 1, SWP_NOMOVE = 2, SWP_NOACTIVATE = 0x10;
        public const uint MOD_ALT = 1, MOD_CONTROL = 2, MOD_NOREPEAT = 0x4000;
        public const int WM_HOTKEY = 0x0312;

        public static void PressKey(byte vk)
        {
            keybd_event(vk, 0, 1, UIntPtr.Zero);       // KEYEVENTF_EXTENDEDKEY
            keybd_event(vk, 0, 1 | 2, UIntPtr.Zero);   // + KEYEVENTF_KEYUP
        }

        // Ẩn khỏi Alt+Tab và không cướp focus
        public static void MakeToolWindow(Window w)
        {
            var hwnd = new WindowInteropHelper(w).Handle;
            SetWindowLong(hwnd, GWL_EXSTYLE, GetWindowLong(hwnd, GWL_EXSTYLE) | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE);
        }

        public static void RaiseTopmost(Window w)
        {
            var hwnd = new WindowInteropHelper(w).Handle;
            SetWindowPos(hwnd, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
        }
    }

    enum IslandState { Compact, Activity, Expanded }

    static class Theme
    {
        public static readonly Brush Green = Hex("#30D158");
        public static readonly Brush Orange = Hex("#FF9F0A");
        public static readonly Brush Red = Hex("#FF453A");
        public static readonly Brush Blue = Hex("#0A84FF");
        public static readonly Brush Gray = Hex("#98989F");
        public static readonly Brush ArtBg = new SolidColorBrush(Color.FromArgb(50, 255, 255, 255));
        public static readonly Brush Btn = new SolidColorBrush(Color.FromArgb(38, 255, 255, 255));
        public static readonly Brush BtnHover = new SolidColorBrush(Color.FromArgb(70, 255, 255, 255));
        public static readonly Brush Track = new SolidColorBrush(Color.FromArgb(50, 255, 255, 255));
        // Font chữ: NANG Intro (Book cho chữ thường, Bold cho chữ đậm); thiếu file thì dùng Segoe UI
        public static readonly FontFamily Ui = LoadFont("NANG Intro Book", "NANGIntro-Book.ttf");
        public static readonly FontFamily UiBold = LoadFont("NANG Intro Bold", "NANGIntro-Bold.ttf");
        public static bool CustomFont { get { return Ui.Source.Contains("NANG") && UiBold.Source.Contains("NANG"); } }
        static FontFamily LoadFont(string family, string file)
        {
            var dirs = new List<string>();
            if (!string.IsNullOrEmpty(Program.AppDir)) dirs.Add(Path.Combine(Program.AppDir, "fonts"));
            dirs.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Microsoft\Windows\Fonts"));
            dirs.Add(Environment.GetFolderPath(Environment.SpecialFolder.Fonts));
            foreach (var d in dirs)
            {
                try
                {
                    if (File.Exists(Path.Combine(d, file)))
                        return new FontFamily(new Uri(d.TrimEnd('\\') + "\\"), "./#" + family);
                }
                catch { }
            }
            return new FontFamily("Segoe UI Variable Display, Segoe UI");
        }
        public static readonly FontFamily Icons = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");
        public static Brush Hex(string s)
        {
            var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(s)); b.Freeze(); return b;
        }
    }

    static class UiKit
    {
        // Độ đậm gốc của chữ (chỉ gắn cho chữ, không gắn cho icon) để đổi font qua lại mà không mất kiểu
        static readonly DependencyProperty BaseWeightProperty =
            DependencyProperty.RegisterAttached("BaseWeight", typeof(object), typeof(UiKit), new PropertyMetadata(null));

        public static TextBlock Text(string s, double size, Brush fg, FontWeight w)
        {
            var t = MakeText(s, size, fg, w);
            t.SetValue(BaseWeightProperty, w);
            return t;
        }

        // Đổi font cho mọi chữ bên trong root; custom == null: về font mặc định của app
        public static void ApplyFont(DependencyObject root, FontFamily custom)
        {
            var t = root as TextBlock;
            if (t != null)
            {
                object w = t.GetValue(BaseWeightProperty);
                if (w != null) StyleText(t, (FontWeight)w, custom);
                return;
            }
            foreach (var c in LogicalTreeHelper.GetChildren(root))
            {
                var d = c as DependencyObject;
                if (d != null) ApplyFont(d, custom);
            }
        }

        static void StyleText(TextBlock t, FontWeight w, FontFamily custom)
        {
            if (custom != null)
            {
                t.FontFamily = custom; t.FontWeight = w;
                // Có font dòng rất cao: cố định chiều cao dòng để không đẩy lệch bố cục đảo
                t.LineStackingStrategy = LineStackingStrategy.BlockLineHeight;
                t.LineHeight = Math.Ceiling(t.FontSize * 1.33);
                return;
            }
            var d = MakeText("", t.FontSize, t.Foreground, w);
            t.FontFamily = d.FontFamily; t.FontWeight = d.FontWeight;
            t.ClearValue(TextBlock.LineStackingStrategyProperty); t.ClearValue(TextBlock.LineHeightProperty);
        }

        static TextBlock MakeText(string s, double size, Brush fg, FontWeight w)
        {
            if (Theme.CustomFont)
            {
                // Font chỉ có 2 độ đậm: chọn đúng file để không bị làm đậm giả
                bool bold = w.ToOpenTypeWeight() >= 600;
                return new TextBlock
                {
                    Text = s, FontSize = size, Foreground = fg,
                    FontFamily = bold ? Theme.UiBold : Theme.Ui, FontWeight = bold ? FontWeights.Bold : FontWeights.Normal,
                    VerticalAlignment = VerticalAlignment.Center
                };
            }
            return new TextBlock
            {
                Text = s, FontSize = size, Foreground = fg, FontWeight = w, FontFamily = Theme.Ui,
                VerticalAlignment = VerticalAlignment.Center
            };
        }
        public static TextBlock Glyph(string s, double size, Brush fg)
        {
            return new TextBlock
            {
                Text = s, FontSize = size, Foreground = fg, FontFamily = Theme.Icons,
                VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center
            };
        }
        public static BitmapImage LoadImage(string path, int decodeWidth)
        {
            try
            {
                if (string.IsNullOrEmpty(path) || !File.Exists(path)) return null;
                var b = new BitmapImage();
                b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; b.UriSource = new Uri(path);
                b.DecodePixelWidth = decodeWidth; b.EndInit(); b.Freeze();
                return b;
            }
            catch { return null; }
        }
        public static BitmapImage ImageFromBytes(byte[] data, int decodeWidth)
        {
            try
            {
                if (data == null || data.Length == 0) return null;
                var b = new BitmapImage();
                b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; b.StreamSource = new MemoryStream(data);
                b.DecodePixelWidth = decodeWidth; b.EndInit(); b.Freeze();
                return b;
            }
            catch { return null; }
        }
    }

    // ================== Font người dùng tự chọn cho đảo ==================
    public class FontItem
    {
        public string Name { get; set; }        // tên hiện trong danh sách
        public string Family { get; set; }      // tên họ font; rỗng = mặc định của app
        public string Dir { get; set; }         // thư mục chứa font đã thêm từ file; rỗng = font có sẵn trong Windows
        public FontFamily Face { get; set; }
    }

    static class UserFonts
    {
        // Mỗi lần thêm nằm trong một thư mục con riêng, vì WPF nhớ danh sách font của thư mục đã đọc
        static readonly string Root = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"DynamicIslandLaptop\fonts");

        // null: dùng font mặc định của app
        public static FontFamily Resolve(string family, string dir)
        {
            if (string.IsNullOrEmpty(family)) return null;
            try
            {
                string esc = family.Replace(",", ",,"); // dấu phẩy ngăn cách các font dự phòng
                if (string.IsNullOrEmpty(dir)) return new FontFamily(esc + ", Segoe UI");
                if (!Directory.Exists(dir)) return null;
                return new FontFamily(new Uri(dir.TrimEnd('\\') + "\\"), "./#" + esc + ", Segoe UI");
            }
            catch (Exception ex) { IslandWindow.Log("font: " + ex.Message); return null; }
        }

        static string FamilyName(FontFamily f)
        {
            string n;
            if (f.FamilyNames.TryGetValue(System.Windows.Markup.XmlLanguage.GetLanguage("en-us"), out n)) return n;
            foreach (var v in f.FamilyNames.Values) return v;
            return "";
        }

        static List<FontItem> ReadDir(string dir)
        {
            var list = new List<FontItem>();
            try
            {
                foreach (var f in Fonts.GetFontFamilies(dir.TrimEnd('\\') + "\\"))
                {
                    string n = FamilyName(f);
                    if (n.Length == 0) continue;
                    var face = Resolve(n, dir);
                    if (face != null) list.Add(new FontItem { Name = n + "  (đã thêm)", Family = n, Dir = dir, Face = face });
                }
            }
            catch (Exception ex) { IslandWindow.Log("font dir: " + ex.Message); }
            return list;
        }

        // Mặc định, rồi font đã thêm từ file (mới nhất trước), rồi font có sẵn trong Windows
        public static List<FontItem> All()
        {
            var list = new List<FontItem> { new FontItem { Name = "Mặc định", Family = "", Dir = "", Face = Theme.Ui } };
            if (Directory.Exists(Root))
            {
                var dirs = Directory.GetDirectories(Root);
                Array.Sort(dirs, StringComparer.OrdinalIgnoreCase); Array.Reverse(dirs);
                var seen = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
                foreach (var d in dirs)
                    foreach (var it in ReadDir(d))
                        if (!seen.ContainsKey(it.Family)) { seen[it.Family] = true; list.Add(it); }
            }
            var sys = new List<FontItem>();
            foreach (var f in Fonts.SystemFontFamilies)
            {
                string n = f.Source;
                if (string.IsNullOrEmpty(n) || IsSymbol(n)) continue;
                sys.Add(new FontItem { Name = n, Family = n, Dir = "", Face = f });
            }
            sys.Sort(delegate(FontItem a, FontItem b) { return string.Compare(a.Name, b.Name, StringComparison.CurrentCultureIgnoreCase); });
            list.AddRange(sys);
            return list;
        }

        // Font chỉ có ký hiệu, không dùng làm chữ được
        static bool IsSymbol(string n)
        {
            foreach (var x in new[] { "Wingdings", "Webdings", "Marlett", "MDL2", "Fluent Icons", "Symbol", "MT Extra", "Bookshelf" })
                if (n.IndexOf(x, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return false;
        }

        // Chép file font vào %APPDATA%; trả về các họ font đọc được (rỗng nếu file hỏng)
        public static List<FontItem> Import(string[] files)
        {
            string dir = Path.Combine(Root, DateTime.Now.Ticks.ToString(CultureInfo.InvariantCulture));
            Directory.CreateDirectory(dir);
            // Đổi tên file để ký tự lạ (#, %) không làm hỏng đường dẫn font
            for (int i = 0; i < files.Length; i++)
                File.Copy(files[i], Path.Combine(dir, "font" + i + Path.GetExtension(files[i]).ToLowerInvariant()));
            var list = ReadDir(dir);
            if (list.Count == 0) { try { Directory.Delete(dir, true); } catch { } }
            return list;
        }

        public static bool HasVietnamese(FontFamily f)
        {
            try
            {
                GlyphTypeface g;
                if (!new Typeface(f, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal).TryGetGlyphTypeface(out g)) return true;
                foreach (char c in "ăđơưếỡậ") if (!g.CharacterToGlyphMap.ContainsKey(c)) return false;
            }
            catch { }
            return true;
        }
    }

    // ================== Gọi API WinRT (media của Windows) bằng reflection ==================
    static class WinRT
    {
        static readonly Assembly Rt = Assembly.Load("System.Runtime.WindowsRuntime, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089");
        static MethodInfo asTaskOp, asStreamForRead;

        static WinRT()
        {
            foreach (var m in Rt.GetType("System.WindowsRuntimeSystemExtensions").GetMethods())
                if (m.Name == "AsTask" && m.IsGenericMethodDefinition && m.GetParameters().Length == 1 &&
                    m.GetParameters()[0].ParameterType.Name == "IAsyncOperation`1") asTaskOp = m;
            foreach (var m in Rt.GetType("System.IO.WindowsRuntimeStreamExtensions").GetMethods())
                if (m.Name == "AsStreamForRead" && m.GetParameters().Length == 1) asStreamForRead = m;
        }

        public static Type T(string name, string winmd) { return Type.GetType(name + ", " + winmd + ", ContentType=WindowsRuntime", true); }

        static MethodInfo FindMethod(Type t, string name)
        {
            var mi = t.GetMethod(name, Type.EmptyTypes);
            if (mi != null) return mi;
            foreach (var i in t.GetInterfaces()) { mi = i.GetMethod(name, Type.EmptyTypes); if (mi != null) return mi; }
            return null;
        }
        static PropertyInfo FindProp(Type t, string name)
        {
            var pi = t.GetProperty(name);
            if (pi != null) return pi;
            foreach (var i in t.GetInterfaces()) { pi = i.GetProperty(name); if (pi != null) return pi; }
            return null;
        }

        public static object Get(object o, string prop) { var p = FindProp(o.GetType(), prop); return p == null ? null : p.GetValue(o, null); }
        public static object Call(object o, string m) { return FindMethod(o.GetType(), m).Invoke(o, null); }

        static object Await(MethodInfo mi, object target)
        {
            object op = mi.Invoke(target, null);
            var task = (Task)asTaskOp.MakeGenericMethod(mi.ReturnType.GetGenericArguments()[0]).Invoke(null, new[] { op });
            if (!task.Wait(4000)) return null;
            return task.GetType().GetProperty("Result").GetValue(task, null);
        }
        public static object CallAsync(object o, string m) { return Await(FindMethod(o.GetType(), m), o); }
        public static object CallStaticAsync(Type t, string m) { return Await(t.GetMethod(m, Type.EmptyTypes), null); }
        public static Stream AsStream(object winrtStream) { return (Stream)asStreamForRead.Invoke(null, new[] { winrtStream }); }
    }

    class MediaInfo
    {
        public string Title = "", Artist = "", App = "", Key = "";
        public bool Playing;
        public TimeSpan Position, Duration;
        public DateTime PositionAt;
        public byte[] Thumb;
    }

    // Đọc bài/video đang phát mỗi giây trên luồng nền (Spotify, YouTube trong trình duyệt, Media Player...)
    class MediaWatcher
    {
        readonly Dispatcher ui; readonly Action<MediaInfo> onUpdate;
        object mgr, session;
        string thumbKey; byte[] thumb;
        int failures;

        public MediaWatcher(Dispatcher ui, Action<MediaInfo> onUpdate)
        {
            this.ui = ui; this.onUpdate = onUpdate;
            var th = new Thread(Loop) { IsBackground = true, Name = "MediaWatcher" };
            th.SetApartmentState(ApartmentState.MTA);
            th.Start();
        }

        public bool HasSession { get { return session != null; } }

        void Loop()
        {
            while (true)
            {
                MediaInfo info = null;
                try { info = Fetch(); failures = 0; }
                catch (Exception ex)
                {
                    mgr = null; session = null; failures++;
                    if (failures < 4) IslandWindow.Log("media error: " + ex.GetBaseException().Message);
                }
                var copy = info;
                ui.BeginInvoke(new Action(delegate { onUpdate(copy); }));
                Thread.Sleep(failures > 10 ? 10000 : 1000);
            }
        }

        MediaInfo Fetch()
        {
            if (mgr == null)
            {
                var t = WinRT.T("Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager", "Windows.Media.Control");
                mgr = WinRT.CallStaticAsync(t, "RequestAsync");
                if (mgr == null) return null;
            }
            var s = WinRT.Call(mgr, "GetCurrentSession");
            session = s;
            if (s == null) return null;
            var p = WinRT.CallAsync(s, "TryGetMediaPropertiesAsync");
            if (p == null) return null;
            var info = new MediaInfo();
            info.Title = (WinRT.Get(p, "Title") as string) ?? "";
            info.Artist = (WinRT.Get(p, "Artist") as string) ?? "";
            info.App = (WinRT.Get(s, "SourceAppUserModelId") as string) ?? "";
            if (info.Title.Length == 0) return null;
            var pb = WinRT.Call(s, "GetPlaybackInfo");
            info.Playing = Convert.ToString(WinRT.Get(pb, "PlaybackStatus")) == "Playing";
            try
            {
                var tl = WinRT.Call(s, "GetTimelineProperties");
                info.Position = (TimeSpan)WinRT.Get(tl, "Position");
                info.Duration = (TimeSpan)WinRT.Get(tl, "EndTime") - (TimeSpan)WinRT.Get(tl, "StartTime");
                info.PositionAt = ((DateTimeOffset)WinRT.Get(tl, "LastUpdatedTime")).UtcDateTime;
            }
            catch { }
            info.Key = info.Title + "|" + info.Artist + "|" + info.App;
            if (info.Key != thumbKey || thumb == null)
            {
                if (info.Key != thumbKey) thumb = null;
                thumbKey = info.Key;
                var th = WinRT.Get(p, "Thumbnail");
                if (th != null)
                {
                    try
                    {
                        var ws = WinRT.CallAsync(th, "OpenReadAsync");
                        if (ws != null)
                            using (var st = WinRT.AsStream(ws)) using (var ms = new MemoryStream()) { st.CopyTo(ms); thumb = ms.ToArray(); }
                    }
                    catch { }
                }
            }
            info.Thumb = thumb;
            return info;
        }

        // name: TryTogglePlayPauseAsync / TrySkipNextAsync / TrySkipPreviousAsync
        public void Command(string name)
        {
            var s = session;
            if (s == null) return;
            ThreadPool.QueueUserWorkItem(delegate { try { WinRT.CallAsync(s, name); } catch { } });
        }

        public static string AppName(string id)
        {
            if (string.IsNullOrEmpty(id)) return "";
            string s = id.ToLowerInvariant();
            if (s.Contains("spotify")) return "Spotify";
            if (s.Contains("chrome")) return "Chrome";
            if (s.Contains("msedge") || s.Contains("microsoftedge")) return "Edge";
            if (s.Contains("brave")) return "Brave";
            if (s.Contains("firefox")) return "Firefox";
            if (s.Contains("opera")) return "Opera";
            if (s.Contains("coccoc") || s == "browser.exe") return "Cốc Cốc";
            if (s.Contains("zunemusic") || s.Contains("zunevideo") || s.Contains("mediaplayer")) return "Media Player";
            if (s.Contains("vlc")) return "VLC";
            string r = id.Split('!')[0];
            if (r.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) r = r.Substring(0, r.Length - 4);
            int dot = r.LastIndexOf('.'); if (dot >= 0 && dot < r.Length - 1) r = r.Substring(dot + 1);
            int us = r.IndexOf('_'); if (us > 0) r = r.Substring(0, us);
            return r;
        }
    }

    // ================== Lời bài hát chạy theo nhạc (chỉ cho Spotify) ==================
    // Lấy lời có mốc thời gian (LRC) từ LRCLIB (lrclib.net): miễn phí, không cần tài khoản.
    // Chỉ gửi tên bài, nghệ sĩ và độ dài bài.
    class LyricLine { public double T; public string Text; }

    class LyricsService
    {
        readonly Dispatcher ui; readonly Action onLoaded;
        readonly Dictionary<string, List<LyricLine>> cache = new Dictionary<string, List<LyricLine>>();
        readonly HashSet<string> pending = new HashSet<string>();
        static readonly System.Text.RegularExpressions.Regex Stamp =
            new System.Text.RegularExpressions.Regex(@"\[(\d+):(\d+(?:[.:]\d+)?)\]");

        public LyricsService(Dispatcher ui, Action onLoaded) { this.ui = ui; this.onLoaded = onLoaded; }

        // null: đang tải; danh sách rỗng: bài này không có lời đồng bộ
        public List<LyricLine> Get(MediaInfo m)
        {
            List<LyricLine> l;
            if (cache.TryGetValue(m.Key, out l)) return l;
            if (pending.Contains(m.Key)) return null;
            pending.Add(m.Key);
            string key = m.Key, title = m.Title, artist = m.Artist;
            double dur = m.Duration.TotalSeconds;
            ThreadPool.QueueUserWorkItem(delegate
            {
                List<LyricLine> res = null; bool failed = false;
                try { res = Fetch(title, artist, dur); }
                catch (Exception ex) { failed = true; IslandWindow.Log("lyrics: " + ex.GetBaseException().Message); }
                if (failed) Thread.Sleep(30000); // mất mạng: 30 giây sau mới thử lại bài này
                ui.BeginInvoke(new Action(delegate
                {
                    pending.Remove(key);
                    if (!failed) { cache[key] = res; onLoaded(); }
                }));
            });
            return null;
        }

        static List<LyricLine> Fetch(string title, string artist, double dur)
        {
            string first = artist.Split(',')[0].Trim();
            string lrc = null;
            if (dur >= 1)
            {
                string d = "&duration=" + (int)Math.Round(dur);
                lrc = JsonString(Http("https://lrclib.net/api/get?" + Query(title, artist) + d), "syncedLyrics");
                if (string.IsNullOrEmpty(lrc) && first != artist)
                    lrc = JsonString(Http("https://lrclib.net/api/get?" + Query(title, first) + d), "syncedLyrics");
            }
            if (string.IsNullOrEmpty(lrc))
                lrc = JsonString(Http("https://lrclib.net/api/search?" + Query(title, first)), "syncedLyrics");
            return Parse(lrc);
        }

        static string Query(string title, string artist)
        {
            return "track_name=" + Uri.EscapeDataString(title) + "&artist_name=" + Uri.EscapeDataString(artist);
        }

        static string Http(string url)
        {
            System.Net.ServicePointManager.SecurityProtocol |= (System.Net.SecurityProtocolType)3072; // TLS 1.2
            var req = (System.Net.HttpWebRequest)System.Net.WebRequest.Create(url);
            req.UserAgent = "DynamicIslandLaptop (https://github.com/hominhnhut2007/dynamic-island-laptop)";
            req.Timeout = 10000; req.ReadWriteTimeout = 10000;
            try
            {
                using (var resp = req.GetResponse())
                using (var r = new StreamReader(resp.GetResponseStream(), System.Text.Encoding.UTF8))
                    return r.ReadToEnd();
            }
            catch (System.Net.WebException ex)
            {
                var hr = ex.Response as System.Net.HttpWebResponse;
                if (hr != null && hr.StatusCode == System.Net.HttpStatusCode.NotFound) return null;
                throw;
            }
        }

        // Lấy giá trị chuỗi đầu tiên (khác null) của khóa trong JSON, đủ dùng cho phản hồi của LRCLIB
        static string JsonString(string json, string key)
        {
            if (json == null) return null;
            string pat = "\"" + key + "\":";
            int i = 0;
            while ((i = json.IndexOf(pat, i, StringComparison.Ordinal)) >= 0)
            {
                i += pat.Length;
                while (i < json.Length && json[i] == ' ') i++;
                if (i >= json.Length || json[i] != '"') continue;
                var sb = new System.Text.StringBuilder();
                for (i++; i < json.Length; i++)
                {
                    char c = json[i];
                    if (c == '"') return sb.ToString();
                    if (c != '\\') { sb.Append(c); continue; }
                    if (++i >= json.Length) break;
                    char e = json[i];
                    if (e == 'n') sb.Append('\n');
                    else if (e == 't') sb.Append('\t');
                    else if (e == 'r' || e == 'b' || e == 'f') { }
                    else if (e == 'u' && i + 4 < json.Length) { sb.Append((char)Convert.ToInt32(json.Substring(i + 1, 4), 16)); i += 4; }
                    else sb.Append(e);
                }
                return null;
            }
            return null;
        }

        static List<LyricLine> Parse(string lrc)
        {
            var list = new List<LyricLine>();
            if (string.IsNullOrEmpty(lrc)) return list;
            foreach (var raw in lrc.Split('\n'))
            {
                var ms = Stamp.Matches(raw);
                if (ms.Count == 0) continue;
                var last = ms[ms.Count - 1];
                string text = raw.Substring(last.Index + last.Length).Trim();
                foreach (System.Text.RegularExpressions.Match m in ms)
                {
                    double t = int.Parse(m.Groups[1].Value) * 60 +
                        double.Parse(m.Groups[2].Value.Replace(':', '.'), CultureInfo.InvariantCulture);
                    list.Add(new LyricLine { T = t, Text = text });
                }
            }
            list.Sort(delegate(LyricLine x, LyricLine y) { return x.T.CompareTo(y.T); });
            return list;
        }

        // Dòng đang hát tại giây t (-1: chưa tới dòng đầu)
        public static int IndexAt(List<LyricLine> l, double t)
        {
            int idx = -1;
            for (int i = 0; i < l.Count; i++) { if (l[i].T <= t) idx = i; else break; }
            return idx;
        }
    }

    // ================== Cài đặt (lưu trong HKCU\Software\DynamicIslandLaptop) ==================
    class Settings
    {
        public double PosX = double.NaN, PosY = double.NaN;
        public int Size = 1, ThemeId = 0, BgColor = 0, Accent = 0, Opacity = 100, Dim = 1;
        public string ImagePath = "";
        public double FocusX = double.NaN, FocusY = double.NaN; // vị trí mắt nhân vật trong ảnh của bạn (0..1)
        public bool ShowPercent = true, Clock12h = false, ShowSeconds = false, ShowMedia = true, NotifyTrack = true;
        public bool HoverExpand = true, HideFullscreen = true, NotifyPower = true, NotifyCaps = true;
        public bool ShowLyrics = true;
        public int LyricStyle = 0; // 0: chữ nghiêng, 1: kiểu story Instagram
        public string FontName = "", FontDir = ""; // font của đảo; rỗng = mặc định (xem UserFonts)

        public static readonly string[] BgNames = { "Đen", "Than chì", "Xanh đêm", "Tím than", "Rêu" };
        public static readonly string[] BgColors = { "#000000", "#1C1C1E", "#0B1A33", "#1E1030", "#0F2018" };
        public static readonly string[] AccentNames = { "Cam", "Xanh lá", "Xanh dương", "Tím", "Hồng", "Trắng" };
        public static readonly string[] AccentColors = { "#FF9F0A", "#30D158", "#0A84FF", "#BF5AF2", "#FF375F", "#FFFFFF" };
        public static readonly double[] Scales = { 0.85, 1.0, 1.15 };
        public static readonly int[] DimValues = { 0, 25, 45, 65 };
        const string Key = @"Software\DynamicIslandLaptop";

        static int Clamp(int v, int lo, int hi) { return Math.Max(lo, Math.Min(hi, v)); }
        public double Scale { get { return Scales[Clamp(Size, 0, Scales.Length - 1)]; } }
        public int DimPercent { get { return DimValues[Clamp(Dim, 0, DimValues.Length - 1)]; } }
        public Brush AccentBrush { get { return Theme.Hex(AccentColors[Clamp(Accent, 0, AccentColors.Length - 1)]); } }
        public Brush SolidBrush { get { return Theme.Hex(BgColors[Clamp(BgColor, 0, BgColors.Length - 1)]); } }

        public void ResetLook()
        {
            var d = new Settings();
            Size = d.Size; ThemeId = d.ThemeId; BgColor = d.BgColor; Accent = d.Accent; Opacity = d.Opacity; Dim = d.Dim;
            ShowPercent = d.ShowPercent; Clock12h = d.Clock12h; ShowSeconds = d.ShowSeconds; ShowMedia = d.ShowMedia; NotifyTrack = d.NotifyTrack;
            HoverExpand = d.HoverExpand; HideFullscreen = d.HideFullscreen; NotifyPower = d.NotifyPower; NotifyCaps = d.NotifyCaps;
            ShowLyrics = d.ShowLyrics; LyricStyle = d.LyricStyle;
            FontName = d.FontName; FontDir = d.FontDir;
        }

        static int GetInt(RegistryKey k, string n, int def) { object v = k.GetValue(n); return v is int ? (int)v : def; }
        static bool GetBool(RegistryKey k, string n, bool def) { return GetInt(k, n, def ? 1 : 0) != 0; }
        static double GetDouble(RegistryKey k, string n)
        {
            double d;
            var s = k.GetValue(n) as string;
            return s != null && double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out d) ? d : double.NaN;
        }
        static string D(double v) { return double.IsNaN(v) ? "" : v.ToString("R", CultureInfo.InvariantCulture); }

        public static Settings Load()
        {
            var s = new Settings();
            using (var k = Registry.CurrentUser.CreateSubKey(Key))
            {
                if (k == null) return s;
                foreach (var old in new[] { "X", "Y", "Anchor", "Background" }) k.DeleteValue(old, false); // giá trị của bản cũ
                s.PosX = GetDouble(k, "PosX"); s.PosY = GetDouble(k, "PosY");
                s.Size = Clamp(GetInt(k, "Size", s.Size), 0, 2);
                s.ThemeId = Clamp(GetInt(k, "Theme", s.ThemeId), 0, ThemeLayer.Names.Length - 1);
                s.BgColor = Clamp(GetInt(k, "BgColor", s.BgColor), 0, BgColors.Length - 1);
                s.Accent = Clamp(GetInt(k, "Accent", s.Accent), 0, AccentColors.Length - 1);
                s.Opacity = Clamp(GetInt(k, "Opacity", s.Opacity), 30, 100);
                s.Dim = Clamp(GetInt(k, "Dim", s.Dim), 0, DimValues.Length - 1);
                s.ImagePath = (k.GetValue("ImagePath") as string) ?? "";
                s.FocusX = GetDouble(k, "FocusX"); s.FocusY = GetDouble(k, "FocusY");
                s.ShowPercent = GetBool(k, "ShowPercent", true); s.Clock12h = GetBool(k, "Clock12h", false);
                s.ShowSeconds = GetBool(k, "ShowSeconds", false); s.ShowMedia = GetBool(k, "ShowMedia", true);
                s.NotifyTrack = GetBool(k, "NotifyTrack", true); s.HoverExpand = GetBool(k, "HoverExpand", true);
                s.HideFullscreen = GetBool(k, "HideFullscreen", true); s.NotifyPower = GetBool(k, "NotifyPower", true);
                s.NotifyCaps = GetBool(k, "NotifyCaps", true); s.ShowLyrics = GetBool(k, "ShowLyrics", true);
                s.LyricStyle = Clamp(GetInt(k, "LyricStyle", s.LyricStyle), 0, 1);
                s.FontName = (k.GetValue("FontName") as string) ?? ""; s.FontDir = (k.GetValue("FontDir") as string) ?? "";
            }
            if (s.ThemeId == 6 && UiKit.LoadImage(s.ImagePath, 64) == null) s.ThemeId = 0;
            if (!ThemeLayer.Available(s.ThemeId)) s.ThemeId = 0;
            return s;
        }

        public void Save()
        {
            using (var k = Registry.CurrentUser.CreateSubKey(Key))
            {
                if (k == null) return;
                k.SetValue("PosX", D(PosX)); k.SetValue("PosY", D(PosY));
                k.SetValue("Size", Size); k.SetValue("Theme", ThemeId); k.SetValue("BgColor", BgColor);
                k.SetValue("Accent", Accent); k.SetValue("Opacity", Opacity); k.SetValue("Dim", Dim);
                k.SetValue("ImagePath", ImagePath ?? "");
                k.SetValue("FocusX", D(FocusX)); k.SetValue("FocusY", D(FocusY));
                k.SetValue("ShowPercent", ShowPercent ? 1 : 0); k.SetValue("Clock12h", Clock12h ? 1 : 0);
                k.SetValue("ShowSeconds", ShowSeconds ? 1 : 0); k.SetValue("ShowMedia", ShowMedia ? 1 : 0);
                k.SetValue("NotifyTrack", NotifyTrack ? 1 : 0); k.SetValue("HoverExpand", HoverExpand ? 1 : 0);
                k.SetValue("HideFullscreen", HideFullscreen ? 1 : 0); k.SetValue("NotifyPower", NotifyPower ? 1 : 0);
                k.SetValue("NotifyCaps", NotifyCaps ? 1 : 0); k.SetValue("ShowLyrics", ShowLyrics ? 1 : 0);
                k.SetValue("LyricStyle", LyricStyle);
                k.SetValue("FontName", FontName ?? ""); k.SetValue("FontDir", FontDir ?? "");
            }
        }
    }

    // ================== Nền của đảo: màu trơn, theme động, hoặc ảnh ==================
    static class ThemeLayer
    {
        public static readonly string[] Names = { "Trơn", "Cực quang", "Hoàng hôn", "Đại dương", "Neon", "Thiên hà", "Ảnh của bạn", "Phố pixel", "Thế giới khối", "Anime", "Mèo", "Mưa & hoa cúc", "Quán cà phê" };
        // Thứ tự hiện trong cửa sổ Tùy chỉnh (ô "Ảnh của bạn" để cuối)
        public static readonly int[] Order = { 0, 1, 2, 3, 4, 5, 7, 8, 9, 10, 11, 12, 6 };

        // Theme ảnh có sẵn chỉ hiện khi có file ảnh trong thư mục themes (bản công khai không kèm ảnh)
        public static bool Available(int id)
        {
            if (id == 11) return File.Exists(MoreScenes.RainImagePath);
            if (id == 12) return File.Exists(MoreScenes.CafeImagePath);
            return true;
        }

        static DoubleAnimation Loop(double from, double to, double secs)
        {
            var a = new DoubleAnimation(from, to, TimeSpan.FromSeconds(secs))
            {
                AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever,
                EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }
            };
            Timeline.SetDesiredFrameRate(a, 30);
            return a;
        }
        static DoubleAnimation Spin(double secs)
        {
            var a = new DoubleAnimation(0, 360, TimeSpan.FromSeconds(secs)) { RepeatBehavior = RepeatBehavior.Forever };
            Timeline.SetDesiredFrameRate(a, 30);
            return a;
        }
        static Color C(string hex, byte a) { var c = (Color)ColorConverter.ConvertFromString(hex); c.A = a; return c; }

        // Đốm màu mờ trôi chậm
        static void Blob(Canvas host, string hex, byte alpha, double w, double h, double x, double y, double dx, double dy, double tx, double ty)
        {
            var e = new Shapes.Ellipse { Width = w, Height = h, Fill = new RadialGradientBrush(C(hex, alpha), C(hex, 0)) };
            Canvas.SetLeft(e, x); Canvas.SetTop(e, y);
            var t = new TranslateTransform(); e.RenderTransform = t;
            t.BeginAnimation(TranslateTransform.XProperty, Loop(0, dx, tx));
            t.BeginAnimation(TranslateTransform.YProperty, Loop(0, dy, ty));
            host.Children.Add(e);
        }

        static LinearGradientBrush Gradient(double angle, params string[] hex)
        {
            var b = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 1) };
            for (int i = 0; i < hex.Length; i++) b.GradientStops.Add(new GradientStop(C(hex[i], 255), hex.Length == 1 ? 0 : (double)i / (hex.Length - 1)));
            if (angle != 0) b.RelativeTransform = new RotateTransform(angle, 0.5, 0.5);
            return b;
        }

        public static FrameworkElement Build(Settings cfg, out Border neon)
        {
            neon = null;
            var g = new Grid();
            var cv = new Canvas();
            switch (cfg.ThemeId)
            {
                case 1: // Cực quang
                    g.Background = Gradient(0, "#050814", "#0B1030");
                    Blob(cv, "#30D158", 190, 280, 150, -60, -70, 180, 40, 9, 7);
                    Blob(cv, "#64D2FF", 160, 260, 140, 180, -40, -160, 60, 11, 8);
                    Blob(cv, "#BF5AF2", 170, 240, 130, 60, 60, 140, -60, 10, 6);
                    break;
                case 2: // Hoàng hôn: dải màu xoay chậm
                    {
                        var sun = Gradient(0, "#FF9F0A", "#FF375F", "#5E2B97");
                        var rot = new RotateTransform(0, 0.5, 0.5); sun.RelativeTransform = rot;
                        rot.BeginAnimation(RotateTransform.AngleProperty, Spin(24));
                        g.Background = sun;
                        Blob(cv, "#FFD60A", 140, 200, 120, 120, -50, 120, 30, 8, 6);
                    }
                    break;
                case 3: // Đại dương
                    g.Background = Gradient(0, "#00142E", "#003A70");
                    Blob(cv, "#0A84FF", 170, 300, 120, -80, 40, 220, -20, 9, 7);
                    Blob(cv, "#64D2FF", 140, 260, 100, 200, 80, -200, -30, 12, 9);
                    Blob(cv, "#30D0C8", 120, 220, 90, 60, -40, 120, 40, 10, 8);
                    break;
                case 4: // Neon: viền gradient xoay
                    {
                        g.Background = new SolidColorBrush(C("#06060A", 255));
                        Blob(cv, "#FF2D95", 70, 220, 120, -40, -40, 300, 60, 7, 5);
                        Blob(cv, "#00E5FF", 70, 220, 120, 260, 60, -300, -60, 8, 6);
                        var nb = Gradient(0, "#FF2D95", "#7A5CFF", "#00E5FF", "#FF2D95");
                        var nr = new RotateTransform(0, 0.5, 0.5); nb.RelativeTransform = nr;
                        nr.BeginAnimation(RotateTransform.AngleProperty, Spin(6));
                        neon = new Border { BorderBrush = nb, BorderThickness = new Thickness(1.8), IsHitTestVisible = false };
                    }
                    break;
                case 5: // Thiên hà: sao lấp lánh
                    {
                        g.Background = new RadialGradientBrush(C("#2A1454", 255), C("#07071A", 255))
                        {
                            Center = new Point(0.3, 0.2), GradientOrigin = new Point(0.3, 0.2), RadiusX = 0.9, RadiusY = 1.4
                        };
                        Blob(cv, "#BF5AF2", 90, 260, 140, 120, -30, -100, 30, 13, 9);
                        var rnd = new Random(7);
                        for (int i = 0; i < 34; i++)
                        {
                            double sz = 1.2 + rnd.NextDouble() * 1.6;
                            var st = new Shapes.Ellipse { Width = sz, Height = sz, Fill = Brushes.White };
                            Canvas.SetLeft(st, rnd.NextDouble() * 480); Canvas.SetTop(st, rnd.NextDouble() * 230);
                            st.BeginAnimation(UIElement.OpacityProperty, Loop(0.1, 1, 1.4 + rnd.NextDouble() * 2.6));
                            cv.Children.Add(st);
                        }
                    }
                    break;
                case 6: // Ảnh của bạn: căn theo vị trí mắt đã chọn, zoom chậm vào nhân vật
                    if (UiKit.LoadImage(cfg.ImagePath, 64) == null) { g.Background = cfg.SolidBrush; break; }
                    g.Background = Brushes.Black;
                    g.Children.Add(MoreScenes.UserPhoto(cfg.ImagePath, cfg.FocusX, cfg.FocusY, 1200, true));
                    break;
                case 7: // Thành phố pixel
                    g.Background = Theme.Hex("#090B26");
                    g.Children.Add(PixelScenes.City());
                    break;
                case 8: // Thế giới khối
                    g.Background = Theme.Hex("#3F6FD8");
                    g.Children.Add(PixelScenes.BlockWorld());
                    break;
                case 9: // Anime
                    g.Background = Theme.Hex("#16205A");
                    g.Children.Add(AnimeScene.Build(true));
                    break;
                case 10: // Mèo
                    g.Background = Theme.Hex("#1E1838");
                    g.Children.Add(MoreScenes.Cat(true));
                    break;
                case 11: // Mưa & hoa cúc
                    g.Background = Brushes.Black;
                    g.Children.Add(MoreScenes.Rain(true));
                    break;
                case 12: // Quán cà phê
                    g.Background = Brushes.Black;
                    g.Children.Add(MoreScenes.Cafe(true));
                    break;
                default:
                    g.Background = cfg.SolidBrush;
                    break;
            }
            if (cv.Children.Count > 0) g.Children.Add(cv);
            if (cfg.ThemeId != 0 && cfg.DimPercent > 0)
                g.Children.Add(new Border { Background = new SolidColorBrush(Color.FromArgb((byte)(255 * cfg.DimPercent / 100), 0, 0, 0)) });
            if (neon != null) g.Children.Add(neon);
            g.Opacity = cfg.Opacity / 100.0;
            return g;
        }

        // Ô xem trước trong cửa sổ Tùy chỉnh
        public static Border Preview(int id, Settings cfg)
        {
            var b = new Border { Width = 60, Height = 32, CornerRadius = new CornerRadius(9), ClipToBounds = true };
            switch (id)
            {
                case 1: b.Background = Gradient(0, "#0B3D2E", "#1E8F5A", "#2E6FD8", "#8E44D6"); break;
                case 2: b.Background = Gradient(0, "#FF9F0A", "#FF375F", "#5E2B97"); break;
                case 3: b.Background = Gradient(0, "#00142E", "#0A84FF", "#64D2FF"); break;
                case 4:
                    b.Background = new SolidColorBrush(C("#06060A", 255));
                    b.BorderBrush = Gradient(0, "#FF2D95", "#7A5CFF", "#00E5FF"); b.BorderThickness = new Thickness(2);
                    break;
                case 5:
                    {
                        b.Background = new RadialGradientBrush(C("#4A2A8A", 255), C("#07071A", 255));
                        var cv = new Canvas();
                        var pts = new[] { 10, 8, 40, 6, 24, 20, 50, 22, 16, 26 };
                        for (int i = 0; i < pts.Length; i += 2)
                        {
                            var s = new Shapes.Ellipse { Width = 2, Height = 2, Fill = Brushes.White };
                            Canvas.SetLeft(s, pts[i]); Canvas.SetTop(s, pts[i + 1]); cv.Children.Add(s);
                        }
                        b.Child = cv;
                    }
                    break;
                case 6:
                    {
                        var img = UiKit.LoadImage(cfg.ImagePath, 160);
                        if (img != null) b.Background = new ImageBrush(img) { Stretch = Stretch.UniformToFill };
                        else { b.Background = Theme.Hex("#3A3A3C"); b.Child = UiKit.Glyph("", 13, Brushes.White); }
                    }
                    break;
                case 7:
                case 8:
                    b.Background = PixelScenes.PreviewBrush(id);
                    RenderOptions.SetBitmapScalingMode(b, BitmapScalingMode.NearestNeighbor);
                    break;
                case 9:
                    b.Background = AnimeScene.PreviewBrush();
                    break;
                case 10: b.Background = MoreScenes.CatPreview(); break;
                case 11: b.Background = MoreScenes.RainPreview(); break;
                case 12: b.Background = MoreScenes.CafePreview(); break;
                default:
                    b.Background = cfg.SolidBrush;
                    b.BorderBrush = new SolidColorBrush(Color.FromArgb(70, 255, 255, 255)); b.BorderThickness = new Thickness(1);
                    break;
            }
            return b;
        }
    }

    // ================== Cảnh pixel art: Thành phố pixel + Thế giới khối ==================
    // Vẽ từng điểm ảnh vào mảng, phóng to 3 lần không làm mờ (nearest neighbor).
    // Cảnh neo ở đáy đảo nên khi thu gọn vẫn thấy đường phố / mặt cỏ.
    static class PixelScenes
    {
        const int W = 156, H = 72;   // kích thước cảnh (điểm ảnh)
        const double P = 3;          // 1 điểm ảnh = 3 DIP

        static uint C(string hex)
        {
            var c = (Color)ColorConverter.ConvertFromString(hex);
            return 0xFF000000u | ((uint)c.R << 16) | ((uint)c.G << 8) | c.B;
        }
        static uint CA(string hex, byte a) { return (C(hex) & 0x00FFFFFFu) | ((uint)a << 24); }
        static uint Pick(Random r, params string[] hex) { return C(hex[r.Next(hex.Length)]); }

        static void Fill(uint[] px, int w, int x, int y, int rw, int rh, uint col)
        {
            int h = px.Length / w;
            for (int yy = Math.Max(0, y); yy < Math.Min(h, y + rh); yy++)
                for (int xx = Math.Max(0, x); xx < Math.Min(w, x + rw); xx++) px[yy * w + xx] = col;
        }
        static void Over(uint[] dst, uint[] src) { for (int i = 0; i < dst.Length; i++) if ((src[i] >> 24) != 0) dst[i] = src[i]; }

        static BitmapSource Bmp(uint[] px, int w, int h)
        {
            var b = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgra32, null, px, w * 4); b.Freeze(); return b;
        }
        static Image Img(ImageSource src, int w, int h)
        {
            var im = new Image
            {
                Source = src, Width = w * P, Height = h * P, Stretch = Stretch.Fill,
                HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top
            };
            RenderOptions.SetBitmapScalingMode(im, BitmapScalingMode.NearestNeighbor);
            return im;
        }
        static Grid Scene()
        {
            var g = new Grid { Width = W * P, Height = H * P, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Bottom };
            RenderOptions.SetBitmapScalingMode(g, BitmapScalingMode.NearestNeighbor);
            return g;
        }
        static DoubleAnimation Slide(double from, double to, double secs)
        {
            var a = new DoubleAnimation(from, to, TimeSpan.FromSeconds(secs)) { RepeatBehavior = RepeatBehavior.Forever };
            Timeline.SetDesiredFrameRate(a, 30); return a;
        }
        static DoubleAnimation Pulse(double from, double to, double secs)
        {
            var a = new DoubleAnimation(from, to, TimeSpan.FromSeconds(secs))
            {
                AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever, EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }
            };
            Timeline.SetDesiredFrameRate(a, 30); return a;
        }
        // Dải trôi ngang lặp liền mạch: bitmap rộng 2W (2 ô giống nhau), trượt từ 0 về -W
        static UIElement Drifting(uint[] tile, int tileH, double y, double secs)
        {
            var strip = new uint[2 * W * tileH];
            for (int yy = 0; yy < tileH; yy++)
                for (int xx = 0; xx < 2 * W; xx++) strip[yy * 2 * W + xx] = tile[yy * W + (xx % W)];
            var im = Img(Bmp(strip, 2 * W, tileH), 2 * W, tileH);
            var cv = new Canvas();
            Canvas.SetTop(im, y * P);
            var t = new TranslateTransform(); im.RenderTransform = t;
            t.BeginAnimation(TranslateTransform.XProperty, Slide(0, -W * P, secs));
            cv.Children.Add(im);
            return cv;
        }
        static Shapes.Rectangle Dot(string hex, double x, double y)
        {
            var r = new Shapes.Rectangle { Width = P, Height = P, Fill = Theme.Hex(hex) };
            Canvas.SetLeft(r, x * P); Canvas.SetTop(r, y * P);
            return r;
        }
        static void Dither(uint[] px, string[] bands)
        {
            for (int y = 0; y < H; y++)
            {
                double t = (double)y / (H - 1) * bands.Length;
                int bi = Math.Min((int)t, bands.Length - 1);
                double f = t - bi;
                for (int x = 0; x < W; x++)
                {
                    int idx = bi;
                    if (f > 0.55 && ((x + y) & 1) == 0 && bi + 1 < bands.Length) idx = bi + 1; // chuyển màu kiểu caro
                    px[y * W + x] = C(bands[idx]);
                }
            }
        }

        // ---------------- Thành phố pixel ----------------
        const int Road = 4;

        static uint[] CitySky()
        {
            var r = new Random(11);
            var px = new uint[W * H];
            Dither(px, new[] { "#090B26", "#0F1136", "#171645", "#221A53", "#30205E", "#442766", "#5A2E6C" });
            // trăng + vầng sáng
            int mx = 74, my = 13;
            for (int dy = -9; dy <= 9; dy++)
                for (int dx = -9; dx <= 9; dx++)
                {
                    int d = dx * dx + dy * dy, x = mx + dx, y = my + dy;
                    if (x < 0 || x >= W || y < 0 || y >= H) continue;
                    if (d <= 36) px[y * W + x] = C("#F4E7B0");
                    else if (d <= 64 && ((x + y) & 1) == 0) px[y * W + x] = C("#2C2462");
                }
            foreach (var p in new[] { new[] { -2, -1 }, new[] { 1, 2 }, new[] { 2, -2 }, new[] { -1, 3 } })
                px[(my + p[1]) * W + mx + p[0]] = C("#D8C68C");
            // nhà phía xa (mờ)
            int x0 = 0;
            while (x0 < W)
            {
                int bw = 5 + r.Next(9), bh = 24 + r.Next(22);
                Fill(px, W, x0, H - bh, bw, bh, C("#1C1744"));
                for (int k = 0; k < bw * bh / 18; k++) px[(H - bh + 2 + r.Next(Math.Max(1, bh - 3))) * W + Math.Min(W - 1, x0 + 1 + r.Next(Math.Max(1, bw - 2)))] = C("#352E6E");
                x0 += bw + r.Next(2);
            }
            return px;
        }

        static uint[] CityNear(List<int> windows, out int antX, out int antY)
        {
            var r = new Random(23);
            var px = new uint[W * H];
            string[] bodies = { "#0F0C26", "#141033", "#18133B", "#120E2E" };
            int x0 = -2, tallest = H; antX = 10; antY = 10;
            while (x0 < W)
            {
                int bw = 9 + r.Next(10), bh = 16 + r.Next(30);
                if (r.Next(5) == 0) bh += 9;
                int top = H - Road - bh;
                Fill(px, W, x0, top, bw, bh, C(bodies[r.Next(bodies.Length)]));
                Fill(px, W, x0, top, bw, 1, C("#2B245A"));
                for (int wy = top + 3; wy < H - Road - 2; wy += 3)
                    for (int wx = x0 + 2; wx < x0 + bw - 2; wx += 2)
                    {
                        if (wx < 0 || wx >= W) continue;
                        int i = wy * W + wx; windows.Add(i);
                        px[i] = r.NextDouble() < 0.38 ? Lit(r) : C("#231D4C");
                    }
                if (top < tallest && x0 + bw / 2 > 4 && x0 + bw / 2 < W - 4) { tallest = top; antX = x0 + bw / 2; antY = top - 4; }
                x0 += bw + 1 + r.Next(3);
            }
            Fill(px, W, antX, antY + 1, 1, 3, C("#2B245A"));                // cột ăng-ten
            Fill(px, W, 0, H - Road, W, Road, C("#0B0920"));                // đường
            Fill(px, W, 0, H - Road, W, 1, C("#2B245A"));                   // vỉa hè
            for (int x = 0; x < W; x += 6) Fill(px, W, x, H - 2, 3, 1, C("#4A4170")); // vạch kẻ đường
            return px;
        }
        static uint Lit(Random r)
        {
            switch (r.Next(5)) { case 0: return C("#8FE3FF"); case 1: return C("#FFB86B"); default: return C("#FFD36B"); }
        }

        static uint[] Car(bool right, string body)
        {
            var px = new uint[7 * 3];
            Fill(px, 7, 2, 0, 3, 1, C(body));
            Fill(px, 7, 0, 1, 7, 1, C(body));
            px[1 * 7 + (right ? 6 : 0)] = C("#FFF3A0");   // đèn pha
            px[1 * 7 + (right ? 0 : 6)] = C("#FF3B30");   // đèn hậu
            px[0 * 7 + 3] = C("#8FE3FF");                 // kính
            px[2 * 7 + 1] = C("#050510"); px[2 * 7 + 5] = C("#050510"); // bánh xe
            return px;
        }

        public static FrameworkElement City()
        {
            var scene = Scene();
            scene.Children.Add(Img(Bmp(CitySky(), W, H), W, H));

            // sao lấp lánh
            var stars = new Canvas(); var rs = new Random(5);
            for (int i = 0; i < 26; i++)
            {
                int x = rs.Next(W), y = rs.Next(28);
                if (Math.Abs(x - 74) < 11 && y < 24) continue;
                var d = Dot("#FFFFFF", x, y);
                d.BeginAnimation(UIElement.OpacityProperty, Pulse(0.15, 1, 1.2 + rs.NextDouble() * 2.5));
                stars.Children.Add(d);
            }
            scene.Children.Add(stars);

            // mây mỏng trôi
            var cloud = new uint[W * 10];
            var rc = new Random(3);
            for (int k = 0; k < 5; k++) Fill(cloud, W, rc.Next(W), rc.Next(8), 14 + rc.Next(20), 1 + rc.Next(2), CA("#6A4C8F", 150));
            scene.Children.Add(Drifting(cloud, 10, 18, 80));

            // nhà gần + cửa sổ bật/tắt đèn
            var windows = new List<int>(); int antX, antY;
            var near = CityNear(windows, out antX, out antY);
            var wb = new WriteableBitmap(W, H, 96, 96, PixelFormats.Bgra32, null);
            wb.WritePixels(new Int32Rect(0, 0, W, H), near, W * 4, 0);
            scene.Children.Add(Img(wb, W, H));
            var rw = new Random();
            var twinkle = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(650) };
            twinkle.Tick += delegate
            {
                for (int k = 0; k < 2 && windows.Count > 0; k++)
                {
                    int i = windows[rw.Next(windows.Count)];
                    near[i] = near[i] == C("#231D4C") ? Lit(rw) : C("#231D4C");
                    wb.WritePixels(new Int32Rect(i % W, i / W, 1, 1), new[] { near[i] }, 4, 0);
                }
            };
            scene.Loaded += delegate { twinkle.Start(); };
            scene.Unloaded += delegate { twinkle.Stop(); };

            // đèn đỏ trên nóc + xe chạy
            var fx = new Canvas();
            var beacon = Dot("#FF3B30", antX, antY);
            beacon.BeginAnimation(UIElement.OpacityProperty, Pulse(0.1, 1, 0.9));
            fx.Children.Add(beacon);
            var car1 = Img(Bmp(Car(true, "#FF6B6B"), 7, 3), 7, 3); Canvas.SetTop(car1, (H - 4) * P);
            var t1 = new TranslateTransform(); car1.RenderTransform = t1;
            t1.BeginAnimation(TranslateTransform.XProperty, Slide(-8 * P, (W + 2) * P, 15));
            var car2 = Img(Bmp(Car(false, "#6BC5FF"), 7, 3), 7, 3); Canvas.SetTop(car2, (H - 3) * P);
            var t2 = new TranslateTransform(); car2.RenderTransform = t2;
            t2.BeginAnimation(TranslateTransform.XProperty, Slide((W + 2) * P, -8 * P, 22));
            fx.Children.Add(car1); fx.Children.Add(car2);
            scene.Children.Add(fx);
            return scene;
        }

        // ---------------- Thế giới khối ----------------
        static readonly int[] Heights = { 2, 2, 1, 1, 1, 2, 2, 2, 1, 1, 1, 1, 2, 2, 2, 1, 1, 2, 2, 2 };
        static readonly int[] WaterCols = { 9, 10, 11 };

        static void Block(uint[] px, int bx, int by, string kind, Random r)
        {
            for (int y = 0; y < 8; y++)
                for (int x = 0; x < 8; x++)
                {
                    int X = bx + x, Y = by + y;
                    if (X < 0 || X >= W || Y < 0 || Y >= H) continue;
                    uint c;
                    switch (kind)
                    {
                        case "grass":
                            c = (y < 2 || (y == 2 && r.Next(2) == 0) || (y == 3 && r.Next(6) == 0))
                                ? Pick(r, "#5DAA34", "#4E9A2C", "#6CBF3E", "#59A332")
                                : Pick(r, "#8B5A2B", "#7A4E25", "#966233", "#6E4421");
                            break;
                        case "sand": c = Pick(r, "#DBCF8E", "#D2C482", "#E3D89A", "#C9BB78"); break;
                        case "log":
                            c = (x == 0 || x == 7) ? C("#4E3420") : (x % 3 == 1 ? C("#6B4A2B") : Pick(r, "#7E5A36", "#735130"));
                            break;
                        case "leaves":
                            c = r.Next(7) == 0 ? C("#24561A") : Pick(r, "#3E8E2E", "#367F28", "#4BA238", "#2F7524");
                            break;
                        case "water": c = (y == 0 ? CA("#6E9CF2", 220) : CA(r.Next(3) == 0 ? "#3A6FD8" : "#3F76E4", 205)); break;
                        default: c = Pick(r, "#8B5A2B", "#7A4E25", "#966233", "#6E4421"); break; // đất
                    }
                    px[Y * W + X] = c;
                }
        }

        static uint[] BlockSky()
        {
            var px = new uint[W * H];
            Dither(px, new[] { "#3F6FD8", "#4A7ADF", "#5686E6", "#6292EC", "#6F9EF1", "#7DAAF4" });
            Fill(px, W, 68, 6, 12, 12, C("#FFE36B"));   // mặt trời vuông
            Fill(px, W, 70, 8, 8, 8, C("#FFF3A0"));
            return px;
        }

        static uint[] BlockGround(out uint[] water)
        {
            var r = new Random(8);
            var px = new uint[W * H];
            water = new uint[W * H];
            for (int c = 0; c < Heights.Length; c++)
            {
                bool wet = Array.IndexOf(WaterCols, c) >= 0;
                for (int k = 0; k < Heights[c]; k++)
                {
                    bool top = k == Heights[c] - 1;
                    Block(px, c * 8, H - 8 * (k + 1), top ? (wet ? "sand" : "grass") : "dirt", r);
                }
                if (wet) Block(water, c * 8, H - 16, "water", r);
            }
            // cây sồi ở cột 5
            int tx = 5 * 8, gy = H - 8 * Heights[5];
            for (int k = 1; k <= 3; k++) Block(px, tx, gy - 8 * k, "log", r);
            for (int cx = 4; cx <= 6; cx++) { Block(px, cx * 8, gy - 32, "leaves", r); Block(px, cx * 8, gy - 40, "leaves", r); }
            Block(px, tx, gy - 48, "leaves", r);
            // hoa + cỏ cao
            foreach (int c in new[] { 1, 7, 13, 17, 19 })
            {
                int ty = H - 8 * Heights[c], x = c * 8 + 2 + r.Next(4);
                if (x >= W) continue;
                if (r.Next(2) == 0)
                {
                    Fill(px, W, x, ty - 2, 1, 2, C("#3F8F2A"));
                    px[(ty - 3) * W + x] = r.Next(2) == 0 ? C("#E3342F") : C("#F7D43B");
                }
                else { Fill(px, W, x, ty - 2, 1, 2, C("#4E9A2C")); Fill(px, W, Math.Min(W - 1, x + 2), ty - 3, 1, 3, C("#5DAA34")); }
            }
            return px;
        }

        public static FrameworkElement BlockWorld()
        {
            var scene = Scene();
            scene.Children.Add(Img(Bmp(BlockSky(), W, H), W, H));

            // quầng sáng mặt trời "thở" nhẹ
            var halo = new uint[W * H];
            for (int y = 3; y < 21; y++) for (int x = 65; x < 83; x++)
                    if ((y < 6 || y > 17 || x < 68 || x > 79) && ((x + y) & 1) == 0) halo[y * W + x] = CA("#FFF6C8", 200);
            var haloImg = Img(Bmp(halo, W, H), W, H);
            haloImg.BeginAnimation(UIElement.OpacityProperty, Pulse(0.25, 1, 2.6));
            scene.Children.Add(haloImg);

            // mây khối trôi chậm (2 lớp, tốc độ khác nhau)
            var cl = new uint[W * 12];
            int[][] shapes = { new[] { 6, 0, 26, 4 }, new[] { 10, 4, 16, 2 }, new[] { 62, 2, 20, 4 }, new[] { 98, 0, 30, 4 }, new[] { 104, 4, 14, 2 } };
            foreach (var s in shapes) { Fill(cl, W, s[0], s[1], s[2], s[3], CA("#FFFFFF", 190)); Fill(cl, W, s[0], s[1] + s[3] - 1, s[2], 1, CA("#E2EAF6", 190)); }
            scene.Children.Add(Drifting(cl, 12, 4, 95));

            uint[] water;
            scene.Children.Add(Img(Bmp(BlockGround(out water), W, H), W, H));
            var waterImg = Img(Bmp(water, W, H), W, H);
            waterImg.BeginAnimation(UIElement.OpacityProperty, Pulse(0.7, 1, 1.8)); // mặt nước lấp lánh
            scene.Children.Add(waterImg);
            return scene;
        }

        // Ảnh tĩnh cho ô xem trước
        public static Brush PreviewBrush(int id)
        {
            uint[] px;
            if (id == 7)
            {
                px = CitySky(); int ax, ay;
                Over(px, CityNear(new List<int>(), out ax, out ay));
            }
            else
            {
                px = BlockSky(); uint[] water;
                Over(px, BlockGround(out water)); Over(px, water);
            }
            var b = new ImageBrush(Bmp(px, W, H)) { Stretch = Stretch.UniformToFill, AlignmentY = AlignmentY.Bottom };
            RenderOptions.SetBitmapScalingMode(b, BitmapScalingMode.NearestNeighbor);
            return b;
        }
    }

    // ================== Theme Anime: hoàng hôn kiểu phim hoạt hình, hoa anh đào rơi ==================
    // Cảnh tự vẽ (không dùng nhân vật/hình ảnh của phim nào): trời chiều, mây sáng hồng,
    // phố xa, cột điện + dây điện, cành anh đào và cánh hoa bay.
    static class AnimeScene
    {
        const double W = 468, H = 216;
        static Brush cachedPreview;

        static Color C(string hex) { return (Color)ColorConverter.ConvertFromString(hex); }
        static Color CA(string hex, byte a) { var c = C(hex); c.A = a; return c; }
        static SolidColorBrush B(string hex, byte a) { return new SolidColorBrush(CA(hex, a)); }
        static DoubleAnimation Anim(double from, double to, double secs, bool reverse, double begin)
        {
            var a = new DoubleAnimation(from, to, TimeSpan.FromSeconds(secs))
            {
                AutoReverse = reverse, RepeatBehavior = RepeatBehavior.Forever, BeginTime = TimeSpan.FromSeconds(begin)
            };
            if (reverse) a.EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut };
            Timeline.SetDesiredFrameRate(a, 30);
            return a;
        }
        static void At(UIElement e, double x, double y) { Canvas.SetLeft(e, x); Canvas.SetTop(e, y); }
        static LinearGradientBrush Vertical(params object[] stops) // "#hex", offset, "#hex", offset...
        {
            var b = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) };
            for (int i = 0; i < stops.Length; i += 2) b.GradientStops.Add(new GradientStop(C((string)stops[i]), Convert.ToDouble(stops[i + 1])));
            return b;
        }

        // Mây tích kiểu anime: nhiều quả cầu chồng nhau, trên trắng hồng, đáy cam được nắng chiều chiếu
        static Shapes.Path Cloud(double x, double y, double s, double[] puffs)
        {
            var gg = new GeometryGroup { FillRule = FillRule.Nonzero };
            for (int i = 0; i < puffs.Length; i += 3)
                gg.Children.Add(new EllipseGeometry(new Point(puffs[i] * s, puffs[i + 1] * s), puffs[i + 2] * s, puffs[i + 2] * s * 0.82));
            var p = new Shapes.Path
            {
                Data = gg,
                Fill = Vertical("#FFF7FC", 0.0, "#FBD9EC", 0.5, "#FFB49A", 0.85, "#FF9A7E", 1.0),
                Opacity = 0.95
            };
            At(p, x, y);
            return p;
        }

        static Shapes.Path Skyline(Random r, double minH, double maxH, double minW, double maxW, Brush fill, GeometryGroup windows)
        {
            var gg = new GeometryGroup();
            double x = -4;
            while (x < W)
            {
                double bw = minW + r.NextDouble() * (maxW - minW), bh = minH + r.NextDouble() * (maxH - minH);
                gg.Children.Add(new RectangleGeometry(new Rect(x, H - bh, bw, bh + 1)));
                if (windows != null)
                    for (double wy = H - bh + 5; wy < H - 4; wy += 6)
                        for (double wx = x + 3; wx < x + bw - 3; wx += 5)
                            if (r.NextDouble() < 0.22) windows.Children.Add(new RectangleGeometry(new Rect(wx, wy, 2, 2.5)));
                if (r.NextDouble() < 0.25) gg.Children.Add(new RectangleGeometry(new Rect(x + bw / 2, H - bh - 7, 1.2, 7))); // ăng-ten
                x += bw + r.NextDouble() * 2;
            }
            return new Shapes.Path { Data = gg, Fill = fill };
        }

        static Geometry Wire(double x0, double y0, double x1, double y1, double sag)
        {
            var f = new PathFigure { StartPoint = new Point(x0, y0) };
            f.Segments.Add(new QuadraticBezierSegment(new Point((x0 + x1) / 2, Math.Max(y0, y1) + sag), new Point(x1, y1), true));
            var g = new PathGeometry(); g.Figures.Add(f); return g;
        }

        public static FrameworkElement Build(bool live)
        {
            var cv = new Canvas
            {
                Width = W, Height = H, ClipToBounds = true,
                HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Bottom,
                Background = Vertical("#16205A", 0.0, "#33307A", 0.28, "#7A4A9A", 0.5, "#D86C98", 0.7, "#FF9E7C", 0.86, "#FFD29A", 1.0)
            };
            var r = new Random(17);

            // sao mờ ở vùng trời cao
            for (int i = 0; i < 16; i++)
            {
                double sz = 1.2 + r.NextDouble() * 1.2;
                var st = new Shapes.Ellipse { Width = sz, Height = sz, Fill = Brushes.White };
                At(st, r.NextDouble() * W, r.NextDouble() * 60);
                if (live) st.BeginAnimation(UIElement.OpacityProperty, Anim(0.15, 0.9, 1.5 + r.NextDouble() * 2.5, true, -r.NextDouble() * 3));
                else st.Opacity = 0.6;
                cv.Children.Add(st);
            }

            // mặt trời sát chân trời + quầng sáng
            var glow = new Shapes.Ellipse
            {
                Width = 230, Height = 150,
                Fill = new RadialGradientBrush(CA("#FFF1C2", 230), CA("#FFB07A", 0)) { GradientOrigin = new Point(0.5, 0.5) }
            };
            At(glow, 300 - 115, 168 - 75);
            if (live) glow.BeginAnimation(UIElement.OpacityProperty, Anim(0.7, 1, 4, true, 0));
            cv.Children.Add(glow);
            var sun = new Shapes.Ellipse { Width = 26, Height = 26, Fill = B("#FFF6DC", 255) };
            At(sun, 287, 155);
            cv.Children.Add(sun);

            // mây (trôi rất chậm)
            var clouds = new Canvas();
            clouds.Children.Add(Cloud(150, 92, 1.0, new double[] { 0, 30, 26, 28, 18, 30, 60, 10, 34, 92, 22, 28, 120, 34, 20, 64, 38, 26 }));
            clouds.Children.Add(Cloud(-20, 120, 0.8, new double[] { 0, 26, 22, 30, 14, 26, 64, 24, 22, 92, 30, 18 }));
            clouds.Children.Add(Cloud(360, 108, 0.75, new double[] { 0, 28, 20, 26, 12, 24, 54, 18, 22, 82, 28, 18 }));
            if (live)
            {
                var ct = new TranslateTransform(); clouds.RenderTransform = ct;
                ct.BeginAnimation(TranslateTransform.XProperty, Anim(-10, 14, 22, true, 0));
            }
            cv.Children.Add(clouds);

            // phố xa (tím mờ) và phố gần (tối, có cửa sổ sáng)
            cv.Children.Add(Skyline(r, 18, 44, 10, 24, B("#8A5A9C", 200), null));
            var win = new GeometryGroup();
            cv.Children.Add(Skyline(r, 10, 30, 14, 30, B("#2A1A3E", 255), win));
            var lights = new Shapes.Path { Data = win, Fill = B("#FFD58A", 230) };
            if (live) lights.BeginAnimation(UIElement.OpacityProperty, Anim(0.6, 1, 2.6, true, 0));
            cv.Children.Add(lights);

            // cột điện + dây điện (họa tiết quen thuộc của phim anime)
            var dark = B("#24162F", 255);
            double px = 118;
            var pole = new Shapes.Rectangle { Width = 4, Height = H - 58, Fill = dark }; At(pole, px - 2, 58);
            var bar1 = new Shapes.Rectangle { Width = 36, Height = 3, Fill = dark }; At(bar1, px - 18, 70);
            var bar2 = new Shapes.Rectangle { Width = 26, Height = 2.5, Fill = dark }; At(bar2, px - 13, 84);
            cv.Children.Add(pole); cv.Children.Add(bar1); cv.Children.Add(bar2);
            var wires = new GeometryGroup();
            foreach (var w in new[] { new[] { -16.0, 70, 40, 52 }, new[] { 16.0, 70, 60, 64 }, new[] { -11.0, 84, 54, 66 }, new[] { 11.0, 84, 76, 78 } })
            {
                double ax = px + w[0], ay = w[1];
                wires.Children.Add(Wire(-10, w[2], ax, ay, 10));
                wires.Children.Add(Wire(ax, ay, W + 10, w[3], 24));
            }
            cv.Children.Add(new Shapes.Path { Data = wires, Stroke = B("#24162F", 220), StrokeThickness = 1.1 });

            // cành anh đào ở góc phải, đung đưa nhẹ
            var branch = new Canvas();
            var limbs = new GeometryGroup();
            limbs.Children.Add(Wire(W + 6, 4, 392, 12, -4));
            limbs.Children.Add(Wire(436, 8, 414, 30, 0));
            limbs.Children.Add(Wire(410, 11, 384, 26, 0));
            branch.Children.Add(new Shapes.Path { Data = limbs, Stroke = B("#3A2030", 255), StrokeThickness = 2.4, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round });
            string[] pinks = { "#FFC7D9", "#FFB0C8", "#FF9DBB", "#FFD9E6" };
            double[] spots = { 392, 12, 384, 26, 414, 30, 404, 8, 424, 4, 446, 10, 430, 22, 398, 20, 456, 2 };
            for (int i = 0; i < spots.Length; i += 2)
                for (int k = 0; k < 4; k++)
                {
                    double d = 4 + r.NextDouble() * 4;
                    var fl = new Shapes.Ellipse { Width = d, Height = d, Fill = B(pinks[r.Next(pinks.Length)], 240) };
                    At(fl, spots[i] - 5 + r.NextDouble() * 10 - d / 2, spots[i + 1] - 5 + r.NextDouble() * 10 - d / 2);
                    branch.Children.Add(fl);
                }
            if (live)
            {
                var sway = new RotateTransform(0, W, 0); branch.RenderTransform = sway;
                sway.BeginAnimation(RotateTransform.AngleProperty, Anim(-1.5, 2, 3.5, true, 0));
            }
            cv.Children.Add(branch);

            // cánh hoa rơi chéo theo gió
            var petal = Geometry.Parse("M0,0 C2.5,-3.4 7,-3 8.5,0 C7,3 2.5,3.4 0,0 Z"); petal.Freeze();
            for (int i = 0; i < 18; i++)
            {
                var p = new Shapes.Path { Data = petal, Fill = B(pinks[i % pinks.Length], 235) };
                double s = 0.8 + r.NextDouble() * 0.6, x0 = 40 + r.NextDouble() * (W + 80), dur = 7 + r.NextDouble() * 6;
                var tg = new TransformGroup();
                var rot = new RotateTransform(r.Next(360), 4, 0);
                var sc = new ScaleTransform(s, s);
                var tr = new TranslateTransform(x0 - 70 * r.NextDouble(), r.NextDouble() * H);
                tg.Children.Add(rot); tg.Children.Add(sc); tg.Children.Add(tr);
                p.RenderTransform = tg;
                if (live)
                {
                    double off = -r.NextDouble() * dur; // bắt đầu ở giữa chừng để cánh hoa rải đều ngay khi mở
                    tr.BeginAnimation(TranslateTransform.XProperty, Anim(x0, x0 - 150, dur, false, off));
                    tr.BeginAnimation(TranslateTransform.YProperty, Anim(-12, H + 12, dur, false, off));
                    rot.BeginAnimation(RotateTransform.AngleProperty, Anim(0, i % 2 == 0 ? 360 : -360, 2.5 + r.NextDouble() * 3, false, 0));
                }
                cv.Children.Add(p);
            }
            return cv;
        }

        // Ảnh tĩnh cho ô xem trước
        public static Brush PreviewBrush()
        {
            if (cachedPreview != null) return cachedPreview;
            var scene = Build(false);
            scene.Measure(new Size(W, H)); scene.Arrange(new Rect(0, 0, W, H));
            var bmp = new RenderTargetBitmap((int)W, (int)H, 96, 96, PixelFormats.Pbgra32);
            bmp.Render(scene); bmp.Freeze();
            var b = new ImageBrush(bmp) { Stretch = Stretch.UniformToFill, AlignmentY = AlignmentY.Bottom };
            b.Freeze();
            cachedPreview = b;
            return b;
        }
    }

    // ================== Theme Mèo + Theme ảnh "Mưa & hoa cúc" ==================
    static class MoreScenes
    {
        const double W = 468, H = 216;
        static Brush catPreview, rainPreview;

        static Color C(string hex) { return (Color)ColorConverter.ConvertFromString(hex); }
        static Color CA(string hex, byte a) { var c = C(hex); c.A = a; return c; }
        static SolidColorBrush B(string hex, byte a) { return new SolidColorBrush(CA(hex, a)); }
        static void At(UIElement e, double x, double y) { Canvas.SetLeft(e, x); Canvas.SetTop(e, y); }
        static DoubleAnimation Anim(double from, double to, double secs, bool reverse, double begin)
        {
            var a = new DoubleAnimation(from, to, TimeSpan.FromSeconds(secs))
            {
                AutoReverse = reverse, RepeatBehavior = RepeatBehavior.Forever, BeginTime = TimeSpan.FromSeconds(begin)
            };
            if (reverse) a.EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut };
            Timeline.SetDesiredFrameRate(a, 30);
            return a;
        }
        // Hoạt ảnh theo mốc: pairs = giây, giá trị, giây, giá trị...; lặp mãi với chu kỳ "total"
        static DoubleAnimationUsingKeyFrames Keys(double total, double begin, params double[] pairs)
        {
            var a = new DoubleAnimationUsingKeyFrames
            {
                Duration = TimeSpan.FromSeconds(total), RepeatBehavior = RepeatBehavior.Forever, BeginTime = TimeSpan.FromSeconds(begin)
            };
            for (int i = 0; i < pairs.Length; i += 2)
                a.KeyFrames.Add(new EasingDoubleKeyFrame(pairs[i + 1], KeyTime.FromTimeSpan(TimeSpan.FromSeconds(pairs[i])),
                    new SineEase { EasingMode = EasingMode.EaseInOut }));
            Timeline.SetDesiredFrameRate(a, 30);
            return a;
        }
        static Brush Snapshot(FrameworkElement scene, AlignmentY ay)
        {
            scene.Width = W; scene.Height = H;
            scene.Measure(new Size(W, H)); scene.Arrange(new Rect(0, 0, W, H));
            var bmp = new RenderTargetBitmap((int)W, (int)H, 96, 96, PixelFormats.Pbgra32);
            bmp.Render(scene); bmp.Freeze();
            var b = new ImageBrush(bmp) { Stretch = Stretch.UniformToFill, AlignmentY = ay };
            b.Freeze();
            return b;
        }

        // ---------------- Mèo ----------------
        static Geometry pawGeo;
        static Geometry Paw()
        {
            if (pawGeo != null) return pawGeo;
            var g = new GeometryGroup();
            g.Children.Add(new EllipseGeometry(new Point(6, 9), 4.6, 3.8));
            g.Children.Add(new EllipseGeometry(new Point(1.4, 3.6), 1.6, 2.0));
            g.Children.Add(new EllipseGeometry(new Point(4.4, 1.2), 1.6, 2.0));
            g.Children.Add(new EllipseGeometry(new Point(7.6, 1.2), 1.6, 2.0));
            g.Children.Add(new EllipseGeometry(new Point(10.6, 3.6), 1.6, 2.0));
            g.Freeze(); pawGeo = g; return g;
        }

        // Trăng tròn + bóng mèo ngồi trên mái nhà vẫy đuôi
        static FrameworkElement MoonCat(bool live)
        {
            var cv = new Canvas { Width = 110, Height = 84 };
            var halo = new Shapes.Ellipse { Width = 110, Height = 84, Fill = new RadialGradientBrush(CA("#FFE9B8", 90), CA("#FFE9B8", 0)) };
            if (live) halo.BeginAnimation(UIElement.OpacityProperty, Anim(0.6, 1, 3.5, true, 0));
            cv.Children.Add(halo);
            var moon = new Shapes.Ellipse
            {
                Width = 54, Height = 54,
                Fill = new RadialGradientBrush(C("#FFF8E1"), C("#F6D88E")) { GradientOrigin = new Point(0.35, 0.3), Center = new Point(0.4, 0.35) }
            };
            At(moon, 28, 8); cv.Children.Add(moon);
            var dark = B("#1A1226", 255);
            var roof = new Shapes.Rectangle { Width = 110, Height = 4, Fill = dark, RadiusX = 2, RadiusY = 2 };
            At(roof, 0, 66); cv.Children.Add(roof);
            // đuôi (vẫy quanh gốc)
            var tail = new Shapes.Path
            {
                Data = Geometry.Parse("M0,0 C12,0 16,-12 10,-20"), Stroke = dark, StrokeThickness = 3.2,
                StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round
            };
            At(tail, 64, 64);
            if (live)
            {
                var tr = new RotateTransform(0, 0, 0); tail.RenderTransform = tr;
                tr.BeginAnimation(RotateTransform.AngleProperty, Anim(-14, 12, 1.6, true, 0));
            }
            cv.Children.Add(tail);
            var body = new Shapes.Ellipse { Width = 24, Height = 28, Fill = dark }; At(body, 44, 40); cv.Children.Add(body);
            var head = new Shapes.Ellipse { Width = 18, Height = 16, Fill = dark }; At(head, 47, 29); cv.Children.Add(head);
            cv.Children.Add(new Shapes.Polygon { Points = PointCollection.Parse("48,34 49,23 55,31"), Fill = dark });
            cv.Children.Add(new Shapes.Polygon { Points = PointCollection.Parse("57,31 63,23 64,34"), Fill = dark });
            return cv;
        }

        // Mèo cam ló đầu lên ở mép dưới: chớp mắt, giật tai, thỉnh thoảng nhổm lên
        static FrameworkElement PeekCat(bool live)
        {
            var cv = new Canvas { Width = 84, Height = 58 };
            var fur = B("#F2A65A", 255); var furDark = B("#D9822B", 255); var pink = B("#FFB8C2", 255);
            var earL = new Canvas(); var earR = new Canvas();
            earL.Children.Add(new Shapes.Polygon { Points = PointCollection.Parse("12,24 18,0 36,14"), Fill = fur });
            earL.Children.Add(new Shapes.Polygon { Points = PointCollection.Parse("17,19 20,6 30,14"), Fill = pink });
            earR.Children.Add(new Shapes.Polygon { Points = PointCollection.Parse("48,14 66,0 72,24"), Fill = fur });
            earR.Children.Add(new Shapes.Polygon { Points = PointCollection.Parse("54,14 64,6 67,19"), Fill = pink });
            cv.Children.Add(earL); cv.Children.Add(earR);
            var head = new Shapes.Ellipse { Width = 70, Height = 60, Fill = fur }; At(head, 7, 8); cv.Children.Add(head);
            // vằn trên trán
            foreach (var s in new[] { "38,9 42,9 41,19 39,19", "29,11 33,10 34,18 31,18", "47,10 51,11 49,18 46,18" })
                cv.Children.Add(new Shapes.Polygon { Points = PointCollection.Parse(s), Fill = furDark });
            var muzzle = new Shapes.Ellipse { Width = 30, Height = 18, Fill = B("#FFE9D2", 255) }; At(muzzle, 27, 34); cv.Children.Add(muzzle);
            // mắt (chớp)
            var eyes = new Canvas { Width = 84, Height = 58 };
            foreach (double ex in new[] { 23.0, 51.0 })
            {
                var e = new Shapes.Ellipse { Width = 10, Height = 12, Fill = B("#2B1E1E", 255) }; At(e, ex, 22); eyes.Children.Add(e);
                var hl = new Shapes.Ellipse { Width = 4, Height = 4, Fill = Brushes.White }; At(hl, ex + 5, 24); eyes.Children.Add(hl);
            }
            if (live)
            {
                var blink = new ScaleTransform(1, 1, 42, 28); eyes.RenderTransform = blink;
                blink.BeginAnimation(ScaleTransform.ScaleYProperty, Keys(4.6, 0, 0, 1, 3.9, 1, 4.0, 0.1, 4.12, 1, 4.6, 1));
            }
            cv.Children.Add(eyes);
            cv.Children.Add(new Shapes.Polygon { Points = PointCollection.Parse("39,36 45,36 42,40"), Fill = B("#F07C8C", 255) });
            cv.Children.Add(new Shapes.Path
            {
                Data = Geometry.Parse("M36,42 Q39,45 42,41 Q45,45 48,42"), Stroke = B("#7A4A3A", 255), StrokeThickness = 1.2,
                StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round
            });
            foreach (double bx in new[] { 15.0, 59.0 })
            {
                var blush = new Shapes.Ellipse { Width = 10, Height = 6, Fill = B("#FF8FA3", 110) }; At(blush, bx, 35); cv.Children.Add(blush);
            }
            cv.Children.Add(new Shapes.Path
            {
                Data = Geometry.Parse("M26,38 L8,35 M26,41 L8,42 M58,38 L76,35 M58,41 L76,42"),
                Stroke = B("#FFFFFF", 170), StrokeThickness = 0.9
            });
            // hai chân bám mép
            foreach (double px in new[] { 6.0, 60.0 })
            {
                var paw = new Shapes.Ellipse { Width = 18, Height = 12, Fill = fur, Stroke = furDark, StrokeThickness = 0.8 }; At(paw, px, 48); cv.Children.Add(paw);
            }
            if (live)
            {
                var twitch = new RotateTransform(0, 62, 22); earR.RenderTransform = twitch;
                twitch.BeginAnimation(RotateTransform.AngleProperty, Keys(7, 1, 0, 0, 5.0, 0, 5.12, 14, 5.3, 0, 5.45, 10, 5.6, 0, 7, 0));
                var hop = new TranslateTransform(); cv.RenderTransform = hop;
                hop.BeginAnimation(TranslateTransform.YProperty, Keys(11, 2, 0, 0, 8.0, 0, 8.4, -5, 9.6, -5, 10.0, 0, 11, 0));
            }
            // thu nhỏ để khi đảo thu gọn vẫn thấy tai + mắt
            var holder = new Grid
            {
                Children = { cv }, LayoutTransform = new ScaleTransform(0.62, 0.62),
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(0, 0, 0, -3)
            };
            return holder;
        }

        public static FrameworkElement Cat(bool live)
        {
            var root = new Grid { ClipToBounds = true };
            root.Background = new LinearGradientBrush(C("#1E1838"), C("#5B3557"), 90);
            var bg = new Canvas { HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
            var r = new Random(9);
            for (int i = 0; i < 22; i++)
            {
                double sz = 1.2 + r.NextDouble() * 1.4;
                var st = new Shapes.Ellipse { Width = sz, Height = sz, Fill = Brushes.White };
                At(st, r.NextDouble() * W, r.NextDouble() * H);
                if (live) st.BeginAnimation(UIElement.OpacityProperty, Anim(0.1, 0.9, 1.4 + r.NextDouble() * 2.4, true, -r.NextDouble() * 3));
                else st.Opacity = 0.5;
                bg.Children.Add(st);
            }
            // dấu chân mèo + tim nhỏ bay lên chậm
            var heart = Geometry.Parse("M5,9 C-3,3 1,-2 5,2 C9,-2 13,3 5,9 Z"); heart.Freeze();
            for (int i = 0; i < 9; i++)
            {
                bool isPaw = i % 3 != 0;
                var p = new Shapes.Path { Data = isPaw ? Paw() : heart, Fill = isPaw ? B("#FFC9DA", 60) : B("#FF8FB1", 90) };
                double x = 10 + r.NextDouble() * (W - 30), dur = 14 + r.NextDouble() * 8, s = 0.9 + r.NextDouble() * 0.7;
                var tg = new TransformGroup();
                var rot = new RotateTransform(r.Next(-30, 30), 6, 6);
                var tr = new TranslateTransform(x, r.NextDouble() * H);
                tg.Children.Add(new ScaleTransform(s, s)); tg.Children.Add(rot); tg.Children.Add(tr);
                p.RenderTransform = tg;
                if (live)
                {
                    double off = -r.NextDouble() * dur;
                    tr.BeginAnimation(TranslateTransform.YProperty, Anim(H + 10, -20, dur, false, off));
                    tr.BeginAnimation(TranslateTransform.XProperty, Anim(x - 8, x + 8, 3 + r.NextDouble() * 2, true, 0));
                }
                bg.Children.Add(p);
            }
            root.Children.Add(bg);
            // trăng + mèo trên mái: neo theo đáy với lề lớn để chỉ hiện khi đảo mở rộng
            var moon = MoonCat(live);
            moon.HorizontalAlignment = HorizontalAlignment.Left; moon.VerticalAlignment = VerticalAlignment.Bottom;
            moon.Margin = new Thickness(168, 0, 0, 118);
            root.Children.Add(moon);
            root.Children.Add(PeekCat(live));
            return root;
        }

        public static Brush CatPreview()
        {
            if (catPreview == null) catPreview = Snapshot(Cat(false), AlignmentY.Bottom);
            return catPreview;
        }

        // ---------------- Ảnh "Mưa & hoa cúc": ảnh nền + mưa, giọt nước, nắng, bụi sáng ----------------
        public static string RainImagePath
        {
            get { return string.IsNullOrEmpty(Program.AppDir) ? "" : Path.Combine(Program.AppDir, @"themes\mua-hoa-cuc.png"); }
        }

        static ImageBrush PhotoBrush(ImageSource img)
        {
            // Lấy vùng từ tóc tới bông hoa, căn quanh gương mặt
            return new ImageBrush(img)
            {
                Stretch = Stretch.UniformToFill, Viewbox = new Rect(0, 0.04, 1, 0.70), ViewboxUnits = BrushMappingMode.RelativeToBoundingBox,
                AlignmentX = AlignmentX.Center, AlignmentY = AlignmentY.Center
            };
        }

        // ---------- Làm nhân vật trong ảnh tĩnh chuyển động ----------
        // Ý tưởng: tách vài vùng của ảnh (đầu, thân, bông hoa) thành lớp riêng có viền mờ,
        // rồi cho lớp đó nghiêng/thở rất nhẹ; mí mắt vẽ thêm màu da + đường mi để chớp mắt.
        class Eye
        {
            public string Cover, Lash, Skin; public double Thick;
            public Eye(string cover, string lash, string skin, double thick) { Cover = cover; Lash = lash; Skin = skin; Thick = thick; }
        }
        class Part
        {
            public double Cx, Cy, Rx, Ry, Px, Py; // tâm + bán kính vùng, điểm xoay
            public Part(double cx, double cy, double rx, double ry, double px, double py) { Cx = cx; Cy = cy; Rx = rx; Ry = ry; Px = px; Py = py; }
        }

        static Image Layer(ImageSource img, double w, double h, Part mask)
        {
            var im = new Image { Source = img, Width = w, Height = h, Stretch = Stretch.Fill };
            if (mask != null)
            {
                var c = new Point(mask.Cx / w, mask.Cy / h);
                var m = new RadialGradientBrush { Center = c, GradientOrigin = c, RadiusX = mask.Rx / w, RadiusY = mask.Ry / h };
                m.GradientStops.Add(new GradientStop(Color.FromArgb(255, 0, 0, 0), 0));
                m.GradientStops.Add(new GradientStop(Color.FromArgb(255, 0, 0, 0), 0.72));
                m.GradientStops.Add(new GradientStop(Color.FromArgb(0, 0, 0, 0), 1));
                im.OpacityMask = m;
            }
            return im;
        }

        // Mí mắt: tắt/bật nhanh, có lúc chớp đôi
        static DoubleAnimationUsingKeyFrames Blink()
        {
            var a = new DoubleAnimationUsingKeyFrames { Duration = TimeSpan.FromSeconds(7.4), RepeatBehavior = RepeatBehavior.Forever };
            double[] t = { 0, 0, 2.4, 1, 2.53, 0, 5.9, 1, 6.02, 0, 6.2, 1, 6.32, 0 };
            for (int i = 0; i < t.Length; i += 2)
                a.KeyFrames.Add(new DiscreteDoubleKeyFrame(t[i + 1], KeyTime.FromTimeSpan(TimeSpan.FromSeconds(t[i]))));
            return a;
        }

        static FrameworkElement Rig(ImageSource img, double w, double h, Rect crop, Point focus, double band,
            Part body, Part head, double headAmp, Eye[] eyes, Part extra, double extraAmp, bool live)
        {
            var stage = new Canvas { Width = w, Height = h };
            stage.Children.Add(Layer(img, w, h, null));
            if (body != null)
            {
                var b = Layer(img, w, h, body);
                if (live)
                {
                    var s = new ScaleTransform(1, 1, body.Px, body.Py); b.RenderTransform = s;
                    s.BeginAnimation(ScaleTransform.ScaleYProperty, Anim(1, 1.012, 2.3, true, 0)); // thở
                    s.BeginAnimation(ScaleTransform.ScaleXProperty, Anim(1, 1.004, 2.3, true, 0));
                }
                stage.Children.Add(b);
            }
            var hg = new Canvas { Width = w, Height = h };
            hg.Children.Add(Layer(img, w, h, head));
            var lids = new Canvas { Width = w, Height = h, Opacity = 0, IsHitTestVisible = false };
            foreach (var e in eyes)
            {
                lids.Children.Add(new Shapes.Polygon { Points = PointCollection.Parse(e.Cover), Fill = Theme.Hex(e.Skin) });
                lids.Children.Add(new Shapes.Path
                {
                    Data = Geometry.Parse(e.Lash), Stroke = B("#2A1F2B", 255), StrokeThickness = e.Thick,
                    StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round
                });
            }
            hg.Children.Add(lids);
            if (live)
            {
                var rot = new RotateTransform(0, head.Px, head.Py); hg.RenderTransform = rot;   // nghiêng đầu nhẹ
                rot.BeginAnimation(RotateTransform.AngleProperty, Keys(8, 0, 0, 0, 2.2, -headAmp, 4.6, headAmp * 0.7, 6.6, -headAmp * 0.2, 8, 0));
                lids.BeginAnimation(UIElement.OpacityProperty, Blink());
            }
            stage.Children.Add(hg);
            if (extra != null)
            {
                var x = Layer(img, w, h, extra);
                if (live)
                {
                    var rr = new RotateTransform(0, extra.Px, extra.Py); x.RenderTransform = rr;
                    rr.BeginAnimation(RotateTransform.AngleProperty, Anim(-extraAmp, extraAmp, 2.8, true, 0));
                }
                stage.Children.Add(x);
            }
            return Camera(stage, crop, focus, band, live);
        }

        // Khung máy quay: luôn lấy mắt nhân vật (focus) làm tâm, phủ kín đảo, không lộ mép ảnh.
        // Đảo càng dẹt (thu gọn) thì zoom vào dải mắt (cao "band" điểm ảnh) để vẫn thấy mắt.
        public static FrameworkElement Camera(FrameworkElement stage, Rect crop, Point focus, double band, bool live)
        {
            var st = new ScaleTransform(1, 1); var tt = new TranslateTransform();
            var tg = new TransformGroup(); tg.Children.Add(st); tg.Children.Add(tt);
            stage.RenderTransform = tg;
            var cam = new Canvas { ClipToBounds = true, RenderTransformOrigin = new Point(0.5, 0.5) };
            cam.Children.Add(stage);
            cam.SizeChanged += delegate
            {
                double vw = cam.ActualWidth, vh = cam.ActualHeight;
                if (vw <= 0 || vh <= 0) return;
                double fill = Math.Max(vw / crop.Width, vh / crop.Height);
                double t = Math.Max(0, Math.Min(1, (vh - 34) / 46.0));      // 0 = thu gọn, 1 = cao từ 80 trở lên
                double s = Math.Max(fill, (vh / band) * (1 - t));
                // đủ zoom để đưa nhân vật vào giữa theo chiều ngang (tối đa phóng thêm 35%)
                double center = Math.Max((vw / 2) / Math.Max(1, focus.X - crop.Left), (vw / 2) / Math.Max(1, crop.Right - focus.X));
                s = Math.Max(s, Math.Min(center, fill * 1.35));
                double x = vw / 2 - focus.X * s, y = vh / 2 - focus.Y * s;
                x = Math.Min(-crop.Left * s, Math.Max(vw - crop.Right * s, x));
                y = Math.Min(-crop.Top * s, Math.Max(vh - crop.Bottom * s, y));
                st.ScaleX = s; st.ScaleY = s; tt.X = x; tt.Y = y;
            };
            if (live)
            {
                var z = new ScaleTransform(1, 1); cam.RenderTransform = z;   // máy quay zoom rất chậm vào giữa (nhân vật)
                var za = Anim(1.0, 1.05, 16, true, 0);
                z.BeginAnimation(ScaleTransform.ScaleXProperty, za); z.BeginAnimation(ScaleTransform.ScaleYProperty, za);
            }
            return cam;
        }

        public static FrameworkElement Rain(bool live)
        {
            var root = new Grid { ClipToBounds = true, Background = Brushes.Black };
            var img = UiKit.LoadImage(RainImagePath, 1000);
            if (img == null) { root.Background = Theme.Hex("#2A2A35"); return root; }
            root.Children.Add(Rig(img, 576, 324, new Rect(0, 0, 576, 324), new Point(282, 104), 70,
                new Part(330, 290, 190, 110, 330, 324),
                new Part(290, 118, 105, 115, 300, 200), 1.6,
                new[]
                {
                    new Eye("235,99 248,97 260,100 260,111 250,113 236,112", "M236,106 Q248,111 259,105", "#EDD6C8", 1.6),
                    new Eye("296,86 312,84 332,87 332,100 315,102 297,101", "M297,95 Q313,100 331,92", "#F8E3D5", 1.8)
                },
                new Part(324, 205, 30, 30, 318, 238), 4, live));

            var fx = new Canvas { HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
            var r = new Random(4);
            // nắng chiếu qua cửa kính (góc trên phải) "thở" nhẹ
            var sun = new Shapes.Ellipse { Width = 320, Height = 200, Fill = new RadialGradientBrush(CA("#FFF6DA", 120), CA("#FFF6DA", 0)) };
            At(sun, W - 200, -110);
            if (live) sun.BeginAnimation(UIElement.OpacityProperty, Anim(0.45, 1, 5, true, 0));
            fx.Children.Add(sun);
            // vệt sáng lướt qua mỗi ~9 giây
            var sweep = new Shapes.Rectangle
            {
                Width = 70, Height = 420,
                Fill = new LinearGradientBrush(new GradientStopCollection
                {
                    new GradientStop(CA("#FFFFFF", 0), 0), new GradientStop(CA("#FFFFFF", 46), 0.5), new GradientStop(CA("#FFFFFF", 0), 1)
                }, new Point(0, 0.5), new Point(1, 0.5))
            };
            At(sweep, 0, -100);
            var sw = new TransformGroup(); sw.Children.Add(new RotateTransform(22, 35, 210)); var swT = new TranslateTransform(-160, 0); sw.Children.Add(swT);
            sweep.RenderTransform = sw;
            if (live) swT.BeginAnimation(TranslateTransform.XProperty, Keys(9, 1.5, 0, -160, 3.2, W + 80, 9, W + 80));
            else sweep.Visibility = Visibility.Collapsed;
            fx.Children.Add(sweep);
            // mưa rơi
            for (int i = 0; i < 38; i++)
            {
                double len = 10 + r.NextDouble() * 18, x = r.NextDouble() * (W + 20), dur = 0.55 + r.NextDouble() * 0.6;
                var drop = new Shapes.Line
                {
                    X1 = 0, Y1 = 0, X2 = -1.6, Y2 = len, StrokeThickness = 1 + r.NextDouble() * 0.5,
                    Stroke = new LinearGradientBrush(CA("#FFFFFF", 0), CA("#E8F2FF", (byte)(110 + r.Next(80))), 90)
                };
                var tr = new TranslateTransform(x, r.NextDouble() * H);
                drop.RenderTransform = tr;
                if (live)
                {
                    double off = -r.NextDouble() * dur;
                    tr.BeginAnimation(TranslateTransform.YProperty, Anim(-30, H + 10, dur, false, off));
                    tr.BeginAnimation(TranslateTransform.XProperty, Anim(x, x - 8, dur, false, off));
                }
                fx.Children.Add(drop);
            }
            // giọt nước chảy chậm trên kính
            for (int i = 0; i < 8; i++)
            {
                double d = 3 + r.NextDouble() * 3.5, x = r.NextDouble() * W, y0 = r.NextDouble() * 120, dur = 6 + r.NextDouble() * 6;
                var g = new Shapes.Ellipse
                {
                    Width = d, Height = d * 1.25,
                    Fill = new RadialGradientBrush(CA("#FFFFFF", 200), CA("#BFD8FF", 40)) { GradientOrigin = new Point(0.35, 0.3) }
                };
                var tr = new TranslateTransform(x, y0); g.RenderTransform = tr;
                if (live)
                {
                    double off = -r.NextDouble() * dur;
                    tr.BeginAnimation(TranslateTransform.YProperty, Anim(y0, y0 + 90, dur, false, off));
                    g.BeginAnimation(UIElement.OpacityProperty, Keys(dur, off, 0, 0, dur * 0.12, 0.9, dur * 0.8, 0.8, dur, 0));
                }
                fx.Children.Add(g);
            }
            // bụi sáng bay lên trong nắng
            for (int i = 0; i < 10; i++)
            {
                double d = 2 + r.NextDouble() * 3, x = W * 0.45 + r.NextDouble() * W * 0.55, dur = 9 + r.NextDouble() * 6;
                var m = new Shapes.Ellipse { Width = d, Height = d, Fill = new RadialGradientBrush(CA("#FFF4D0", 220), CA("#FFF4D0", 0)) };
                var tr = new TranslateTransform(x, r.NextDouble() * H); m.RenderTransform = tr;
                if (live)
                {
                    double off = -r.NextDouble() * dur;
                    tr.BeginAnimation(TranslateTransform.YProperty, Anim(H, -10, dur, false, off));
                    tr.BeginAnimation(TranslateTransform.XProperty, Anim(x - 10, x + 10, 3 + r.NextDouble() * 2, true, 0));
                    m.BeginAnimation(UIElement.OpacityProperty, Anim(0.2, 1, 1.5 + r.NextDouble(), true, 0));
                }
                fx.Children.Add(m);
            }
            root.Children.Add(fx);
            return root;
        }

        public static Brush RainPreview()
        {
            if (rainPreview != null) return rainPreview;
            var img = UiKit.LoadImage(RainImagePath, 240);
            if (img == null) return Theme.Hex("#2A2A35");
            rainPreview = PhotoBrush(img); rainPreview.Freeze();
            return rainPreview;
        }

        // ---------------- "Ảnh của bạn": căn theo vị trí mắt người dùng đã chọn ----------------
        // fx, fy: vị trí mắt theo tỉ lệ ảnh (0..1); chưa chọn thì lấy giữa, hơi lệch lên trên
        public static FrameworkElement UserPhoto(string path, double fx, double fy, int decode, bool live)
        {
            var img = UiKit.LoadImage(path, decode);
            if (img == null) return new Grid { Background = Theme.Hex("#2A2A35") };
            double w = img.PixelWidth, h = img.PixelHeight;
            if (double.IsNaN(fx)) fx = 0.5;
            if (double.IsNaN(fy)) fy = 0.4;
            var stage = new Canvas { Width = w, Height = h };
            stage.Children.Add(new Image { Source = img, Width = w, Height = h, Stretch = Stretch.Fill });
            return Camera(stage, new Rect(0, 0, w, h), new Point(fx * w, fy * h), Math.Max(h * 0.3, w * 0.12), live);
        }

        // ---------------- Ảnh "Nắng quán cà phê": nhân vật chuyển động + nắng qua cửa sổ ----------------
        static Brush cafePreview;
        public static string CafeImagePath
        {
            get { return string.IsNullOrEmpty(Program.AppDir) ? "" : Path.Combine(Program.AppDir, @"themes\quan-ca-phe.jpg"); }
        }

        public static FrameworkElement Cafe(bool live)
        {
            var root = new Grid { ClipToBounds = true, Background = Brushes.Black };
            var img = UiKit.LoadImage(CafeImagePath, 1400);
            if (img == null) { root.Background = Theme.Hex("#3A2E25"); return root; }
            root.Children.Add(Rig(img, 2000, 833, new Rect(0, 0, 2000, 833), new Point(835, 350), 230,
                new Part(1150, 770, 520, 250, 1150, 833),
                new Part(900, 330, 330, 300, 980, 520), 1.4,
                new[]
                {
                    new Eye("836,300 858,282 885,274 912,274 928,286 928,300 870,336 848,330", "M840,318 Q882,322 926,294", "#FEF8E2", 5),
                    new Eye("742,400 760,384 778,381 792,388 792,398 762,416 746,412", "M744,407 Q770,410 791,395", "#FDECD6", 4.5)
                },
                null, 0, live));

            var fx = new Canvas { HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
            var r = new Random(21);
            // ánh sáng cửa sổ (bên trái) sáng lên rồi dịu xuống
            var bloom = new Shapes.Ellipse { Width = 300, Height = 200, Fill = new RadialGradientBrush(CA("#FFF3D6", 110), CA("#FFF3D6", 0)) };
            At(bloom, -90, -70);
            if (live) bloom.BeginAnimation(UIElement.OpacityProperty, Anim(0.4, 1, 4.5, true, 0));
            fx.Children.Add(bloom);
            // tia nắng xiên từ cửa sổ
            for (int i = 0; i < 3; i++)
            {
                var ray = new Shapes.Rectangle
                {
                    Width = 26 + i * 10, Height = 360,
                    Fill = new LinearGradientBrush(new GradientStopCollection
                    {
                        new GradientStop(CA("#FFE9B8", 0), 0), new GradientStop(CA("#FFE9B8", 52), 0.5), new GradientStop(CA("#FFE9B8", 0), 1)
                    }, new Point(0, 0.5), new Point(1, 0.5))
                };
                At(ray, 20 + i * 58, -90);
                ray.RenderTransform = new RotateTransform(-34, 0, 0);
                if (live) ray.BeginAnimation(UIElement.OpacityProperty, Anim(0.15, 0.9, 3.2 + i * 1.1, true, -i * 1.3));
                else ray.Opacity = 0.6;
                fx.Children.Add(ray);
            }
            // bụi lấp lánh trôi trong nắng
            for (int i = 0; i < 16; i++)
            {
                double d = 1.6 + r.NextDouble() * 2.6, x = r.NextDouble() * W * 0.6, y = r.NextDouble() * H, dur = 10 + r.NextDouble() * 8;
                var m = new Shapes.Ellipse { Width = d, Height = d, Fill = new RadialGradientBrush(CA("#FFF6DC", 230), CA("#FFF6DC", 0)) };
                var tr = new TranslateTransform(x, y); m.RenderTransform = tr;
                if (live)
                {
                    double off = -r.NextDouble() * dur;
                    tr.BeginAnimation(TranslateTransform.XProperty, Anim(x - 20, x + 40, dur, true, off));
                    tr.BeginAnimation(TranslateTransform.YProperty, Anim(y + 12, y - 18, dur * 0.8, true, off));
                    m.BeginAnimation(UIElement.OpacityProperty, Anim(0.1, 1, 1.4 + r.NextDouble() * 1.6, true, -r.NextDouble() * 2));
                }
                fx.Children.Add(m);
            }
            root.Children.Add(fx);
            return root;
        }

        public static Brush CafePreview()
        {
            if (cafePreview != null) return cafePreview;
            var img = UiKit.LoadImage(CafeImagePath, 240);
            if (img == null) return Theme.Hex("#3A2E25");
            var b = new ImageBrush(img) { Stretch = Stretch.UniformToFill, Viewbox = new Rect(0.15, 0, 0.7, 0.9), ViewboxUnits = BrushMappingMode.RelativeToBoundingBox };
            b.Freeze(); cafePreview = b;
            return b;
        }
    }

    // Biểu tượng pin tự vẽ
    class BatteryIcon : Grid
    {
        readonly Border fill;
        public BatteryIcon()
        {
            Width = 25; Height = 12;
            var body = new Border
            {
                Width = 22, Height = 12, HorizontalAlignment = HorizontalAlignment.Left,
                BorderBrush = new SolidColorBrush(Color.FromArgb(150, 255, 255, 255)),
                BorderThickness = new Thickness(1.2), CornerRadius = new CornerRadius(3.5)
            };
            fill = new Border
            {
                HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(1.6),
                CornerRadius = new CornerRadius(1.8), Width = 10, Background = Brushes.White
            };
            body.Child = fill;
            var cap = new Border
            {
                Width = 2, Height = 5, HorizontalAlignment = HorizontalAlignment.Right,
                CornerRadius = new CornerRadius(0, 1.5, 1.5, 0),
                Background = new SolidColorBrush(Color.FromArgb(150, 255, 255, 255))
            };
            Children.Add(body); Children.Add(cap);
        }
        public void Update(double pct, bool charging)
        {
            fill.Width = Math.Max(1.5, 16.4 * Math.Max(0, Math.Min(1, pct)));
            fill.Background = charging ? Theme.Green : (pct <= 0.2 ? Theme.Red : Brushes.White);
        }
    }

    // Sóng nhạc 4 vạch
    class Equalizer : StackPanel
    {
        static readonly double[] Durations = { 0.45, 0.62, 0.38, 0.53 };
        readonly List<ScaleTransform> bars = new List<ScaleTransform>();
        readonly List<Border> rects = new List<Border>();
        bool? playing; Brush color;

        public Equalizer()
        {
            Orientation = Orientation.Horizontal; VerticalAlignment = VerticalAlignment.Center; Height = 14;
            for (int i = 0; i < 4; i++)
            {
                var st = new ScaleTransform(1, 0.3);
                var b = new Border
                {
                    Width = 3, Height = 14, CornerRadius = new CornerRadius(1.5), Margin = new Thickness(1, 0, 1, 0),
                    RenderTransformOrigin = new Point(0.5, 0.5), RenderTransform = st, Background = Brushes.White
                };
                Children.Add(b); bars.Add(st); rects.Add(b);
            }
        }

        public void Set(bool isPlaying, Brush c)
        {
            if (!ReferenceEquals(c, color)) { color = c; foreach (var r in rects) r.Background = c; }
            if (playing.HasValue && playing.Value == isPlaying) return;
            playing = isPlaying;
            for (int i = 0; i < bars.Count; i++)
            {
                if (isPlaying)
                {
                    var a = new DoubleAnimation(0.25, 1.0, TimeSpan.FromSeconds(Durations[i]))
                    {
                        AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever,
                        EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }
                    };
                    Timeline.SetDesiredFrameRate(a, 30);
                    bars[i].BeginAnimation(ScaleTransform.ScaleYProperty, a);
                }
                else { bars[i].BeginAnimation(ScaleTransform.ScaleYProperty, null); bars[i].ScaleY = 0.3; }
            }
        }
    }

    // ================== Đảo ==================
    class IslandWindow : Window
    {
        const double CompactW = 200, CompactMediaW = 270, CompactH = 34;
        const double ActivityW = 350, ActivityH = 50;
        const double ExpandedW = 460, ExpandedH = 214;
        const double Pad = 16; // chỗ cho bóng đổ quanh đảo

        static readonly CultureInfo Vi = new CultureInfo("vi-VN");

        readonly Settings cfg;
        double S = 1;
        Brush accent = Theme.Orange;
        FontFamily userFont; // null: font mặc định

        // vị trí: tâm của viên thuốc (DIP), hướng mở rộng tự chọn theo chỗ trống
        double cx, cy; int hAlign = -1; bool vBottom;

        readonly Border island; readonly Grid bgHost;
        Border neonBorder;
        readonly Grid compactView, activityView, expandedView;
        IslandState state = IslandState.Compact;
        double lastCompactW = CompactW;
        bool hovering, pinned, activityActive, hiddenByUser, hiddenByFullscreen;

        // thu gọn
        Grid cNormal, cMedia; TextBlock cLeft, cPct, cMTitle; BatteryIcon cBatt; Border cArt; Equalizer cEq;
        // thông báo
        Border aIconBg; TextBlock aIcon, aTitle, aSub, aValue; Equalizer aEq;
        // mở rộng
        TextBlock eTime, eDate, ePlayGlyph, ePin;
        Border eArt; TextBlock eArtGlyph, eMTitle, eMSub, eMPos, eMDur; Grid eMProgress, eMTrack; Border eMFill;
        FrameworkElement eTxtRow, eCtl; bool? eHasMedia; bool debugMedia;
        // lời bài hát
        TextBlock eLyric; LyricsService lyrics; bool lyricsOn; string lyricText;
        const double LyricW = 136, LyricMaxH = 70;
        Border ePower; TextBlock ePowerGlyph, ePowerText; bool powerArmed;

        readonly DispatcherTimer slowTick, fastTick, activityTimer, hoverTimer, leaveTimer, powerTimer, dragTimer, moveTimer;

        // kéo thả
        bool mouseDownOnIsland, dragging;
        SD.Point dragStartCursor; double dragStartCx, dragStartCy;
        // trượt về vị trí mặc định
        double moveFromX, moveFromY, moveToX, moveToY; DateTime moveStart; bool moving;

        // trạng thái hệ thống
        WF.PowerLineStatus lastLine = WF.PowerLineStatus.Unknown;
        int lastPct = -1;
        bool lastCaps;
        WF.NotifyIcon tray; WF.ToolStripMenuItem toggleItem;
        SettingsWindow settingsWin;

        // media
        MediaWatcher media; MediaInfo curMedia; bool mediaSeen;
        byte[] artBytes; ImageBrush artBrush;

        public IslandWindow(string[] args)
        {
            cfg = Settings.Load();
            WindowStyle = WindowStyle.None; AllowsTransparency = true;
            Background = Brushes.Transparent; ShowInTaskbar = false; Topmost = true;
            ResizeMode = ResizeMode.NoResize; ShowActivated = false;
            Title = "Dynamic Island";
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal);

            compactView = BuildCompact();
            activityView = BuildActivity();
            expandedView = BuildExpanded();

            bgHost = new Grid();
            var content = new Grid();
            content.Children.Add(bgHost);
            content.Children.Add(compactView);
            content.Children.Add(activityView);
            content.Children.Add(expandedView);

            island = new Border { Width = CompactW, Height = CompactH, Child = content };
            island.SizeChanged += delegate
            {
                double r = Math.Min(island.ActualHeight / 2, 34);
                island.Clip = new RectangleGeometry(new Rect(0, 0, island.ActualWidth, island.ActualHeight), r, r);
                if (neonBorder != null) neonBorder.CornerRadius = new CornerRadius(r);
            };
            island.MouseEnter += delegate
            {
                hovering = true; leaveTimer.Stop();
                if (state != IslandState.Expanded && cfg.HoverExpand && !dragging) hoverTimer.Start();
            };
            island.MouseLeave += delegate { hovering = false; hoverTimer.Stop(); if (!pinned && !dragging) leaveTimer.Start(); };
            // Nhấn giữ + kéo: di chuyển tự do. Bấm nhanh: ghim/bỏ ghim.
            island.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                e.Handled = true;
                mouseDownOnIsland = true; dragging = false;
                if (moving) { moveTimer.Stop(); moving = false; }
                dragStartCursor = WF.Cursor.Position; dragStartCx = cx; dragStartCy = cy;
                dragTimer.Start();
            };
            island.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; };
            island.MouseRightButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; tray.ContextMenuStrip.Show(WF.Cursor.Position); };

            // Bóng đổ đặt ở lớp ngoài để không bị cắt
            Content = new Grid
            {
                Children = { island },
                Effect = new DropShadowEffect { BlurRadius = 16, ShadowDepth = 2, Opacity = 0.35, Direction = 270 }
            };

            SetViewVisible(compactView, true, false);
            SetViewVisible(activityView, false, false);
            SetViewVisible(expandedView, false, false);

            hoverTimer = MakeTimer(260, delegate { hoverTimer.Stop(); if (hovering && !mouseDownOnIsland) SetState(IslandState.Expanded); });
            leaveTimer = MakeTimer(380, delegate { leaveTimer.Stop(); if (!hovering && !pinned && !dragging) Collapse(); });
            activityTimer = MakeTimer(2600, delegate
            {
                activityTimer.Stop(); activityActive = false;
                if (state == IslandState.Activity) SetState(IslandState.Compact);
            });
            powerTimer = MakeTimer(3000, delegate { DisarmPower(); });
            dragTimer = MakeTimer(15, delegate { DragTick(); });
            moveTimer = MakeTimer(15, delegate { MoveTick(); });
            slowTick = MakeTimer(1000, delegate { SlowUpdate(); });
            fastTick = MakeTimer(150, delegate { FastUpdate(); });

            SourceInitialized += delegate
            {
                Native.MakeToolWindow(this);
                var hwnd = new WindowInteropHelper(this).Handle;
                HwndSource.FromHwnd(hwnd).AddHook(WndProc);
                bool ok = Native.RegisterHotKey(hwnd, HotkeyId, Native.MOD_CONTROL | Native.MOD_ALT | Native.MOD_NOREPEAT, 0x49);
                Log("RegisterHotKey ok=" + ok + " err=" + Marshal.GetLastWin32Error());
            };
            Loaded += delegate
            {
                lastCaps = CapsOn();
                var ps = WF.SystemInformation.PowerStatus;
                lastLine = ps.PowerLineStatus;
                lastPct = (int)Math.Round(ps.BatteryLifePercent * 100);
                ApplyPosition();
                SlowUpdate();
                slowTick.Start(); fastTick.Start();
                lyrics = new LyricsService(Dispatcher, delegate { UpdateLyrics(); });
                try { media = new MediaWatcher(Dispatcher, delegate(MediaInfo mi) { if (!debugMedia) OnMedia(mi); }); }
                catch (Exception ex) { Log("media init: " + ex.Message); }
                ApplyDebugArgs(args);
            };
            Closed += delegate { if (tray != null) { tray.Visible = false; tray.Dispose(); } };
            SetupTray();

            var wa = SystemParameters.WorkArea;
            cx = double.IsNaN(cfg.PosX) ? DefaultCx(wa) : cfg.PosX;
            cy = double.IsNaN(cfg.PosY) ? DefaultCy(wa) : cfg.PosY;
            ApplySettings(false);
        }

        static DispatcherTimer MakeTimer(int ms, EventHandler h)
        {
            var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(ms) };
            t.Tick += h; return t;
        }

        // ---------- dựng giao diện ----------
        static Border Button(FrameworkElement child, double w, double h, Action click)
        {
            child.HorizontalAlignment = HorizontalAlignment.Center;
            child.VerticalAlignment = VerticalAlignment.Center;
            var b = new Border
            {
                Width = w, Height = h, CornerRadius = new CornerRadius(h / 2), Background = Theme.Btn,
                Child = child, Cursor = Cursors.Hand, Margin = new Thickness(0, 0, 8, 0)
            };
            b.MouseEnter += delegate { b.Background = Theme.BtnHover; };
            b.MouseLeave += delegate { b.Background = Theme.Btn; };
            b.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; };
            b.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; click(); };
            return b;
        }

        static TextBlock Trim(TextBlock t) { t.TextTrimming = TextTrimming.CharacterEllipsis; return t; }

        Grid BuildCompact()
        {
            var root = new Grid { Height = CompactH };

            // Bình thường: giờ bên trái, pin bên phải
            cNormal = new Grid { Margin = new Thickness(16, 0, 14, 0) };
            cNormal.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            cNormal.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var left = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            cLeft = UiKit.Text("00:00", 13, Brushes.White, FontWeights.SemiBold);
            left.Children.Add(cLeft);
            var right = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            cPct = UiKit.Text("", 12, Brushes.White, FontWeights.SemiBold); cPct.Margin = new Thickness(0, 0, 6, 0);
            cBatt = new BatteryIcon();
            right.Children.Add(cPct); right.Children.Add(cBatt);
            Grid.SetColumn(right, 1);
            cNormal.Children.Add(left); cNormal.Children.Add(right);

            // Đang phát: ảnh bìa + tên bài + sóng nhạc
            cMedia = new Grid { Margin = new Thickness(7, 0, 14, 0), Visibility = Visibility.Collapsed };
            cMedia.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            cMedia.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            cMedia.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            cArt = new Border { Width = 22, Height = 22, CornerRadius = new CornerRadius(6), Background = Theme.ArtBg, VerticalAlignment = VerticalAlignment.Center, Child = UiKit.Glyph("", 10, Brushes.White) };
            cMTitle = Trim(UiKit.Text("", 12.5, Brushes.White, FontWeights.SemiBold)); cMTitle.Margin = new Thickness(9, 0, 10, 0);
            cEq = new Equalizer();
            Grid.SetColumn(cMTitle, 1); Grid.SetColumn(cEq, 2);
            cMedia.Children.Add(cArt); cMedia.Children.Add(cMTitle); cMedia.Children.Add(cEq);

            root.Children.Add(cNormal); root.Children.Add(cMedia);
            return root;
        }

        Grid BuildActivity()
        {
            var g = new Grid { Width = ActivityW, Height = ActivityH };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            aIcon = UiKit.Glyph("", 15, Brushes.Black);
            aIconBg = new Border { Width = 34, Height = 34, CornerRadius = new CornerRadius(17), Margin = new Thickness(8, 0, 10, 0), Child = aIcon, VerticalAlignment = VerticalAlignment.Center };
            var mid = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            aTitle = Trim(UiKit.Text("", 13, Brushes.White, FontWeights.SemiBold));
            aSub = Trim(UiKit.Text("", 11, Theme.Gray, FontWeights.Normal));
            mid.Children.Add(aTitle); mid.Children.Add(aSub);
            var rightCell = new Grid { Margin = new Thickness(10, 0, 18, 0) };
            aValue = UiKit.Text("", 16, Brushes.White, FontWeights.SemiBold);
            aEq = new Equalizer { Visibility = Visibility.Collapsed };
            rightCell.Children.Add(aValue); rightCell.Children.Add(aEq);
            Grid.SetColumn(mid, 1); Grid.SetColumn(rightCell, 2);
            g.Children.Add(aIconBg); g.Children.Add(mid); g.Children.Add(rightCell);
            return g;
        }

        Grid BuildExpanded()
        {
            // Giữa đảo để trống cho mặt nhân vật trong theme.
            // Có nhạc:
            //   [ẢNH BÌA] đồng hồ              lời bài hát
            //   tên bài + nghệ sĩ (căn trái)   (nghiêng, phải)
            //   0:00 ━━━━━━━━━━━━━━━━━━━━━━━━━━ 3:45
            //   [⏻]         [⏮] [▶] [⏭]          [⚙]
            // Không có nhạc: chỉ đồng hồ (trái) cùng 2 nút góc dưới.
            var outer = new Grid { Width = ExpandedW, Height = ExpandedH };
            var g = new Grid { Margin = new Thickness(20, 19, 20, 11) };
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            // Hàng 1: ảnh bìa + đồng hồ (trái)
            var r0 = new Grid();
            var clock = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            eTime = UiKit.Text("00:00", 34, Brushes.White, FontWeights.Light);
            eDate = UiKit.Text("", 12.5, Theme.Gray, FontWeights.Normal); eDate.Margin = new Thickness(1, -4, 0, 0);
            clock.Children.Add(eTime); clock.Children.Add(eDate);
            eArtGlyph = UiKit.Glyph("", 24, Brushes.White);
            eArt = new Border
            {
                Width = 56, Height = 56, CornerRadius = new CornerRadius(14), Background = Theme.ArtBg, Child = eArtGlyph,
                VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0),
                Effect = new DropShadowEffect { BlurRadius = 16, ShadowDepth = 3, Direction = 270, Opacity = 0.5 }
            };
            var left = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center };
            left.Children.Add(eArt); left.Children.Add(clock);
            r0.Children.Add(left);

            // Hàng 2: tên bài + nghệ sĩ, căn trái, giới hạn bề rộng để không che giữa đảo
            var txt = new StackPanel { Margin = new Thickness(2, 8, 0, 0), HorizontalAlignment = HorizontalAlignment.Left, MaxWidth = 190 };
            eMTitle = Trim(UiKit.Text("", 14, Brushes.White, FontWeights.SemiBold));
            eMSub = Trim(UiKit.Text("", 12, Theme.Gray, FontWeights.Normal));
            txt.Children.Add(eMTitle); txt.Children.Add(eMSub);
            eTxtRow = txt;

            // Lời bài hát (Spotify): khoảng trống góc trên phải. Kiểu chữ đặt trong ApplyLyricStyle.
            eLyric = new TextBlock
            {
                TextWrapping = TextWrapping.Wrap, LineStackingStrategy = LineStackingStrategy.BlockLineHeight,
                Width = LyricW, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center,
                RenderTransformOrigin = new Point(0, 0.5), RenderTransform = new ScaleTransform(1, 1),
                Visibility = Visibility.Collapsed
            };
            Grid.SetRowSpan(eLyric, 2);

            // Hàng 3: thanh tiến trình rộng hết đảo (ẩn nhưng vẫn giữ chỗ khi không có nhạc để bố cục không nhảy)
            eMProgress = new Grid { Margin = new Thickness(2, 9, 2, 0), Visibility = Visibility.Hidden };
            eMProgress.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(34) });
            eMProgress.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            eMProgress.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(34) });
            eMPos = UiKit.Text("0:00", 10.5, Theme.Gray, FontWeights.Normal); eMPos.HorizontalAlignment = HorizontalAlignment.Left;
            eMDur = UiKit.Text("0:00", 10.5, Theme.Gray, FontWeights.Normal); eMDur.HorizontalAlignment = HorizontalAlignment.Right;
            eMTrack = new Grid { Height = 4, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(4, 0, 4, 0) };
            eMTrack.Children.Add(new Border { CornerRadius = new CornerRadius(2), Background = Theme.Track });
            eMFill = new Border { CornerRadius = new CornerRadius(2), HorizontalAlignment = HorizontalAlignment.Left, Width = 0, Background = Brushes.White };
            eMTrack.Children.Add(eMFill);
            Grid.SetColumn(eMTrack, 1); Grid.SetColumn(eMDur, 2);
            eMProgress.Children.Add(eMPos); eMProgress.Children.Add(eMTrack); eMProgress.Children.Add(eMDur);

            // Hàng 4: tắt (trái) – lùi / phát / tới (giữa) – cài đặt (phải)
            var r3 = new Grid { VerticalAlignment = VerticalAlignment.Bottom };
            var gear = Button(UiKit.Glyph("", 13, Brushes.White), 32, 30, delegate { OpenSettings(); });
            gear.HorizontalAlignment = HorizontalAlignment.Right; gear.VerticalAlignment = VerticalAlignment.Center; gear.Margin = new Thickness(0);

            var ctl = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            ePlayGlyph = UiKit.Glyph("", 16, Brushes.White);
            var prev = Button(UiKit.Glyph("", 13, Brushes.White), 36, 36, delegate { MediaCmd("TrySkipPreviousAsync", 0xB1); });
            var play = Button(ePlayGlyph, 44, 44, delegate
            {
                MediaCmd("TryTogglePlayPauseAsync", 0xB3);
                ePlayGlyph.Text = ePlayGlyph.Text == "" ? "" : "";
            });
            var next = Button(UiKit.Glyph("", 13, Brushes.White), 36, 36, delegate { MediaCmd("TrySkipNextAsync", 0xB0); });
            prev.Margin = new Thickness(0, 0, 12, 0); play.Margin = new Thickness(0, 0, 12, 0); next.Margin = new Thickness(0);
            ctl.Children.Add(prev); ctl.Children.Add(play); ctl.Children.Add(next);
            eCtl = ctl;

            // Nút tắt: bấm 1 lần -> đỏ "Tắt?", bấm lần nữa trong 3 giây -> thoát app
            ePowerGlyph = UiKit.Glyph("", 13, Brushes.White);
            ePowerText = UiKit.Text("Tắt?", 12, Brushes.White, FontWeights.SemiBold);
            ePowerText.HorizontalAlignment = HorizontalAlignment.Center; ePowerText.Visibility = Visibility.Collapsed;
            var pwInner = new Grid(); pwInner.Children.Add(ePowerGlyph); pwInner.Children.Add(ePowerText);
            ePower = new Border
            {
                Width = 32, Height = 30, CornerRadius = new CornerRadius(15), Background = Theme.Btn,
                Child = pwInner, Cursor = Cursors.Hand, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Left
            };
            ePower.MouseEnter += delegate { if (!powerArmed) ePower.Background = Theme.BtnHover; };
            ePower.MouseLeave += delegate { if (!powerArmed) ePower.Background = Theme.Btn; };
            ePower.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; };
            ePower.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
            {
                e.Handled = true;
                if (powerArmed) { Quit(); return; }
                powerArmed = true;
                ePower.Background = Theme.Red; ePower.Width = 54;
                ePowerGlyph.Visibility = Visibility.Collapsed; ePowerText.Visibility = Visibility.Visible;
                powerTimer.Stop(); powerTimer.Start();
            };
            r3.Children.Add(gear); r3.Children.Add(ctl); r3.Children.Add(ePower);

            Grid.SetRow(txt, 1); Grid.SetRow(eMProgress, 2); Grid.SetRow(r3, 3);
            g.Children.Add(r0); g.Children.Add(txt); g.Children.Add(eLyric); g.Children.Add(eMProgress); g.Children.Add(r3);

            ePin = UiKit.Glyph("", 9, Theme.Gray);
            ePin.HorizontalAlignment = HorizontalAlignment.Center; ePin.VerticalAlignment = VerticalAlignment.Top;
            ePin.Margin = new Thickness(0, 4, 0, 0); ePin.Visibility = Visibility.Hidden;
            outer.Children.Add(g); outer.Children.Add(ePin);
            ApplyExpandedLayout();
            return outer;
        }

        // Không có nhạc: chỉ giữ đồng hồ để thấy rõ theme. Có nhạc (kể cả đang tạm dừng): hiện đủ.
        void ApplyExpandedLayout()
        {
            bool has = curMedia != null;
            if (eHasMedia.HasValue && eHasMedia.Value == has) return;
            eHasMedia = has;
            var v = has ? Visibility.Visible : Visibility.Collapsed;
            eArt.Visibility = v; eTxtRow.Visibility = v; eCtl.Visibility = v;
            if (!has) eMProgress.Visibility = Visibility.Collapsed;
        }

        // ---------- áp dụng cài đặt ----------
        public void ApplySettings(bool animate)
        {
            S = cfg.Scale;
            accent = cfg.AccentBrush;
            island.LayoutTransform = new ScaleTransform(S, S);

            bgHost.Children.Clear();
            Border nb;
            bgHost.Children.Add(ThemeLayer.Build(cfg, out nb));
            neonBorder = nb;
            if (neonBorder != null) neonBorder.CornerRadius = new CornerRadius(Math.Min(island.ActualHeight / 2, 34));

            eMFill.Background = accent;
            ApplyFont();
            hAlign = -1; // bắt buộc tính lại căn lề
            ApplyPosition();
            if (!cfg.HideFullscreen && hiddenByFullscreen) { hiddenByFullscreen = false; UpdateVisibility(); }
            if (IsLoaded)
            {
                UpdateClock(); UpdateBattery(false);
                OnMedia(curMedia);
            }
        }

        // Font chỉ đổi trên đảo; cửa sổ Tùy chỉnh giữ font mặc định để luôn đọc được
        public void ApplyFont()
        {
            userFont = UserFonts.Resolve(cfg.FontName, cfg.FontDir);
            UiKit.ApplyFont(compactView, userFont);
            UiKit.ApplyFont(activityView, userFont);
            UiKit.ApplyFont(expandedView, userFont);
            ApplyLyricStyle();
        }

        // ---------- vị trí tự do ----------
        static double DefaultCx(Rect wa) { return wa.Left + wa.Width / 2; }
        double DefaultCy(Rect wa) { return wa.Top + 6 + CompactH * S / 2; }
        static double Clamp(double v, double lo, double hi) { return hi < lo ? (lo + hi) / 2 : Math.Max(lo, Math.Min(hi, v)); }

        void GetDeviceScale(out double sx, out double sy)
        {
            sx = 1; sy = 1;
            var src = PresentationSource.FromVisual(this);
            if (src != null && src.CompositionTarget != null)
            {
                sx = src.CompositionTarget.TransformFromDevice.M11; sy = src.CompositionTarget.TransformFromDevice.M22;
            }
        }

        // Vùng làm việc (trừ taskbar) của màn hình chứa điểm (x, y), đơn vị DIP
        Rect WorkAreaAt(double x, double y)
        {
            if (PresentationSource.FromVisual(this) == null) return SystemParameters.WorkArea;
            double sx, sy; GetDeviceScale(out sx, out sy);
            var r = WF.Screen.FromPoint(new SD.Point((int)(x / sx), (int)(y / sy))).WorkingArea;
            return new Rect(r.Left * sx, r.Top * sy, r.Width * sx, r.Height * sy);
        }

        // Đặt cửa sổ sao cho viên thuốc nằm tại (cx, cy), luôn trong màn hình,
        // và chọn hướng mở rộng về phía còn chỗ trống.
        void ApplyPosition()
        {
            var wa = WorkAreaAt(cx, cy);
            double cw = CompactW * S, ch = CompactH * S, ew = ExpandedW * S, eh = ExpandedH * S;
            cx = Clamp(cx, wa.Left + 4 + cw / 2, wa.Right - 4 - cw / 2);
            cy = Clamp(cy, wa.Top + 2 + ch / 2, wa.Bottom - 2 - ch / 2);

            int h = cx - ew / 2 < wa.Left + 4 ? 0 : (cx + ew / 2 > wa.Right - 4 ? 2 : 1);
            bool bottom = (cy - ch / 2) + eh > wa.Bottom - 4;
            double W = ew + 2 * Pad, H = eh + 2 * Pad;
            if (Math.Abs(Width - W) > 0.1) Width = W;
            if (Math.Abs(Height - H) > 0.1) Height = H;
            if (h != hAlign || bottom != vBottom)
            {
                hAlign = h; vBottom = bottom;
                island.HorizontalAlignment = h == 0 ? HorizontalAlignment.Left : h == 1 ? HorizontalAlignment.Center : HorizontalAlignment.Right;
                island.VerticalAlignment = bottom ? VerticalAlignment.Bottom : VerticalAlignment.Top;
                island.Margin = new Thickness(h == 0 ? Pad : 0, bottom ? 0 : Pad, h == 2 ? Pad : 0, bottom ? Pad : 0);
            }
            double left = h == 1 ? cx - W / 2 : h == 0 ? cx - cw / 2 - Pad : cx + cw / 2 + Pad - W;
            double top = bottom ? cy + ch / 2 + Pad - H : cy - ch / 2 - Pad;
            if (Math.Abs(Left - left) > 0.1) Left = left;
            if (Math.Abs(Top - top) > 0.1) Top = top;
        }

        public void ResetPosition()
        {
            var wa = SystemParameters.WorkArea;
            cfg.PosX = double.NaN; cfg.PosY = double.NaN; cfg.Save();
            moveFromX = cx; moveFromY = cy; moveToX = DefaultCx(wa); moveToY = DefaultCy(wa);
            moveStart = DateTime.Now; moving = true; moveTimer.Start();
        }

        void MoveTick()
        {
            double t = Math.Min(1, (DateTime.Now - moveStart).TotalMilliseconds / 450.0);
            const double c1 = 1.1, c3 = c1 + 1;
            double e = 1 + c3 * Math.Pow(t - 1, 3) + c1 * Math.Pow(t - 1, 2); // ease-out-back (nảy nhẹ)
            cx = moveFromX + (moveToX - moveFromX) * e;
            cy = moveFromY + (moveToY - moveFromY) * e;
            ApplyPosition();
            if (t >= 1) { moveTimer.Stop(); moving = false; }
        }

        // Theo dõi chuột mỗi 15ms khi đang nhấn
        void DragTick()
        {
            int vk = SystemParameters.SwapButtons ? 0x02 : 0x01;
            bool down = (Native.GetAsyncKeyState(vk) & 0x8000) != 0;
            var c = WF.Cursor.Position;
            double dx = c.X - dragStartCursor.X, dy = c.Y - dragStartCursor.Y;
            if (down)
            {
                if (!dragging && Math.Abs(dx) < 6 && Math.Abs(dy) < 6) return;
                if (!dragging)
                {
                    dragging = true; hoverTimer.Stop(); leaveTimer.Stop(); pinned = false;
                    if (state == IslandState.Expanded) SetState(activityActive ? IslandState.Activity : IslandState.Compact);
                    island.Cursor = Cursors.SizeAll; Log("drag start");
                }
                double sx, sy; GetDeviceScale(out sx, out sy);
                cx = dragStartCx + dx * sx; cy = dragStartCy + dy * sy;
                ApplyPosition();
                return;
            }
            dragTimer.Stop(); mouseDownOnIsland = false;
            if (dragging)
            {
                dragging = false; island.Cursor = null;
                cfg.PosX = cx; cfg.PosY = cy; cfg.Save();
                Log("drag end at " + cx.ToString("0") + "," + cy.ToString("0") + " align=" + hAlign + (vBottom ? " bottom" : " top"));
                if (!island.IsMouseOver) hovering = false;
            }
            else OnIslandClick();
        }

        // ---------- chuyển trạng thái + hiệu ứng ----------
        double CompactWidthNow()
        {
            return cMedia.Visibility == Visibility.Visible ? CompactMediaW : CompactW;
        }

        void SetState(IslandState s)
        {
            if (hiddenByUser || hiddenByFullscreen) { state = s; return; }
            state = s;
            double w, h;
            if (s == IslandState.Expanded) { w = ExpandedW; h = ExpandedH; }
            else if (s == IslandState.Activity) { w = ActivityW; h = ActivityH; }
            else { w = CompactWidthNow(); h = CompactH; lastCompactW = w; }
            bool grow = h > island.ActualHeight + 1 || w > island.ActualWidth + 1;
            AnimateSize(w, h, grow);
            SetViewVisible(compactView, s == IslandState.Compact, true);
            SetViewVisible(activityView, s == IslandState.Activity, true);
            SetViewVisible(expandedView, s == IslandState.Expanded, true);
            ePin.Visibility = pinned ? Visibility.Visible : Visibility.Hidden;
            if (s != IslandState.Expanded) DisarmPower();
        }

        void AnimateSize(double w, double h, bool grow)
        {
            IEasingFunction ease = grow
                ? (IEasingFunction)new BackEase { Amplitude = 0.32, EasingMode = EasingMode.EaseOut }
                : new CubicEase { EasingMode = EasingMode.EaseInOut };
            var dur = TimeSpan.FromMilliseconds(grow ? 520 : 360);
            island.BeginAnimation(WidthProperty, new DoubleAnimation(w, dur) { EasingFunction = ease });
            island.BeginAnimation(HeightProperty, new DoubleAnimation(h, dur) { EasingFunction = ease });
        }

        static void SetViewVisible(FrameworkElement v, bool show, bool animate)
        {
            v.IsHitTestVisible = show;
            if (!(v.RenderTransform is ScaleTransform))
            {
                v.RenderTransformOrigin = new Point(0.5, 0.5);
                v.RenderTransform = new ScaleTransform(1, 1);
            }
            var st = (ScaleTransform)v.RenderTransform;
            if (!animate) { v.Opacity = show ? 1 : 0; return; }
            var fade = new DoubleAnimation(show ? 1 : 0, TimeSpan.FromMilliseconds(show ? 260 : 120));
            if (show) fade.BeginTime = TimeSpan.FromMilliseconds(110);
            v.BeginAnimation(OpacityProperty, fade);
            if (show)
            {
                var sc = new DoubleAnimation(0.9, 1, TimeSpan.FromMilliseconds(420))
                {
                    BeginTime = TimeSpan.FromMilliseconds(60),
                    EasingFunction = new BackEase { Amplitude = 0.4, EasingMode = EasingMode.EaseOut }
                };
                st.BeginAnimation(ScaleTransform.ScaleXProperty, sc);
                st.BeginAnimation(ScaleTransform.ScaleYProperty, sc);
            }
        }

        void Collapse() { SetState(activityActive ? IslandState.Activity : IslandState.Compact); }

        void OnIslandClick()
        {
            if (state != IslandState.Expanded) { pinned = true; SetState(IslandState.Expanded); }
            else
            {
                pinned = !pinned;
                ePin.Visibility = pinned ? Visibility.Visible : Visibility.Hidden;
                if (!pinned) Collapse();
            }
        }

        void StartActivity(int ms)
        {
            activityActive = true;
            activityTimer.Stop(); activityTimer.Interval = TimeSpan.FromMilliseconds(ms); activityTimer.Start();
            if (state != IslandState.Expanded && !dragging) SetState(IslandState.Activity);
        }

        void ShowActivity(string glyph, Brush color, string title, string sub, string value, int ms)
        {
            // Ký tự thường (vd. ⇪) dùng Segoe UI Symbol, ký tự vùng riêng (U+E000+) dùng font icon
            aIcon.FontFamily = glyph.Length > 0 && glyph[0] >= '' ? Theme.Icons : new FontFamily("Segoe UI Symbol");
            aIcon.Text = glyph; aIcon.Foreground = Brushes.Black;
            aIconBg.Background = color; aIconBg.CornerRadius = new CornerRadius(17);
            aTitle.Text = title; aSub.Text = sub; aValue.Text = value; aValue.Foreground = color;
            aValue.Visibility = Visibility.Visible; aEq.Visibility = Visibility.Collapsed;
            StartActivity(ms);
        }

        void ShowTrackActivity(MediaInfo m)
        {
            aIcon.FontFamily = Theme.Icons;
            aIcon.Text = artBrush == null ? "" : ""; aIcon.Foreground = Brushes.White;
            aIconBg.Background = artBrush ?? Theme.ArtBg; aIconBg.CornerRadius = new CornerRadius(9);
            aTitle.Text = m.Title; aSub.Text = SubText(m);
            aValue.Visibility = Visibility.Collapsed; aEq.Visibility = Visibility.Visible; aEq.Set(true, accent);
            StartActivity(3200);
        }

        void DisarmPower()
        {
            powerTimer.Stop();
            if (!powerArmed) return;
            powerArmed = false;
            ePower.Background = ePower.IsMouseOver ? Theme.BtnHover : Theme.Btn; ePower.Width = 32;
            ePowerGlyph.Visibility = Visibility.Visible; ePowerText.Visibility = Visibility.Collapsed;
        }

        void Quit()
        {
            if (tray != null) tray.Visible = false;
            Application.Current.Shutdown();
        }

        // ---------- media ----------
        void MediaCmd(string winrtName, byte fallbackKey)
        {
            if (media != null && media.HasSession) media.Command(winrtName);
            else Native.PressKey(fallbackKey);
        }

        static string SubText(MediaInfo m)
        {
            string app = MediaWatcher.AppName(m.App);
            if (string.IsNullOrEmpty(m.Artist)) return app;
            return string.IsNullOrEmpty(app) ? m.Artist : m.Artist + "  ·  " + app;
        }

        void OnMedia(MediaInfo m)
        {
            string oldKey = curMedia == null ? null : curMedia.Key;
            curMedia = m;
            if (m == null)
            {
                eMTitle.Text = "Không có gì đang phát";
                eMSub.Text = "Mở nhạc hoặc video để điều khiển ở đây";
                eMProgress.Visibility = Visibility.Hidden;
                SetArt(null);
                ePlayGlyph.Text = "";
            }
            else
            {
                if (!ReferenceEquals(m.Thumb, artBytes)) SetArt(m.Thumb);
                eMTitle.Text = m.Title; eMSub.Text = SubText(m);
                cMTitle.Text = m.Title;
                ePlayGlyph.Text = m.Playing ? "" : "";
                cEq.Set(m.Playing, accent);
                bool changed = oldKey != null && m.Key != oldKey || oldKey == null && mediaSeen;
                if (changed && m.Playing && cfg.ShowMedia && cfg.NotifyTrack && state != IslandState.Expanded && !dragging)
                    ShowTrackActivity(m);
            }
            mediaSeen = true;
            UpdateLyrics();
            RefreshCompactMode();
            ApplyExpandedLayout();
            UpdateProgress();
        }

        // Vị trí đang phát, ước lượng tiếp từ lần cập nhật cuối của app phát nhạc
        static TimeSpan CurrentPos(MediaInfo m)
        {
            var pos = m.Position;
            var since = DateTime.UtcNow - m.PositionAt;
            if (m.Playing && since > TimeSpan.Zero && since < TimeSpan.FromHours(6)) pos += since;
            if (m.Duration > TimeSpan.Zero && pos > m.Duration) pos = m.Duration;
            if (pos < TimeSpan.Zero) pos = TimeSpan.Zero;
            return pos;
        }

        // Spotify + có lời đồng bộ: khi mở rộng, khoảng trống bên phải chạy theo lời (thu gọn vẫn chỉ hiện tên bài)
        void UpdateLyrics()
        {
            var m = curMedia;
            List<LyricLine> l = null;
            if (m != null && cfg.ShowLyrics && lyrics != null && MediaWatcher.AppName(m.App) == "Spotify")
                l = lyrics.Get(m);
            bool on = l != null && l.Count > 0;
            if (on != lyricsOn)
            {
                lyricsOn = on; lyricText = null;
                eLyric.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
            }
            if (!on) return;
            int i = LyricsService.IndexAt(l, CurrentPos(m).TotalSeconds + 0.2);
            string text = i < 0 || l[i].Text.Length == 0 ? "♪" : l[i].Text;
            if (text == lyricText) return;
            lyricText = text;
            ShowLyricLine(text);
        }

        bool StoryLyrics { get { return cfg.LyricStyle == 1; } }

        // 0: chữ nghiêng mảnh, màu nhấn, căn phải. 1: kiểu story Instagram: in hoa rất đậm, trắng, dòng sát nhau, căn trái
        void ApplyLyricStyle()
        {
            if (StoryLyrics)
            {
                eLyric.FontFamily = userFont ?? new FontFamily("Segoe UI Black, Arial Black, Segoe UI");
                eLyric.FontWeight = FontWeights.Black; eLyric.FontStyle = FontStyles.Normal;
                eLyric.Foreground = Brushes.White; eLyric.TextAlignment = TextAlignment.Left;
                eLyric.TextTrimming = TextTrimming.None;
                eLyric.Effect = new DropShadowEffect { BlurRadius = 8, ShadowDepth = 1, Direction = 270, Opacity = 0.6 };
            }
            else
            {
                var proto = UiKit.Text("", 13, accent, FontWeights.Normal);
                eLyric.FontFamily = userFont ?? proto.FontFamily; eLyric.FontWeight = proto.FontWeight; eLyric.FontStyle = FontStyles.Italic;
                eLyric.Foreground = accent; eLyric.TextAlignment = TextAlignment.Right;
                eLyric.TextTrimming = TextTrimming.CharacterEllipsis;
                eLyric.FontSize = 13; eLyric.LineHeight = 17; eLyric.MaxHeight = 4 * 17;
                eLyric.Effect = null;
            }
            if (lyricText != null) { string t = lyricText; lyricText = null; ShowLyricLine(t); lyricText = t; }
        }

        void ShowLyricLine(string s)
        {
            var st = (ScaleTransform)eLyric.RenderTransform;
            if (!StoryLyrics)
            {
                eLyric.Text = s;
                st.BeginAnimation(ScaleTransform.ScaleXProperty, null); st.BeginAnimation(ScaleTransform.ScaleYProperty, null);
                eLyric.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0.2, 1, TimeSpan.FromMilliseconds(240)));
                return;
            }
            eLyric.Text = s.ToUpper(Vi);
            // Chọn cỡ chữ lớn nhất mà cả dòng lời vẫn nằm gọn trong khung
            eLyric.MaxHeight = double.PositiveInfinity;
            for (double size = 22; size >= 11; size -= 1)
            {
                eLyric.FontSize = size; eLyric.LineHeight = Math.Round(size * 1.05);
                eLyric.Measure(new Size(LyricW, double.PositiveInfinity));
                if (eLyric.DesiredSize.Height <= LyricMaxH) break;
            }
            eLyric.MaxHeight = LyricMaxH;
            // Hiện ra kiểu "bật" như sticker story
            var pop = new DoubleAnimation(0.82, 1, TimeSpan.FromMilliseconds(320)) { EasingFunction = new BackEase { Amplitude = 0.45, EasingMode = EasingMode.EaseOut } };
            st.BeginAnimation(ScaleTransform.ScaleXProperty, pop); st.BeginAnimation(ScaleTransform.ScaleYProperty, pop);
            eLyric.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(180)));
        }

        void SetArt(byte[] data)
        {
            artBytes = data;
            var img = UiKit.ImageFromBytes(data, 200);
            artBrush = img == null ? null : new ImageBrush(img) { Stretch = Stretch.UniformToFill };
            if (artBrush != null) artBrush.Freeze();
            eArt.Background = artBrush ?? Theme.ArtBg; eArtGlyph.Visibility = artBrush == null ? Visibility.Visible : Visibility.Collapsed;
            cArt.Background = artBrush ?? Theme.ArtBg; cArt.Child.Visibility = artBrush == null ? Visibility.Visible : Visibility.Collapsed;
        }

        void RefreshCompactMode()
        {
            bool mediaMode = cfg.ShowMedia && curMedia != null && curMedia.Playing;
            cNormal.Visibility = mediaMode ? Visibility.Collapsed : Visibility.Visible;
            cMedia.Visibility = mediaMode ? Visibility.Visible : Visibility.Collapsed;
            if (state == IslandState.Compact && Math.Abs(CompactWidthNow() - lastCompactW) > 0.5) SetState(IslandState.Compact);
        }

        static string Fmt(TimeSpan t) { return t.TotalHours >= 1 ? t.ToString(@"h\:mm\:ss") : t.ToString(@"m\:ss"); }

        void UpdateProgress()
        {
            var m = curMedia;
            if (m == null) { eMProgress.Visibility = Visibility.Collapsed; return; }
            if (m.Duration.TotalSeconds < 1) { eMProgress.Visibility = Visibility.Hidden; return; }
            eMProgress.Visibility = Visibility.Visible;
            var pos = CurrentPos(m);
            eMFill.Width = eMTrack.ActualWidth * pos.TotalSeconds / m.Duration.TotalSeconds;
            eMPos.Text = Fmt(pos); eMDur.Text = Fmt(m.Duration);
        }

        // ---------- dữ liệu hệ thống ----------
        void UpdateClock()
        {
            var now = DateTime.Now;
            eTime.Inlines.Clear();
            if (cfg.Clock12h)
            {
                eTime.Inlines.Add(new System.Windows.Documents.Run(now.ToString("h:mm")));
                eTime.Inlines.Add(new System.Windows.Documents.Run(now.Hour < 12 ? " SA" : " CH") { FontSize = 16 });
            }
            else eTime.Inlines.Add(new System.Windows.Documents.Run(now.ToString("HH:mm")));
            string d = now.ToString("dddd, d 'tháng' M", Vi);
            eDate.Text = d.Length > 0 ? char.ToUpper(d[0]) + d.Substring(1) : d;
            {
                string f = cfg.Clock12h ? (cfg.ShowSeconds ? "h:mm:ss" : "h:mm") : (cfg.ShowSeconds ? "HH:mm:ss" : "HH:mm");
                cLeft.Text = now.ToString(f);
            }
        }

        void UpdateBattery(bool notify)
        {
            var ps = WF.SystemInformation.PowerStatus;
            bool noBattery = (ps.BatteryChargeStatus & WF.BatteryChargeStatus.NoSystemBattery) != 0;
            int pct = (int)Math.Round(ps.BatteryLifePercent * 100);
            bool plugged = ps.PowerLineStatus == WF.PowerLineStatus.Online;
            if (noBattery)
            {
                cPct.Visibility = Visibility.Collapsed; cBatt.Visibility = Visibility.Collapsed;
                return;
            }
            cPct.Visibility = cfg.ShowPercent ? Visibility.Visible : Visibility.Collapsed;
            cPct.Text = pct + "%"; cBatt.Update(pct / 100.0, plugged);

            if (notify && cfg.NotifyPower)
            {
                if (lastLine != WF.PowerLineStatus.Unknown && ps.PowerLineStatus != lastLine)
                {
                    if (plugged) ShowActivity("", Theme.Green, "Đang sạc", "Đã cắm nguồn", pct + "%", 2800);
                    else ShowActivity("", Theme.Gray, "Đã rút sạc", "Chuyển sang dùng pin", pct + "%", 2800);
                }
                if (!plugged && lastPct > 20 && pct <= 20)
                    ShowActivity("", Theme.Red, "Pin yếu", "Hãy cắm sạc", pct + "%", 4000);
                if (plugged && lastPct >= 0 && lastPct < 100 && pct >= 100)
                    ShowActivity("", Theme.Green, "Đã sạc đầy", "Có thể rút sạc", "100%", 3000);
            }
            if (notify) { lastLine = ps.PowerLineStatus; lastPct = pct; }
        }

        void SlowUpdate()
        {
            UpdateClock();
            UpdateBattery(true);

            // Ẩn khi có app toàn màn hình (xem phim, game, trình chiếu)
            int qs;
            bool full = cfg.HideFullscreen && Native.SHQueryUserNotificationState(out qs) == 0 && (qs == 2 || qs == 3 || qs == 4);
            if (full != hiddenByFullscreen) { hiddenByFullscreen = full; UpdateVisibility(); }

            // Giữ đảo trong màn hình nếu taskbar / độ phân giải thay đổi
            if (!dragging && !moving && !mouseDownOnIsland) ApplyPosition();

            if (IsVisible && !dragging) Native.RaiseTopmost(this);
        }

        static bool CapsOn() { return (Native.GetKeyState(0x14) & 1) != 0; }

        void FastUpdate()
        {
            bool caps = CapsOn();
            if (caps != lastCaps)
            {
                lastCaps = caps;
                if (cfg.NotifyCaps)
                    ShowActivity("⇪", caps ? Theme.Blue : Theme.Gray, caps ? "Caps Lock: Bật" : "Caps Lock: Tắt",
                        caps ? "Đang gõ chữ IN HOA" : "Gõ chữ thường", caps ? "ON" : "OFF", 1600);
            }
            if (cfg.ShowSeconds) UpdateClock();
            if (state == IslandState.Expanded) UpdateProgress();
            if (lyricsOn) UpdateLyrics();
        }

        void UpdateVisibility()
        {
            bool hide = hiddenByUser || hiddenByFullscreen;
            island.Visibility = hide ? Visibility.Hidden : Visibility.Visible;
            if (!hide) SetState(state);
        }

        // ---------- phím tắt Ctrl+Alt+I: ẩn/hiện ----------
        const int HotkeyId = 0x4449;

        IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == Native.WM_HOTKEY && wParam.ToInt32() == HotkeyId) { Log("hotkey"); ToggleHidden(); handled = true; }
            return IntPtr.Zero;
        }

        void ToggleHidden()
        {
            hiddenByUser = !hiddenByUser;
            if (toggleItem != null) toggleItem.Text = hiddenByUser ? "Hiện đảo (Ctrl+Alt+I)" : "Ẩn đảo (Ctrl+Alt+I)";
            if (hiddenByUser) { pinned = false; hovering = false; state = activityActive ? IslandState.Activity : IslandState.Compact; }
            UpdateVisibility();
        }

        // ---------- cửa sổ tùy chỉnh ----------
        public void OpenSettings()
        {
            if (settingsWin == null)
            {
                settingsWin = new SettingsWindow(this, cfg);
                settingsWin.Closed += delegate { settingsWin = null; };
                settingsWin.Show();
            }
            settingsWin.Activate();
        }

        // ---------- khay hệ thống ----------
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string RunName = "DynamicIslandLaptop";

        void SetupTray()
        {
            tray = new WF.NotifyIcon { Text = "Dynamic Island", Icon = MakeTrayIcon(), Visible = true };
            var menu = new WF.ContextMenuStrip();
            var settings = new WF.ToolStripMenuItem("Tùy chỉnh…");
            settings.Font = new SD.Font(settings.Font, SD.FontStyle.Bold);
            settings.Click += delegate { OpenSettings(); };
            toggleItem = new WF.ToolStripMenuItem("Ẩn đảo (Ctrl+Alt+I)");
            toggleItem.Click += delegate { ToggleHidden(); };
            var reset = new WF.ToolStripMenuItem("Về giữa mép trên");
            reset.Click += delegate { ResetPosition(); };
            var startup = new WF.ToolStripMenuItem("Khởi động cùng Windows");
            startup.Click += delegate { SetStartup(!IsStartupEnabled()); };
            menu.Opening += delegate { startup.Checked = IsStartupEnabled(); };
            if (IsStartupEnabled()) SetStartup(true); // cập nhật đường dẫn nếu thư mục app bị chuyển chỗ
            var exit = new WF.ToolStripMenuItem("Tắt Dynamic Island");
            exit.Click += delegate { Quit(); };
            menu.Items.Add(settings); menu.Items.Add(toggleItem); menu.Items.Add(reset); menu.Items.Add(startup);
            menu.Items.Add(new WF.ToolStripSeparator()); menu.Items.Add(exit);
            tray.ContextMenuStrip = menu;
            tray.DoubleClick += delegate { OpenSettings(); };
        }

        static SD.Icon MakeTrayIcon()
        {
            using (var bmp = new SD.Bitmap(32, 32))
            using (var g = SD.Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SD.Drawing2D.SmoothingMode.AntiAlias;
                using (var path = new SD.Drawing2D.GraphicsPath())
                {
                    path.AddArc(1, 9, 14, 14, 90, 180); path.AddArc(17, 9, 14, 14, 270, 180); path.CloseFigure();
                    g.FillPath(SD.Brushes.Black, path);
                    using (var pen = new SD.Pen(SD.Color.FromArgb(200, 255, 255, 255), 1.5f)) g.DrawPath(pen, path);
                }
                g.FillEllipse(new SD.SolidBrush(SD.Color.FromArgb(48, 209, 88)), 21, 13, 6, 6);
                IntPtr h = bmp.GetHicon();
                var icon = (SD.Icon)SD.Icon.FromHandle(h).Clone();
                Native.DestroyIcon(h);
                return icon;
            }
        }

        public static bool IsStartupEnabled()
        {
            using (var k = Registry.CurrentUser.OpenSubKey(RunKey)) return k != null && k.GetValue(RunName) != null;
        }
        public static void SetStartup(bool on)
        {
            using (var k = Registry.CurrentUser.OpenSubKey(RunKey, true))
            {
                if (k == null) return;
                string cmd = Program.LaunchCommand;
                if (string.IsNullOrEmpty(cmd)) cmd = "\"" + Assembly.GetExecutingAssembly().Location + "\"";
                if (on) k.SetValue(RunName, cmd);
                else k.DeleteValue(RunName, false);
            }
        }

        public static void Log(string s)
        {
            var p = Environment.GetEnvironmentVariable("DI_LOG");
            if (string.IsNullOrEmpty(p)) return;
            try { File.AppendAllText(p, DateTime.Now.ToString("HH:mm:ss.fff ") + s + Environment.NewLine); } catch { }
        }

        // Dùng để kiểm thử: --state expanded|expanded-media|expanded-nomedia|compact-media|activity|settings|focus|font
        // (expanded-media / compact-media giả lập một bài thật đang phát trên Spotify để thử lời bài hát)
        void ApplyDebugArgs(string[] args)
        {
            for (int i = 0; i + 1 < args.Length; i++)
            {
                // --lyric-style italic|story: thử kiểu lời mà không lưu vào cài đặt
                if (args[i] == "--lyric-style") { cfg.LyricStyle = args[i + 1] == "story" ? 1 : 0; ApplyLyricStyle(); continue; }
                if (args[i] != "--state") continue;
                string v = args[i + 1];
                if (v == "expanded") { pinned = true; SetState(IslandState.Expanded); }
                if (v == "expanded-nomedia" || v == "expanded-media" || v == "compact-media")
                {
                    // Bỏ qua bài đang phát thật, dùng dữ liệu giả để chụp ảnh bố cục
                    debugMedia = true;
                    MediaInfo fake = null;
                    if (v != "expanded-nomedia")
                        fake = new MediaInfo
                        {
                            Title = "Shape of You", Artist = "Ed Sheeran", App = "Spotify.exe", Key = "debug",
                            Playing = true, Position = TimeSpan.FromSeconds(75), Duration = TimeSpan.FromSeconds(233), PositionAt = DateTime.UtcNow
                        };
                    OnMedia(fake);
                    if (v != "compact-media") { pinned = true; SetState(IslandState.Expanded); }
                }
                if (v == "activity") ShowActivity("", Theme.Green, "Đang sạc", "Đã cắm nguồn", lastPct + "%", 600000);
                if (v == "settings") OpenSettings();
                if (v == "font") new FontPicker(this, cfg).Show();
                if (v == "focus") new FocusPicker(cfg.ImagePath, cfg.FocusX, cfg.FocusY).Show();
            }
        }
    }

    // ================== Cửa sổ chọn vị trí mắt cho "Ảnh của bạn" ==================
    // Người dùng bấm vào giữa hai mắt nhân vật; xem trước ngay đảo thu gọn + mở rộng.
    class FocusPicker : Window
    {
        public double FX, FY;
        readonly string path;
        Image pic; Canvas overlay; Border marker; Border compactBox, expandedBox;

        public FocusPicker(string path, double fx, double fy)
        {
            this.path = path;
            FX = double.IsNaN(fx) ? 0.5 : fx; FY = double.IsNaN(fy) ? 0.4 : fy;
            Title = "Chọn vị trí mắt nhân vật";
            WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize; SizeToContent = SizeToContent.WidthAndHeight;
            WindowStartupLocation = WindowStartupLocation.CenterOwner; Topmost = true; ShowInTaskbar = false;
            FontFamily = Theme.Ui;
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal);
            KeyDown += delegate(object s, KeyEventArgs e) { if (e.Key == Key.Escape) Close(); if (e.Key == Key.Enter) DialogResult = true; };
            Content = Build();
        }

        UIElement Build()
        {
            var root = new Border
            {
                Background = Theme.Hex("#1C1C1E"), CornerRadius = new CornerRadius(18), BorderBrush = Theme.Hex("#3A3A3C"),
                BorderThickness = new Thickness(1), Padding = new Thickness(22, 16, 22, 18), Margin = new Thickness(20),
                Effect = new DropShadowEffect { BlurRadius = 28, ShadowDepth = 6, Direction = 270, Opacity = 0.55 }
            };
            var stack = new StackPanel();
            var head = new StackPanel { Background = Brushes.Transparent };
            head.Children.Add(UiKit.Text("Chọn vị trí mắt nhân vật", 18, Brushes.White, FontWeights.SemiBold));
            head.Children.Add(UiKit.Text("Bấm vào giữa hai mắt. Đảo sẽ luôn căn vào điểm này, kể cả khi thu gọn.", 12, Theme.Gray, FontWeights.Normal));
            head.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                if (e.ButtonState == MouseButtonState.Pressed) { try { DragMove(); } catch (InvalidOperationException) { } }
            };
            stack.Children.Add(head);

            // Ảnh để bấm chọn
            var img = UiKit.LoadImage(path, 1100);
            pic = new Image { Source = img, Stretch = Stretch.Uniform, MaxWidth = 600, MaxHeight = 340, Cursor = Cursors.Cross };
            overlay = new Canvas { IsHitTestVisible = false };
            marker = new Border
            {
                Width = 30, Height = 30, CornerRadius = new CornerRadius(15), BorderBrush = Brushes.White, BorderThickness = new Thickness(2.5),
                Background = new SolidColorBrush(Color.FromArgb(50, 255, 255, 255)),
                Effect = new DropShadowEffect { BlurRadius = 6, ShadowDepth = 0, Opacity = 0.9 },
                Child = new Shapes.Ellipse { Width = 6, Height = 6, Fill = Theme.Hex("#30D158"), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }
            };
            overlay.Children.Add(marker);
            var picHost = new Grid { Margin = new Thickness(0, 14, 0, 0), HorizontalAlignment = HorizontalAlignment.Center };
            picHost.Children.Add(new Border { CornerRadius = new CornerRadius(10), ClipToBounds = true, Child = pic });
            picHost.Children.Add(overlay);
            pic.SizeChanged += delegate { PlaceMarker(); };
            pic.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                var p = e.GetPosition(pic);
                if (pic.ActualWidth <= 0 || pic.ActualHeight <= 0) return;
                FX = Math.Max(0, Math.Min(1, p.X / pic.ActualWidth));
                FY = Math.Max(0, Math.Min(1, p.Y / pic.ActualHeight));
                PlaceMarker(); UpdatePreviews();
            };
            stack.Children.Add(picHost);

            // Xem trước
            var lbl = UiKit.Text("XEM TRƯỚC", 11, Theme.Gray, FontWeights.SemiBold);
            lbl.Margin = new Thickness(2, 16, 0, 8);
            stack.Children.Add(lbl);
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            compactBox = new Border { Width = 270, Height = 34, VerticalAlignment = VerticalAlignment.Top, Clip = new RectangleGeometry(new Rect(0, 0, 270, 34), 17, 17) };
            expandedBox = new Border { Width = 230, Height = 107, Margin = new Thickness(18, 0, 0, 0), Clip = new RectangleGeometry(new Rect(0, 0, 230, 107), 22, 22) };
            var compactCol = new StackPanel();
            compactCol.Children.Add(compactBox);
            var cl = UiKit.Text("Thu gọn", 11, Theme.Gray, FontWeights.Normal); cl.Margin = new Thickness(2, 6, 0, 0);
            compactCol.Children.Add(cl);
            var expandedCol = new StackPanel();
            expandedCol.Children.Add(expandedBox);
            var el = UiKit.Text("Mở rộng", 11, Theme.Gray, FontWeights.Normal); el.Margin = new Thickness(20, 6, 0, 0);
            expandedCol.Children.Add(el);
            row.Children.Add(compactCol); row.Children.Add(expandedCol);
            stack.Children.Add(row);
            UpdatePreviews();

            // Nút
            var btns = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 16, 0, 0) };
            btns.Children.Add(SettingsWindow.PillButton("Giữa ảnh", false, delegate { FX = 0.5; FY = 0.4; PlaceMarker(); UpdatePreviews(); }));
            btns.Children.Add(SettingsWindow.PillButton("Hủy", false, delegate { Close(); }));
            btns.Children.Add(SettingsWindow.PillButton("Xong", true, delegate { DialogResult = true; }));
            stack.Children.Add(btns);
            root.Child = stack;
            return root;
        }

        void PlaceMarker()
        {
            Canvas.SetLeft(marker, pic.ActualWidth * FX - 15 + (overlay.ActualWidth - pic.ActualWidth) / 2);
            Canvas.SetTop(marker, pic.ActualHeight * FY - 15);
        }

        static FrameworkElement WithText(FrameworkElement photo, bool compact)
        {
            var g = new Grid();
            g.Children.Add(photo);
            g.Children.Add(new Border { Background = new SolidColorBrush(Color.FromArgb(70, 0, 0, 0)) });
            var t = UiKit.Text(DateTime.Now.ToString("HH:mm"), compact ? 13 : 24, Brushes.White, compact ? FontWeights.SemiBold : FontWeights.Normal);
            t.HorizontalAlignment = HorizontalAlignment.Left;
            t.VerticalAlignment = compact ? VerticalAlignment.Center : VerticalAlignment.Top;
            t.Margin = compact ? new Thickness(16, 0, 0, 0) : new Thickness(14, 8, 0, 0);
            g.Children.Add(t);
            return g;
        }

        void UpdatePreviews()
        {
            compactBox.Child = WithText(MoreScenes.UserPhoto(path, FX, FY, 900, false), true);
            expandedBox.Child = WithText(MoreScenes.UserPhoto(path, FX, FY, 900, false), false);
        }
    }

    // ================== Cửa sổ chọn font chữ cho đảo ==================
    // Bấm một font là đảo đổi ngay; có ô tìm và nút thêm font từ file.
    class FontPicker : Window
    {
        readonly IslandWindow owner; readonly Settings cfg;
        List<FontItem> all; TextBox search; ListBox list; TextBlock note; bool loading;

        public FontPicker(IslandWindow owner, Settings cfg)
        {
            this.owner = owner; this.cfg = cfg;
            Title = "Chọn font chữ";
            WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize; SizeToContent = SizeToContent.WidthAndHeight;
            WindowStartupLocation = WindowStartupLocation.CenterOwner; Topmost = true; ShowInTaskbar = false;
            FontFamily = Theme.Ui;
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal);
            KeyDown += delegate(object s, KeyEventArgs e) { if (e.Key == Key.Escape) Close(); };
            all = UserFonts.All();
            Content = Build();
            Fill();
            Loaded += delegate { search.Focus(); if (list.SelectedItem != null) list.ScrollIntoView(list.SelectedItem); };
        }

        UIElement Build()
        {
            var root = new Border
            {
                Background = Theme.Hex("#1C1C1E"), CornerRadius = new CornerRadius(18), BorderBrush = Theme.Hex("#3A3A3C"),
                BorderThickness = new Thickness(1), Padding = new Thickness(22, 16, 22, 18), Margin = new Thickness(20),
                Effect = new DropShadowEffect { BlurRadius = 28, ShadowDepth = 6, Direction = 270, Opacity = 0.55 }
            };
            var stack = new StackPanel { Width = 470 };
            var head = new StackPanel { Background = Brushes.Transparent };
            head.Children.Add(UiKit.Text("Chọn font chữ", 18, Brushes.White, FontWeights.SemiBold));
            head.Children.Add(UiKit.Text("Bấm vào một font, chữ trên đảo đổi ngay", 12, Theme.Gray, FontWeights.Normal));
            head.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                if (e.ButtonState == MouseButtonState.Pressed) { try { DragMove(); } catch (InvalidOperationException) { } }
            };
            stack.Children.Add(head);

            // Ô tìm font
            search = new TextBox
            {
                Background = Brushes.Transparent, BorderThickness = new Thickness(0), Foreground = Brushes.White,
                CaretBrush = Brushes.White, FontSize = 13.5, VerticalContentAlignment = VerticalAlignment.Center
            };
            var hint = UiKit.Text("Tìm font…", 13.5, Theme.Gray, FontWeights.Normal);
            hint.IsHitTestVisible = false; hint.Margin = new Thickness(3, 0, 0, 0);
            search.TextChanged += delegate { hint.Visibility = search.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed; Fill(); };
            var box = new Grid(); box.Children.Add(search); box.Children.Add(hint);
            stack.Children.Add(new Border
            {
                Background = Theme.Hex("#2C2C2E"), CornerRadius = new CornerRadius(8), Padding = new Thickness(8, 6, 8, 6),
                Margin = new Thickness(0, 14, 0, 8), Child = box
            });

            // Danh sách: tên font (chữ mặc định, luôn đọc được) + chữ mẫu bằng chính font đó
            list = new ListBox
            {
                Height = 340, Background = Theme.Hex("#2C2C2E"), BorderThickness = new Thickness(0), Padding = new Thickness(4),
                ItemTemplate = ItemTemplateOf(), ItemContainerStyle = ItemStyle(), HorizontalContentAlignment = HorizontalAlignment.Stretch
            };
            ScrollViewer.SetHorizontalScrollBarVisibility(list, ScrollBarVisibility.Disabled);
            list.SelectionChanged += delegate
            {
                var it = list.SelectedItem as FontItem;
                if (loading || it == null) return;
                cfg.FontName = it.Family; cfg.FontDir = it.Dir; cfg.Save();
                owner.ApplyFont();
                UpdateNote(it);
            };
            stack.Children.Add(list);

            note = UiKit.Text("", 12, Theme.Orange, FontWeights.Normal);
            note.Margin = new Thickness(2, 8, 0, 0); note.MinHeight = 18;
            stack.Children.Add(note);

            var btns = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 8, 0, 0) };
            btns.Children.Add(SettingsWindow.PillButton("Thêm từ file…", false, delegate { ImportFiles(); }));
            btns.Children.Add(SettingsWindow.PillButton("Mặc định", false, delegate { search.Text = ""; list.SelectedItem = all[0]; list.ScrollIntoView(all[0]); }));
            btns.Children.Add(SettingsWindow.PillButton("Xong", true, delegate { Close(); }));
            stack.Children.Add(btns);
            root.Child = stack;
            return root;
        }

        static DataTemplate ItemTemplateOf()
        {
            var name = new FrameworkElementFactory(typeof(TextBlock));
            name.SetBinding(TextBlock.TextProperty, new Binding("Name"));
            name.SetValue(FrameworkElement.WidthProperty, 210.0);
            name.SetValue(TextBlock.FontSizeProperty, 13.0);
            name.SetValue(TextBlock.ForegroundProperty, Brushes.White);
            name.SetValue(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis);
            name.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            var sample = new FrameworkElementFactory(typeof(TextBlock));
            sample.SetValue(TextBlock.TextProperty, "12:34  Tiếng Việt");
            sample.SetBinding(TextBlock.FontFamilyProperty, new Binding("Face"));
            sample.SetValue(TextBlock.FontSizeProperty, 16.0);
            sample.SetValue(TextBlock.ForegroundProperty, Brushes.White);
            sample.SetValue(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis);
            sample.SetValue(FrameworkElement.MarginProperty, new Thickness(12, 0, 0, 0));
            sample.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            var row = new FrameworkElementFactory(typeof(DockPanel));
            row.SetValue(FrameworkElement.HeightProperty, 30.0);
            row.AppendChild(name); row.AppendChild(sample);
            return new DataTemplate { VisualTree = row };
        }

        // Dòng đang chọn tô xám kiểu app, thay cho màu xanh nhạt mặc định của Windows
        static Style ItemStyle()
        {
            var bd = new FrameworkElementFactory(typeof(Border), "bd");
            bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(6));
            bd.SetValue(Border.PaddingProperty, new Thickness(8, 0, 8, 0));
            bd.SetValue(Border.BackgroundProperty, Brushes.Transparent);
            bd.AppendChild(new FrameworkElementFactory(typeof(ContentPresenter)));
            var tpl = new ControlTemplate(typeof(ListBoxItem)) { VisualTree = bd };
            var hover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            hover.Setters.Add(new Setter(Border.BackgroundProperty, Theme.Hex("#3A3A3C"), "bd"));
            var sel = new Trigger { Property = ListBoxItem.IsSelectedProperty, Value = true };
            sel.Setters.Add(new Setter(Border.BackgroundProperty, Theme.Hex("#636366"), "bd"));
            tpl.Triggers.Add(hover); tpl.Triggers.Add(sel);
            var st = new Style(typeof(ListBoxItem));
            st.Setters.Add(new Setter(Control.TemplateProperty, tpl));
            st.Setters.Add(new Setter(FrameworkElement.CursorProperty, Cursors.Hand));
            return st;
        }

        // Lọc theo ô tìm và đánh dấu font đang dùng (không tính là người dùng vừa chọn)
        void Fill()
        {
            string q = search.Text.Trim();
            var shown = new List<FontItem>(); FontItem cur = null;
            foreach (var it in all)
            {
                if (q.Length > 0 && it.Name.IndexOf(q, StringComparison.CurrentCultureIgnoreCase) < 0) continue;
                shown.Add(it);
                if (it.Family == cfg.FontName && it.Dir == cfg.FontDir) cur = it;
            }
            loading = true;
            list.ItemsSource = shown; list.SelectedItem = cur;
            loading = false;
            if (cur != null) UpdateNote(cur);
        }

        void UpdateNote(FontItem it)
        {
            note.Text = UserFonts.HasVietnamese(it.Face) ? "" : "Font này thiếu dấu tiếng Việt: các chữ thiếu sẽ hiện bằng font khác.";
        }

        void ImportFiles()
        {
            var dlg = new OpenFileDialog
            {
                Title = "Chọn file font (chọn nhiều file nếu font có bản đậm riêng)",
                Filter = "Font|*.ttf;*.otf;*.ttc", Multiselect = true
            };
            if (dlg.ShowDialog(this) != true) return;
            List<FontItem> added;
            try { added = UserFonts.Import(dlg.FileNames); }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Không thêm được font: " + ex.Message, "Dynamic Island");
                return;
            }
            if (added.Count == 0)
            {
                MessageBox.Show(this, "Không đọc được file font này. Hãy thử một file TTF hoặc OTF khác.", "Dynamic Island");
                return;
            }
            // Bản cũ cùng tên được thay bằng bản vừa thêm
            all.RemoveAll(delegate(FontItem o) { return o.Dir.Length > 0 && added.Exists(delegate(FontItem n) { return string.Equals(n.Family, o.Family, StringComparison.OrdinalIgnoreCase); }); });
            all.InsertRange(1, added);
            search.Text = ""; Fill();
            list.SelectedItem = added[0]; list.ScrollIntoView(added[0]);
        }
    }

    // ================== Cửa sổ Tùy chỉnh ==================
    class SettingsWindow : Window
    {
        readonly IslandWindow owner; readonly Settings cfg;
        static readonly Brush BgB = Theme.Hex("#1C1C1E"), CardB = Theme.Hex("#2C2C2E"), LineB = Theme.Hex("#3A3A3C");
        static readonly Brush OffB = Theme.Hex("#48484A"), SegSel = Theme.Hex("#636366");
        static readonly int[] OpacityValues = { 60, 75, 90, 100 };

        public SettingsWindow(IslandWindow owner, Settings cfg)
        {
            this.owner = owner; this.cfg = cfg;
            Title = "Tùy chỉnh Dynamic Island";
            WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize; SizeToContent = SizeToContent.WidthAndHeight;
            WindowStartupLocation = WindowStartupLocation.CenterScreen; Topmost = true;
            FontFamily = Theme.Ui;
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal);
            KeyDown += delegate(object s, KeyEventArgs e) { if (e.Key == Key.Escape) Close(); };
            Content = Build();
        }

        public void Refresh() { Content = Build(); }

        void Changed() { cfg.Save(); owner.ApplySettings(true); Content = Build(); }

        // Mở cửa sổ chọn vị trí mắt; trả về true nếu người dùng bấm Xong
        bool PickFocus()
        {
            if (UiKit.LoadImage(cfg.ImagePath, 64) == null) return false;
            var dlg = new FocusPicker(cfg.ImagePath, cfg.FocusX, cfg.FocusY) { Owner = this };
            if (dlg.ShowDialog() != true) return false;
            cfg.FocusX = dlg.FX; cfg.FocusY = dlg.FY;
            return true;
        }

        bool PickImage()
        {
            var dlg = new OpenFileDialog
            {
                Title = "Chọn ảnh nền cho Dynamic Island",
                Filter = "Ảnh|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.webp;*.tif;*.tiff|Tất cả tệp|*.*"
            };
            if (dlg.ShowDialog(this) != true) return false;
            if (UiKit.LoadImage(dlg.FileName, 64) == null)
            {
                MessageBox.Show(this, "Không đọc được ảnh này. Hãy thử một ảnh PNG hoặc JPG khác.", "Dynamic Island");
                return false;
            }
            try
            {
                // Chép ảnh vào %APPDATA%\DynamicIslandLaptop để không phụ thuộc vào file gốc
                string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "DynamicIslandLaptop");
                Directory.CreateDirectory(dir);
                string dest = Path.Combine(dir, "background-" + DateTime.Now.Ticks + Path.GetExtension(dlg.FileName).ToLowerInvariant());
                File.Copy(dlg.FileName, dest, true);
                foreach (var f in Directory.GetFiles(dir, "background-*"))
                    if (!string.Equals(f, dest, StringComparison.OrdinalIgnoreCase)) { try { File.Delete(f); } catch { } }
                cfg.ImagePath = dest;
                cfg.FocusX = double.NaN; cfg.FocusY = double.NaN;
                PickFocus(); // hỏi luôn vị trí mắt của ảnh mới
                return true;
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Không lưu được ảnh: " + ex.Message, "Dynamic Island");
                return false;
            }
        }

        UIElement Build()
        {
            var root = new Border
            {
                Background = BgB, CornerRadius = new CornerRadius(18), BorderBrush = LineB, BorderThickness = new Thickness(1),
                Padding = new Thickness(22, 16, 22, 18), Margin = new Thickness(20),
                Effect = new DropShadowEffect { BlurRadius = 28, ShadowDepth = 6, Direction = 270, Opacity = 0.55 }
            };
            var stack = new StackPanel();

            // Tiêu đề (kéo để di chuyển cửa sổ)
            var header = new Grid { Background = Brushes.Transparent, Margin = new Thickness(0, 0, 0, 4) };
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var titles = new StackPanel { Orientation = Orientation.Horizontal };
            var logo = new Border
            {
                Width = 36, Height = 15, CornerRadius = new CornerRadius(7.5), Background = Brushes.Black,
                BorderBrush = Theme.Hex("#5A5A5E"), BorderThickness = new Thickness(1), Margin = new Thickness(0, 0, 12, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            var tstack = new StackPanel();
            tstack.Children.Add(UiKit.Text("Tùy chỉnh Dynamic Island", 18, Brushes.White, FontWeights.SemiBold));
            tstack.Children.Add(UiKit.Text("Mọi thay đổi được áp dụng ngay", 12, Theme.Gray, FontWeights.Normal));
            titles.Children.Add(logo); titles.Children.Add(tstack);
            var close = IconButton("", delegate { Close(); });
            Grid.SetColumn(close, 1);
            header.Children.Add(titles); header.Children.Add(close);
            header.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                if (e.ButtonState == MouseButtonState.Pressed) { try { DragMove(); } catch (InvalidOperationException) { } }
            };
            stack.Children.Add(header);

            var cols = new Grid();
            cols.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(310) });
            cols.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(18) });
            cols.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(300) });
            var left = new StackPanel(); var right = new StackPanel();
            Grid.SetColumn(right, 2);

            // --- Chủ đề ---
            left.Children.Add(Section("CHỦ ĐỀ"));
            var lookRows = new List<FrameworkElement>();
            lookRows.Add(ThemeGallery());
            if (cfg.ThemeId == 0)
                lookRows.Add(Row("Màu nền", null, Swatches(Settings.BgColors, Settings.BgNames, cfg.BgColor, delegate(int i) { cfg.BgColor = i; })));
            if (cfg.ThemeId == 6)
                {
                    var pbtn = new StackPanel { Orientation = Orientation.Horizontal };
                    pbtn.Children.Add(PillButton("Vị trí mắt", false, delegate { if (PickFocus()) Changed(); }));
                    pbtn.Children.Add(PillButton("Đổi ảnh", false, delegate { if (PickImage()) Changed(); }));
                    lookRows.Add(Row("Ảnh nền", "Đảo luôn căn vào mắt nhân vật", pbtn));
                }
            if (cfg.ThemeId != 0)
                lookRows.Add(Row("Làm tối", "Giúp chữ dễ đọc hơn", Segmented(new[] { "0%", "25%", "45%", "65%" }, cfg.Dim, delegate(int i) { cfg.Dim = i; })));
            left.Children.Add(Card(lookRows.ToArray()));

            left.Children.Add(Section("GIAO DIỆN"));
            left.Children.Add(Card(
                Row("Font chữ", cfg.FontName.Length == 0 ? "Mặc định" : cfg.FontName, PillButton("Đổi font", false, delegate
                {
                    new FontPicker(owner, cfg) { Owner = this }.ShowDialog();
                    Refresh();
                })),
                Row("Kích thước", null, Segmented(new[] { "Nhỏ", "Vừa", "Lớn" }, cfg.Size, delegate(int i) { cfg.Size = i; })),
                Row("Màu nhấn", null, Swatches(Settings.AccentColors, Settings.AccentNames, cfg.Accent, delegate(int i) { cfg.Accent = i; })),
                Row("Độ đậm nền", null, Segmented(new[] { "60%", "75%", "90%", "100%" }, Array.IndexOf(OpacityValues, cfg.Opacity), delegate(int i) { cfg.Opacity = OpacityValues[i]; }))
            ));

            left.Children.Add(Section("VỊ TRÍ"));
            left.Children.Add(Card(
                Row("Kéo đảo tới bất kỳ đâu", "Luôn nằm trong màn hình, tự mở về phía còn trống",
                    PillButton("Về giữa", false, delegate { owner.ResetPosition(); }))
            ));

            // --- Hiển thị + hành vi ---
            right.Children.Add(Section("HIỂN THỊ"));
            var showRows = new List<FrameworkElement>
            {
                Row("Hiện bài đang phát", "Nhạc, YouTube, Spotify…", Toggle(cfg.ShowMedia, delegate(bool v) { cfg.ShowMedia = v; })),
                Row("Báo khi đổi bài", null, Toggle(cfg.NotifyTrack, delegate(bool v) { cfg.NotifyTrack = v; })),
                Row("Hiện lời bài hát", "Spotify · lời lấy từ lrclib.net", Toggle(cfg.ShowLyrics, delegate(bool v) { cfg.ShowLyrics = v; }))
            };
            if (cfg.ShowLyrics)
                showRows.Add(Row("Kiểu lời", "Khi đảo mở rộng", Segmented(new[] { "Nghiêng", "Story" }, cfg.LyricStyle, delegate(int i) { cfg.LyricStyle = i; })));
            showRows.Add(Row("Hiện % pin", null, Toggle(cfg.ShowPercent, delegate(bool v) { cfg.ShowPercent = v; })));
            showRows.Add(Row("Đồng hồ 12 giờ", "Ví dụ 7:30 CH", Toggle(cfg.Clock12h, delegate(bool v) { cfg.Clock12h = v; })));
            showRows.Add(Row("Hiện giây", "Trên viên thuốc thu gọn", Toggle(cfg.ShowSeconds, delegate(bool v) { cfg.ShowSeconds = v; })));
            right.Children.Add(Card(showRows.ToArray()));
            right.Children.Add(Section("HÀNH VI"));
            right.Children.Add(Card(
                Row("Rê chuột để mở rộng", "Tắt: chỉ mở khi bấm vào đảo", Toggle(cfg.HoverExpand, delegate(bool v) { cfg.HoverExpand = v; })),
                Row("Ẩn khi toàn màn hình", "Xem phim, chơi game, trình chiếu", Toggle(cfg.HideFullscreen, delegate(bool v) { cfg.HideFullscreen = v; })),
                Row("Thông báo pin & sạc", null, Toggle(cfg.NotifyPower, delegate(bool v) { cfg.NotifyPower = v; })),
                Row("Thông báo Caps Lock", null, Toggle(cfg.NotifyCaps, delegate(bool v) { cfg.NotifyCaps = v; })),
                Row("Khởi động cùng Windows", null, Toggle(IslandWindow.IsStartupEnabled(), delegate(bool v) { IslandWindow.SetStartup(v); }))
            ));
            cols.Children.Add(left); cols.Children.Add(right);
            stack.Children.Add(cols);

            // Chân: mẹo + nút
            var footer = new Grid { Margin = new Thickness(0, 18, 0, 0) };
            footer.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            footer.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var tip = UiKit.Text("Mẹo: giữ chuột và kéo đảo để di chuyển  ·  Ctrl+Alt+I để ẩn/hiện", 12, Theme.Gray, FontWeights.Normal);
            var btns = new StackPanel { Orientation = Orientation.Horizontal };
            btns.Children.Add(PillButton("Mặc định", false, delegate { cfg.ResetLook(); Changed(); }));
            btns.Children.Add(PillButton("Xong", true, delegate { Close(); }));
            Grid.SetColumn(btns, 1);
            footer.Children.Add(tip); footer.Children.Add(btns);
            stack.Children.Add(footer);

            root.Child = stack;
            return root;
        }

        FrameworkElement ThemeGallery()
        {
            var wrap = new WrapPanel { Margin = new Thickness(-3, 10, 0, 6) };
            foreach (int i in ThemeLayer.Order)
            {
                if (!ThemeLayer.Available(i)) continue;
                int idx = i; bool sel = cfg.ThemeId == i;
                var tile = ThemeLayer.Preview(i, cfg);
                var ring = new Border
                {
                    CornerRadius = new CornerRadius(12), BorderThickness = new Thickness(2), Padding = new Thickness(2),
                    BorderBrush = sel ? Brushes.White : Brushes.Transparent, Child = tile, HorizontalAlignment = HorizontalAlignment.Center
                };
                var label = UiKit.Text(ThemeLayer.Names[i], 10.5, sel ? Brushes.White : Theme.Gray, sel ? FontWeights.SemiBold : FontWeights.Normal);
                label.HorizontalAlignment = HorizontalAlignment.Center; label.Margin = new Thickness(0, 3, 0, 0);
                var cell = new StackPanel { Width = 70, Margin = new Thickness(0, 0, 1, 8), Cursor = Cursors.Hand, Background = Brushes.Transparent };
                cell.Children.Add(ring); cell.Children.Add(label);
                cell.MouseLeftButtonUp += delegate
                {
                    if (idx == 6 && (cfg.ThemeId == 6 || UiKit.LoadImage(cfg.ImagePath, 64) == null))
                    {
                        if (!PickImage()) return; // chưa có ảnh (hoặc bấm lại ô Ảnh) -> chọn ảnh
                    }
                    if ((idx == 6 || idx == 8 || idx == 9 || idx == 11 || idx == 12) && cfg.ThemeId != idx && cfg.Dim < 2) cfg.Dim = 2; // ảnh thường sáng: làm tối 45% cho dễ đọc
                    cfg.ThemeId = idx; Changed();
                };
                wrap.Children.Add(cell);
            }
            return wrap;
        }

        static TextBlock Section(string t)
        {
            var tb = UiKit.Text(t, 11, Theme.Gray, FontWeights.SemiBold);
            tb.Margin = new Thickness(4, 14, 0, 6);
            return tb;
        }

        static Border Card(params FrameworkElement[] rows)
        {
            var sp = new StackPanel();
            for (int i = 0; i < rows.Length; i++)
            {
                if (i > 0) sp.Children.Add(new Border { Height = 1, Background = LineB });
                sp.Children.Add(rows[i]);
            }
            return new Border { Background = CardB, CornerRadius = new CornerRadius(12), Padding = new Thickness(14, 2, 14, 2), Child = sp };
        }

        static Grid Row(string label, string sub, FrameworkElement control)
        {
            var g = new Grid { Margin = new Thickness(0, 8, 0, 8), MinHeight = 28 };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var ls = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0) };
            ls.Children.Add(UiKit.Text(label, 13.5, Brushes.White, FontWeights.Normal));
            if (sub != null)
            {
                var st = UiKit.Text(sub, 11.5, Theme.Gray, FontWeights.Normal);
                st.TextWrapping = TextWrapping.Wrap;
                ls.Children.Add(st);
            }
            control.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(control, 1);
            g.Children.Add(ls); g.Children.Add(control);
            return g;
        }

        FrameworkElement Segmented(string[] names, int sel, Action<int> set)
        {
            var sp = new StackPanel { Orientation = Orientation.Horizontal };
            for (int i = 0; i < names.Length; i++)
            {
                int idx = i;
                var item = new Border
                {
                    CornerRadius = new CornerRadius(6), Padding = new Thickness(9, 3, 9, 4), Cursor = Cursors.Hand,
                    Background = i == sel ? SegSel : Brushes.Transparent,
                    Child = UiKit.Text(names[i], 12, i == sel ? Brushes.White : Theme.Gray, i == sel ? FontWeights.SemiBold : FontWeights.Normal)
                };
                item.MouseLeftButtonUp += delegate { set(idx); Changed(); };
                sp.Children.Add(item);
            }
            return new Border { Background = BgB, CornerRadius = new CornerRadius(8), Padding = new Thickness(2), Child = sp };
        }

        FrameworkElement Swatches(string[] colors, string[] names, int sel, Action<int> set)
        {
            var sp = new StackPanel { Orientation = Orientation.Horizontal };
            for (int i = 0; i < colors.Length; i++)
            {
                int idx = i;
                var dot = new Border
                {
                    Width = 20, Height = 20, CornerRadius = new CornerRadius(10), Background = Theme.Hex(colors[i]),
                    BorderBrush = new SolidColorBrush(Color.FromArgb(90, 255, 255, 255)), BorderThickness = new Thickness(1)
                };
                var ring = new Border
                {
                    Width = 28, Height = 28, CornerRadius = new CornerRadius(14), BorderThickness = new Thickness(2),
                    BorderBrush = i == sel ? Brushes.White : Brushes.Transparent, Background = Brushes.Transparent,
                    Child = dot, Margin = new Thickness(2, 0, 0, 0), Cursor = Cursors.Hand, ToolTip = names[i]
                };
                ring.MouseLeftButtonUp += delegate { set(idx); Changed(); };
                sp.Children.Add(ring);
            }
            return sp;
        }

        FrameworkElement Toggle(bool on, Action<bool> set)
        {
            var knob = new Shapes.Ellipse
            {
                Width = 18, Height = 18, Fill = Brushes.White, Margin = new Thickness(2),
                HorizontalAlignment = on ? HorizontalAlignment.Right : HorizontalAlignment.Left
            };
            var t = new Border { Width = 40, Height = 22, CornerRadius = new CornerRadius(11), Background = on ? Theme.Green : OffB, Child = knob, Cursor = Cursors.Hand };
            t.MouseLeftButtonUp += delegate { set(!on); Changed(); };
            return t;
        }

        public static Border IconButton(string glyph, Action click)
        {
            var b = new Border
            {
                Width = 30, Height = 30, CornerRadius = new CornerRadius(15), Background = Brushes.Transparent,
                Cursor = Cursors.Hand, Child = UiKit.Glyph(glyph, 12, Theme.Gray), VerticalAlignment = VerticalAlignment.Top
            };
            b.MouseEnter += delegate { b.Background = LineB; };
            b.MouseLeave += delegate { b.Background = Brushes.Transparent; };
            b.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; };
            b.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; click(); };
            return b;
        }

        public static Border PillButton(string text, bool primary, Action click)
        {
            var normal = primary ? Theme.Blue : LineB;
            var b = new Border
            {
                CornerRadius = new CornerRadius(8), Padding = new Thickness(14, 6, 14, 7), Margin = new Thickness(8, 0, 0, 0),
                Background = normal, Cursor = Cursors.Hand,
                Child = UiKit.Text(text, 12.5, Brushes.White, FontWeights.SemiBold)
            };
            b.MouseEnter += delegate { b.Opacity = 0.85; };
            b.MouseLeave += delegate { b.Opacity = 1; };
            b.MouseLeftButtonUp += delegate { click(); };
            return b;
        }
    }

    public static class Program
    {
        // Lệnh dùng để mở lại app (cho mục "Khởi động cùng Windows"); trình khởi chạy PowerShell gán giá trị này
        public static string LaunchCommand;
        // Thư mục chứa app (để tìm thư mục fonts); trình khởi chạy gán giá trị này
        public static string AppDir;

        [STAThread]
        public static void Main(string[] args)
        {
            bool created;
            var mutex = new Mutex(true, "DynamicIslandLaptop_SingleInstance", out created);
            bool debug = args.Length > 0;
            if (!created && !debug) return;
            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            var w = new IslandWindow(args);
            w.Show();
            app.Run();
            GC.KeepAlive(mutex);
        }
    }
}
