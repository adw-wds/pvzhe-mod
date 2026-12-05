using System;
using System.Reflection;
using Godot;

namespace PvzheMod
{
    public static partial class GameCheats
    {
        // ===== 自制关卡（咖啡豆赌博 / 导入关卡）状态 =====
        static bool _customLevelInit;       // 卡槽是否已改造
        static int _customWave;             // 当前波次索引
        static int _customWaveTimer;        // 波次帧计数
        static int _customExitTimer;        // 不在对局帧计数（用于退出模式）
        static bool _customNoSpawnSaved;    // 进入时 NoZombieSpawn 原值
        static bool _customNoSpawnTouched;  // 是否已临时开启禁止出怪
        static bool _coffeeGamble;          // 咖啡豆赌博模式（种咖啡豆随机生成；导入关卡为 false）
        class CustomWaveDef { public int delay; public string zombie; public int num; }
        static System.Collections.Generic.List<CustomWaveDef> _customWaves;   // 当前波次列表（导入或默认）
        static string _importedMap;
        static string _importedCardMode;
        static string _importedTemplate;      // 官方关卡模板（res:// 路径，可选）：克隆官方配置为基础
        static System.Collections.Generic.List<(string name, string val)> _importedFeatures;  // 机制 FEATURE=name:params
        static System.Collections.Generic.List<string> _importedCards;
        static System.Collections.Generic.List<CustomWaveDef> _importedWaves;
        static System.Collections.Generic.List<(string id, string prop, string val)> _importedOverrides;   // 属性覆盖 id:prop=val
        static System.Collections.Generic.List<(int x, int y, string id)> _importedPrePlant;              // 初始植物 x,y:id
        static System.Collections.Generic.List<(int x, int y, string id)> _importedPreZombie;             // 初始僵尸 x,y:id
        static bool _customPreDone;            // 初始布局是否已生成
        static int _overrideApplyTimer;        // 属性覆盖应用降频
        static int _globalOverrideTimer;       // 全局覆盖应用降频
        static bool _consoleReady;             // 整树 ProcessMode=Always 已确保（切场景重新挂载后重置）
        static int _consoleTimer;              // 控制台挂载降频
        static Node _consoleRoot;              // 最近一帧根节点（控制台查找/呼出用）
        static double _consoleKeyLastMs = -1000; // 控制台按键防重（300ms 内只触发一次）
        static bool _capPrev;                  // Caps Lock 轮询边沿
        static bool _panelKeyPrev;             // 自定义项目面板 F9 轮询边沿
        static System.Collections.Generic.List<(string id, string prop, string val)> _globalOverrides; // 全局植物属性覆盖（所有关卡生效）
        static bool _globalOverridesLoaded;
        static string _globalOverridesPath;

        /// <summary>点「自制关卡（阳光豆赌博）」进入：进对局 + 开启自制关卡模式。</summary>
        public static void LaunchCustomLevel()
        {
            try
            {
                ModSettings.CustomLevelActive = true;
                _customLevelInit = false;
                _customWave = 0;
                _customWaveTimer = 0;
                _customExitTimer = 0;
                _customNoSpawnSaved = ModSettings.NoZombieSpawn;
                _customNoSpawnTouched = false;
                _coffeeGamble = true;
                _customWaves = DefaultWaves();
                object cfg = CustomLevelSource.GetTestLevelConfig();
                if (cfg == null) { Bootstrap.Log("自制关卡: 配置加载失败 " + CustomLevelSource.TestLevelPath); return; }
                // 改造配置：前院地图 + 预设固定卡槽（咖啡豆，禁自选）
                ApplyCustomLevelConfig(cfg);
                EnterLevelWithConfig(cfg);
            }
            catch (System.Exception ex) { Bootstrap.Log("自制关卡异常: " + ex.Message); }
        }

        /// <summary>改造自制关卡配置：map=Frontlawn(前院) + _packetBankMethod=PRESET(固定预设，禁自选) + packetBankList=咖啡豆x6。失败只日志不阻断。</summary>
        static void ApplyCustomLevelConfig(object cfg)
        {
            try
            {
                var mapF = FindFieldInfo(cfg, "map");
                if (mapF != null && mapF.FieldType == typeof(string)) { mapF.SetValue(cfg, "Frontlawn"); Bootstrap.Log("自制关卡: 地图=Frontlawn(前院)"); }
                var bm = FindFieldInfo(cfg, "_packetBankMethod");
                if (bm != null && bm.FieldType.IsEnum)
                {
                    bool set = false;
                    try { bm.SetValue(cfg, Enum.Parse(bm.FieldType, "PRESET", true)); set = true; } catch { }
                    if (!set) { try { bm.SetValue(cfg, System.Enum.ToObject(bm.FieldType, 2)); set = true; } catch { } }
                    if (set) Bootstrap.Log("自制关卡: 卡槽模式=PRESET(禁自选)");
                }
                var coffeeCfg = GetCoffeeBeanConfig();
                var pbl = FindFieldInfo(cfg, "packetBankList");
                if (pbl != null && pbl.FieldType.IsArray && coffeeCfg != null)
                {
                    var elem = pbl.FieldType.GetElementType();
                    var arr = System.Array.CreateInstance(elem, 6);
                    for (int i = 0; i < 6; i++) { try { arr.SetValue(coffeeCfg, i); } catch { } }
                    pbl.SetValue(cfg, arr);
                    Bootstrap.Log("自制关卡: 预设卡槽=咖啡豆 x6");
                }
            }
            catch (System.Exception ex) { Bootstrap.Log("自制关卡配置改造异常: " + ex.Message); }
        }

        /// <summary>获取咖啡豆卡配置（GetPacketIds 里匹配 Coffeebean/CoffeeBean，fallback 匹配 Coffee 排除 leaf/Blover/Sheild）。</summary>
        static object GetCoffeeBeanConfig()
        {
            try
            {
                var plantIds = GetPacketIds(true);
                if (plantIds == null) return null;
                string id = null;
                foreach (var pid in plantIds)
                {
                    if (pid == null) continue;
                    if (pid.IndexOf("Coffeebean", StringComparison.OrdinalIgnoreCase) >= 0 || pid.IndexOf("CoffeeBean", StringComparison.OrdinalIgnoreCase) >= 0) { id = pid; break; }
                }
                if (id == null)
                {
                    foreach (var pid in plantIds)
                    {
                        if (pid == null || pid.IndexOf("Coffee", StringComparison.OrdinalIgnoreCase) < 0) continue;
                        if (pid.IndexOf("leaf", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                        if (pid.IndexOf("Blover", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                        if (pid.IndexOf("Sheild", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                        id = pid; break;
                    }
                }
                if (id == null) { Bootstrap.Log("自制关卡: 未找到咖啡豆卡 id"); return null; }
                Bootstrap.Log("自制关卡: 咖啡豆卡 id=" + id);
                return GetConfig(id);
            }
            catch (System.Exception ex) { Bootstrap.Log("自制关卡咖啡豆异常: " + ex.Message); return null; }
        }

        /// <summary>默认 3 波普通僵尸（3/5/8，每 25 秒）。</summary>
        static System.Collections.Generic.List<CustomWaveDef> DefaultWaves()
        {
            var l = new System.Collections.Generic.List<CustomWaveDef>();
            l.Add(new CustomWaveDef { delay = 25, zombie = "ZombieNormal", num = 3 });
            l.Add(new CustomWaveDef { delay = 25, zombie = "ZombieNormal", num = 5 });
            l.Add(new CustomWaveDef { delay = 25, zombie = "ZombieNormal", num = 8 });
            return l;
        }

        /// <summary>解析 .pvzlevel 关卡文件（自定义紧凑格式）为内存数据。失败返回 false。</summary>
        static bool ParsePvzLevelFile(string path)
        {
            try
            {
                if (!GodotFileExists(path)) { Bootstrap.Log("导入关卡: 文件不存在 " + path); return false; }
                string[] lines = ReadLinesGodot(path);
                _importedMap = null; _importedCardMode = null; _importedTemplate = null;
                _importedFeatures = new System.Collections.Generic.List<(string, string)>();
                _importedCards = new System.Collections.Generic.List<string>();
                _importedWaves = new System.Collections.Generic.List<CustomWaveDef>();
                _importedOverrides = new System.Collections.Generic.List<(string, string, string)>();
                _importedPrePlant = new System.Collections.Generic.List<(int, int, string)>();
                _importedPreZombie = new System.Collections.Generic.List<(int, int, string)>();
                _customPreDone = false;
                foreach (var raw in lines)
                {
                    var line = raw.Trim();
                    if (line.Length == 0 || line.StartsWith("#")) continue;
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    string key = line.Substring(0, eq).Trim().ToUpperInvariant();
                    string val = line.Substring(eq + 1).Trim();
                    switch (key)
                    {
                        case "MAP": _importedMap = val; break;
                        case "TEMPLATE": _importedTemplate = val; break;
                        case "FEATURE":
                            { int cidx = val.IndexOf(':'); _importedFeatures.Add((cidx > 0 ? val.Substring(0, cidx).Trim() : val.Trim(), val)); }
                            break;
                        case "CARDMODE": _importedCardMode = val.ToLowerInvariant(); break;
                        case "CARDS":
                            foreach (var c in val.Split(','))
                            {
                                var t = c.Trim();
                                if (t.Length == 0) continue;
                                int x = t.IndexOf('×');
                                if (x > 0 && int.TryParse(t.Substring(x + 1), out int cnt))
                                {
                                    string id = t.Substring(0, x).Trim();
                                    for (int i = 0; i < cnt; i++) _importedCards.Add(id);
                                }
                                else _importedCards.Add(t);
                            }
                            break;
                        case "WAVE":
                            // 格式：delay:zombie×num（或 delay:zombie，默认 num=1）
                            var d = new CustomWaveDef { delay = 25, zombie = "ZombieNormal", num = 1 };
                            string rest = val;
                            int colon = val.IndexOf(':');
                            if (colon > 0)
                            {
                                if (int.TryParse(val.Substring(0, colon).Trim(), out int dv)) d.delay = dv;
                                rest = val.Substring(colon + 1);
                            }
                            int x2 = rest.IndexOf('×');
                            if (x2 > 0)
                            {
                                d.zombie = rest.Substring(0, x2).Trim();
                                if (int.TryParse(rest.Substring(x2 + 1).Trim(), out int c2)) d.num = c2;
                            }
                            else
                            {
                                int xi = rest.ToLowerInvariant().IndexOf('x');
                                if (xi > 0)
                                {
                                    d.zombie = rest.Substring(0, xi).Trim();
                                    if (int.TryParse(rest.Substring(xi + 1).Trim(), out int c3)) d.num = c3;
                                }
                                else d.zombie = rest.Trim();
                            }
                            if (d.zombie.Length == 0) d.zombie = "ZombieNormal";
                            _importedWaves.Add(d);
                            break;
                        case "OVERRIDE":
                            // 格式：id:prop=val,prop=val （cost/cooldown/hp/fireInterval/damage/range/sunProduce/speed）
                            {
                                int co = val.IndexOf(':');
                                if (co > 0)
                                {
                                    string id = val.Substring(0, co).Trim();
                                    foreach (var kv in val.Substring(co + 1).Split(','))
                                    {
                                        var t = kv.Trim();
                                        int eq2 = t.IndexOf('=');
                                        if (eq2 > 0) _importedOverrides.Add((id, t.Substring(0, eq2).Trim().ToLowerInvariant(), t.Substring(eq2 + 1).Trim()));
                                    }
                                }
                            }
                            break;
                        case "PREPLANT":
                        case "PREZOMBIE":
                            // 格式：x,y:id
                            {
                                int cc = val.IndexOf(':');
                                if (cc > 0)
                                {
                                    var pos = val.Substring(0, cc).Trim().Split(',');
                                    string id = val.Substring(cc + 1).Trim();
                                    if (pos.Length == 2 && int.TryParse(pos[0].Trim(), out int px) && int.TryParse(pos[1].Trim(), out int py))
                                    {
                                        if (key == "PREPLANT") _importedPrePlant.Add((px, py, id));
                                        else _importedPreZombie.Add((px, py, id));
                                    }
                                }
                            }
                            break;
                    }
                }
                Bootstrap.Log("导入关卡: 解析完成 地图=" + (_importedMap ?? "默认") + " 卡=" + _importedCards.Count + " 波=" + _importedWaves.Count);
                return true;
            }
            catch (System.Exception ex) { Bootstrap.Log("导入关卡解析异常: " + ex.Message); return false; }
        }

        /// <summary>导入 .pvzlevel 关卡文件：解析 → 应用地图/卡槽/波次 → 进对局。供 ModUI「导入关卡」调用。</summary>
        public static void ImportLevelFile(string path)
        {
            try
            {
                if (string.IsNullOrEmpty(path)) return;
                // 记住这份关卡定义段 —— 之后在此关内保存阵型时原样保留，
                // 这样存出来的文件既能"关卡内恢复战场"，也能"关卡外自动进同一关"。
                try { _lastBoardLevelText = BoardDefinitionSection(BoardReadText(path)); } catch { }
                if (!ParsePvzLevelFile(path)) return;
                ModSettings.CustomLevelActive = true;
                _customLevelInit = false;
                _customWave = 0;
                _customWaveTimer = 0;
                _customExitTimer = 0;
                _customNoSpawnSaved = ModSettings.NoZombieSpawn;
                _customNoSpawnTouched = false;
                _coffeeGamble = false;
                _customWaves = (_importedWaves != null && _importedWaves.Count > 0) ? _importedWaves : DefaultWaves();
                // 基础配置：优先官方关卡模板（克隆官方全部机制），否则内置测试关卡
                object cfg;
                if (!string.IsNullOrEmpty(_importedTemplate))
                {
                    cfg = Godot.GD.Load(_importedTemplate);
                    if (cfg == null) { Bootstrap.Log("导入关卡: 官方模板加载失败 " + _importedTemplate); return; }
                    Bootstrap.Log("导入关卡: 已加载官方模板 " + _importedTemplate);
                }
                else
                {
                    cfg = CustomLevelSource.GetTestLevelConfig();
                    if (cfg == null) { Bootstrap.Log("导入关卡: 基础配置加载失败"); return; }
                }
                // 地图
                if (!string.IsNullOrEmpty(_importedMap))
                {
                    var mapF = FindFieldInfo(cfg, "map");
                    if (mapF != null && mapF.FieldType == typeof(string)) mapF.SetValue(cfg, _importedMap);
                }
                // 卡槽模式（preset/choose）
                var bm = FindFieldInfo(cfg, "_packetBankMethod");
                if (bm != null && bm.FieldType.IsEnum)
                {
                    string mode = _importedCardMode ?? "preset";
                    string enumName = mode.StartsWith("choose") ? "CHOOSE" : "PRESET";
                    try { bm.SetValue(cfg, Enum.Parse(bm.FieldType, enumName, true)); } catch { }
                }
                // 卡槽列表
                if (_importedCards != null && _importedCards.Count > 0)
                {
                    var pbl = FindFieldInfo(cfg, "packetBankList");
                    if (pbl != null && pbl.FieldType.IsArray)
                    {
                        var elem = pbl.FieldType.GetElementType();
                        var arr = System.Array.CreateInstance(elem, _importedCards.Count);
                        for (int i = 0; i < _importedCards.Count; i++)
                        {
                            var cc = GetConfig(_importedCards[i]);
                            if (cc != null) { try { arr.SetValue(cc, i); } catch { } }
                        }
                        pbl.SetValue(cfg, arr);
                    }
                }
                // 应用关卡机制（FEATURE=name），进对局开对应 MOD 功能
                if (_importedFeatures != null && _importedFeatures.Count > 0)
                {
                    foreach (var (fname, _) in _importedFeatures)
                    {
                        string fn = fname.ToUpperInvariant();
                        if (fn == "FOG") ModSettings.ForceFog = true;
                        else if (fn == "RAIN") ModSettings.ForceRain = true;
                        else if (fn == "BOSS") ModSettings.BossNoBow = true;
                        else if (fn == "SEEDRANDOM") ModSettings.SeedBankRandom = true;
                        else if (fn == "CHOOSEALL") ModSettings.CanChooseAll = true;
                        else if (fn == "NOREDLINE") ModSettings.IgnoreRedLine = true;
                        else if (fn == "NOSPAWN") ModSettings.NoZombieSpawn = true;
                        else if (fn == "WAVEPAUSE") ModSettings.WavePaused = true;
                        else if (fn == "VASERANDOM") ModSettings.VaseRandom = true;
                        else if (fn == "CONVEYOR") ModSettings.ConveyorFast = true;
                    }
                    ModSettings.Save();
                    Bootstrap.Log("导入关卡: 应用机制 " + _importedFeatures.Count + " 项");
                }
                EnterLevelWithConfig(cfg);
                Bootstrap.Log("导入关卡: 进入对局 " + FileNameNoExt(path));
            }
            catch (System.Exception ex) { Bootstrap.Log("导入关卡异常: " + ex.Message); }
        }

        /// <summary>导出图鉴数据 pvz_data.json（关卡制作器加载用）：全图鉴 id+中文名+卡层属性 + 地图清单。返回文件路径。</summary>
        public static string ExportPvzData()
        {
            try
            {
                string json = BuildPvzDataJson();
                string dir = GetExeDir();
                string path = dir + (dir.EndsWith("\\") || dir.EndsWith("/") ? "" : "\\") + "pvz_data.json";
                WriteTextGodot(path, json);
                Bootstrap.Log("导出图鉴数据: " + path);
                return path;
            }
            catch (System.Exception ex) { Bootstrap.Log("导出图鉴数据异常: " + ex.Message); return null; }
        }

        /// <summary>游戏 exe 所在目录。</summary>
        static string GetExeDir()
        {
            try { var exe = Godot.OS.GetExecutablePath(); int si = LastSlashIdx(exe); if (si > 0) return ReplaceChars(exe.Substring(0, si), '/', '\\'); } catch { }
            return Godot.ProjectSettings.GlobalizePath("user://");
        }

        /// <summary>构建图鉴数据 JSON（真中文名+属性+地图清单）。</summary>
        static string BuildPvzDataJson()
        {
            var sb = new System.Text.StringBuilder();
            sb.AppendLine("{");
            // 植物
            sb.AppendLine("  \"plants\": [");
            var pRows = new System.Collections.Generic.List<string>();
            var plants = GetPacketIds(true);
            foreach (var id in plants) { if (string.IsNullOrEmpty(id)) continue; pRows.Add("    " + DumpCardJson(id, true)); }
            sb.AppendLine(string.Join(",\n", pRows));
            sb.AppendLine("  ],");
            // 僵尸
            sb.AppendLine("  \"zombies\": [");
            var zRows = new System.Collections.Generic.List<string>();
            var zombies = GetPacketIds(false);
            foreach (var id in zombies) { if (string.IsNullOrEmpty(id)) continue; zRows.Add("    " + DumpCardJson(id, false)); }
            sb.AppendLine(string.Join(",\n", zRows));
            sb.AppendLine("  ],");
            // 地图（内置常用 + 格子数）
            sb.AppendLine("  \"maps\": [");
            var mRows = new System.Collections.Generic.List<string>();
            var maps = new (string id, string name, int cols, int rows)[]
            {
                ("Frontlawn", "前院", 9, 5),
                ("FrontlawnNight", "前院·夜晚", 9, 5),
                ("Pool", "泳池", 9, 6),
                ("PoolNight", "泳池·夜晚", 9, 6),
                ("Roof", "屋顶", 9, 5),
                ("RoofNight", "屋顶·夜晚", 9, 5),
                ("Fog", "迷雾", 9, 6),
                ("NightFog", "迷雾·夜晚", 9, 6),
                ("TreasureIslandFrontLawn", "藏宝岛前院", 9, 5),
                ("Vase", "罐子关", 9, 5),
            };
            foreach (var m in maps) mRows.Add("    { \"id\": \"" + m.id + "\", \"name\": \"" + m.name + "\", \"cols\": " + m.cols + ", \"rows\": " + m.rows + " }");
            sb.AppendLine(string.Join(",\n", mRows));
            sb.AppendLine("  ]");
            sb.AppendLine("}");
            return sb.ToString();
        }

        /// <summary>导出关卡制作器资源包（levelmaker/）：图鉴数据（真中文）+地图背景+卡牌图标。返回目录。</summary>
        public static string ExportLevelMakerAssets()
        {
            try
            {
                string lmDir = GetLevelMakerDir();
                string mapsDir = lmDir + "\\maps";
                Godot.DirAccess.MakeDirAbsolute(lmDir);
                Godot.DirAccess.MakeDirAbsolute(mapsDir);
                // 图鉴数据（真中文名）
                WriteTextGodot(lmDir + "\\pvz_data.json", BuildPvzDataJson());
                // 地图背景（游戏资源渲染保存 PNG）
                var maps = new (string id, string res)[]
                {
                    ("Frontlawn", "res://Asset/Texture/TowerDefense/Background/TowerDefenseMap/Frontlawn/Frontlawn.jpg"),
                    ("FrontlawnNight", "res://Asset/Texture/TowerDefense/Background/TowerDefenseMap/Frontlawn/FrontlawnNight.jpg"),
                    ("Pool", "res://Asset/Texture/TowerDefense/Background/TowerDefenseMap/Backyard/PoolBase.jpg"),
                    ("PoolNight", "res://Asset/Texture/TowerDefense/Background/TowerDefenseMap/Backyard/PoolBaseNight.jpg"),
                    ("Roof", "res://Asset/Texture/TowerDefense/Background/TowerDefenseMap/Roof/Roof.jpg"),
                    ("RoofNight", "res://Asset/Texture/TowerDefense/Background/TowerDefenseMap/Roof/RoofNight.jpg"),
                    ("Fog", "res://Asset/Texture/TowerDefense/Background/TowerDefenseMap/Backyard/PoolBase.jpg"),
                    ("NightFog", "res://Asset/Texture/TowerDefense/Background/TowerDefenseMap/Backyard/PoolBaseNight.jpg"),
                    ("TreasureIslandFrontLawn", "res://Asset/Texture/TowerDefense/Background/TowerDefenseMap/TreasureIsland/TreasureIslandFrontlawn.jpg"),
                    ("Vase", "res://Asset/Texture/TowerDefense/Background/TowerDefenseMap/Frontlawn/Frontlawn.jpg"),
                };
                int okMaps = 0;
                foreach (var m in maps)
                {
                    try
                    {
                        var tex = Godot.GD.Load<Godot.Texture2D>(m.res);
                        if (tex != null && GodotObject.IsInstanceValid(tex))
                        {
                            var img = tex.GetImage();
                            if (img != null) { img.SavePng(mapsDir + "\\" + m.id + ".png"); okMaps++; }
                        }
                    }
                    catch { }
                }
                // 卡牌图标（游戏内渲染分帧导出）
                StartIconExport();
                Bootstrap.Log("导出制作器资源包: " + lmDir + " 地图" + okMaps + "张");
                return lmDir;
            }
            catch (System.Exception ex) { Bootstrap.Log("导出制作器资源包异常: " + ex.Message); return null; }
        }

        static string GetLevelMakerDir()
        {
            string dir = GetExeDir();
            return dir + (dir.EndsWith("\\") || dir.EndsWith("/") ? "" : "\\") + "levelmaker";
        }

        /// <summary>递归收集官方关卡配置 .tres 到清单行。</summary>
        static void CollectOfficialTres(string dir, string chapter, System.Collections.Generic.List<string> rows)
        {
            var da = Godot.DirAccess.Open(dir);
            if (da == null) return;
            var files = da.GetFiles();
            for (int i = 0; i < files.Length; i++)
            {
                var f = files[i];
                if (f.EndsWith(".tres", StringComparison.OrdinalIgnoreCase))
                {
                    string id = FileNameNoExt(f);
                    rows.Add("    { \"id\": \"" + EscapeJson(id) + "\", \"name\": \"" + EscapeJson(chapter + " / " + id) + "\", \"path\": \"" + EscapeJson(dir + "/" + f) + "\" }");
                }
            }
            var dirs = da.GetDirectories();
            for (int i = 0; i < dirs.Length; i++)
                CollectOfficialTres(dir + "/" + dirs[i], chapter, rows);
        }

        /// <summary>导出官方关卡清单 official_levels.json（制作器「官方模板」下拉用）。返回路径。</summary>
        public static string ExportOfficialLevelList()
        {
            try
            {
                var rows = new System.Collections.Generic.List<string>();
                string baseDir = "res://Asset/Config/Level/TowerDefense";
                var chapters = new[] { "Chapter1", "Chapter2", "Chapter3", "Chapter4", "Chapter5", "Chapter6", "Chapter7", "Chapter8", "Chapter9", "Challenge", "MiniGames", "IZM", "IZM2", "Survival", "Quiz", "Shooting", "Vase" };
                foreach (var ch in chapters)
                    CollectOfficialTres(baseDir + "/" + ch, ch, rows);
                var sb = new System.Text.StringBuilder();
                sb.AppendLine("[");
                sb.AppendLine(string.Join(",\n", rows));
                sb.AppendLine("]");
                string path = GetLevelMakerDir() + "\\official_levels.json";
                WriteTextGodot(path, sb.ToString());
                Bootstrap.Log("导出官方关卡清单: " + rows.Count + " 关 -> " + path);
                return path;
            }
            catch (System.Exception ex) { Bootstrap.Log("导出官方关卡清单异常: " + ex.Message); return null; }
        }

    }
}
