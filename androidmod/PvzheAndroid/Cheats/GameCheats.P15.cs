using System;
using System.Reflection;
using Godot;

namespace PvzheMod
{
    public static partial class GameCheats
    {
        

        
        
        public static int NetGetPlantReady()
        {
            try
            {
                var tdm = GetTdmInstance();
                if (tdm == null) return -1;
                var control = GetBattleControl(tdm);
                if (control == null) return -1;
                var wave = FindWaveFeatureInstance(control);
                if (wave == null) return -1;
                object v = FindFieldVal(wave, "readySetPlantOver");
                if (v is bool b) return b ? 1 : 0;
            }
            catch { }
            return -1;
        }

        
        
        
        
        public static bool NetIsSceneLoading()
        {
            try
            {
                var root = GetTreeRoot();
                return root != null && IsSceneLoadingFast(root);
            }
            catch { return false; }
        }

        
        
        
        
        public static bool ShouldBlockClientAward()
        {
            try
            {
                if (NetSession.State == NetState.Offline) return false;   
                if (!NetSession.InRoom) return false;
                return !NetSession.IsHost;                                
            }
            catch { return false; }
        }

        
        public static bool NetIsInBattleLevel()
        {
            try
            {
                var tdm = GetTdmInstance();
                if (tdm == null) return false;
                var control = GetBattleControl(tdm);
                if (control == null) return false;
                return FindWaveFeatureInstance(control) != null;
            }
            catch { return false; }
        }

        
        
        
        
        
        
        
        
        
        public static bool NetZeroLocalSpawns()
        {
            try
            {
                var tdm = GetTdmInstance();
                if (tdm == null) return false;
                object control = GetBattleControl(tdm);
                if (control == null) return false;
                object wave = FindWaveFeatureInstance(control);
                if (wave == null) return false;
                var cfg = FindPropOrFieldVal(wave, "config");
                if (cfg == null) return false;
                var waveArr = FindPropOrFieldVal(cfg, "wave");       
                if (!(waveArr is System.Collections.IEnumerable waveEnum)) return false;

                int changed = 0;
                foreach (var waveObj in waveEnum)
                {
                    if (waveObj == null) continue;
                    var spawnList = FindFieldVal(waveObj, "spawn");
                    if (spawnList == null) spawnList = FindPropOrFieldVal(waveObj, "spawn");
                    if (!(spawnList is System.Collections.IEnumerable spawnEnum)) continue;
                    foreach (var spawnObj in spawnEnum)
                    {
                        if (spawnObj == null) continue;
                        try
                        {
                            var st = spawnObj.GetType();
                            const System.Reflection.BindingFlags BF =
                                System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;

                            
                            var numF = st.GetField("num", BF) ?? st.GetField("Num", BF);
                            if (numF != null)
                            {
                                object raw = numF.GetValue(spawnObj);
                                int cv = raw is int iv ? iv : (raw is double dv ? (int)dv : -1);
                                if (cv == 0) continue;
                                if (!_netSpawnBackup.ContainsKey(spawnObj))
                                    _netSpawnBackup[spawnObj] = new NetSpawnNum { F = numF, Orig = cv };
                                if (numF.FieldType == typeof(double)) numF.SetValue(spawnObj, 0.0);
                                else numF.SetValue(spawnObj, 0);
                                changed++;
                                continue;
                            }

                            var numP = st.GetProperty("num", BF) ?? st.GetProperty("Num", BF);
                            if (numP != null && numP.CanWrite)
                            {
                                object raw = numP.GetValue(spawnObj);
                                int cv = raw is int iv2 ? iv2 : (raw is double dv2 ? (int)dv2 : -1);
                                if (cv == 0) continue;
                                if (!_netSpawnBackup.ContainsKey(spawnObj))
                                    _netSpawnBackup[spawnObj] = new NetSpawnNum { P = numP, Orig = cv };
                                if (numP.PropertyType == typeof(double)) numP.SetValue(spawnObj, 0.0);
                                else numP.SetValue(spawnObj, 0);
                                changed++;
                            }
                        }
                        catch { }
                    }
                }
                if (changed > 0)
                {
                    _netWaveZeroed = true;
                    Bootstrap.Log("联机镜像: 客机本关刷怪已清零（" + changed + " 处），僵尸全部由房主同步");
                }
                return changed > 0;
            }
            catch { return false; }
        }

        static bool _netWaveZeroed;

        
        sealed class NetSpawnNum
        {
            public System.Reflection.FieldInfo F;
            public System.Reflection.PropertyInfo P;
            public int Orig;
        }

        static readonly System.Collections.Generic.Dictionary<object, NetSpawnNum> _netSpawnBackup =
            new System.Collections.Generic.Dictionary<object, NetSpawnNum>();

        
        
        public static void NetWaveSpawnsRestore()
        {
            try
            {
                if (_netSpawnBackup.Count == 0) { _netWaveZeroed = false; return; }
                int n = 0;
                foreach (var kv in _netSpawnBackup)
                {
                    var b = kv.Value;
                    if (b == null) continue;
                    try
                    {
                        if (b.F != null)
                        {
                            if (b.F.FieldType == typeof(double)) b.F.SetValue(kv.Key, (double)b.Orig);
                            else b.F.SetValue(kv.Key, b.Orig);
                            n++;
                        }
                        else if (b.P != null && b.P.CanWrite)
                        {
                            if (b.P.PropertyType == typeof(double)) b.P.SetValue(kv.Key, (double)b.Orig);
                            else b.P.SetValue(kv.Key, b.Orig);
                            n++;
                        }
                    }
                    catch { }
                }
                _netSpawnBackup.Clear();
                _netWaveZeroed = false;
                if (n > 0) Bootstrap.Log("联机镜像: 已还原本地刷怪数量（" + n + " 处）");
            }
            catch { }
        }

        
        public static bool NetWaveZeroed { get { return _netWaveZeroed; } }

        static bool _netNoWaves;

        
        public static bool NetNoLocalWavesOn { get { return _netNoWaves; } }

        
        
        
        
        
        
        
        
        
        
        public static bool NetNoLocalWaves(bool on)
        {
            if (on == _netNoWaves) return true;      
            if (!on)
            {
                _netNoWaves = false;
                NetWaveSpawnsRestore();
                return true;
            }

            bool haveWave = false;
            try
            {
                var tdm = GetTdmInstance();
                if (tdm != null)
                {
                    var control = GetBattleControl(tdm);
                    var wave = control != null ? FindWaveFeatureInstance(control) : null;
                    if (wave != null)
                    {
                        SetPropOrField(wave, "waveStart", false);
                        SetPropOrField(wave, "awaitSpawn", false);
                        haveWave = true;
                    }
                }
            }
            catch { }

            NetZeroLocalSpawns();                   

            if (haveWave)
            {
                _netNoWaves = true;
                Bootstrap.Log("联机镜像: 客机波次已停用（不刷怪、不推进），僵尸全由房主同步");
            }
            return haveWave;
        }

        
        
        public static bool NetGetNodeCharmed(Node2D n)
        {
            try
            {
                if (n == null) return false;
                string[] names = { "charm", "charmed", "isCharm", "isCharmed", "mindControl", "isMindControl" };
                for (int i = 0; i < names.Length; i++)
                {
                    object v = FindPropOrFieldVal(n, names[i]);
                    if (v is bool b) return b;
                }
            }
            catch { }
            return false;
        }

        
        
        
        
        public static bool NetSetWaveIndex(int waveIndex)
        {
            try
            {
                if (waveIndex < 0) return false;
                var tdm = GetTdmInstance();
                if (tdm == null) return false;
                var control = GetBattleControl(tdm);
                if (control == null) return false;
                var wave = FindWaveFeatureInstance(control);
                if (wave == null) return false;

                if (!NetSession.IsHost)
                {
                    int total = NetGetWaveTotal(wave);
                    if (total > 1 && waveIndex >= total)
                    {
                        if (!_netWaveClampLogged)
                        {
                            _netWaveClampLogged = true;
                            Bootstrap.Log("联机镜像: 客机波次夹到 " + (total - 1) + "（总 " + total + " 波），避免客机自行通关弹奖杯");
                        }
                        waveIndex = total - 1;
                    }
                }

                var cur = FindFieldVal(wave, "currentWave");
                if (cur != null && System.Convert.ToInt32(cur) == waveIndex) return true;
                SetPropOrField(wave, "currentWave", waveIndex);
                return true;
            }
            catch { return false; }
        }

        static bool _netWaveClampLogged;

        
        static int NetGetWaveTotal(object wave)
        {
            try
            {
                var cfg = FindPropOrFieldVal(wave, "config");
                if (cfg != null)
                {
                    var arr = FindPropOrFieldVal(cfg, "wave");
                    if (arr is System.Collections.ICollection col && col.Count > 0) return col.Count;
                }
                string[] names = { "totalWave", "maxWave", "waveCount", "totalWaves", "allWaveCount" };
                for (int i = 0; i < names.Length; i++)
                {
                    object v = FindPropOrFieldVal(wave, names[i]);
                    if (v is int n && n > 0) return n;
                }
            }
            catch { }
            return -1;
        }

static MethodInfo _netGetSun, _netSetSun;

        
        public static long NetGetSun()
        {
            try
            {
                var tdm = GetTdmInstance();
                if (tdm == null) return -1;
                if (_netGetSun == null) _netGetSun = tdm.GetType().GetMethod("GetSun", Type.EmptyTypes);
                if (_netGetSun == null) return -1;
                return System.Convert.ToInt64(_netGetSun.Invoke(tdm, null));
            }
            catch { return -1; }
        }

        
        public static bool NetSetSun(long v)
        {
            try
            {
                if (v < 0) v = 0;
                var tdm = GetTdmInstance();
                if (tdm == null) return false;
                if (_netSetSun == null) _netSetSun = tdm.GetType().GetMethod("SetSun", new Type[] { typeof(long) });
                if (_netSetSun == null) return false;
                _netSetSun.Invoke(tdm, new object[] { v });
                return true;
            }
            catch { return false; }
        }

        
        public static bool NetInBattle()
        {
            try
            {
                var tdm = GetTdmInstance();
                return tdm != null && GetBattleControl(tdm) != null;
            }
            catch { return false; }
        }

        
        public static int NetGetWave()
        {
            try
            {
                var tdm = GetTdmInstance();
                if (tdm == null) return -1;
                var control = GetBattleControl(tdm);
                if (control == null) return -1;
                var wave = FindWaveFeatureInstance(control);
                if (wave == null) return -1;
                var v = FindFieldVal(wave, "currentWave");
                if (v == null) return -1;
                return System.Convert.ToInt32(v);
            }
            catch { return -1; }
        }

        
        public static int NetGetZombieCount()
        {
            try { return _zombieCache != null ? _zombieCache.Count : -1; }
            catch { return -1; }
        }

        

        public static string NetUserLevelDir(string key)
        {
            if (string.IsNullOrEmpty(key)) return "";
            if (key.StartsWith("DailyLevel-", System.StringComparison.Ordinal)) return "user://DailyLevel";
            if (key.StartsWith("OnlineLevel-", System.StringComparison.Ordinal)) return "user://OnlineLevel";
            return "";
        }

        
        
        
        
        static bool NetSafeLevelKey(string key)
        {
            if (string.IsNullOrEmpty(key)) return false;
            if (key.Length > 120) return false;
            if (key == "." || key == "..") return false;
            if (key.Contains("..")) return false;
            for (int i = 0; i < key.Length; i++)
            {
                char c = key[i];
                if (c == '/' || c == '\\' || c == ':' || c == '*' || c == '?'
                    || c == '"' || c == '<' || c == '>' || c == '|') return false;
                if (c < 32) return false;
            }
            return true;
        }

        
        
        
        public static string NetUserLevelPath(string key)
        {
            string dir = NetUserLevelDir(key);
            if (dir.Length == 0 || !NetSafeLevelKey(key)) return "";
            string direct = dir + "/" + key + ".json";
            try
            {
                if (Godot.FileAccess.FileExists(direct)) return direct;
                var da = Godot.DirAccess.Open(dir);
                if (da != null)
                {
                    var files = da.GetFiles();
                    for (int i = 0; i < files.Length; i++)
                    {
                        string fn = files[i];
                        if (string.IsNullOrEmpty(fn)) continue;
                        if (!fn.EndsWith(".json", System.StringComparison.OrdinalIgnoreCase)) continue;
                        string baseName = fn.Substring(0, fn.Length - 5);
                        if (string.Equals(baseName, key, System.StringComparison.OrdinalIgnoreCase))
                            return dir + "/" + fn;
                    }
                }
            }
            catch { }
            return direct;   
        }

        public static bool NetHasUserLevelFile(string key)
        {
            try
            {
                string p = NetUserLevelPath(key);
                return p.Length > 0 && Godot.FileAccess.FileExists(p);
            }
            catch { return false; }
        }

        public static string NetReadUserLevelFile(string key)
        {
            try
            {
                string p = NetUserLevelPath(key);
                if (p.Length == 0 || !Godot.FileAccess.FileExists(p)) return null;
                return Godot.FileAccess.GetFileAsString(p);
            }
            catch { return null; }
        }

        
        public static bool NetWriteUserLevelFile(string key, string text)
        {
            try
            {
                string p = NetUserLevelPath(key);
                if (p.Length == 0 || string.IsNullOrEmpty(text)) return false;
                string dir = NetUserLevelDir(key);
                if (Godot.DirAccess.Open(dir) == null)
                {
                    try { Godot.DirAccess.MakeDirRecursiveAbsolute(dir); } catch { }
                }
                var fa = Godot.FileAccess.Open(p, Godot.FileAccess.ModeFlags.Write);
                if (fa == null) return false;
                fa.StoreString(text);
                fa.Close();
                return true;
            }
            catch (System.Exception ex) { Bootstrap.Log("关卡文件写入异常 " + key + ": " + ex.Message); return false; }
        }

        
        static void WalkSaveKeys(Godot.Variant node, string chapter, System.Collections.Generic.List<string[]> outp)
        {
            try
            {
                if (node.VariantType == Variant.Type.Dictionary)
                {
                    var d = node.AsGodotDictionary();
                    string cur = chapter;
                    if (d.ContainsKey("Name"))
                    {
                        var nv = d["Name"];
                        if (nv.VariantType == Variant.Type.String)
                        {
                            string s = CleanLevelText(nv.AsString());
                            if (!string.IsNullOrEmpty(s)) cur = s;
                        }
                    }
                    if (d.ContainsKey("SaveKey"))
                    {
                        var sv = d["SaveKey"];
                        if (sv.VariantType == Variant.Type.String)
                        {
                            string key = sv.AsString();
                            if (!string.IsNullOrEmpty(key)) outp.Add(new string[] { key, cur, "" });
                        }
                    }
                    foreach (var k in d.Keys)
                    {
                        if (k.VariantType != Variant.Type.String) continue;
                        var v = d[k];
                        if (v.VariantType == Variant.Type.Dictionary || v.VariantType == Variant.Type.Array)
                            WalkSaveKeys(v, cur, outp);
                    }
                }
                else if (node.VariantType == Variant.Type.Array)
                {
                    var a = node.AsGodotArray();
                    for (int i = 0; i < a.Count; i++) WalkSaveKeys(a[i], chapter, outp);
                }
            }
            catch { }
        }

        
        
        static double NetToDouble(object v)
        {
            if (v is double d) return d;
            if (v is float f) return f;
            if (v is int i) return i;
            if (v is long l) return l;
            if (v is uint u) return u;
            if (v is short s) return s;
            if (v is byte b) return b;
            return -1;
        }
        
        public static string CleanLevelText(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            try
            {
                var sb = new System.Text.StringBuilder(s.Length);
                int depth = 0;
                for (int i = 0; i < s.Length; i++)
                {
                    char c = s[i];
                    if (c == '[') { depth++; continue; }
                    if (c == ']') { if (depth > 0) depth--; continue; }
                    if (depth > 0) continue;
                    if (c == '\n' || c == '\r' || c == '|') { sb.Append(' '); continue; }
                    sb.Append(c);
                }
                string r = sb.ToString().Trim();
                while (r.Contains("  ")) r = r.Replace("  ", " ");
                if (r.Length > 40) r = r.Substring(0, 40);
                return r;
            }
            catch { return s; }
        }
        static Node GetTreeRoot()
        {
            try
            {
                var tree = Engine.GetMainLoop();
                if (tree is SceneTree st && st.Root != null) return st.Root;
            }
            catch { }
            return null;
        }
        
        public static void ListLevelsFromDir(string userDir, System.Collections.Generic.List<string[]> outp)
        {
            try
            {
                var da = Godot.DirAccess.Open(userDir);
                if (da == null)
                {
                    
                    
                    try { Godot.DirAccess.MakeDirRecursiveAbsolute(userDir); } catch { }
                    Bootstrap.Log("选关列表: " + userDir + " 不存在（已尝试创建；需要先在游戏内下载过，或由房主推送）");
                    return;
                }
                var files = da.GetFiles();
                for (int i = 0; i < files.Length; i++)
                {
                    string fn = files[i];
                    if (string.IsNullOrEmpty(fn)) continue;
                    if (!fn.EndsWith(".json", System.StringComparison.OrdinalIgnoreCase)) continue;
                    string key = fn.Substring(0, fn.Length - 5);
                    string full = userDir + "/" + fn;
                    string name = key, desc = "";
                    try
                    {
                        var fa = Godot.FileAccess.Open(full, Godot.FileAccess.ModeFlags.Read);
                        if (fa != null)
                        {
                            string txt = fa.GetAsText();
                            fa.Close();
                            var j = new Godot.Json();
                            if (j.Parse(txt, false) == Godot.Error.Ok && j.Data.VariantType == Variant.Type.Dictionary)
                            {
                                var d = j.Data.AsGodotDictionary();
                                if (d.ContainsKey("LevelName")) name = CleanLevelText(d["LevelName"].AsString());
                                if (d.ContainsKey("Description")) desc = CleanLevelText(d["Description"].AsString());
                            }
                        }
                    }
                    catch { }
                    if (string.IsNullOrEmpty(name)) name = key;
                    outp.Add(new string[] { key, name, desc });
                }
                Bootstrap.Log("选关列表: " + userDir + " → " + outp.Count + " 关");
            }
            catch (System.Exception ex) { Bootstrap.Log("选关目录异常 " + userDir + ": " + ex.Message); }
        }
        
        
        public static System.Collections.Generic.List<string[]> ListLevels(string type)
        {
            var outp = new System.Collections.Generic.List<string[]>();
            try
            {
                if (type == "daily") { ListLevelsFromDir("user://DailyLevel", outp); return outp; }
                if (type == "online") { ListLevelsFromDir("user://OnlineLevel", outp); return outp; }

                string mode = "Adventure";
                if (type == "fun") mode = "MiniGames";
                else if (type == "challenge") mode = "Challenge";
                else if (type == "puzzle") mode = "Puzzle";
                else if (type == "survival") mode = "Survival";

                var fa = Godot.FileAccess.Open("res://Asset/Config/Level/LevelResource.json", Godot.FileAccess.ModeFlags.Read);
                if (fa == null) return outp;
                string jsonText = fa.GetAsText();
                fa.Close();
                var json = new Godot.Json();
                if (json.Parse(jsonText, false) != Godot.Error.Ok) return outp;
                if (json.Data.VariantType != Variant.Type.Dictionary) return outp;
                var root = json.Data.AsGodotDictionary();
                if (!root.ContainsKey(mode)) return outp;
                WalkSaveKeys(root[mode], "", outp);

                
                var counter = new System.Collections.Generic.Dictionary<string, int>();
                for (int i = 0; i < outp.Count; i++)
                {
                    string ch = outp[i][1];
                    int n;
                    if (!counter.TryGetValue(ch, out n)) n = 0;
                    n++;
                    counter[ch] = n;
                    outp[i][1] = string.IsNullOrEmpty(ch) ? outp[i][0] : ch + " 第" + n + "关";
                }
            }
            catch (System.Exception ex) { Bootstrap.Log("选关列表异常: " + ex.Message); }
            return outp;
        }
    }
}
