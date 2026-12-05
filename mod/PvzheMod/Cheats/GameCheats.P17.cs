using System;
using System.Reflection;
using Godot;

namespace PvzheMod
{
    public static partial class GameCheats
    {
        // ================= M4 真·共享战场实体同步 =================

        /// <summary>从任意角色节点反查「可再生成」的卡牌 id（植物/僵尸通用）。
        /// ★ 逐个候选名尝试并用 GetConfig 验证：卡配置上的 name 可能是 TOWERDEFENSE_* 翻译键，
        ///   直接拿去 SpawnCharacter 会失败，所以能解析成真配置的才算数。</summary>
        public static string NetGetNodePacketId(Node2D n)
        {
            try
            {
                if (n == null) return null;
                // ★ 小推车/车辆不是“可同步实体”：它们会被 ESP 判成 Plant 阵营而混进 _cachePlants，
                //   拿去另一侧 SpawnCharacter 会真的生成一辆车 → **草坪上多刷出小推车**（用户实际报过）。
                string tname = n.GetType().Name;
                if (tname.IndexOf("Mower", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    tname.IndexOf("Car", StringComparison.OrdinalIgnoreCase) >= 0) return null;
                object cfg = FindPropOrFieldVal(n, "config");
                if (cfg == null) cfg = FindPropOrFieldVal(n, "characterConfig");
                if (cfg == null) cfg = FindPropOrFieldVal(n, "packetConfig");
                if (cfg == null) return null;
                string[] names = { "saveKey", "packetSaveKey", "id", "packetId", "characterId", "name" };
                for (int i = 0; i < names.Length; i++)
                {
                    var v = FindPropOrFieldVal(cfg, names[i]) as string;
                    if (string.IsNullOrEmpty(v)) continue;
                    if (GetConfig(v) != null) return v;
                }
            }
            catch { }
            return null;
        }

        /// <summary>联机：这个格子是不是“草坪上的合法格子”。
        /// ★ 地图格索引从 1 开始（GetMapGridPos 返回的就是 1 基坐标），
        ///   **(0,0) / 负值不是草坪** —— 传进 Plant 会生成在卡槽那一带（用户实际报过）。
        ///   任何要同步出去的坐标都必须先过这一层校验。</summary>
        public static bool NetIsGridOnLawn(Vector2I g)
        {
            return g.X >= 1 && g.X <= 40 && g.Y >= 1 && g.Y <= 8;
        }

        static MethodInfo _netMapGridPos;

        /// <summary>联机：世界坐标 → 草坪格子。
        /// 优先用游戏自己的 <c>GetMapGridPos(Vector2)</c>（与 Glove 模式同一调用）；
        /// 拿不到时按 80×100 像素粗算（与 ZombieBehaviorControllers.ReadGridPos 一致）。
        /// 返回 (-1,-1) = 算不出来。</summary>
        public static Vector2I NetWorldToGrid(Vector2 world)
        {
            try
            {
                var tdm = GetTdmInstance();
                if (tdm != null)
                {
                    if (_netMapGridPos == null)
                        _netMapGridPos = tdm.GetType().GetMethod("GetMapGridPos", new Type[] { typeof(Vector2) });
                    if (_netMapGridPos != null && _netMapGridPos.Invoke(tdm, new object[] { world }) is Vector2I g
                        && NetIsGridOnLawn(g))
                        return g;
                }
            }
            catch { }
            try
            {
                var g2 = new Vector2I(1 + (int)(world.X / 80.0), 1 + (int)(world.Y / 100.0));
                if (NetIsGridOnLawn(g2)) return g2;
            }
            catch { }
            return new Vector2I(-1, -1);
        }

        /// <summary>联机：节点所在格子。
        /// ★ 读不到 或 读出来不在草坪上（僵尸常见：没格子 / 是 (0,0) / 是负值）时，
        ///   **用世界坐标反推一个合法格子** —— 直接把非法格子发出去会让对方生成在卡槽一带。</summary>
        public static Vector2I NetGetNodeGridPos(Node2D n)
        {
            try
            {
                if (n == null) return new Vector2I(-1, -1);
                var v = FindPropOrFieldVal(n, "gridPos");
                if (v is Vector2I gi && NetIsGridOnLawn(gi)) return gi;
                var w = NetGetNodeWorldPos(n);
                if (w.X > -1e6f) return NetWorldToGrid(w);
            }
            catch { }
            return new Vector2I(-1, -1);
        }

        /// <summary>联机：节点世界坐标（读不到返回 (-1e7,-1e7)）。</summary>
        public static Vector2 NetGetNodeWorldPos(Node2D n)
        {
            try { if (n != null && GodotObject.IsInstanceValid(n)) return n.GlobalPosition; } catch { }
            return new Vector2(-1e7f, -1e7f);
        }

        /// <summary>联机：把刚生成的镜像僵尸摆到发送方的真实位置。
        /// 格子已由 NetGetNodeGridPos 保证 ≥1（不会落到卡槽），但格子只是“整格对齐”，
        /// 僵尸实际 x 是用世界坐标给的 —— 不然同步过来的僵尸全挤在格子中心。
        /// ★ 这里**不再回写 gridPos**：Plant(gridPos) 已经用同一个格子生成过了，
        ///   重复设字段只会多触发一次格子变更回调，没好处。
        /// gx/gy 保留只是为了挡住非法值。</summary>
        public static void NetPlaceEntity(Node2D n, float wx, float wy, int gx, int gy)
        {
            try
            {
                if (n == null || !GodotObject.IsInstanceValid(n)) return;
                if (gx < 1 || gy < 1 || gx > 40 || gy > 8) return;   // 坐标非法就不动它
                if (wx > -1e5f && wx < 1e5f && wy > -1e5f && wy < 1e5f)
                    n.GlobalPosition = new Vector2(wx, wy);
            }
            catch { }
        }

        /// <summary>删掉本关所有小推车（游戏自带接口：CommandManager.RemoveAllMowers）。</summary>
        public static bool PvpRemoveAllMowers(out string err)
        {
            err = "";
            try
            {
                var t = FindType("CommandManager");
                if (t == null) { err = "找不到 CommandManager"; return false; }
                object inst = null;
                var p = t.GetProperty("Instance", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
                if (p != null) inst = p.GetValue(null);
                if (inst == null)
                {
                    var f = t.GetField("Instance", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
                    if (f != null) inst = f.GetValue(null);
                }
                if (inst == null) { err = "CommandManager.Instance 为空"; return false; }
                var m = t.GetMethod("RemoveAllMowers", Type.EmptyTypes);
                if (m == null) { err = "找不到 RemoveAllMowers"; return false; }
                m.Invoke(inst, null);
                return true;
            }
            catch (Exception ex) { err = ex.GetType().Name + " " + ex.Message; return false; }
        }

        /// <summary>取一个 battle feature（先拿卡槽 feature 当入口，再 GetFeature(name)）。</summary>
        public static object NetGetFeature(string name)
        {
            try
            {
                var ctrl = NetBattleControlNode();
                if (ctrl == null) return null;

                // 主路径：control.featureDictionary（本项目取 feature 一直用这个）
                var fd = FindFieldInfo(ctrl, "featureDictionary");
                var v = fd != null ? fd.GetValue(ctrl) : null;
                if (v is System.Collections.IDictionary dict)
                {
                    foreach (System.Collections.DictionaryEntry e in dict)
                    {
                        object val = e.Value;
                        if (val == null) continue;
                        string k = e.Key as string ?? (e.Key != null ? e.Key.ToString() : "");
                        if (k.IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0) return val;
                        if (val.GetType().Name.IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0) return val;
                    }
                }

                // 兜底：GetFeature —— 它是接口 IBattleEventNetworkContext 上的，
                //   若类里是**显式接口实现**，方法名会是 "命名空间.IBattleEventNetworkContext.GetFeature"，
                //   直接 GetMethod("GetFeature") 是找不到的（上一版就死在道，日志“找不到 GetFeature”）。
                var ms = ctrl.GetType().GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                for (int i = 0; i < ms.Length; i++)
                {
                    string nm = ms[i].Name;
                    if (nm != "GetFeature" && !nm.EndsWith(".GetFeature", StringComparison.Ordinal)) continue;
                    var ps = ms[i].GetParameters();
                    if (ps.Length != 1) continue;
                    object arg = ps[0].ParameterType == typeof(string) ? (object)name : new Godot.StringName(name);
                    try { var r = ms[i].Invoke(ctrl, new object[] { arg }); if (r != null) return r; } catch { }
                }
            }
            catch { }
            return null;
        }

        /// <summary>用**游戏自己的接口**在指定列加一条警戒线（分界线）。
        ///
        /// ★ 反编译 TowerDefenseBattleFeatureWarningLine.AddWarningColumn 得到的事实：
        ///   警戒线是**按需创建**的（WarningLineScene.Instantiate → AddChild 到
        ///   TowerDefenseManager.GetCharacterNode() → 用 GetMapCellPos(column+1,1) 定位，
        ///   并把 Sprite 纵向缩放拉到整条草坪）。
        ///   关卡默认场景里**根本没有这个节点** —— 这就是我 FindWarningLine 一直找不到、
        ///   红线一直不显示的原因：不该去“找”，而应该让游戏去“建”。
        ///
        /// 加完后把 _triggered 置 true：Process 与 OnWarningLineTriggered 开头都有
        /// if(_triggered) return，置 true 后这条线只剩展示作用，僵尸越线不会判负。</summary>
        public static bool PvpAddWarningColumn(int column, out string err)
        {
            err = "";
            try
            {
                object warn = NetGetFeature("WarningLine");
                if (warn == null) { err = "拿不到 WarningLine feature"; return false; }
                var m = warn.GetType().GetMethod("AddWarningColumn", new Type[] { typeof(int) });
                if (m == null) { err = "找不到 AddWarningColumn"; return false; }
                m.Invoke(warn, new object[] { column });
                PvpWriteField(warn, "_triggered", true);
                _pvpWarnFeature = warn;
                return true;
            }
            catch (Exception ex) { err = ex.GetType().Name + " " + ex.Message; return false; }
        }

        static object _pvpWarnFeature;
        /// <summary>每帧把警戒线置为不触发（游戏只在自己加载时重置它）。</summary>
        public static void PvpKeepWarningLineInert()
        {
            try { if (_pvpWarnFeature != null) PvpWriteField(_pvpWarnFeature, "_triggered", true); }
            catch { }
        }

        /// <summary>对战模式的僵尸方：让游戏自己认为处于 IZM（我是僵尸）模式。
        ///
        /// ★ 依据（反编译 TowerDefenseBattleFeaturePacketBank.SetPacketBankData 原文）：
        ///     packetBankData = _data; RebuildPacketAvailabilityIndex(); PacketClear();
        ///     if (TowerDefenseManager.Instance.IsIZMMode() || IsIZM2Mode()) CategoryChoose("Zombie");
        ///     else CategoryChoose("White", reFresh: true);
        ///   游戏**自己会选分类**，判据就是这个 IsIZMMode()。
        ///   我们之前在外面反复调 SetPacketBankData/CategoryChoose，但这个开关没打开，
        ///   所以每次都落到 else 分支选 "White"（植物分类）—— 僵尸分类自然是空的。
        ///   “僵尸方”在游戏里的表达方式就是 IZM 模式，按它来而不是绕它。
        ///
        /// ★ 注意：IZM 会在多处被判定，可能附带其它行为。先用日志观察，
        ///   若出现关卡流程异常，换成“只对卡槽 feature 生效”的局部方案。</summary>
        public static bool ShouldForceIzMMode()
        {
            try
            {
                if (NetPvp.Active && NetSession.MyFaction == NetFaction.Zombie)
                {
                    if (!_izmForcedLogged)
                    {
                        _izmForcedLogged = true;
                        Bootstrap.Log("对战：已让僵尸方处于 IZM 模式（卡槽会走 CategoryChoose(\"Zombie\")）");
                        Bootstrap.FlushLog();
                    }
                    return true;
                }
            }
            catch { }
            return false;
        }
        static bool _izmForcedLogged;

        /// <summary>给 NetPvp 用的类型查找（FindType 是私有）。</summary></summary></summary>
        public static Type NetFindType(string name) { return FindType(name); }

        /// <summary>M4：在指定格子生成实体（植物/僵尸通用，走已验证的 SpawnCharacter）。
        /// ★ 坐标必须落在草坪上（≥1）：非法格子会被夹到 (1,1)，
        ///   否则实体会生成在卡槽那一带（用户实际报过）。</summary>
        public static bool NetSpawnEntity(string packetId, Vector2I gridPos, bool charm)
        {
            try
            {
                if (string.IsNullOrEmpty(packetId)) return false;
                if (gridPos.X < 1) gridPos.X = 1;
                if (gridPos.Y < 1) gridPos.Y = 1;
                if (gridPos.Y > 8) gridPos.Y = 8;
                return SpawnCharacter(packetId, gridPos, charm);
            }
            catch { return false; }
        }

        /// <summary>联机/对战：格子 → 世界坐标（正向映射）。
        /// 用游戏自己的 <c>TowerDefenseManager.GetMapCellPlantPos(Vector2I)</c>，与刷卡牌/货币同一条路径。
        /// 拿不到时返回 (-1e7,-1e7)。
        ///
        /// ★ 有了它就别再用"扫世界坐标反推格子"那套：反推要扫一大片、谓词还不单调
        ///   （草坪外返回非法值，和"在右半场"同为 false），脆得很。</summary>
        public static Vector2 NetGridToWorld(Vector2I grid)
        {
            try
            {
                var tdm = GetTdmInstance();
                if (tdm == null || _tdmType == null) return new Vector2(-1e7f, -1e7f);
                if (_getMapCellPlantPos == null)
                    _getMapCellPlantPos = _tdmType.GetMethod("GetMapCellPlantPos", new Type[] { typeof(Vector2I) });
                if (_getMapCellPlantPos == null) return new Vector2(-1e7f, -1e7f);
                if (_getMapCellPlantPos.Invoke(null, new object[] { grid }) is Vector2 v) return v;
            }
            catch { }
            return new Vector2(-1e7f, -1e7f);
        }

        /// <summary>M4：删除一个实体（镜像副本，直接 QueueFree）。</summary>
        public static void NetFreeEntity(Node2D n)
        {
            try { if (n != null && GodotObject.IsInstanceValid(n)) n.QueueFree(); } catch { }
        }

        /// <summary>M4：强制刷新角色缓存。差分必须在同一帧拿到最新植物/僵尸列表，
        /// 不能等 RefreshRoleCache 的 60 帧节流（1 秒前的缓存会漏掉刚生成的实体）。</summary>
        public static void NetRefreshRoleCache()
        {
            try
            {
                var tree = Engine.GetMainLoop() as SceneTree;
                var root = tree != null ? tree.Root : null;
                if (root == null) return;
                _cacheTimer = 0; _cacheDirty = false;
                _cachePlants.Clear(); _cacheZombies.Clear();
                WalkRoleCache(root);
            }
            catch { }
        }

        /// <summary>把反射读到的值安全转 double（避开 AOT 裁剪的 Convert）。</summary>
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

        static MethodInfo _netGetSun, _netSetSun;

        /// <summary>联机：当前阳光（-1 = 不在战斗/读取失败）。</summary>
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

        /// <summary>联机：把阳光设为指定值（客机服从房主）。</summary>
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

        /// <summary>联机：是否在战斗中（有 currentControl）。</summary>
        public static bool NetInBattle()
        {
            try
            {
                var tdm = GetTdmInstance();
                return tdm != null && GetBattleControl(tdm) != null;
            }
            catch { return false; }
        }

        /// <summary>联机：当前波次（-1 = 未知）。</summary>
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

        /// <summary>联机：场上僵尸数（-1 = 无缓存）。</summary>
        public static int NetGetZombieCount()
        {
            try { return _cacheZombies != null ? _cacheZombies.Count : -1; }
            catch { return -1; }
        }

    }
}
