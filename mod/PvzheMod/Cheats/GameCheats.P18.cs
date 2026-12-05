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

        
        public static string NetGetLevelKey()
        {
            try
            {
                var tdm = GetTdmInstance();
                if (tdm == null) return "";
                var cfg = FindPropOrFieldVal(tdm, "currentLevelConfig");
                if (cfg != null)
                {
                    foreach (var nm in new string[] { "saveKey", "SaveKey", "name", "Name", "levelId", "LevelId", "id", "Id" })
                    {
                        var s = FindPropOrFieldVal(cfg, nm) as string;
                        if (!string.IsNullOrEmpty(s)) return s;
                    }
                }
            }
            catch { }
            return "";
        }

        
        static string NameOf(object v)
        {
            if (v == null) return "";
            if (v is string s) return s;
            try { if (v is Godot.Variant var) return var.AsString(); } catch { }
            try { if (v is int || v is long || v is uint || v is ulong || v is short || v is ushort || v is byte) return ""; } catch { }
            try { return v.ToString(); } catch { }
            return "";
        }

        static string TrimName(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            s = s.Trim();
            if (s.Length > NetConstants.MaxNickChars) s = s.Substring(0, NetConstants.MaxNickChars);
            return s;
        }

        const System.Reflection.BindingFlags AnyFlag =
            System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic |
            System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Instance;

        
        static System.Reflection.MethodInfo FindZeroArg(System.Type t, string name)
        {
            try
            {
                if (t == null) return null;
                var all = t.GetMethods(AnyFlag);
                for (int i = 0; i < all.Length; i++)
                {
                    if (all[i].Name != name) continue;
                    if (all[i].GetParameters().Length != 0) continue;
                    return all[i];
                }
            }
            catch { }
            return null;
        }

        
        static object GetGameSaveManager()
        {
            try
            {
                var t = FindType("GameSaveManager");
                if (t == null) return null;
                const System.Reflection.BindingFlags F = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static;
                try { var f = t.GetField("Instance", F); if (f != null) { var o = f.GetValue(null); if (o != null) return o; } } catch { }
                try { var p = t.GetProperty("Instance", F); if (p != null) { var o = p.GetValue(null); if (o != null) return o; } } catch { }
            }
            catch { }
            return null;
        }

        
        static string OnlyNameFromList(object list)
        {
            try
            {
                if (list == null) return "";
                if (list is string ss) return TrimName(ss);
                var arr = list as System.Collections.IEnumerable;
                if (arr == null) return "";
                string first = "";
                int n = 0;
                foreach (var item in arr)
                {
                    n++;
                    if (n > 2) return "";
                    string s = TrimName(NameOf(item));
                    if (string.IsNullOrEmpty(s)) return "";
                    if (first.Length == 0) first = s;
                }
                return n == 1 ? first : "";
            }
            catch { }
            return "";
        }

        
        public static string NetGetSaveName()
        {
            string diag;
            return NetGetSaveNameEx(out diag);
        }

        
        
        
        
        
        
        
        
        public static string NetGetSaveNameEx(out string diag)
        {
            
            string fromConfig = "", fromCurrent = "", fromList = "", fromDir = "";
            diag = "";
            var gsm = GetGameSaveManager();
            if (gsm == null) diag += "GameSaveManager=null; ";
            else
            {
                var t = gsm.GetType();

                string[] mnames = { "GetUserCurrent", "_GetUserCurrentSafe" };
                for (int i = 0; i < mnames.Length; i++)
                {
                    try
                    {
                        var m = FindZeroArg(t, mnames[i]);
                        if (m == null) continue;
                        string s = TrimName(NameOf(m.Invoke(gsm, null)));
                        diag += mnames[i] + "=" + s + "; ";
                        if (!string.IsNullOrEmpty(s) && fromCurrent.Length == 0) fromCurrent = s;
                    }
                    catch (System.Exception ex) { diag += mnames[i] + "!=" + ex.GetType().Name + "; "; }
                }

                string[] holders = { "config", "gameConfig" };
                for (int i = 0; i < holders.Length; i++)
                {
                    try
                    {
                        var cfg = FindPropOrFieldVal(gsm, holders[i]);
                        if (cfg == null) continue;
                        string s = TrimName(NameOf(FindPropOrFieldVal(cfg, "userCurrent")));
                        diag += holders[i] + ".userCurrent=" + s + "; ";
                        if (!string.IsNullOrEmpty(s) && fromConfig.Length == 0) fromConfig = s;
                    }
                    catch { }
                }

                try
                {
                    var m = FindZeroArg(t, "GetUserList");
                    if (m != null)
                    {
                        string one = OnlyNameFromList(m.Invoke(gsm, null));
                        diag += "GetUserList=" + one + "; ";
                        if (!string.IsNullOrEmpty(one)) fromList = one;
                    }
                }
                catch { }
            }

            
            try
            {
                string basePath = Godot.ProjectSettings.GlobalizePath("user://Progress");
                if (!string.IsNullOrEmpty(basePath) && System.IO.Directory.Exists(basePath))
                {
                    var dirs = System.IO.Directory.GetDirectories(basePath);
                    string best = null;
                    ulong bestT = 0;
                    for (int i = 0; i < dirs.Length; i++)
                    {
                        string n = System.IO.Path.GetFileName(dirs[i]);
                        if (string.IsNullOrEmpty(n)) continue;
                        ulong tt = 0;
                        
                        try { tt = Godot.FileAccess.GetModifiedTime(dirs[i].Replace('\\', '/')); } catch { }
                        if (best == null || tt > bestT) { best = n; bestT = tt; }
                    }
                    if (!string.IsNullOrEmpty(best)) fromDir = TrimName(best);
                    diag += "dir=" + (best ?? "") + "(" + dirs.Length + "); ";
                }
            }
            catch { }

            
            diag = "config=" + fromConfig + "; current=" + fromCurrent + "; list=" + fromList + "; dir=" + fromDir + "; " + diag;
            if (!string.IsNullOrEmpty(fromConfig)) return fromConfig;
            if (!string.IsNullOrEmpty(fromCurrent)) return fromCurrent;
            if (!string.IsNullOrEmpty(fromList)) return fromList;
            return fromDir;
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

    }
}
