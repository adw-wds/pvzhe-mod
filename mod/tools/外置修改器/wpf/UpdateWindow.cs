using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace PvzheRemote
{
    /// <summary>更新窗口：检查 GitHub Release → 下载「一键注入器」到修改器同目录并启动。
    /// 不再单独做更新器软件；MSIX 装的就是这个外置修改器。</summary>
    public sealed class UpdateWindow : Window
    {
        const string ApiLatest = "https://api.github.com/repos/adw-wds/pvzhe-mod/releases/latest";
        const string ApiList = "https://api.github.com/repos/adw-wds/pvzhe-mod/releases?per_page=20";

        static readonly HttpClient Http = CreateHttp();
        static HttpClient CreateHttp()
        {
            var h = new HttpClient { Timeout = TimeSpan.FromMinutes(30) };
            h.DefaultRequestHeaders.UserAgent.ParseAdd("PvzheRemote/26.11.12");
            h.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
            return h;
        }

        sealed class Asset { public string Name = ""; public string Url = ""; public long Size; }

        readonly List<Asset> _assets = new();
        string _latest = "";
        string _tag = "";

        readonly TextBlock _localText;
        readonly TextBlock _latestText;
        readonly TextBox _notes;
        readonly TextBlock _status;
        readonly Button _checkBtn;
        readonly Button _getBtn;

        public UpdateWindow()
        {
            Title = "检查更新";
            Width = 720;
            Height = 560;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            Background = new SolidColorBrush(Color.FromRgb(0xF3, 0xF4, 0xF7));
            FontFamily = new FontFamily("Microsoft YaHei UI");

            var root = new Grid { Margin = new Thickness(18) };
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var top = new StackPanel { Orientation = Orientation.Horizontal };
            top.Children.Add(new TextBlock
            {
                Text = "更新（下载最新一键注入器）",
                FontSize = 17,
                FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(Color.FromRgb(0x2B, 0x31, 0x38)),
                VerticalAlignment = VerticalAlignment.Center
            });
            var verPanel = new StackPanel { Margin = new Thickness(24, 0, 0, 0), Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            _localText = MakeVer("本机：—", 0x7C, 0x87, 0x94);
            _latestText = MakeVer("最新：—", 0x3A, 0xAE, 0x74);
            verPanel.Children.Add(_localText);
            verPanel.Children.Add(_latestText);
            top.Children.Add(verPanel);
            root.Children.Add(top);

            var btns = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 12, 0, 8) };
            _checkBtn = MakeBtn("检查更新", 0xED, 0xF1, 0xF7, 0x2B, 0x31, 0x38);
            _checkBtn.Click += (s, e) => _ = CheckAsync();
            _getBtn = MakeBtn("下载并运行一键注入器", 0x3A, 0xAE, 0x74, 0xFF, 0xFF, 0xFF);
            _getBtn.IsEnabled = false;
            _getBtn.Click += (s, e) => _ = DownloadInjectorAsync();
            btns.Children.Add(_checkBtn);
            var b2 = _getBtn; b2.Margin = new Thickness(10, 0, 0, 0);
            btns.Children.Add(b2);
            root.Children.Add(btns);
            Grid.SetRow(btns, 1);

            _notes = new TextBox
            {
                IsReadOnly = true,
                AcceptsReturn = true,
                TextWrapping = TextWrapping.Wrap,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                BorderThickness = new Thickness(1),
                BorderBrush = new SolidColorBrush(Color.FromRgb(0xE2, 0xE7, 0xEF)),
                Background = Brushes.White,
                Padding = new Thickness(12),
                FontSize = 13,
                Text = "点「检查更新」获取更新说明。"
            };
            Grid.SetRow(_notes, 2);
            root.Children.Add(_notes);

            _status = new TextBlock
            {
                Text = "就绪",
                Foreground = new SolidColorBrush(Color.FromRgb(0x7C, 0x87, 0x94)),
                FontSize = 12,
                Margin = new Thickness(0, 10, 0, 0),
                TextWrapping = TextWrapping.Wrap
            };
            Grid.SetRow(_status, 3);
            root.Children.Add(_status);

            Content = root;
            Loaded += (s, e) => _localText.Text = "本机：" + LocalVersion();
        }

        static TextBlock MakeVer(string text, byte r, byte g, byte b) => new()
        {
            Text = text,
            Margin = new Thickness(0, 0, 14, 0),
            FontSize = 13,
            Foreground = new SolidColorBrush(Color.FromRgb(r, g, b))
        };

        static Button MakeBtn(string text, byte br, byte bg, byte bb, byte fr, byte fg, byte fb) => new()
        {
            Content = text,
            Padding = new Thickness(16, 9, 16, 9),
            Background = new SolidColorBrush(Color.FromRgb(br, bg, bb)),
            Foreground = new SolidColorBrush(Color.FromRgb(fr, fg, fb)),
            BorderThickness = new Thickness(0),
            FontWeight = FontWeights.Bold,
            Cursor = System.Windows.Input.Cursors.Hand
        };

        static string LocalVersion()
        {
            try
            {
                var exe = Process.GetCurrentProcess().MainModule?.FileName;
                if (exe != null)
                {
                    var v = FileVersionInfo.GetVersionInfo(exe);
                    return v.FileVersion ?? v.ProductVersion ?? "—";
                }
            }
            catch { }
            return "—";
        }

        // ================= 检查 =================

        async Task CheckAsync()
        {
            _checkBtn.IsEnabled = false;
            _status.Text = "正在连接 GitHub…";
            try
            {
                var json = await GetBestReleaseJsonAsync();
                if (json == null) { _status.Text = "GitHub 上没有可用的 Release"; return; }
                using var doc = JsonDocument.Parse(json);
                var root = doc.RootElement;
                _tag = root.TryGetProperty("tag_name", out var t) ? (t.GetString() ?? "") : "";
                var title = root.TryGetProperty("name", out var n) ? (n.GetString() ?? "") : "";
                var body = root.TryGetProperty("body", out var b) ? (b.GetString() ?? "") : "";
                _assets.Clear();
                if (root.TryGetProperty("assets", out var arr) && arr.ValueKind == JsonValueKind.Array)
                {
                    foreach (var a in arr.EnumerateArray())
                    {
                        _assets.Add(new Asset
                        {
                            Name = a.TryGetProperty("name", out var an) ? (an.GetString() ?? "") : "",
                            Url = a.TryGetProperty("browser_download_url", out var au) ? (au.GetString() ?? "") : "",
                            Size = a.TryGetProperty("size", out var asz) && asz.TryGetInt64(out var sv) ? sv : 0
                        });
                    }
                }
                _latest = Normalize(_tag);
                _latestText.Text = "最新：" + (string.IsNullOrEmpty(_latest) ? "—" : _latest);

                var sb = new StringBuilder();
                if (!string.IsNullOrWhiteSpace(title)) sb.AppendLine(title).AppendLine();
                sb.AppendLine(string.IsNullOrWhiteSpace(body) ? "（发行说明为空）" : body);
                if (_assets.Count > 0)
                {
                    sb.AppendLine();
                    sb.AppendLine("—— 附件 ——");
                    foreach (var a in _assets)
                        sb.AppendLine("· " + a.Name + (a.Size > 0 ? "  (" + (a.Size / 1048576.0).ToString("0.0") + " MB)" : ""));
                }
                _notes.Text = sb.ToString();

                var inj = FindInjector();
                _getBtn.IsEnabled = inj != null;
                _status.Text = inj == null
                    ? "该发行版里没有「一键注入器」附件（现有：" + string.Join(" / ", _assets.Select(x => x.Name)) + "）"
                    : "找到一键注入器：" + inj.Name;
            }
            catch (Exception ex)
            {
                _status.Text = "检查失败：" + ex.Message;
            }
            finally
            {
                _checkBtn.IsEnabled = true;
            }
        }

        static string Normalize(string v)
        {
            if (string.IsNullOrWhiteSpace(v)) return "";
            var m = System.Text.RegularExpressions.Regex.Match(v, @"(\d{2}\.\d{1,2}\.\d{1,2})");
            return m.Success ? m.Groups[1].Value : v.Trim().TrimStart('v', 'V');
        }

        Asset? FindInjector()
            => _assets.FirstOrDefault(x => x.Name.Contains("注入器") && x.Name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
               ?? _assets.FirstOrDefault(x => x.Name.Contains("注入器") && x.Name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase));

        static async Task<string?> GetBestReleaseJsonAsync()
        {
            string? latest = null;
            try
            {
                using var resp = await Http.GetAsync(ApiLatest);
                if (resp.IsSuccessStatusCode) latest = await resp.Content.ReadAsStringAsync();
            }
            catch { }
            if (latest != null && latest.IndexOf("注入器", StringComparison.OrdinalIgnoreCase) >= 0) return latest;

            try
            {
                using var resp = await Http.GetAsync(ApiList);
                if (!resp.IsSuccessStatusCode) return latest;
                using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync());
                foreach (var r in doc.RootElement.EnumerateArray())
                {
                    if (r.TryGetProperty("assets", out var arr) && arr.ValueKind == JsonValueKind.Array)
                        foreach (var a in arr.EnumerateArray())
                        {
                            var nm = a.TryGetProperty("name", out var nn) ? (nn.GetString() ?? "") : "";
                            if (nm.Contains("注入器")) return r.GetRawText();
                        }
                }
            }
            catch { }
            return latest;
        }

        // ================= 下载 =================

        async Task DownloadInjectorAsync()
        {
            var inj = FindInjector();
            if (inj == null) return;
            _getBtn.IsEnabled = false;
            try
            {
                var dir = PickWritableDir();
                var file = Path.Combine(dir, inj.Name);
                _status.Text = "正在下载 " + inj.Name + " …";
                await DownloadAsync(inj, file);

                string exePath = file;
                if (file.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
                {
                    var unz = Path.Combine(dir, "一键注入器");
                    if (Directory.Exists(unz)) Directory.Delete(unz, true);
                    ZipFile.ExtractToDirectory(file, unz, true);
                    exePath = Directory.GetFiles(unz, "*.exe", SearchOption.AllDirectories).FirstOrDefault() ?? "";
                    if (exePath.Length == 0) { _status.Text = "压缩包里没有 exe"; return; }
                }

                _status.Text = "已下载到：" + file + "，正在启动…";
                Process.Start(new ProcessStartInfo(exePath) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(exePath)! });
                _status.Text = "一键注入器已启动（它会自动找游戏目录并注入最新 DLL）";
            }
            catch (Exception ex)
            {
                _status.Text = "失败：" + ex.Message;
            }
            finally
            {
                _getBtn.IsEnabled = true;
            }
        }

        static string PickWritableDir()
        {
            var cands = new[]
            {
                AppContext.BaseDirectory,
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads")
            };
            foreach (var d in cands)
            {
                try
                {
                    Directory.CreateDirectory(d);
                    var probe = Path.Combine(d, ".pvzhe_write_test");
                    File.WriteAllText(probe, "ok");
                    File.Delete(probe);
                    return d;
                }
                catch { }
            }
            return Path.GetTempPath();
        }

        async Task DownloadAsync(Asset a, string path)
        {
            using var resp = await Http.GetAsync(a.Url, HttpCompletionOption.ResponseHeadersRead);
            resp.EnsureSuccessStatusCode();
            long total = resp.Content.Headers.ContentLength ?? a.Size;
            await using var src = await resp.Content.ReadAsStreamAsync();
            await using var dst = File.Create(path);
            var buf = new byte[81920];
            long done = 0;
            int n;
            while ((n = await src.ReadAsync(buf)) > 0)
            {
                await dst.WriteAsync(buf.AsMemory(0, n));
                done += n;
                if (total > 0)
                    _status.Text = "下载中 " + (done / 1048576.0).ToString("0.0") + " / " + (total / 1048576.0).ToString("0.0") + " MB";
            }
        }
    }
}
