using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace PvzheRemote;

/// <summary>
/// 电脑端「刷物」页（朴素版）：
/// 左上搜索 + 近期搜索、植物/僵尸滑槽、行列选择、200×74 小卡横向排布（之前的排序布局）。
/// 卡牌上只显示名字 + id；操作：「刷卡」= 刷到所选格子；「加卡槽」= 加入卡槽。
/// 另外：长按拖到游戏窗口 = 按鼠标落点刷出；右键 = 从列表移除。
/// </summary>
public sealed class SpawnView : UserControl
{
    readonly Func<string, Task<string?>> _get;
    readonly Func<string, int, int, Task>? _spawn;
    readonly Action<string> _log;
    readonly Func<Rect> _gameRect;

    readonly Dictionary<bool, List<PacketInfo>> _cache = new();
    readonly List<PacketInfo> _all = new();
    readonly List<SpawnCard> _shown = new();
    readonly List<string> _recent = new();

    int _row = 3, _col = 5;

    readonly WrapPanel _wrap = new() { Orientation = Orientation.Horizontal, Margin = new Thickness(10, 8, 4, 4) };
    readonly ScrollViewer _scroll = new()
    {
        HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
        VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
        PanningMode = PanningMode.VerticalOnly,
        CanContentScroll = false,
    };

    readonly TextBox _search = new()
    {
        Background = Brushes.Transparent, BorderThickness = new Thickness(0),
        FontSize = 14, VerticalContentAlignment = VerticalAlignment.Center,
        Padding = new Thickness(12, 0, 12, 0), Foreground = new SolidColorBrush(Color.FromRgb(0x1A, 0x1A, 0x1A)),
    };
    readonly TextBlock _placeholder = new()
    {
        Text = "搜索植物 / 僵尸……", FontSize = 13, Foreground = new SolidColorBrush(Color.FromRgb(0x8A, 0x8A, 0x8A)),
        VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(13, 0, 0, 0), IsHitTestVisible = false,
    };
    readonly Popup _recentPopup = new() { StaysOpen = false, AllowsTransparency = true, Placement = PlacementMode.Bottom };
    readonly ListBox _recentList = new() { BorderThickness = new Thickness(0), Background = Brushes.Transparent, FontSize = 13 };
    readonly TextBlock _count = new() { FontSize = 12, Foreground = new SolidColorBrush(Color.FromRgb(0x66, 0x66, 0x66)), VerticalAlignment = VerticalAlignment.Center };
    readonly Border _thumb = new() { Width = 112, Height = 34, CornerRadius = new CornerRadius(17), Background = new SolidColorBrush(Color.FromRgb(0x00, 0x78, 0xD4)) };
    readonly TranslateTransform _thumbTx = new();
    readonly TextBlock _plantLbl = new() { Text = "植物", FontSize = 13, FontWeight = FontWeights.Bold, Foreground = Brushes.White, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
    readonly TextBlock _zombieLbl = new() { Text = "僵尸", FontSize = 13, FontWeight = FontWeights.Bold, Foreground = new SolidColorBrush(Color.FromRgb(0x66, 0x66, 0x66)), VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
    bool _plant = true;
    bool _loading;

    public SpawnView(Func<string, Task<string?>> get, Func<string, int, int, Task>? spawn,
                     Action<string> log, Func<Rect> gameRect)
    {
        _get = get; _spawn = spawn; _log = log; _gameRect = gameRect;

        var root = new Grid { Margin = new Thickness(10, 6, 10, 6) };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        // ---------- 顶栏：搜索（左上）/ 植物僵尸滑槽 / 行列 / 刷新 ----------
        var head = new Grid();
        head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        head.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var searchHost = new Border
        {
            Width = 330, Height = 40, CornerRadius = new CornerRadius(20),
            Background = Brushes.White, BorderBrush = new SolidColorBrush(Color.FromRgb(0xDD, 0xE3, 0xEA)),
            BorderThickness = new Thickness(1), Margin = new Thickness(0, 0, 14, 0),
        };
        var searchGrid = new Grid();
        searchGrid.Children.Add(_placeholder);
        searchGrid.Children.Add(_search);
        searchHost.Child = searchGrid;
        head.Children.Add(searchHost);

        var switchHost = new Grid { Width = 220, Height = 40, HorizontalAlignment = HorizontalAlignment.Center };
        var track = new Border
        {
            CornerRadius = new CornerRadius(20), Background = new SolidColorBrush(Color.FromRgb(0xEE, 0xF2, 0xF7)),
            BorderBrush = new SolidColorBrush(Color.FromRgb(0xDD, 0xE3, 0xEA)), BorderThickness = new Thickness(1),
        };
        _thumb.RenderTransform = _thumbTx;
        _thumb.HorizontalAlignment = HorizontalAlignment.Left; _thumb.Margin = new Thickness(3, 0, 0, 0);
        _thumb.VerticalAlignment = VerticalAlignment.Center;
        var labels = new Grid();
        labels.ColumnDefinitions.Add(new ColumnDefinition());
        labels.ColumnDefinitions.Add(new ColumnDefinition());
        labels.Children.Add(_plantLbl); labels.Children.Add(_zombieLbl);
        Grid.SetColumn(_zombieLbl, 1);
        switchHost.Children.Add(track); switchHost.Children.Add(_thumb); switchHost.Children.Add(labels);
        Grid.SetColumn(switchHost, 1);
        head.Children.Add(switchHost);

        // 右侧：行 / 列 选择 + 刷新 + 计数
        var right = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

        var rowBox = MakeCombo(6, _row, "行");
        rowBox.SelectionChanged += (_, _) => { if (rowBox.SelectedIndex >= 0) _row = rowBox.SelectedIndex + 1; };
        var colBox = MakeCombo(9, _col, "列");
        colBox.SelectionChanged += (_, _) => { if (colBox.SelectedIndex >= 0) _col = colBox.SelectedIndex + 1; };
        right.Children.Add(new TextBlock
        {
            Text = "刷到", FontSize = 12, Foreground = new SolidColorBrush(Color.FromRgb(0x66, 0x66, 0x66)),
            VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0),
        });
        right.Children.Add(rowBox);
        right.Children.Add(colBox);

        var refresh = new Button
        {
            Content = "刷新列表", Padding = new Thickness(14, 6, 14, 6), FontSize = 12,
            Background = Brushes.White, Foreground = new SolidColorBrush(Color.FromRgb(0x1A, 0x1A, 0x1A)),
            BorderBrush = new SolidColorBrush(Color.FromRgb(0xDD, 0xE3, 0xEA)), BorderThickness = new Thickness(1),
            Cursor = Cursors.Hand, Margin = new Thickness(12, 0, 12, 0),
        };
        right.Children.Add(refresh); right.Children.Add(_count);
        Grid.SetColumn(right, 2);
        head.Children.Add(right);
        root.Children.Add(head);

        // ---------- 卡牌区：200×74 小卡横向排布（之前的排序布局） ----------
        _scroll.Content = _wrap;
        var scrollBorder = new Border
        {
            Margin = new Thickness(0, 12, 0, 0), CornerRadius = new CornerRadius(16),
            Background = new SolidColorBrush(Color.FromRgb(0xF7, 0xFA, 0xFE)),
            BorderBrush = new SolidColorBrush(Color.FromRgb(0xE3, 0xEA, 0xF2)), BorderThickness = new Thickness(1),
            ClipToBounds = true,
        };
        scrollBorder.Child = _scroll;
        Grid.SetRow(scrollBorder, 1);
        root.Children.Add(scrollBorder);

        // ---------- 底部提示 ----------
        var tip = new TextBlock
        {
            Text = "「刷卡」刷到所选格子　·　「加卡槽」加入卡槽　·　长按拖到游戏窗口按落点刷出　·　右键从列表移除",
            FontSize = 11.5, Foreground = new SolidColorBrush(Color.FromRgb(0x7A, 0x8A, 0x9A)),
            Margin = new Thickness(4, 8, 0, 0),
        };
        Grid.SetRow(tip, 2);
        root.Children.Add(tip);

        Content = root;

        // ---------- 事件 ----------
        _search.GotFocus += (_, _) => { _placeholder.Visibility = Visibility.Collapsed; ShowRecent(); };
        _search.LostFocus += (_, _) => { if (string.IsNullOrEmpty(_search.Text)) _placeholder.Visibility = Visibility.Visible; };
        _search.TextChanged += (_, _) => { _placeholder.Visibility = string.IsNullOrEmpty(_search.Text) ? Visibility.Visible : Visibility.Collapsed; ApplyFilter(); };
        _search.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter)
            {
                AddRecent(_search.Text);
                _recentPopup.IsOpen = false;
                ApplyFilter();
            }
        };
        _recentPopup.Child = new Border
        {
            Width = 330, Background = Brushes.White, CornerRadius = new CornerRadius(10),
            BorderBrush = new SolidColorBrush(Color.FromRgb(0xDD, 0xE3, 0xEA)), BorderThickness = new Thickness(1),
            Padding = new Thickness(8), Child = _recentList,
        };
        _recentPopup.PlacementTarget = searchHost;
        _recentList.SelectionChanged += (_, _) =>
        {
            if (_recentList.SelectedItem is string s && !s.StartsWith("（"))
            {
                _search.Text = s;
                _recentPopup.IsOpen = false;
                _search.Focus();
                _search.CaretIndex = _search.Text.Length;
            }
        };
        switchHost.MouseLeftButtonUp += (_, _) => SetPlant(!_plant);
        _plantLbl.MouseLeftButtonUp += (_, e) => { SetPlant(true); e.Handled = true; };
        _zombieLbl.MouseLeftButtonUp += (_, e) => { SetPlant(false); e.Handled = true; };
        refresh.Click += async (_, _) => { _cache.Clear(); await ReloadAsync(); };
        Loaded += async (_, _) => { LoadRecent(); await ReloadAsync(); };
    }

    static ComboBox MakeCombo(int n, int sel, string prefix)
    {
        var cb = new ComboBox
        {
            Width = 68, Height = 28, FontSize = 12, Margin = new Thickness(0, 0, 8, 0),
            VerticalContentAlignment = VerticalAlignment.Center,
        };
        for (int i = 1; i <= n; i++) cb.Items.Add(prefix + i);
        cb.SelectedIndex = Math.Max(0, Math.Min(n - 1, sel - 1));
        return cb;
    }

    // ================= 加载（游戏原生全量） =================

    async Task ReloadAsync()
    {
        if (_loading) return;
        _loading = true;
        _count.Text = "读取卡牌…";
        try
        {
            if (!_cache.TryGetValue(_plant, out var list))
            {
                string kind = _plant ? "plant" : "zombie";
                string? json = await _get("/packets?type=" + kind);
                list = ParsePackets(json);
                _cache[_plant] = list;
            }
            _all.Clear(); _all.AddRange(list);
            ApplyFilter();
        }
        catch (Exception ex) { _log("读取卡牌失败: " + ex.Message); }
        finally { _loading = false; }
    }

    static List<PacketInfo> ParsePackets(string? json)
    {
        var r = new List<PacketInfo>();
        if (string.IsNullOrEmpty(json) || !json.StartsWith("[")) return r;
        try
        {
            using var doc = JsonDocument.Parse(json);
            foreach (var el in doc.RootElement.EnumerateArray())
            {
                string id = "", name = "", desc = "", type = "";
                if (el.ValueKind == JsonValueKind.String)
                {
                    id = name = el.GetString() ?? "";
                }
                else
                {
                    id = el.TryGetProperty("id", out var i) ? i.GetString() ?? "" : "";
                    name = el.TryGetProperty("name", out var n) ? n.GetString() ?? id : id;
                    desc = el.TryGetProperty("desc", out var d) ? d.GetString() ?? "" : "";
                    type = el.TryGetProperty("type", out var t) ? t.GetString() ?? "" : "";
                }
                if (id.Length == 0) continue;
                r.Add(new PacketInfo(id, string.IsNullOrEmpty(name) ? id : name, desc, type));
            }
        }
        catch { }
        return r;
    }

    void ApplyFilter()
    {
        string f = (_search.Text ?? "").Trim().ToLowerInvariant();
        var items = f.Length == 0
            ? _all
            : _all.Where(p => p.Id.ToLowerInvariant().Contains(f) || p.Name.ToLowerInvariant().Contains(f)).ToList();

        foreach (var c in _shown) c.Detach();
        _shown.Clear();
        _wrap.Children.Clear();

        foreach (var p in items)
        {
            var card = new SpawnCard(p, _get, _log, _gameRect, _spawn, () => _row, () => _col);
            card.RemoveRequested += OnCardRemove;
            _wrap.Children.Add(card);
            _shown.Add(card);
        }
        _count.Text = items.Count + " 张";
        _scroll.ScrollToTop();
    }

    void OnCardRemove(SpawnCard card, DragOutcome outcome)
    {
        if (outcome.Kind != DragOutcomeKind.Destroy) return;
        var idx = _shown.IndexOf(card);
        if (idx >= 0) _shown.RemoveAt(idx);
        _wrap.Children.Remove(card);
        _count.Text = _shown.Count + " 张";
    }

    void SetPlant(bool plant)
    {
        if (_plant == plant) return;
        _plant = plant;
        _thumbTx.BeginAnimation(TranslateTransform.XProperty,
            new System.Windows.Media.Animation.DoubleAnimation(plant ? 0 : 120, TimeSpan.FromMilliseconds(200)));
        _plantLbl.Foreground = plant ? Brushes.White : new SolidColorBrush(Color.FromRgb(0x66, 0x66, 0x66));
        _zombieLbl.Foreground = plant ? new SolidColorBrush(Color.FromRgb(0x66, 0x66, 0x66)) : Brushes.White;
        _ = ReloadAsync();
    }

    // ================= 近期搜索（只写工作区，不写 C 盘） =================

    static string DataDir()
    {
        string baseDir = AppDomain.CurrentDomain.BaseDirectory;
        if (baseDir.StartsWith("C:", StringComparison.OrdinalIgnoreCase))
            return @"mod\tools\外置修改器\wpf";
        return baseDir;
    }

    static string RecentFile => Path.Combine(DataDir(), "spawn_recent.txt");

    void LoadRecent()
    {
        try
        {
            if (File.Exists(RecentFile))
                foreach (var line in File.ReadAllLines(RecentFile))
                    if (!string.IsNullOrWhiteSpace(line) && !_recent.Contains(line)) _recent.Add(line);
        }
        catch { }
    }

    void AddRecent(string q)
    {
        q = (q ?? "").Trim();
        if (q.Length == 0) return;
        _recent.Remove(q);
        _recent.Insert(0, q);
        while (_recent.Count > 12) _recent.RemoveAt(_recent.Count - 1);
        try { File.WriteAllLines(RecentFile, _recent); } catch { }
    }

    void ShowRecent()
    {
        _recentList.Items.Clear();
        if (_recent.Count == 0)
        {
            _recentList.Items.Add("（暂无近期搜索）");
            _recentList.IsEnabled = false;
        }
        else
        {
            _recentList.IsEnabled = true;
            foreach (var s in _recent) _recentList.Items.Add(s);
        }
        _recentPopup.IsOpen = true;
    }
}

public sealed record PacketInfo(string Id, string Name, string Desc, string Type);

/// <summary>200×74 小卡：名字 + id + 「刷卡」（刷到所选格子）「加卡槽」。长按拖出按落点刷，右键移除。</summary>
public sealed class SpawnCard : Border
{
    public PacketInfo Info { get; }
    public event Action<SpawnCard, DragOutcome>? RemoveRequested;

    readonly Func<string, Task<string?>> _get;
    readonly Action<string> _log;
    readonly Func<Rect> _gameRect;
    readonly Func<string, int, int, Task>? _spawn;
    readonly Func<int> _getRow;
    readonly Func<int> _getCol;
    readonly DispatcherTimer _hold = new() { Interval = TimeSpan.FromMilliseconds(430) };
    readonly TextBlock _stateLine;

    bool _holding;
    bool _dragging;
    bool _busy;
    DragGhost? _ghost;

    public SpawnCard(PacketInfo p, Func<string, Task<string?>> get, Action<string> log, Func<Rect> gameRect,
                     Func<string, int, int, Task>? spawn, Func<int> getRow, Func<int> getCol)
    {
        Info = p; _get = get; _log = log; _gameRect = gameRect; _spawn = spawn; _getRow = getRow; _getCol = getCol;

        Width = 200; Height = 74;
        Margin = new Thickness(0, 0, 8, 8);
        CornerRadius = new CornerRadius(12);
        BorderThickness = new Thickness(1);
        BorderBrush = new SolidColorBrush(Color.FromRgb(0xDF, 0xE6, 0xEF));
        Background = Brushes.White;
        Cursor = Cursors.Hand;

        var g = new Grid();

        var name = new TextBlock
        {
            Text = p.Name,
            FontSize = 13,
            FontWeight = FontWeights.Bold,
            Foreground = new SolidColorBrush(Color.FromRgb(0x16, 0x22, 0x2E)),
            Margin = new Thickness(10, 8, 6, 0),
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
            TextTrimming = TextTrimming.CharacterEllipsis,
            MaxWidth = 184,
            ToolTip = p.Id,
        };
        g.Children.Add(name);

        _stateLine = new TextBlock
        {
            Text = p.Id,
            FontSize = 9,
            Foreground = new SolidColorBrush(Color.FromRgb(0x8A, 0x96, 0xA3)),
            Margin = new Thickness(10, 28, 6, 0),
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
            TextTrimming = TextTrimming.CharacterEllipsis,
            MaxWidth = 184,
        };
        g.Children.Add(_stateLine);

        var btns = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Bottom,
            Margin = new Thickness(0, 0, 8, 7),
        };

        var spawnBtn = Mini("刷卡");
        spawnBtn.Click += async (_, e) => { e.Handled = true; await SpawnAsync(); };
        var addBtn = Mini("加卡槽");
        addBtn.Click += async (_, e) => { e.Handled = true; await AddToBankAsync(); };
        btns.Children.Add(spawnBtn);
        btns.Children.Add(addBtn);
        g.Children.Add(btns);

        Child = g;

        MouseEnter += (_, _) => Background = new SolidColorBrush(Color.FromRgb(0xF2, 0xF7, 0xFD));
        MouseLeave += (_, _) => Background = Brushes.White;

        MouseLeftButtonDown += OnDown;
        MouseMove += OnDragMove;
        MouseLeftButtonUp += OnUp;
        MouseRightButtonDown += (_, e) =>
        {
            e.Handled = true;
            _hold.Stop(); _holding = false;
            if (_dragging)
            {
                _dragging = false;
                try { ReleaseMouseCapture(); } catch { }
                if (_ghost != null) { try { _ghost.Close(); } catch { } _ghost = null; }
                Opacity = 1;
            }
            RemoveRequested?.Invoke(this, new DragOutcome { Kind = DragOutcomeKind.Destroy });
        };

        // 鼠标在游戏里松开可能收不到 MouseUp → 兜底收尾，避免残影
        LostMouseCapture += (_, _) => { if (_dragging) FinishDrag(); };

        _hold.Tick += (_, _) =>
        {
            _hold.Stop();
            if (!_holding) return;
            StartDrag();
        };
    }

    static Button Mini(string text) => new()
    {
        Content = text,
        FontSize = 11,
        Padding = new Thickness(8, 2, 8, 3),
        Margin = new Thickness(6, 0, 0, 0),
        Background = Brushes.White,
        Foreground = new SolidColorBrush(Color.FromRgb(0x1A, 0x1A, 0x1A)),
        BorderBrush = new SolidColorBrush(Color.FromRgb(0xDD, 0xE3, 0xEA)),
        BorderThickness = new Thickness(1),
        Cursor = Cursors.Hand,
        Focusable = false,
    };

    // ---------- 刷卡：刷到顶栏所选行列 ----------
    async Task SpawnAsync()
    {
        if (_busy) return;
        _busy = true;
        try
        {
            int row = _getRow(), col = _getCol();
            if (_spawn != null)
            {
                await _spawn(Info.Id, row, col);
                _stateLine.Text = "已刷到 第" + row + "行 第" + col + "列";
            }
            else
            {
                _log("刷卡失败: 未接到刷出通道");
                _stateLine.Text = "未连接";
            }
        }
        catch (Exception ex) { _log("刷卡异常: " + ex.Message); }
        finally { _busy = false; }
    }

    async Task AddToBankAsync()
    {
        try
        {
            var r = await _get("/addpacket?id=" + Uri.EscapeDataString(Info.Id));
            bool ok = r == "ok";
            _stateLine.Text = ok ? "已加入卡槽" : "加卡槽失败";
            _log(ok ? "已加入卡槽 " + Info.Name : "加入卡槽失败: " + Info.Name);
        }
        catch (Exception ex) { _log("加入卡槽异常: " + ex.Message); }
    }

    // ---------- 拖拽刷物 ----------
    void OnDown(object sender, MouseButtonEventArgs e)
    {
        // 点在按钮上时不要把鼠标捕获抢走，否则按钮点不动
        if (e.OriginalSource is DependencyObject src && FindAncestor<Button>(src) != null) return;
        _holding = true; _dragging = false;
        CaptureMouse();
        _hold.Start();
        e.Handled = true;
    }

    static T? FindAncestor<T>(DependencyObject? d) where T : DependencyObject
    {
        while (d != null)
        {
            if (d is T t) return t;
            d = d is Visual || d is System.Windows.Media.Media3D.Visual3D
                ? VisualTreeHelper.GetParent(d)
                : LogicalTreeHelper.GetParent(d);
        }
        return null;
    }

    void OnDragMove(object sender, MouseEventArgs e)
    {
        if (!_dragging) return;
        UpdateGhost();
    }

    void StartDrag()
    {
        if (_dragging) return;
        _dragging = true; _holding = false;
        Opacity = 0.3;
        var bmp = new RenderTargetBitmap((int)ActualWidth, (int)ActualHeight, 96, 96, PixelFormats.Pbgra32);
        try { bmp.Render(this); } catch { }
        _ghost = new DragGhost(bmp, (int)ActualWidth, (int)ActualHeight);
        _ghost.Show();
        UpdateGhost();
    }

    void UpdateGhost()
    {
        if (_ghost == null) return;
        GetCursorPos(out var p);
        _ghost.Left = p.X - _ghost.Width / 2;
        _ghost.Top = p.Y - _ghost.Height / 2;
    }

    void OnUp(object sender, MouseButtonEventArgs e)
    {
        _hold.Stop();
        if (!_dragging)
        {
            _holding = false;
            try { ReleaseMouseCapture(); } catch { }
            return;
        }
        FinishDrag();
    }

    void FinishDrag(bool cancel = false)
    {
        _dragging = false;
        try { ReleaseMouseCapture(); } catch { }
        if (_ghost != null) { try { _ghost.Close(); } catch { } _ghost = null; }
        Opacity = 1;

        if (cancel) return;

        GetCursorPos(out var p);
        var rect = _gameRect();
        bool inGame = !rect.IsEmpty && rect.Contains(new Point(p.X, p.Y));
        // 拖到游戏外面松开：只取消，不从列表删卡
        if (!inGame) return;

        double colF = (p.X - rect.Left - rect.Width * 0.075) / (rect.Width * 0.85 / 9.0);
        double rowF = (p.Y - rect.Top - rect.Height * 0.14) / (rect.Height * 0.72 / 6.0);
        int col = Math.Clamp((int)Math.Floor(colF) + 1, 1, 9);
        int row = Math.Clamp((int)Math.Floor(rowF) + 1, 1, 6);

        if (_spawn != null) _ = _spawn(Info.Id, row, col);
        else _log("拖拽刷出 " + Info.Name + "（第" + row + "行 第" + col + "列）");
        _stateLine.Text = "已刷到 第" + row + "行 第" + col + "列";
    }

    public void Detach()
    {
        _hold.Stop(); _holding = false; _dragging = false;
        try { ReleaseMouseCapture(); } catch { }
        if (_ghost != null) { try { _ghost.Close(); } catch { } _ghost = null; }
        Opacity = 1;
    }

    [DllImport("user32.dll")] static extern bool GetCursorPos(out POINT p);
    [StructLayout(LayoutKind.Sequential)] struct POINT { public int X, Y; }
}

public enum DragOutcomeKind { Destroy, Spawn }

public sealed class DragOutcome
{
    public DragOutcomeKind Kind { get; init; } = DragOutcomeKind.Destroy;
    public int Row { get; init; }
    public int Col { get; init; }
}

/// <summary>拖拽时跟随鼠标的透明置顶小窗（卡牌快照）。</summary>
sealed class DragGhost : Window
{
    public DragGhost(BitmapSource bmp, int w, int h)
    {
        WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent;
        ShowInTaskbar = false; Topmost = true; Width = w; Height = h; ResizeMode = ResizeMode.NoResize;
        IsHitTestVisible = false; Focusable = false;
        Content = new Image { Source = bmp, Width = w, Height = h, Opacity = 0.94 };
    }
}
