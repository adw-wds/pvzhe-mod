using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace PvzheRemote
{
    /// <summary>0.33 禅境花园页面（外置修改器）。</summary>
    public partial class MainWindow
    {
        TextBlock _gardenStatus = null!;
        WrapPanel _gardenPlantsWrap = null!;
        WrapPanel _gardenCatalogWrap = null!;
        TextBox _gardenCatalogSearch = null!;
        TextBox _gardenSpawnId = null!;
        TextBox _gardenSpawnCount = null!;
        string _gardenCatalogJson = "";
        bool _gardenBusy;

        void ShowGarden()
        {
            ContentPanel.Children.Clear();
            var page = new StackPanel();

            // ===== 顶部说明 + 状态 =====
            var head = MakePanel();
            var headSp = new StackPanel();
            headSp.Children.Add(MakeText("花园 · 禅境花园（0.33）", 16, FontWeights.Bold, (Brush)FindResource("AccentBrush")));
            headSp.Children.Add(MakeText("进花园后改动即时生效；没进花园时会写进存档，下次进花园生效。", 11, FontWeights.Normal,
                (Brush)FindResource("SubBrush"), new Thickness(0, 6, 0, 0), true));
            _gardenStatus = MakeText("正在读取花园状态…", 12, FontWeights.Normal, (Brush)FindResource("TextBrush"), new Thickness(0, 10, 0, 0), true);
            headSp.Children.Add(_gardenStatus);
            head.Child = headSp;
            page.Children.Add(head);

            // ===== 一键功能 =====
            var one = MakePanel();
            var oneSp = new StackPanel();
            oneSp.Children.Add(MakeText("一键功能", 14, FontWeights.Bold, (Brush)FindResource("AccentBrush")));
            var oneWrap = new WrapPanel { Margin = new Thickness(0, 10, 0, 0) };

            oneWrap.Children.Add(GardenActionBtn("解锁全部花园", "解锁蘑菇园/水族馆/手推车/智慧树/音乐/搬运/金水壶 + 蜗牛",
                "/cmd?name=GardenUnlockAll", "解锁全部花园"));
            oneWrap.Children.Add(GardenActionBtn("肥料等补给 10 亿", "肥料 / 杀虫剂 / 巧克力 / 树食 全部 10 亿",
                "/cmd?name=GardenSupplies&n=1000000000", "补给 10 亿"));
            oneWrap.Children.Add(GardenActionBtn("植物一键满级", "当前花园所有盆栽 → 成年 + 开心（持续产币）",
                "/cmd?name=GardenMaxPlants", "植物全部满级"));
            oneWrap.Children.Add(GardenActionBtn("智慧树 10 亿米", "智慧树高度直接设为 10 亿，并把树食拉满",
                "/cmd?name=GardenTreeHeight&n=1000000000", "智慧树 10 亿米"));
            oneWrap.Children.Add(GardenActionBtn("一键填满当前花园", "当前花园所有空位刷满随机花园植物",
                "/cmd?name=GardenFill", "填满当前花园"));
            oneWrap.Children.Add(GardenActionBtn("进入花园", "从主界面切换到禅境花园场景",
                "/cmd?name=GardenOpen", "进入花园"));
            var refreshBtn = MakeMiniBtn("刷新状态");
            refreshBtn.Margin = new Thickness(0, 0, 10, 8);
            refreshBtn.Click += async (s, e) => await RefreshGardenAsync();
            oneWrap.Children.Add(refreshBtn);

            oneSp.Children.Add(oneWrap);
            one.Child = oneSp;
            page.Children.Add(one);

            // ===== 自定义刷出 =====
            var custom = MakePanel();
            var customSp = new StackPanel();
            customSp.Children.Add(MakeText("自定义刷出植物", 14, FontWeights.Bold, (Brush)FindResource("AccentBrush")));
            customSp.Children.Add(MakeText("填花园植物 id（下方图鉴里每张卡都标了 id）；数量留空 = 填满当前花园", 11,
                FontWeights.Normal, (Brush)FindResource("SubBrush"), new Thickness(0, 6, 0, 0), true));
            var customLine = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 10, 0, 0) };
            _gardenSpawnId = new TextBox
            {
                Style = (Style)FindResource("GlassTextBox"),
                Width = 300,
                FontFamily = (FontFamily)FindResource("MonoFont"),
                FontSize = 12,
                ToolTip = "例如 PlantMarigold",
            };
            _gardenSpawnCount = new TextBox
            {
                Style = (Style)FindResource("GlassTextBox"),
                Width = 80,
                Margin = new Thickness(10, 0, 0, 0),
                Text = "1",
                ToolTip = "数量；留空或 0 = 填满",
            };
            var spawnBtn = MakeMiniBtn("刷出");
            spawnBtn.Margin = new Thickness(10, 0, 0, 0);
            spawnBtn.Click += async (s, e) =>
            {
                string id = (_gardenSpawnId.Text ?? "").Trim();
                if (id.Length == 0) { Log("请先填植物 id（可在下方图鉴里看）"); return; }
                int count = 0;
                int.TryParse((_gardenSpawnCount.Text ?? "").Trim(), out count);
                await GardenCallAsync("/cmd?name=GardenSpawn&id=" + Uri.EscapeDataString(id) + "&count=" + count,
                    "刷出 " + id + " x" + (count <= 0 ? "填满" : count.ToString()));
            };
            customLine.Children.Add(MakeText("id:", 12, FontWeights.Bold, (Brush)FindResource("TextBrush"), new Thickness(0, 0, 8, 0)));
            customLine.Children.Add(_gardenSpawnId);
            customLine.Children.Add(MakeText("数量:", 12, FontWeights.Bold, (Brush)FindResource("TextBrush"), new Thickness(14, 0, 8, 0)));
            customLine.Children.Add(_gardenSpawnCount);
            customLine.Children.Add(spawnBtn);
            customSp.Children.Add(customLine);
            custom.Child = customSp;
            page.Children.Add(custom);

            // ===== 当前花园植物（改成长状态） =====
            var cur = MakePanel();
            var curSp = new StackPanel();
            curSp.Children.Add(MakeText("当前花园植物（改成长状态 / 开心 / 删除）", 14, FontWeights.Bold, (Brush)FindResource("AccentBrush")));
            _gardenPlantsWrap = new WrapPanel { Margin = new Thickness(0, 10, 0, 0) };
            curSp.Children.Add(_gardenPlantsWrap);
            cur.Child = curSp;
            page.Children.Add(cur);

            // ===== 花园植物图鉴（一件件刷出） =====
            var cat = MakePanel();
            var catSp = new StackPanel();
            catSp.Children.Add(MakeText("花园植物图鉴（一件件刷出）", 14, FontWeights.Bold, (Brush)FindResource("AccentBrush")));
            var searchLine = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 10, 0, 6) };
            _gardenCatalogSearch = new TextBox
            {
                Style = (Style)FindResource("GlassTextBox"),
                Width = 260,
                ToolTip = "搜索植物名或 id",
            };
            _gardenCatalogSearch.TextChanged += (s, e) => RenderGardenCatalog();
            searchLine.Children.Add(MakeText("搜索:", 12, FontWeights.Bold, (Brush)FindResource("TextBrush"), new Thickness(0, 0, 8, 0)));
            searchLine.Children.Add(_gardenCatalogSearch);
            catSp.Children.Add(searchLine);
            var catHost = new ScrollViewer { MaxHeight = 460, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            _gardenCatalogWrap = new WrapPanel { Orientation = Orientation.Horizontal };
            catHost.Content = _gardenCatalogWrap;
            catSp.Children.Add(catHost);
            cat.Child = catSp;
            page.Children.Add(cat);

            ContentPanel.Children.Add(page);
            AnimateIn(page);

            _ = RefreshGardenAsync();
        }

        Button GardenActionBtn(string text, string tip, string path, string logName)
        {
            var b = MakeMiniBtn(text);
            b.Margin = new Thickness(0, 0, 10, 8);
            b.ToolTip = tip;
            b.Click += async (s, e) => await GardenCallAsync(path, logName);
            return b;
        }

        async Task GardenCallAsync(string path, string action)
        {
            if (_gardenBusy) return;
            _gardenBusy = true;
            try
            {
                var r = await GetAsync(path);
                if (r == null)
                {
                    SetStatus(false, "未连接");
                    Log(action + " 失败（未连接游戏）");
                }
                else if (r.StartsWith("err", StringComparison.OrdinalIgnoreCase))
                {
                    Log(action + " 失败：" + r);
                }
                else
                {
                    SetStatus(true, "已连接");
                    Log(action + " 已执行（" + r + "）");
                }
            }
            catch (Exception ex) { Log(action + " 异常：" + ex.Message); }
            finally { _gardenBusy = false; }
            await RefreshGardenAsync();
        }

        async Task RefreshGardenAsync()
        {
            try
            {
                string status = await GetAsync("/cmd?name=GardenStatus");
                string state = await GetAsync("/cmd?name=GardenState");
                if (state == null)
                {
                    if (_gardenStatus != null) _gardenStatus.Text = "花园状态：未连接游戏";
                    return;
                }
                if (state.StartsWith("{\"err\"", StringComparison.Ordinal))
                {
                    if (_gardenStatus != null) _gardenStatus.Text = "花园状态：" + state;
                    return;
                }

                using var doc = JsonDocument.Parse(state);
                var root = doc.RootElement;
                bool inGarden = root.TryGetProperty("inGarden", out var ig) && ig.GetBoolean();
                string curName = root.TryGetProperty("current", out var cu) ? (cu.GetString() ?? "") : "";
                int fert = GetInt(root, "fertilizer");
                int spray = GetInt(root, "spray");
                int choco = GetInt(root, "chocolate");
                int treeFood = GetInt(root, "treeFood");
                int treeHeight = GetInt(root, "treeHeight");
                int unlocked = root.TryGetProperty("unlocked", out var un) && un.ValueKind == JsonValueKind.Array ? un.GetArrayLength() : 0;
                int plants = root.TryGetProperty("plants", out var pl) && pl.ValueKind == JsonValueKind.Array ? pl.GetArrayLength() : 0;

                if (_gardenStatus != null)
                {
                    _gardenStatus.Text = (inGarden ? "当前在花园内（改动即时生效）" : "未进入花园（改动写入存档，下次进花园生效）")
                        + " · 当前花园=" + GardenKindZh(curName)
                        + " · 已解锁=" + unlocked + "/4"
                        + " · 植物=" + plants
                        + "\n肥料=" + Fert(fert) + " · 杀虫剂=" + Fert(spray) + " · 巧克力=" + Fert(choco) + " · 树食=" + Fert(treeFood)
                        + " · 智慧树=" + treeHeight + " 米";
                }

                RenderGardenPlants(root);
                await RefreshGardenCatalogAsync();
            }
            catch (Exception ex)
            {
                if (_gardenStatus != null) _gardenStatus.Text = "花园状态读取失败：" + ex.Message;
            }
        }

        static int GetInt(JsonElement el, string name)
        {
            if (!el.TryGetProperty(name, out var v)) return 0;
            try
            {
                if (v.ValueKind == JsonValueKind.Number) return v.GetInt32();
                return int.TryParse(v.ToString(), out int n) ? n : 0;
            }
            catch { return 0; }
        }

        static string Fert(int n) => n >= 1000000000 ? "10亿" : n.ToString();

        static string GardenKindZh(string key)
        {
            switch (key)
            {
                case "Greenhouse": return "温室";
                case "Mushroom": return "蘑菇园";
                case "Aquarium": return "水族馆";
                case "Wheelbarrow": return "手推车";
                case "WisdomTree": return "智慧树";
                default: return key;
            }
        }

        void RenderGardenPlants(JsonElement root)
        {
            if (_gardenPlantsWrap == null) return;
            _gardenPlantsWrap.Children.Clear();
            if (!root.TryGetProperty("plants", out var arr) || arr.ValueKind != JsonValueKind.Array || arr.GetArrayLength() == 0)
            {
                _gardenPlantsWrap.Children.Add(MakeText("当前花园没有植物。去下方图鉴里刷几株，或点「一键填满当前花园」。",
                    12, FontWeights.Normal, (Brush)FindResource("SubBrush"), new Thickness(4, 4, 4, 4), true));
                return;
            }

            foreach (var p in arr.EnumerateArray())
            {
                string id = p.TryGetProperty("id", out var i1) ? (i1.GetString() ?? "") : "";
                string name = p.TryGetProperty("name", out var n1) ? (n1.GetString() ?? "") : "";
                string packet = p.TryGetProperty("packet", out var pk) ? (pk.GetString() ?? "") : "";
                string garden = p.TryGetProperty("garden", out var g1) ? (g1.GetString() ?? "") : "";
                int slot = GetInt(p, "slot");
                int age = GetInt(p, "age");
                int water = GetInt(p, "waterings");
                int waterTarget = GetInt(p, "waterTarget");
                bool happy = p.TryGetProperty("happy", out var h1) && h1.ValueKind == JsonValueKind.True;

                var card = new Border
                {
                    Background = (Brush)FindResource("CardBrushW"),
                    BorderBrush = (Brush)FindResource("LineBrush"),
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(4),
                    Padding = new Thickness(10),
                    Margin = new Thickness(0, 0, 10, 10),
                    Width = 236,
                };
                var sp = new StackPanel();
                sp.Children.Add(MakeText(name.Length == 0 ? packet : name, 13, FontWeights.Bold, (Brush)FindResource("TextBrush")));
                sp.Children.Add(MakeText(GardenKindZh(garden) + " · 第 " + (slot + 1) + " 格 · 成长 " + AgeZh(age) + (happy ? " · 开心" : ""),
                    11, FontWeights.Normal, (Brush)FindResource("SubBrush"), new Thickness(0, 3, 0, 0)));
                sp.Children.Add(MakeText("浇水 " + water + "/" + waterTarget + " · " + id, 10, FontWeights.Normal,
                    (Brush)FindResource("SubBrush"), new Thickness(0, 2, 0, 0), true));

                var btns = new WrapPanel { Margin = new Thickness(0, 6, 0, 0) };
                for (int a = 0; a <= 3; a++)
                {
                    int aa = a;
                    var ab = MakeMiniBtn("成长" + a);
                    ab.Margin = new Thickness(0, 0, 4, 4);
                    ab.FontSize = 11;
                    ab.IsEnabled = age != aa;
                    ab.Click += async (s, e) => await GardenCallAsync(
                        "/cmd?name=GardenSetAge&id=" + Uri.EscapeDataString(id) + "&age=" + aa, "设置成长状态");
                    btns.Children.Add(ab);
                }
                var happyBtn = MakeMiniBtn(happy ? "开心✓" : "开心");
                happyBtn.Margin = new Thickness(0, 0, 4, 4);
                happyBtn.FontSize = 11;
                happyBtn.Click += async (s, e) => await GardenCallAsync(
                    "/cmd?name=GardenHappy&id=" + Uri.EscapeDataString(id), "让植物开心");
                btns.Children.Add(happyBtn);

                var del = MakeMiniBtn("删除");
                del.Margin = new Thickness(0, 0, 4, 4);
                del.FontSize = 11;
                del.Click += async (s, e) => await GardenCallAsync(
                    "/cmd?name=GardenRemove&id=" + Uri.EscapeDataString(id), "删除植物");
                btns.Children.Add(del);

                sp.Children.Add(btns);
                card.Child = sp;
                _gardenPlantsWrap.Children.Add(card);
            }
        }

        static string AgeZh(int age)
        {
            switch (age)
            {
                case 0: return "幼苗";
                case 1: return "小";
                case 2: return "中";
                case 3: return "成年";
                default: return age.ToString();
            }
        }

        async Task RefreshGardenCatalogAsync()
        {
            if (_gardenCatalogWrap == null) return;
            var json = await GetAsync("/cmd?name=GardenCatalog");
            if (json == null) return;
            _gardenCatalogJson = json;
            RenderGardenCatalog();
        }

        void RenderGardenCatalog()
        {
            if (_gardenCatalogWrap == null) return;
            _gardenCatalogWrap.Children.Clear();
            if (string.IsNullOrEmpty(_gardenCatalogJson))
            {
                _gardenCatalogWrap.Children.Add(MakeText("未能读取花园植物目录（游戏未连接）", 12, FontWeights.Normal,
                    (Brush)FindResource("SubBrush")));
                return;
            }
            string filter = (_gardenCatalogSearch?.Text ?? "").Trim();
            int shown = 0;
            try
            {
                using var doc = JsonDocument.Parse(_gardenCatalogJson);
                foreach (var el in doc.RootElement.EnumerateArray())
                {
                    string id = el.TryGetProperty("id", out var i1) ? (i1.GetString() ?? "") : "";
                    string name = el.TryGetProperty("name", out var n1) ? (n1.GetString() ?? "") : "";
                    if (filter.Length > 0
                        && name.IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0
                        && id.IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0) continue;

                    var card = new Border
                    {
                        Background = (Brush)FindResource("CardBrushW"),
                        BorderBrush = (Brush)FindResource("LineBrush"),
                        BorderThickness = new Thickness(1),
                        CornerRadius = new CornerRadius(4),
                        Padding = new Thickness(10),
                        Margin = new Thickness(0, 0, 10, 10),
                        Width = 210,
                    };
                    var sp = new StackPanel();
                    sp.Children.Add(MakeText(string.IsNullOrEmpty(name) ? id : name, 13, FontWeights.Bold, (Brush)FindResource("TextBrush")));
                    sp.Children.Add(MakeText(id, 10, FontWeights.Normal, (Brush)FindResource("SubBrush"), new Thickness(0, 2, 0, 0), true));

                    var line = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 0) };
                    var one = MakeMiniBtn("刷出");
                    one.FontSize = 11;
                    one.Margin = new Thickness(0, 0, 6, 0);
                    one.Click += async (s, e) => await GardenCallAsync(
                        "/cmd?name=GardenSpawn&id=" + Uri.EscapeDataString(id) + "&count=1", "刷出 " + name);
                    var full = MakeMiniBtn("刷满");
                    full.FontSize = 11;
                    full.ToolTip = "把这个植物填满当前花园的空位";
                    full.Click += async (s, e) => await GardenCallAsync(
                        "/cmd?name=GardenSpawn&id=" + Uri.EscapeDataString(id) + "&count=999", "刷满 " + name);
                    line.Children.Add(one);
                    line.Children.Add(full);
                    sp.Children.Add(line);

                    card.Child = sp;
                    _gardenCatalogWrap.Children.Add(card);
                    shown++;
                    if (shown >= 300) break;
                }
            }
            catch (Exception ex)
            {
                _gardenCatalogWrap.Children.Add(MakeText("目录解析失败：" + ex.Message, 12, FontWeights.Normal,
                    (Brush)FindResource("SubBrush")));
                return;
            }
            if (shown == 0)
                _gardenCatalogWrap.Children.Add(MakeText("没有匹配的植物。", 12, FontWeights.Normal, (Brush)FindResource("SubBrush")));
        }
    }
}
