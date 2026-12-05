using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Threading.Tasks;
using Godot;

namespace PvzheMod
{
    /// <summary>
    /// 0.33 禅境花园（ZenGarden）修改。
    /// 花园状态存在用户存档的 "ZenGarden" 键（JSON），运行中的界面由 ZenGardenScreen.Session.State 持有。
    /// 进花园时直接改运行中的 State 并保存；不在花园时读存档 → 改 → 写回（下次进花园生效）。
    /// 全部通过反射调用游戏类型（本 MOD 不直接引用主程序集）。
    /// </summary>
    public static partial class GameCheats
    {
        const int GardenBig = 1000000000;

        static Type _zgScreenType;
        static Type _zgSessionType;
        static Type _zgStateType;
        static Type _zgKindType;
        static Type _zgHabitatType;

        static void GardenInitTypes()
        {
            if (_zgScreenType != null) return;
            _zgScreenType = FindType("ZenGardenScreen");
            _zgSessionType = FindType("ZenGardenSession");
            _zgStateType = FindType("ZenGardenState");
            _zgKindType = FindType("ZenGardenKind");
            _zgHabitatType = FindType("ZenGardenHabitat");
        }

        static long GardenNow()
        {
            try { return DateTimeOffset.UtcNow.ToUnixTimeSeconds(); }
            catch { return 0; }
        }

        // ================= 运行中花园（场景里的 ZenGardenScreen） =================

        static Node GardenFindScreen(Node root)
        {
            if (root == null || !GodotObject.IsInstanceValid(root)) return null;
            try
            {
                if (root.GetType().Name == "ZenGardenScreen") return root;
                var children = root.GetChildren(false);
                for (int i = 0; i < children.Count; i++)
                {
                    var c = children[i] as Node;
                    if (c == null) continue;
                    var r = GardenFindScreen(c);
                    if (r != null) return r;
                }
            }
            catch { }
            return null;
        }

        static object GardenScreen() { return GardenFindScreen(GetTreeRoot()); }

        static object GardenSessionLive()
        {
            var screen = GardenScreen();
            return screen == null ? null : FindPropOrFieldVal(screen, "Session");
        }

        static object GardenStateLive()
        {
            var s = GardenSessionLive();
            return s == null ? null : FindPropOrFieldVal(s, "State");
        }

        // ================= 基础反射工具 =================

        static object GardenEnumByName(Type enumType, string name)
        {
            try
            {
                // ★ AOT：不用 Enum.GetValues/Enum.Parse（可能被裁），直接取枚举的静态字段
                var f = enumType.GetField(name, BindingFlags.Public | BindingFlags.Static);
                if (f != null) return f.GetValue(null);
            }
            catch { }
            return null;
        }

        /// <summary>AOT 安全的 object→string（Convert.ToString(object) 在游戏 AOT 裁剪里不存在）。</summary>
        static string GardenStr(object v)
        {
            if (v == null) return "";
            var s = v as string;
            if (s != null) return s;
            try { return v.ToString(); } catch { return ""; }
        }

        /// <summary>AOT 安全的 object→int（Convert.ToInt32(object) 可能被裁）。</summary>
        static int GardenIntOf(object v)
        {
            if (v == null) return 0;
            if (v is int i) return i;
            if (v is long l) return (int)l;
            if (v is short sh) return sh;
            if (v is byte by) return by;
            if (v is float f) return (int)f;
            if (v is double d) return (int)d;
            if (v is bool b) return b ? 1 : 0;
            int n;
            if (int.TryParse(GardenStr(v), out n)) return n;
            return 0;
        }

        /// <summary>AOT 安全的 object→long。</summary>
        static long GardenLongOf(object v)
        {
            if (v == null) return 0;
            if (v is long l) return l;
            if (v is int i) return i;
            if (v is short sh) return sh;
            if (v is byte by) return by;
            if (v is float f) return (long)f;
            if (v is double d) return (long)d;
            long n;
            if (long.TryParse(GardenStr(v), out n)) return n;
            return 0;
        }

        /// <summary>枚举数值（读 value__，不依赖 Convert/Enum API）。</summary>
        static int GardenEnumNumber(object e)
        {
            if (e == null) return 0;
            try
            {
                var f = e.GetType().GetField("value__", BindingFlags.Public | BindingFlags.Instance);
                if (f != null) return GardenIntOf(f.GetValue(e));
            }
            catch { }
            return 0;
        }

        static bool GardenBool(object v) { return v is bool b && b; }

        static int GardenInt(object obj, string name)
        {
            try { return GardenIntOf(FindPropOrFieldVal(obj, name)); }
            catch { return 0; }
        }

        static long GardenLong(object obj, string name)
        {
            try { return GardenLongOf(FindPropOrFieldVal(obj, name)); }
            catch { return 0; }
        }

        static string GardenFloatText(object obj, string name)
        {
            try
            {
                var v = FindPropOrFieldVal(obj, name);
                if (v == null) return "0";
                string s = GardenStr(v);
                return s.Replace(',', '.');
            }
            catch { return "0"; }
        }

        static IList GardenPlantList(object state)
        {
            try { return FindPropOrFieldVal(state, "Plants") as IList; }
            catch { return null; }
        }

        static object GardenCatalogDict()
        {
            try
            {
                var rmT = FindType("ResourceManager");
                if (rmT == null) return null;
                var rm = GetSingleton(rmT);
                if (rm == null) return null;
                return FindPropOrFieldVal(rm, "GardenPlants");
            }
            catch { return null; }
        }

        /// <summary>花园植物目录（packet id + 配置对象）。</summary>
        static List<KeyValuePair<string, object>> GardenCatalog()
        {
            var result = new List<KeyValuePair<string, object>>();
            var dict = GardenCatalogDict();
            if (dict == null) return result;
            try
            {
                if (dict is IEnumerable en)
                {
                    foreach (var kv in en)
                    {
                        var k = FindPropOrFieldVal(kv, "Key") as string;
                        var v = FindPropOrFieldVal(kv, "Value");
                        if (!string.IsNullOrEmpty(k) && v != null)
                            result.Add(new KeyValuePair<string, object>(k, v));
                    }
                }
            }
            catch { }
            return result;
        }

        static bool _gardenResRequested;

        /// <summary>玩法资源未就绪时，让游戏自己异步加载（花园目录在 LoadFullGameplayResources 里填充）。
        /// ★ 0.33 实测：headless/主菜单早期需要主动触发，否则花园目录一直是空的；游戏内部会自己记录加载错误但不影响流程。</summary>
        static void GardenRequestResources()
        {
            try
            {
                if (_gardenResRequested) return;
                var rmT = FindType("ResourceManager");
                var rm = rmT == null ? null : GetSingleton(rmT);
                if (rm == null) return;
                var m = FindMethodExact(rm.GetType(), "EnsureFullGameplayResourcesReadyAsync", Type.EmptyTypes);
                if (m == null) return;
                m.Invoke(rm, null);
                _gardenResRequested = true;
                Bootstrap.Log("花园: 已请求加载玩法资源");
            }
            catch { }
        }

        static object GardenHabitatOf(object packetConfig)
        {
            try
            {
                if (_zgSessionType == null) return null;
                var m = FindMethodExact(_zgSessionType, "Habitat", new Type[] { packetConfig.GetType() });
                if (m == null)
                {
                    foreach (var cand in _zgSessionType.GetMethods(BindingFlags.Public | BindingFlags.Static))
                    {
                        if (cand.Name == "Habitat" && cand.GetParameters().Length == 1) { m = cand; break; }
                    }
                }
                return m == null ? null : m.Invoke(null, new object[] { packetConfig });
            }
            catch { return null; }
        }

        static int GardenCapacity(object kind)
        {
            try
            {
                var m = _zgStateType.GetMethod("Capacity", BindingFlags.Public | BindingFlags.Static);
                if (m == null) return 0;
                return GardenIntOf(m.Invoke(null, new object[] { kind }));
            }
            catch { return 0; }
        }

        static object GardenCurrentKind(object state)
        {
            try { return FindPropOrFieldVal(state, "CurrentGarden"); }
            catch { return null; }
        }

        static bool GardenSlotTaken(IList plants, object kind, int slot)
        {
            if (plants == null) return false;
            for (int i = 0; i < plants.Count; i++)
            {
                var p = plants[i];
                try
                {
                    var g = FindPropOrFieldVal(p, "Garden");
                    var s = FindPropOrFieldVal(p, "Slot");
                    if (g != null && Equals(g, kind) && s != null && GardenIntOf(s) == slot) return true;
                }
                catch { }
            }
            return false;
        }

        static object GardenAddPlant(object state, string packetId, object kind)
        {
            try
            {
                object cfg = null;
                foreach (var kv in GardenCatalog())
                {
                    if (kv.Key == packetId) { cfg = kv.Value; break; }
                }
                if (cfg == null) return null;
                var habitat = GardenHabitatOf(cfg);
                if (habitat == null) return null;
                var m = FindMethodExact(_zgStateType, "Add", new Type[] { typeof(string), _zgHabitatType, _zgKindType, typeof(int), typeof(long) });
                if (m == null) return null;
                var plants = GardenPlantList(state);
                int cap = GardenCapacity(kind);
                for (int slot = 0; slot < cap; slot++)
                {
                    if (GardenSlotTaken(plants, kind, slot)) continue;
                    return m.Invoke(state, new object[] { packetId, habitat, kind, slot, GardenNow() });
                }
            }
            catch { }
            return null;
        }

        static void GardenAddUpgrade(object state, string name)
        {
            try
            {
                var upProp = _zgStateType.GetProperty("Upgrades");
                if (upProp == null) return;
                var set = upProp.GetValue(state);
                if (set == null) return;
                var add = set.GetType().GetMethod("Add");
                var et = set.GetType().GetGenericArguments()[0];
                var val = GardenEnumByName(et, name);
                if (add != null && val != null) add.Invoke(set, new object[] { val });
            }
            catch { }
        }

        static object GardenFindPlant(object state, string id)
        {
            var plants = GardenPlantList(state);
            if (plants == null) return null;
            for (int i = 0; i < plants.Count; i++)
            {
                var p = plants[i];
                try
                {
                    if (GardenStr(FindPropOrFieldVal(p, "Id")) == id) return p;
                }
                catch { }
            }
            return null;
        }

        // ================= 应用修改（状态对象通用） =================

        static void GardenApplyUnlockAll(object state)
        {
            var upProp = _zgStateType.GetProperty("Upgrades");
            if (upProp != null)
            {
                try
                {
                    var set = upProp.GetValue(state);
                    if (set != null)
                    {
                        var setType = set.GetType();
                        var et = setType.GetGenericArguments()[0];
                        var clear = setType.GetMethod("Clear", Type.EmptyTypes);
                        if (clear != null) clear.Invoke(set, null);
                        var add = setType.GetMethod("Add", new Type[] { et });
                        string[] names = { "GoldWateringCan", "Music", "Move", "Mushroom", "Aquarium", "Wheelbarrow", "TreeOfWisdom" };
                        for (int i = 0; i < names.Length; i++)
                        {
                            var val = GardenEnumByName(et, names[i]);
                            if (val != null && add != null) add.Invoke(set, new object[] { val });
                        }
                    }
                }
                catch { }
            }
            SetPropOrField(state, "HasSnail", true);
            long now = GardenNow();
            SetPropOrField(state, "SnailAwakeUntil", now + 86400L * 365);
            SetPropOrField(state, "SnailChocolateUntil", now + 86400L * 365);
        }

        static void GardenApplySupplies(object state, int n)
        {
            if (n <= 0) n = GardenBig;
            SetPropOrField(state, "Fertilizer", n);
            SetPropOrField(state, "Spray", n);
            SetPropOrField(state, "Chocolate", n);
            SetPropOrField(state, "TreeFood", n);
        }

        static void GardenApplyMaxPlants(object state)
        {
            var plants = GardenPlantList(state);
            if (plants == null) return;
            long now = GardenNow();
            long happyUntil = now + 86400L * 3650;
            for (int i = 0; i < plants.Count; i++)
            {
                var p = plants[i];
                try
                {
                    int wt = GardenInt(p, "WaterTarget");
                    if (wt < 3 || wt > 5) wt = 3;
                    SetPropOrField(p, "Age", 3);
                    SetPropOrField(p, "Waterings", wt);
                    SetPropOrField(p, "WantsMusic", false);
                    SetPropOrField(p, "HappySince", now);
                    SetPropOrField(p, "HappyUntil", happyUntil);
                    SetPropOrField(p, "NextCareAt", 0L);
                    SetPropOrField(p, "LastWateredAt", now);
                }
                catch { }
            }
        }

        static void GardenApplyTreeHeight(object state, int height)
        {
            if (height < 0) height = 0;
            GardenAddUpgrade(state, "TreeOfWisdom");
            SetPropOrField(state, "TreeHeight", height);
            SetPropOrField(state, "TreeFood", GardenBig);
        }

        // ================= 存档读写（不在花园时） =================

        static object GardenGameSave()
        {
            var t = FindType("GameSaveManager");
            return t == null ? null : GetSingleton(t);
        }

        static string GardenCurrentUser()
        {
            try
            {
                var gsm = GardenGameSave();
                if (gsm == null) return "";
                var m = FindMethodExact(gsm.GetType(), "GetUserCurrent", Type.EmptyTypes);
                return m == null ? "" : (m.Invoke(gsm, null) as string ?? "");
            }
            catch { return ""; }
        }

        /// <summary>读存档里的 ZenGarden JSON 反序列化为状态；没有存档则新建空状态。</summary>
        static object GardenLoadStateFromSave(out string err)
        {
            err = null;
            try
            {
                var gsm = GardenGameSave();
                if (gsm == null) { err = "找不到 GameSaveManager"; return null; }
                string user = GardenCurrentUser();
                if (string.IsNullOrEmpty(user)) { err = "请先在游戏里选择本地用户"; return null; }

                string json = "";
                var dict = FindMethodExact(gsm.GetType(), "GetUserDictionary", new Type[] { typeof(string) })?.Invoke(gsm, new object[] { user }) as Godot.Collections.Dictionary;
                if (dict != null)
                {
                    try
                    {
                        // ★ 直接强类型调用（Godot 的 TryGetValue 参数是 Variant，不是 string）
                        Godot.Variant v;
                        if (dict.TryGetValue(Godot.Variant.From("ZenGarden"), out v))
                            json = v.AsString();
                    }
                    catch { }
                }

                if (string.IsNullOrEmpty(json))
                    return GardenNewState();

                var read = FindMethodExact(_zgSessionType, "ReadSavedGarden", new Type[] { typeof(string) });
                var st = read == null ? null : read.Invoke(null, new object[] { json });
                if (st == null) { err = "花园存档解析失败"; return null; }
                return st;
            }
            catch (Exception ex) { err = ex.Message; return null; }
        }

        static string GardenDefaultJson()
        {
            return "{\"Plants\":[],\"Fertilizer\":9,\"Spray\":5,\"Chocolate\":3,\"HasSnail\":false," +
                   "\"Upgrades\":[],\"TreeFood\":0,\"TreeHeight\":0,\"SnailAwakeUntil\":0," +
                   "\"SnailChocolateUntil\":0,\"SnailX\":100,\"SnailY\":460," +
                   "\"CurrentGarden\":0,\"LastObservedTime\":0}";
        }

        /// <summary>新建花园状态：用游戏自己的 ReadSavedGarden 构造，避开 Activator（AOT 可能裁）。</summary>
        static object GardenNewState()
        {
            try
            {
                var read = FindMethodExact(_zgSessionType, "ReadSavedGarden", new Type[] { typeof(string) });
                return read == null ? null : read.Invoke(null, new object[] { GardenDefaultJson() });
            }
            catch { return null; }
        }

        static string GardenPlantToJson(object p)
        {
            string s = "{";
            s += "\"Id\":\"" + EscapeJson(GardenStr(FindPropOrFieldVal(p, "Id"))) + "\"";
            s += ",\"Packet\":\"" + EscapeJson(GardenStr(FindPropOrFieldVal(p, "Packet"))) + "\"";
            s += ",\"Habitat\":" + GardenEnumNumber(FindPropOrFieldVal(p, "Habitat"));
            s += ",\"Garden\":" + GardenEnumNumber(FindPropOrFieldVal(p, "Garden"));
            s += ",\"Slot\":" + GardenInt(p, "Slot");
            s += ",\"Age\":" + GardenInt(p, "Age");
            s += ",\"Waterings\":" + GardenInt(p, "Waterings");
            s += ",\"WaterTarget\":" + GardenInt(p, "WaterTarget");
            s += ",\"NextCareAt\":" + GardenLong(p, "NextCareAt");
            s += ",\"WantsMusic\":" + (GardenBool(FindPropOrFieldVal(p, "WantsMusic")) ? "true" : "false");
            s += ",\"HappyUntil\":" + GardenLong(p, "HappyUntil");
            s += ",\"HappySince\":" + GardenLong(p, "HappySince");
            s += ",\"LastWateredAt\":" + GardenLong(p, "LastWateredAt");
            s += ",\"FacingLeft\":" + (GardenBool(FindPropOrFieldVal(p, "FacingLeft")) ? "true" : "false");
            s += ",\"ChocolateUntil\":" + GardenLong(p, "ChocolateUntil");
            s += "}";
            return s;
        }

        /// <summary>手写 ZenGardenState JSON（避开 System.Text.Json 反射/源生成上下文的 AOT 风险）。</summary>
        static string GardenStateToJson(object state)
        {
            if (state == null) return null;
            string s = "{";
            s += "\"Plants\":[";
            var plants = GardenPlantList(state);
            if (plants != null)
            {
                for (int i = 0; i < plants.Count; i++)
                {
                    if (i > 0) s += ",";
                    s += GardenPlantToJson(plants[i]);
                }
            }
            s += "],";
            s += "\"Fertilizer\":" + GardenInt(state, "Fertilizer");
            s += ",\"Spray\":" + GardenInt(state, "Spray");
            s += ",\"Chocolate\":" + GardenInt(state, "Chocolate");
            s += ",\"HasSnail\":" + (GardenBool(FindPropOrFieldVal(state, "HasSnail")) ? "true" : "false");
            s += ",\"Upgrades\":[";
            try
            {
                var upProp = _zgStateType.GetProperty("Upgrades");
                var set = upProp == null ? null : upProp.GetValue(state);
                bool first = true;
                if (set is IEnumerable en)
                {
                    foreach (var u in en)
                    {
                        if (!first) s += ",";
                        first = false;
                        s += GardenEnumNumber(u);
                    }
                }
            }
            catch { }
            s += "],";
            s += "\"TreeFood\":" + GardenInt(state, "TreeFood");
            s += ",\"TreeHeight\":" + GardenInt(state, "TreeHeight");
            s += ",\"SnailAwakeUntil\":" + GardenLong(state, "SnailAwakeUntil");
            s += ",\"SnailChocolateUntil\":" + GardenLong(state, "SnailChocolateUntil");
            s += ",\"SnailX\":" + GardenFloatText(state, "SnailX");
            s += ",\"SnailY\":" + GardenFloatText(state, "SnailY");
            s += ",\"CurrentGarden\":" + GardenEnumNumber(FindPropOrFieldVal(state, "CurrentGarden"));
            s += ",\"LastObservedTime\":" + GardenLong(state, "LastObservedTime");
            s += "}";
            return s;
        }

        static long GardenCurrentCoins()
        {
            try
            {
                var tdm = GetTdmInstance();
                if (tdm == null) return -1;
                var m = FindMethodExact(tdm.GetType(), "GetCoin", Type.EmptyTypes);
                if (m == null) return -1;
                return GardenLongOf(m.Invoke(tdm, null));
            }
            catch { return -1; }
        }

        /// <summary>不在花园：读存档 → 改 → 写回。成功返回 ok:offline。</summary>
        static string GardenApplyOffline(string action, Action<object> mutate)
        {
            string err;
            var state = GardenLoadStateFromSave(out err);
            if (state == null) return "err:" + (err ?? "读存档失败");
            try { mutate(state); } catch (Exception ex) { return "err:" + ex.Message; }

            string json = GardenStateToJson(state);
            if (string.IsNullOrEmpty(json)) return "err:序列化失败";

            try
            {
                var gsm = GardenGameSave();
                if (gsm == null) return "err:找不到 GameSaveManager";
                string user = GardenCurrentUser();
                if (string.IsNullOrEmpty(user)) return "err:请先在游戏里选择本地用户";
                long coins = GardenCurrentCoins();
                if (coins < 0) return "err:不在游戏内，无法写入存档";

                var save = FindMethodExact(gsm.GetType(), "TrySaveUserValueAsync",
                    new Type[] { typeof(string), typeof(string), typeof(string), typeof(long) });
                if (save == null) return "err:存档接口不可用";
                save.Invoke(gsm, new object[] { user, "ZenGarden", json, coins });
                Bootstrap.Log("花园(存档): " + action + " 已写入，下次进入花园生效");
                return "ok:offline";
            }
            catch (Exception ex) { return "err:" + ex.Message; }
        }

        /// <summary>运行中花园：改 State → Save → Refresh。成功返回 ok:live。</summary>
        static string GardenApplyLive(string action, Action<object> mutate)
        {
            try
            {
                var screen = GardenScreen();
                if (screen == null) return null;
                var session = FindPropOrFieldVal(screen, "Session");
                var state = session == null ? null : FindPropOrFieldVal(session, "State");
                if (state == null) return null;

                mutate(state);

                try
                {
                    var save = FindMethodExact(session.GetType(), "Save", Type.EmptyTypes);
                    if (save != null) save.Invoke(session, null);
                }
                catch (Exception ex) { Bootstrap.Log("花园: 保存异常 " + ex.Message); }

                try
                {
                    var refresh = FindMethodExact(screen.GetType(), "Refresh", Type.EmptyTypes);
                    if (refresh != null) refresh.Invoke(screen, null);
                }
                catch { }

                Bootstrap.Log("花园: " + action + " 已应用");
                return "ok:live";
            }
            catch (Exception ex) { return "err:" + ex.Message; }
        }

        static string GardenApply(string action, Action<object> mutate)
        {
            GardenInitTypes();
            if (_zgStateType == null) return "err:0.33 花园类型不存在";
            string live = GardenApplyLive(action, mutate);
            if (live != null) return live;
            return GardenApplyOffline(action, mutate);
        }

        // ================= 对外命令 =================

        /// <summary>一键解锁全部花园内容（蘑菇园/水族馆/手推车/智慧树/音乐/搬运/金水壶 + 蜗牛）。</summary>
        public static string GardenUnlockAll()
        {
            return GardenApply("解锁全部花园", GardenApplyUnlockAll);
        }

        /// <summary>肥料/杀虫剂/巧克力/树食全部设为 n（默认 10 亿）。</summary>
        public static string GardenSupplies(int n)
        {
            if (n <= 0) n = GardenBig;
            return GardenApply("补给 " + n, st => GardenApplySupplies(st, n));
        }

        /// <summary>当前花园所有植物一键满级（成年 + 开心 + 可产币）。</summary>
        public static string GardenMaxPlants()
        {
            return GardenApply("植物全部满级", GardenApplyMaxPlants);
        }

        /// <summary>智慧树高度设为 height（默认 10 亿）并把树食拉满。</summary>
        public static string GardenTreeHeight(int height)
        {
            if (height <= 0) height = GardenBig;
            return GardenApply("智慧树 " + height, st => GardenApplyTreeHeight(st, height));
        }

        /// <summary>往当前花园空位刷植物。packetId 为空 = 随机；count 默认填满。</summary>
        public static string GardenFill(string packetId, int count)
        {
            GardenInitTypes();
            if (_zgStateType == null) return "err:0.33 花园类型不存在";
            var catalog = GardenCatalog();
            if (catalog.Count == 0)
            {
                return "err:花园植物目录还没加载，请先进入一次花园或关卡再试";
            }

            string pid = packetId;
            if (string.IsNullOrEmpty(pid))
            {
                var rnd = new System.Random();
                pid = catalog[rnd.Next(catalog.Count)].Key;
            }
            else
            {
                bool found = false;
                for (int i = 0; i < catalog.Count; i++) if (catalog[i].Key == pid) { found = true; break; }
                if (!found) return "err:不是花园植物: " + pid;
            }
            if (count <= 0) count = 999;

            return GardenApply("刷植物 " + pid + " x" + count, st =>
            {
                var kind = GardenCurrentKind(st) ?? GardenEnumByName(_zgKindType, "Greenhouse");
                for (int i = 0; i < count; i++)
                {
                    if (GardenAddPlant(st, pid, kind) == null) break;
                }
            });
        }

        /// <summary>修改植物成长状态（Age 0-3）。</summary>
        public static string GardenSetPlantAge(string id, int age)
        {
            if (string.IsNullOrEmpty(id)) return "err:no-id";
            if (age < 0) age = 0;
            if (age > 3) age = 3;
            return GardenApply("设置成长 " + age, st =>
            {
                var p = GardenFindPlant(st, id);
                if (p == null) return;
                SetPropOrField(p, "Age", age);
                SetPropOrField(p, "Waterings", 0);
                SetPropOrField(p, "NextCareAt", 0L);
            });
        }

        /// <summary>让指定植物开心（当天持续产币）。</summary>
        public static string GardenMakeHappy(string id)
        {
            if (string.IsNullOrEmpty(id)) return "err:no-id";
            return GardenApply("植物开心", st =>
            {
                var p = GardenFindPlant(st, id);
                if (p == null) return;
                long now = GardenNow();
                SetPropOrField(p, "HappySince", now);
                SetPropOrField(p, "HappyUntil", now + 86400L * 3650);
                SetPropOrField(p, "NextCareAt", 0L);
            });
        }

        /// <summary>删除指定植物。</summary>
        public static string GardenRemovePlant(string id)
        {
            if (string.IsNullOrEmpty(id)) return "err:no-id";
            return GardenApply("删除植物", st =>
            {
                var plants = GardenPlantList(st);
                var p = GardenFindPlant(st, id);
                if (plants != null && p != null) plants.Remove(p);
            });
        }

        /// <summary>进入花园（主界面 → ZenGarden 场景）。</summary>
        public static string GardenOpen()
        {
            try
            {
                var smT = FindType("SceneManager");
                var sm = smT == null ? null : GetSingleton(smT);
                if (sm != null)
                {
                    var cs = FindMethodExact(smT, "ChangeScene", new Type[] { typeof(string) });
                    if (cs != null) { cs.Invoke(sm, new object[] { "ZenGarden" }); return "ok"; }
                }
                var root = GetTreeRoot();
                var tree = root == null ? null : root.GetTree();
                if (tree != null)
                {
                    tree.ChangeSceneToFile("res://Scene/ZenGarden/ZenGardenScreen.tscn");
                    return "ok";
                }
                return "err:场景切换不可用";
            }
            catch (Exception ex) { return "err:" + ex.Message; }
        }

        /// <summary>花园当前状态（供外置修改器面板显示）。</summary>
        public static string GardenStateJson()
        {
            GardenInitTypes();
            if (_zgStateType == null) return "{\"err\":\"0.33 花园类型不存在\"}";

            object state = GardenStateLive();
            bool inGarden = state != null;
            string err = null;
            if (state == null) state = GardenLoadStateFromSave(out err);
            if (state == null)
                return "{\"err\":\"" + EscapeJson(err ?? "读存档失败") + "\"}";

            string s = "{";
            s += "\"inGarden\":" + (inGarden ? "true" : "false");
            var cur = GardenCurrentKind(state);
            s += ",\"current\":\"" + EscapeJson(cur == null ? "" : cur.ToString()) + "\"";

            s += ",\"unlocked\":[";
            try
            {
                var upProp = _zgStateType.GetProperty("Upgrades");
                var set = upProp == null ? null : upProp.GetValue(state);
                bool first = true;
                if (set is IEnumerable en)
                {
                    foreach (var u in en)
                    {
                        if (!first) s += ",";
                        first = false;
                        s += "\"" + EscapeJson(GardenStr(u)) + "\"";
                    }
                }
            }
            catch { }
            s += "]";

            s += ",\"fertilizer\":" + GardenInt(state, "Fertilizer");
            s += ",\"spray\":" + GardenInt(state, "Spray");
            s += ",\"chocolate\":" + GardenInt(state, "Chocolate");
            s += ",\"treeFood\":" + GardenInt(state, "TreeFood");
            s += ",\"treeHeight\":" + GardenInt(state, "TreeHeight");
            s += ",\"hasSnail\":" + (FindPropOrFieldVal(state, "HasSnail") is bool hb && hb ? "true" : "false");
            s += ",\"now\":" + GardenNow();

            s += ",\"plants\":[";
            var plants = GardenPlantList(state);
            if (plants != null)
            {
                bool first = true;
                for (int i = 0; i < plants.Count; i++)
                {
                    var p = plants[i];
                    try
                    {
                        if (!first) s += ",";
                        first = false;
                        string packet = GardenStr(FindPropOrFieldVal(p, "Packet"));
                        s += "{";
                        s += "\"id\":\"" + EscapeJson(GardenStr(FindPropOrFieldVal(p, "Id"))) + "\"";
                        s += ",\"packet\":\"" + EscapeJson(packet) + "\"";
                        s += ",\"name\":\"" + EscapeJson(GetPacketDisplayNameZh(packet)) + "\"";
                        var g = FindPropOrFieldVal(p, "Garden");
                        s += ",\"garden\":\"" + EscapeJson(g == null ? "" : g.ToString()) + "\"";
                        s += ",\"slot\":" + GardenInt(p, "Slot");
                        s += ",\"age\":" + GardenInt(p, "Age");
                        s += ",\"waterings\":" + GardenInt(p, "Waterings");
                        s += ",\"waterTarget\":" + GardenInt(p, "WaterTarget");
                        var hu = FindPropOrFieldVal(p, "HappyUntil");
                        long happyUntil = 0;
                        try { happyUntil = GardenLongOf(hu); } catch { }
                        s += ",\"happy\":" + (happyUntil > GardenNow() ? "true" : "false");
                        s += "}";
                    }
                    catch { }
                }
            }
            s += "]}";
            return s;
        }

        /// <summary>花园植物目录（id + 中文名），供面板列出一件件刷出。</summary>
        public static string GardenCatalogJson()
        {
            GardenInitTypes();
            var list = GardenCatalog();
            if (list.Count == 0) GardenRequestResources();
            list.Sort((a, b) =>
            {
                string na = GetPacketDisplayNameZh(a.Key);
                string nb = GetPacketDisplayNameZh(b.Key);
                return string.CompareOrdinal(na, nb);
            });
            string s = "[";
            for (int i = 0; i < list.Count; i++)
            {
                if (i > 0) s += ",";
                string id = list[i].Key;
                string name = GetPacketDisplayNameZh(id);
                s += "{\"id\":\"" + EscapeJson(id) + "\",\"name\":\"" + EscapeJson(string.IsNullOrEmpty(name) ? id : name) + "\"}";
            }
            s += "]";
            return s;
        }

        /// <summary>花园补给数量（给外置面板一个轻量接口）。</summary>
        public static string GardenQuickStatus()
        {
            GardenInitTypes();
            object state = GardenStateLive();
            bool live = state != null;
            if (state == null)
            {
                string err;
                state = GardenLoadStateFromSave(out err);
            }
            if (state == null) return "err";
            return (live ? "live" : "save")
                + "|F=" + GardenInt(state, "Fertilizer")
                + "|S=" + GardenInt(state, "Spray")
                + "|C=" + GardenInt(state, "Chocolate")
                + "|TF=" + GardenInt(state, "TreeFood")
                + "|TH=" + GardenInt(state, "TreeHeight");
        }
    }
}
