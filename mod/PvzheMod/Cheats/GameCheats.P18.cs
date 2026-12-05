using System;
using System.Reflection;
using Godot;

namespace PvzheMod
{
    public static partial class GameCheats
    {
        // ================= M4b：客机波次跟随房主 =================

        /// <summary>M4b：本机是否已完成"选卡"阶段（游戏自己的 readySetPlantOver 标志）。
        /// 返回 -1 = 还没进关卡/读不到（等价于"未准备"），0 = 选卡中，1 = 已选好。</summary>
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

        /// <summary>联机：当前是否在加载/切场景。
        /// 房主“离开战斗就自动结束对局”的判定必须把这段跳过 ——
        /// 在线/每日关卡装填很慢，旧逻辑会在装填期间误判“房主已离开战斗”，
        /// 5 秒后自动结束对局 → 客机立刻看到「房主退出」（用户实际报过）。</summary>
        public static bool NetIsSceneLoading()
        {
            try
            {
                var root = GetTreeRoot();
                return root != null && IsSceneLoadingFast(root);
            }
            catch { return false; }
        }

        /// <summary>Patcher 注入到 levelControl.AwardCreate 开头：返回 true 就直接 return（不结算）。
        /// ★ 客机不自己弹通关奖杯：游戏的胜利判定是“到末波 + 场上无僵尸”，
        ///   而客机的僵尸全是镜像的（会被打光）→ 一到末波客机就自己弹奖杯。
        ///   通关只由房主判定；房主结算后会自动结束对局、双方回主菜单。</summary>
        public static bool ShouldBlockClientAward()
        {
            try
            {
                if (NetSession.State == NetState.Offline) return false;   // 单机照常结算
                if (!NetSession.InRoom) return false;
                return !NetSession.IsHost;                                // 联机中的客机：不结算
            }
            catch { return false; }
        }

        /// <summary>M4b：本机是否正处于塔防战斗关卡里（房主用它自动结束对局）。</summary>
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

        /// <summary>M4b：把客机本关**所有波次**的刷怪数量改成 0。
        /// 客机不再刷任何僵尸（僵尸全部由房主同步过来），但**波次流程本身照常跑** ——
        /// 进度条、波次旗子、波次计数显示都正常。
        ///
        /// ★ 上一版是直接掐掉波次处理（debugWavePaused / waveStart=false / awaitSpawn=false），
        ///   结果连波次显示一起没了（用户反馈「波次在客机不显示」）。
        ///   现在改成从"刷什么"下手，不碰波次流程本身。
        /// 首次清零时会把原值快照下来，NetWaveSpawnsRestore() 可以完整还原。
        /// 返回是否至少改了一处（无改动 / 读不到都返回 false）。</summary>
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
                var waveArr = FindPropOrFieldVal(cfg, "wave");       // get_wave 属性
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

                            // num 是小写 Int32 字段（0.26 实测）；兜底大写 Num / 同名的 double 与属性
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

        /// <summary>被清零的刷怪项：记住成员与原始数量，退出联机时原样写回。</summary>
        sealed class NetSpawnNum
        {
            public System.Reflection.FieldInfo F;
            public System.Reflection.PropertyInfo P;
            public int Orig;
        }

        static readonly System.Collections.Generic.Dictionary<object, NetSpawnNum> _netSpawnBackup =
            new System.Collections.Generic.Dictionary<object, NetSpawnNum>();

        /// <summary>把被 NetZeroLocalSpawns 清零的刷怪数量还原回原值。
        /// 退出联机 / 对局结束时必须调用，否则之后单机玩同一关会一个僵尸都不刷。</summary>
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

        /// <summary>客机本关刷怪是否已清零（面板显示用）。</summary>
        public static bool NetWaveZeroed { get { return _netWaveZeroed; } }

        static bool _netNoWaves;

        /// <summary>客机是否处于「不跑自己的波次」状态。</summary>
        public static bool NetNoLocalWavesOn { get { return _netNoWaves; } }

        /// <summary>M4g：客机**完全不跑自己的波次**（僵尸全部由房主同步）。
        /// 做两件事，且只在开关变化时做一次（不重复扫、不反复写，避免和游戏抢状态）：
        ///   ① 快照并清零本关所有波次的刷怪数量 → 客机一个僵尸都不会自己刷出来
        ///   ② Wave feature 的 <c>waveStart</c> / <c>awaitSpawn</c> 置 false → 客机波次不再自己推进
        ///
        /// ★ 故意**不碰** <c>CommandManager.debugWavePaused</c>：
        ///   那个开关会让 <c>WavePhysicsProcess</c> 整段被跳过，而客机的
        ///   <c>readySetPlantOver</c>（准备门禁唯一信号）很可能就在那段里置位 ——
        ///   一旦被跳过，客机的准备状态永远是“没选好”，准备门禁直接卡死。
        /// ★ 不还原 waveStart/awaitSpawn（关卡重载会重建这些对象），只还原刷怪数量。</summary>
        public static bool NetNoLocalWaves(bool on)
        {
            if (on == _netNoWaves) return true;      // 幂等：状态没变什么都不做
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

            NetZeroLocalSpawns();                   // 刷怪清零（内部有快照 + 去重）

            if (haveWave)
            {
                _netNoWaves = true;
                Bootstrap.Log("联机镜像: 客机波次已停用（不刷怪、不推进），僵尸全由房主同步");
            }
            return haveWave;
        }

        /// <summary>M4：读一个实体是不是"魅惑/我方"状态（同步时要带过去，否则镜像出来阵营是错的）。
        /// 只读布尔语义的字段名，不去猜 camp/side 这类数值阵营字段（猜错反而更糟）。</summary>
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

        /// <summary>M4b：把本机波次号对齐到房主的波次（两边进度/显示一致）。
        /// ★ 客机会被夹到“倒数第二波”：游戏的胜利判定是“到末波 + 场上无僵尸”，
        ///   而客机的僵尸全是镜像的（会被打光）→ 一到末波客机就自己弹通关奖杯。
        ///   通关只应该由房主判定（房主结算后会自动结束对局、双方回主菜单）。</summary>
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

        /// <summary>本关总波数（读不到返回 -1）。优先 config.wave 数组长度，兜底 wave 对象上的几个常见总波数字段。</summary>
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

        /// <summary>联机：当前关卡标识（saveKey/name/levelId 依次尝试；读不到返回空串）。</summary>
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

        /// <summary>把任意（string / Godot.Variant）值转成名字文本；数字类返回空。</summary>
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

        /// <summary>按名字找无参方法（避开 GetMethod(name, binder, types, modifiers) —— AOT 下会被裁）。</summary>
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

        /// <summary>联机：取 GameSaveManager 单例（游戏的多用户存档管理器）。</summary>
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

        /// <summary>从用户列表（string[]/List/Godot 数组）里取出唯一名字（多于一个则放弃）。</summary>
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

        /// <summary>联机：玩家昵称来源 = 游戏存档名（读不到返回空串，调用方兜底）。</summary>
        public static string NetGetSaveName()
        {
            string diag;
            return NetGetSaveNameEx(out diag);
        }

        /// <summary>
        /// 联机：玩家昵称来源 = 游戏存档名。顺序：
        /// ① GameSaveManager.Instance.GetUserCurrent() / _GetUserCurrentSafe()
        /// ② config.userCurrent
        /// ③ GetUserList()（只有一个用户时）
        /// ④ user://Progress/&lt;用户名&gt;/ 目录名
        /// diag 输出每个来源的取值，便于排查（/cmd?name=NetNames）。
        /// </summary>
        public static string NetGetSaveNameEx(out string diag)
        {
            // 收集所有来源后再决策（不提前返回，便于 NetNames 排查到底哪一个才对）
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

            // 存档目录名：user://Progress/<用户名>/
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
                        // ★ AOT 裁剪会移除 System.IO.Directory.GetLastWriteTime → 用 Godot 的（unix 秒）
                        try { tt = Godot.FileAccess.GetModifiedTime(dirs[i].Replace('\\', '/')); } catch { }
                        if (best == null || tt > bestT) { best = n; bestT = tt; }
                    }
                    if (!string.IsNullOrEmpty(best)) fromDir = TrimName(best);
                    diag += "dir=" + (best ?? "") + "(" + dirs.Length + "); ";
                }
            }
            catch { }

            // 优先级：存档里持久化的当前用户 > 管理器当前用户 > 唯一用户 > 存档目录名
            diag = "config=" + fromConfig + "; current=" + fromCurrent + "; list=" + fromList + "; dir=" + fromDir + "; " + diag;
            if (!string.IsNullOrEmpty(fromConfig)) return fromConfig;
            if (!string.IsNullOrEmpty(fromCurrent)) return fromCurrent;
            if (!string.IsNullOrEmpty(fromList)) return fromList;
            return fromDir;
        }

        /// <summary>联机选关：去掉富文本标签（如 [rainbow freq=1 …]）与换行。</summary>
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

        /// <summary>联机选关：扫描 user:// 下的关卡 json（每日/在线），取 key + 中文关卡名 + 说明。</summary>
        public static void ListLevelsFromDir(string userDir, System.Collections.Generic.List<string[]> outp)
        {
            try
            {
                var da = Godot.DirAccess.Open(userDir);
                if (da == null)
                {
                    // 目录还不存在（新号 / 手机上从没下载过每日-在线关卡）→
                    // 建出来，这样房主推过来的关卡文件有地方落盘；列表这次还是空的。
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
