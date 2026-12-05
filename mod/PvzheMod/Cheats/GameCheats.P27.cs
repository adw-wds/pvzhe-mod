using System;
using System.Reflection;
using Godot;

namespace PvzheMod
{
    public static partial class GameCheats
    {
        

        
        
        public static bool ShouldSkipCooldownSet(bool value)
        {
            return value && ModSettings.NoCooldown;
        }

        
        
        public static void ForcePacketUsable(object packet)
        {
            try
            {
                if (!ModSettings.NoCooldown && !ModSettings.IgnorePurple) return;
                if (packet == null) return;
                var t = packet.GetType();
                if (ModSettings.NoCooldown)
                {
                    var po = t.GetProperty("coldDownOpen", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                    if (po != null && po.PropertyType == typeof(bool) && (bool)po.GetValue(packet))
                    {
                        
                        var setter = po.GetSetMethod(true);
                        if (setter != null) setter.Invoke(packet, new object[] { false });
                    }
                    var tf = t.GetField("coldDownTimer", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                    if (tf != null && tf.FieldType == typeof(double) && (double)tf.GetValue(packet) > 0.0)
                        tf.SetValue(packet, 0.0);
                    var cf = t.GetField("coldDown", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                    if (cf != null && cf.FieldType == typeof(double) && (double)cf.GetValue(packet) > 0.0)
                        cf.SetValue(packet, 0.0);
                }
                if (ModSettings.IgnorePurple)
                {
                    
                    
                    
                    
                    var lf = t.GetField("_lock", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                    if (lf != null && lf.FieldType == typeof(bool) && (bool)lf.GetValue(packet))
                        lf.SetValue(packet, false);
                }
            }
            catch { }
        }

        
        
        
        static readonly System.Collections.Generic.HashSet<ulong> _charmedSet = new System.Collections.Generic.HashSet<ulong>();

        
        static ulong NodeIdOf(Node2D n2)
        {
            try
            {
                var inst = FindFieldVal(n2, "instance");
                if (inst == null || !GodotObject.IsInstanceValid((GodotObject)inst)) return 0;
                return ((GodotObject)inst).GetInstanceId();
            }
            catch { return 0; }
        }

        
        
        
        
        static readonly System.Collections.Generic.HashSet<ulong> _bossAuraSet = new System.Collections.Generic.HashSet<ulong>();
        static int _bossAuraTimer;
        static bool _bossAuraLogged;

        
        static void PropagateBossCharm()
        {
            if (++_bossAuraTimer % 30 != 0) return;
            try
            {
                
                _bossAuraSet.Clear();
                if (!ModSettings.BossCharmAura) return;
                float r = ModSettings.BossCharmRadius * 80f;   
                if (r <= 0f) return;
                
                var bosses = new System.Collections.Generic.List<Vector2>();
                foreach (var n2 in _cacheZombies)
                {
                    if (n2 == null || !GodotObject.IsInstanceValid(n2)) continue;
                    if (!IsTypeOf(n2, "TowerDefenseZombieBoss")) continue;
                    ulong bid = NodeIdOf(n2);
                    if (bid == 0 || !_charmedSet.Contains(bid)) continue;
                    bosses.Add(n2.GlobalPosition);
                }
                if (bosses.Count == 0) return;
                
                foreach (var n2 in _cacheZombies)
                {
                    if (n2 == null || !GodotObject.IsInstanceValid(n2)) continue;
                    ulong id = NodeIdOf(n2);
                    if (id == 0 || _charmedSet.Contains(id)) continue;
                    var p = n2.GlobalPosition;
                    for (int i = 0; i < bosses.Count; i++)
                        if (p.DistanceTo(bosses[i]) <= r) { _bossAuraSet.Add(id); break; }
                }
                if (_bossAuraSet.Count > 0 && !_bossAuraLogged)
                {
                    _bossAuraLogged = true;
                    Bootstrap.Log("BOSS魅惑光环: 覆盖 " + _bossAuraSet.Count + " 个僵尸 半径=" + r);
                }
            }
            catch { }
        }
        static readonly System.Collections.Generic.Dictionary<ulong, float> _charmFacing = new System.Collections.Generic.Dictionary<ulong, float>();   
        static bool _charmDiagLogged;
        static bool _charmCallLogged;
        static int _charmDiagTimer;
        static int _accelDiagTimer;
        static int _accelCallCount;
        static int _asDiagTimer;
        static int _charmStateDiagTimer;
        static string _lastCharmState;
        static System.Type _fireCompType;
        static readonly System.Collections.Generic.Dictionary<ulong, float> _charmLastScaleX = new System.Collections.Generic.Dictionary<ulong, float>();
        static readonly System.Collections.Generic.Dictionary<ulong, Godot.Vector2> _charmLastPos = new System.Collections.Generic.Dictionary<ulong, Godot.Vector2>();
        static int _charmFlipCount;
        static int _charmMoveCount;
        static int _charmJitterCount;
        static int _flipReportTimer;
        static int _cannonTimer;
        static int _cannonLogTimer;
        static int _houseTimer;
        static bool _houseLogged;
        static int _warningTimer;
        static bool _warningLineLogged;
        static int _squashTimer;
        static readonly System.Collections.Generic.List<Node2D> _squashCache = new();
        static int _squashRefreshTimer;
        static int _conveyorTimer;
        static int _forceLvTimer;
        static bool _forceLevelApplied;
        static object _forceLvControlRef;
        static string _forceSceneName;   
        static int _forceRainTimer;
        static int _redLineTimer;
        static bool _redLineLogged;
        static bool _conveyorLogged;
        static object _convCfgRef;
        static object _convOrigVal;
        static bool _convOrigSet;
        static int _rainTimer;
        static bool _rainLogged;
        static object _rainCfgRef;
        static object _rainOrigVal;
        static bool _rainOrigSet;
        static int _vaseTimer;
        static bool _vaseDone;
        static int _lastVaseCount;
        static int _sbTimer;
        static bool _sbDone;
        static int _lastSbCount;
        
        
        static readonly Random _rndSb = new Random();
        static int _sbCursor;          
        static int _sbRoundChanged;    
        static int _sbRetryTimer;   
        static int _rndDiagTimer;

        public static void ApplyCharmPatch(object character)
        {
            Probe();
            try
            {
                
                if (!_charmCallLogged)
                {
                    _charmCallLogged = true;
                    var instT = character != null ? FindFieldVal(character, "instance") : null;
                    Bootstrap.Log("魅惑函数入口: argType=" + (character != null ? character.GetType().Name : "null") + " isNode2D=" + (character is Node2D) + " inst=" + (instT != null ? "ok" : "null") + " 植开关=" + ModSettings.CharmPlant + " 僵开关=" + ModSettings.CharmZombie);
                }
                if (++_charmTick % 10 != 0) return;
                if (!(character is Node2D n2)) return;
                ulong id = NodeIdOf(n2);
                if (id == 0) return;
                bool isPlant = IsTypeOf(n2, "TowerDefensePlant");
                bool isZombie = IsTypeOf(n2, "TowerDefenseZombie");
                bool isBoss = IsTypeOf(n2, "TowerDefenseZombieBoss");   
                
                if (!_charmDiagLogged || ++_charmDiagTimer >= 300)
                {
                    if (_charmDiagTimer >= 300) _charmDiagTimer = 0;
                    _charmDiagLogged = true;
                    Bootstrap.Log("魅惑诊断: type=" + n2.GetType().Name + " isPlant=" + isPlant + " isZombie=" + isZombie + " 植开关=" + ModSettings.CharmPlant + " 僵开关=" + ModSettings.CharmZombie);
                }
                if (!isPlant && !isZombie) return;
                
                bool inAura = isZombie && _bossAuraSet.Contains(id);
                bool wantCharm = (isPlant && ModSettings.CharmPlant) || (isZombie && (ModSettings.CharmZombie || inAura));
                bool already = _charmedSet.Contains(id);
                if (wantCharm && !already)
                {
                    
                    
                    try
                    {
                        ClearHypnosisImmune(n2);   
                        if (!BuffHas(n2, "Hypnoses")) InvokeHypnoses(n2);
                        
                        SetCharmFlagAndClearTarget(n2);
                        
                        if (isZombie) SetCampEnum(n2, "PLANT");
                        _charmedSet.Add(id);
                        if (!_charmLogged) { _charmLogged = true; Bootstrap.Log("魅惑已生效(Hypnoses): " + n2.GetType().Name); }
                    }
                    catch { }
                }
                else if (wantCharm && already)
                {
                    
                    try { ClearHypnosisImmune(n2); if (!BuffHas(n2, "Hypnoses")) InvokeHypnoses(n2); SetCharmFlagAndClearTarget(n2); if (isZombie) SetCampEnum(n2, "PLANT"); } catch { }
                }
                else if (!wantCharm && already)
                {
                    try
                    {
                        if (BuffHas(n2, "Hypnoses")) InvokeHypnoses(n2);   
                        _charmedSet.Remove(id);
                        _charmFacing.Remove(id);
                        Bootstrap.Log("魅惑已还原: " + n2.GetType().Name);
                    }
                    catch { }
                }
            }
            catch (System.Exception ex) { if (!_charmLogged) { _charmLogged = true; Bootstrap.Log("魅惑异常: " + ex.Message); } }
        }

        
        
        static int _charmLoopTimer;
        static void ApplyCharmFromCache()
        {
            try
            {
                foreach (var n2 in _cacheZombies)
                    if (n2 != null && GodotObject.IsInstanceValid(n2)) ApplyCharmPatch(n2);
                foreach (var n2 in _cachePlants)
                    if (n2 != null && GodotObject.IsInstanceValid(n2)) ApplyCharmPatch(n2);
            }
            catch { }
        }

        
        static bool IsTypeOf(Node2D n, string typeName)
        {
            try
            {
                var target = FindType(typeName);
                if (target == null) return false;
                return target.IsAssignableFrom(n.GetType());
            }
            catch { return false; }
        }

        
        static bool SetCampEnum(Node2D n, string enumName)
        {
            try
            {
                var t = n.GetType();
                var campProp = t.GetProperty("camp", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (campProp == null) return false;
                var cur = campProp.GetValue(n);
                object target;
                try { target = Enum.Parse(campProp.PropertyType, enumName); }
                catch { return false; }
                if (cur.Equals(target)) return true;
                var setter = campProp.GetSetMethod(true);
                if (setter == null) return false;
                setter.Invoke(n, new object[] { target });
                return true;
            }
            catch { return false; }
        }

        
        static System.Reflection.FieldInfo FindFieldInfo(object obj, string name)
        {
            try
            {
                var t = obj.GetType();
                while (t != null)
                {
                    var f = t.GetField(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                    if (f != null) return f;
                    t = t.BaseType;
                }
            }
            catch { }
            return null;
        }

        
        
        static void ClearHypnosisImmune(Node2D n)
        {
            try
            {
                var inst = FindFieldVal(n, "instance");
                if (inst == null) return;
                var uf = FindFieldInfo(inst, "unUseBuffFlags");
                if (uf == null || uf.FieldType != typeof(int)) return;
                int flags = (int)uf.GetValue(inst);
                if ((flags & 8) != 0)
                {
                    uf.SetValue(inst, flags & ~8);
                    if (!_charmImmuneLogged) { _charmImmuneLogged = true; Bootstrap.Log("魅惑: 清除免疫位 unUseBuffFlags " + flags + "->" + (flags & ~8) + " " + n.GetType().Name); }
                }
            }
            catch { }
        }

        
        static void SetCharmFlagAndClearTarget(Node2D n)
        {
            try
            {
                var inst = FindFieldVal(n, "instance");
                if (inst != null && GodotObject.IsInstanceValid((GodotObject)inst))
                {
                    var t = inst.GetType();
                    var hf = t.GetField("hypnoses", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                    if (hf != null && hf.FieldType == typeof(bool)) hf.SetValue(inst, true);
                }
                var comp = FindFieldVal(n, "attackComponent");
                if (comp == null) comp = FindFieldVal(n, "_attackComponent");
                if (comp != null)
                {
                    var ct = comp.GetType();
                    var tf = ct.GetField("target", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                    if (tf != null) tf.SetValue(comp, null);
                }
            }
            catch { }
        }

        
        
        
        static void ApplyIgnoreHouse(Node root)
        {
            try
            {
                var tree = root.GetTree();
                Node start = tree != null && tree.Root != null ? tree.Root : root;
                HouseWalk(start);
            }
            catch { }
        }

        static void HouseWalk(Node node)
        {
            foreach (var child in node.GetChildren(true))
            {
                try
                {
                    if (child.GetType().Name.Contains("ZombieWon"))
                        TryResetFailPresentation(child);
                }
                catch { }
                HouseWalk(child);
            }
        }

        static void TryResetFailPresentation(object won)
        {
            try
            {
                var t = won.GetType();
                var f = t.GetField("_failurePresentationStarted", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (f == null || f.FieldType != typeof(bool)) return;
                if (!(bool)f.GetValue(won)) return;
                f.SetValue(won, false);
                
                var sp = t.GetField("_sprite", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (sp != null && sp.GetValue(won) is GodotObject s) s.Set("visible", false);
                
                var cr = t.GetField("_colorRect", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (cr != null && cr.GetValue(won) is GodotObject c)
                {
                    var m = c.Get("modulate");
                    if (m.VariantType == Variant.Type.Color) c.Set("modulate", new Color(m.AsColor().R, m.AsColor().G, m.AsColor().B, 0f));
                }
                
                try { if (won is Node wonNode) CloseFailDialogs(wonNode.GetTree()); } catch { }
                if (!_houseLogged) { _houseLogged = true; Bootstrap.Log("无视进家: 已拦截失败流程"); }
            }
            catch { }
        }

        static void CloseFailDialogs(SceneTree tree)
        {
            if (tree == null || tree.Root == null) return;
            foreach (var n in tree.Root.GetChildren(true))
            {
                try
                {
                    if (n is Node nd && nd.GetType().Name.Contains("DialogBoxBattleFail") && GodotObject.IsInstanceValid(nd))
                    {
                        nd.Set("visible", false);
                        nd.QueueFree();
                    }
                }
                catch { }
            }
        }

        
        
        
        
        static void ApplyIgnoreWarningLine(Node root)
        {
            try
            {
                var tree = root.GetTree();
                Node start = tree != null && tree.Root != null ? tree.Root : root;
                WarningLineFeatureWalk(start);
            }
            catch { }
        }

        static void WarningLineFeatureWalk(Node node)
        {
            foreach (var child in node.GetChildren(true))
            {
                try
                {
                    
                    if (child.GetType().Name == "WarningLine")
                    {
                        var t = child.GetType();
                        var ff = t.GetField("feature", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                        var feat = ff?.GetValue(child);
                        if (feat != null)
                        {
                            var ft = feat.GetType();
                            var f = ft.GetField("_triggered", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                            if (f != null && f.FieldType == typeof(bool) && !(bool)f.GetValue(feat))
                            {
                                f.SetValue(feat, true);
                                if (!_warningLineLogged) { _warningLineLogged = true; Bootstrap.Log("无视警戒线: 已预置 _triggered (feature=" + ft.Name + ")"); }
                            }
                        }
                        
                        try
                        {
                            if (ModSettings.IgnoreWarningLine) child.Set("process_mode", 3);   
                        }
                        catch { }
                    }
                }
                catch { }
                WarningLineFeatureWalk(child);
            }
        }

        
        static void ApplyForceRainRuntime(Node root)
        {
            try
            {
                var ids = GetPacketIds(true);
                if (ids.Count == 0) { Bootstrap.Log("强制种子雨: 无植物卡池"); return; }
                var id = ids[_bulletRand.Next(ids.Count)];
                var grid = new Vector2I(GD.RandRange(1, 9), GD.RandRange(1, 5));
                bool ok = SpawnPacketToScene(id, grid);
                Bootstrap.Log("强制种子雨: " + (ok ? "掉落 " : "失败 ") + id + " @" + grid);
            }
            catch (System.Exception ex) { Bootstrap.Log("强制种子雨异常: " + ex.Message); }
        }

        
        static bool _pvpBankLogged;

        
        
        
        
        
        
        
        
        const bool PvpCardExperiment = true;
        
        
        
        static object _pvpBankLcRef;
        
        static bool _pvpReachLogged;
        
        static bool _pvpMowerLogged;
        
        static int _pvpMowerTimer;
        
        static bool _pvpPreSpawnDone, _pvpBankDone;
        
        static bool _pvpTrayDone;

        
        
        
        
        
        
        
        
        
        
        
        
        
        
        
        
        
        
        
        
        
        
        
        
        static bool _pvpTrayV3Done;
        public static void PvpFillZombieTrayV3()
        {
            try
            {
                if (NetPvp.Active == false || NetSession.MyFaction != NetFaction.Zombie) return;
                if (_pvpTrayV3Done) return;
                var tdm = GetTdmInstance();
                if (tdm == null || _tdmType == null) return;

                var gm = _tdmType.GetMethod("GetPacketBankFeature", Type.EmptyTypes);
                if (gm == null) { _pvpTrayV3Done = true; Bootstrap.Log("卡槽V3: 找不到 GetPacketBankFeature"); Bootstrap.FlushLog(); return; }
                object bank = gm.Invoke(tdm, null);
                if (bank == null) return;   
                var bt = bank.GetType();

                
                object seed = null;
                try
                {
                    
                    
                    seed = NetGetFeature("SeedBank");
                    if (seed == null)
                    {
                        var gfm = bt.GetMethod("GetFeature");
                        if (gfm != null)
                        {
                            var ps2 = gfm.GetParameters();
                            if (ps2.Length == 1)
                            {
                                object a2 = ps2[0].ParameterType == typeof(string) ? (object)"SeedBank" : new Godot.StringName("SeedBank");
                                seed = gfm.Invoke(bank, new object[] { a2 });
                            }
                        }
                    }
                }
                catch (Exception ex) { _pvpTrayV3Done = true; Bootstrap.Log("卡槽V3: 取 SeedBank 异常 " + ex.Message); Bootstrap.FlushLog(); return; }
                if (seed == null) { _pvpTrayV3Done = true; Bootstrap.Log("卡槽V3: 拿不到 SeedBank feature"); Bootstrap.FlushLog(); return; }

                object scfg = PvpReadField(seed, "config");
                if (scfg == null) { _pvpTrayV3Done = true; Bootstrap.Log("卡槽V3: SeedBank.config 为空"); Bootstrap.FlushLog(); return; }

                
                string bankName = PvpBestZombieBankName();
                if (string.IsNullOrEmpty(bankName)) { _pvpTrayV3Done = true; Bootstrap.Log("卡槽V3: 找不到含僵尸卡的卡包"); Bootstrap.FlushLog(); return; }

                
                
                
                
                object fcfg = PvpReadField(bank, "config");
                if (fcfg == null) { _pvpTrayV3Done = true; Bootstrap.Log("卡槽V3: 拿不到 PacketBank.config"); Bootstrap.FlushLog(); return; }
                string oldName = PvpReadField(fcfg, "packetBankType") as string;
                if (!PvpWriteField(fcfg, "packetBankType", bankName))
                {
                    _pvpTrayV3Done = true;
                    Bootstrap.Log("卡槽V3: packetBankType 写入失败（类型=" + fcfg.GetType().Name + "）");
                    Bootstrap.FlushLog();
                    return;
                }

                
                
                var pbi = bt.GetMethod("PacketBankInit", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (pbi == null) { _pvpTrayV3Done = true; Bootstrap.Log("卡槽V3: 找不到 PacketBankInit"); Bootstrap.FlushLog(); return; }
                pbi.Invoke(bank, null);

                
                try
                {
                    var gbd = _tdmType.GetMethod("GetPacketBankData", new Type[] { typeof(string) });
                    var data = gbd != null ? gbd.Invoke(null, new object[] { bankName }) : null;
                    if (data != null)
                    {
                        var spd = bt.GetMethod("SetPacketBankData", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                        if (spd != null) spd.Invoke(bank, new object[] { data });
                    }
                    var cc = bt.GetMethod("CategoryChoose", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                    if (cc != null)
                    {
                        var p0 = cc.GetParameters()[0].ParameterType;
                        object cat = p0 == typeof(string) ? (object)"Zombie" : new Godot.StringName("Zombie");
                        cc.Invoke(bank, new object[] { cat, true });
                    }
                }
                catch { }

                _pvpTrayV3Done = true;
                Bootstrap.Log("对战V3：packetBankType " + oldName + " → " + bankName + "，已 PacketBankInit + SetPacketBankData + CategoryChoose(Zombie)");
                Bootstrap.FlushLog();
            }
            catch (Exception ex) { _pvpTrayV3Done = true; Bootstrap.Log("卡槽V3异常: " + ex.GetType().Name + " " + ex.Message); Bootstrap.FlushLog(); }
        }

        static string _pvpBestBank;
        static bool _pvpBestBankTried;
        
        
        public static string PvpBestZombieBankName()
        {
            if (_pvpBestBankTried) return _pvpBestBank;
            try
            {
                if (_tdmType == null) return null;
                var gbd = _tdmType.GetMethod("GetPacketBankData", new Type[] { typeof(string) });
                if (gbd == null) return null;
                var rmType = FindType("ResourceManager");
                if (rmType == null) return null;
                var fld = rmType.GetField("Instance", BindingFlags.Public | BindingFlags.Static);
                object rm = fld != null ? fld.GetValue(null) : null;
                if (rm == null) { var p = rmType.GetProperty("Instance", BindingFlags.Public | BindingFlags.Static); if (p != null) rm = p.GetValue(null); }
                if (rm == null) return null;
                var bp = rm.GetType().GetProperty("TOWERDEFENSE_PACKETBANKS", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (bp == null) return null;
                if (!(bp.GetValue(rm) is System.Collections.IDictionary banks)) return null;

                int best = 0;
                foreach (var k in banks.Keys)
                {
                    try
                    {
                        string name = k as string ?? k.ToString();
                        var d = gbd.Invoke(null, new object[] { name });
                        if (d == null) continue;
                        var zl = d.GetType().GetMethod("GetZombieList", Type.EmptyTypes);
                        if (zl == null) continue;
                        var r = zl.Invoke(d, null);
                        if (!(r is System.Collections.ICollection c)) continue;
                        if (c.Count > best) { best = c.Count; _pvpBestBank = name; }
                    }
                    catch { }
                }
                _pvpBestBankTried = true;
                Bootstrap.Log("卡槽V3: 僵尸卡最多的卡包 = " + _pvpBestBank + "（" + best + " 张）");
                Bootstrap.FlushLog();
            }
            catch { _pvpBestBankTried = true; }
            return _pvpBestBank;
        }

        public static void PvpFillZombieTray()
        {
            try
            {
                if (!PvpCardExperiment) return;
                PvpFillZombieTrayV3();
                return;
                if (!NetPvp.Active || NetSession.MyFaction != NetFaction.Zombie) return;
                if (_pvpTrayDone) return;
                var tdm = GetTdmInstance();
                if (tdm == null || _tdmType == null) return;

                var gm = _tdmType.GetMethod("GetPacketBankFeature", Type.EmptyTypes);
                if (gm == null) { _pvpTrayDone = true; Bootstrap.Log("卡槽: 找不到 GetPacketBankFeature"); Bootstrap.FlushLog(); return; }
                object bank = gm.Invoke(tdm, null);
                if (bank == null) return;   

                var bt = bank.GetType();
                var ids = NetPvp.ZombieTrayIds();
                var arr = new Godot.Collections.Array();
                for (int i = 0; i < ids.Count; i++)
                {
                    var cc = GetConfig(ids[i]);
                    
                    if (cc is Godot.GodotObject go) arr.Add(go);
                }
                if (arr.Count == 0) { _pvpTrayDone = true; Bootstrap.Log("卡槽: 僵尸卡配置全为空"); Bootstrap.FlushLog(); return; }

                
                try { bt.GetMethod("PacketBankInit", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)?.Invoke(bank, null); } catch { }

                var plc = bt.GetMethod("PacketListChoose", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (plc != null)
                {
                    plc.Invoke(bank, new object[] { arr });
                    _pvpTrayDone = true;
                    Bootstrap.Log("对战：已用 PacketListChoose 把 " + arr.Count + " 张僵尸卡交给卡槽（" + bt.Name + "）");
                    Bootstrap.FlushLog();
                    return;
                }

                
                var svp = bt.GetMethod("SetVirtualizedPackets", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (svp == null) { _pvpTrayDone = true; Bootstrap.Log("卡槽: " + bt.Name + " 上既没有 PacketListChoose 也没有 SetVirtualizedPackets"); Bootstrap.FlushLog(); return; }
                svp.Invoke(bank, new object[] { arr });
                _pvpTrayDone = true;
                Bootstrap.Log("对战：已把 " + arr.Count + " 张僵尸卡灌入卡槽（退化路径 SetVirtualizedPackets）");
                Bootstrap.FlushLog();
            }
            catch (Exception ex) { _pvpTrayDone = true; Bootstrap.Log("卡槽异常: " + ex.GetType().Name + " " + ex.Message); Bootstrap.FlushLog(); }
        }

        
        
        
        
        
        
        
        
        static bool PvpFillEntryArray(object owner, string objField, string objField2, string arrField, string[] names, out string err)
        {
            err = "";
            try
            {
                object target = owner;
                
                var of = FindFieldInfo(owner, objField) ?? FindFieldInfo(owner, objField2);
                if (of == null) { err = "找不到字段 " + objField + "/" + objField2; return false; }
                if (!of.FieldType.IsArray)
                {
                    target = of.GetValue(owner);
                    if (target == null) { err = objField + " 为空"; return false; }
                    var af = FindFieldInfo(target, arrField) ?? FindFieldInfo(target, arrField.Substring(0, 1).ToUpperInvariant() + arrField.Substring(1));
                    if (af == null) { err = "找不到 " + of.FieldType.Name + "." + arrField; return false; }
                    of = af;
                }
                if (!of.FieldType.IsArray) { err = of.Name + " 不是数组（" + of.FieldType.Name + "）"; return false; }

                var elem = of.FieldType.GetElementType();
                var arr = System.Array.CreateInstance(elem, names.Length);
                int n = 0;
                for (int i = 0; i < names.Length; i++)
                {
                    object item = null;
                    try { item = Activator.CreateInstance(elem); } catch { }
                    if (item == null) continue;
                    bool set = PvpWriteField(item, "Name", names[i]);
                    if (!set) set = PvpWriteField(item, "PacketName", names[i]);
                    if (!set) continue;
                    arr.SetValue(item, n++);
                }
                if (n == 0) { err = elem.Name + " 上没有 Name/PacketName 字段"; return false; }
                if (n != arr.Length) { var t2 = System.Array.CreateInstance(elem, n); System.Array.Copy(arr, t2, n); arr = t2; }
                of.SetValue(target, arr);
                return true;
            }
            catch (Exception ex) { err = ex.GetType().Name + " " + ex.Message; return false; }
        }

        
        
        static void PvpDiag(string why)
        {
            if (!NetPvp.Active || _pvpReachLogged) return;
            
            
            if (!NetIsInBattleLevel()) return;
            _pvpReachLogged = true;
            Bootstrap.Log("对战换卡槽: 未生效 —— " + why);
            Bootstrap.FlushLog();
        }

        
        
        
        
        static void ApplyForceLevelFeatures(Node root)
        {
            try
            {
                if (_forceLevelApplied) { PvpDiag("本关已经注入过了(_forceLevelApplied=true)"); return; }
                var tdm = GetTdmInstance();
                if (tdm == null || _tdmType == null) { PvpDiag("拿不到 TowerDefenseManager"); return; }
                object control = null;
                try
                {
                    var cp = _tdmType.GetProperty("CurrentControl", BindingFlags.Public | BindingFlags.Static);
                    if (cp != null) control = cp.GetValue(null);
                }
                catch { }
                if (control == null) { PvpDiag("CurrentControl 为空（战斗还没开始）"); return; }   
                
                if (!ReferenceEquals(_forceLvControlRef, control)) { _forceLvControlRef = control; _forceLevelApplied = false; }
                
                try
                {
                    var cs = root != null && root.GetTree() != null ? root.GetTree().CurrentScene : null;
                    string csn = cs != null && GodotObject.IsInstanceValid(cs) ? cs.GetType().Name : "";
                    if (csn.Length > 0 && csn != _forceSceneName)
                    {
                        _forceSceneName = csn;
                        _forceLevelApplied = false;
                    }
                }
                catch { }
                var ct = control.GetType();
                var readyF = ct.GetField("_battleGraphReady", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (readyF == null) { PvpDiag("找不到 _battleGraphReady 字段"); return; }
                bool ready = (bool)readyF.GetValue(control);
                if (ready) { PvpDiag("battleGraphReady 已为 true —— 注入窗口已经错过了"); return; }   
                var lc = FindPropOrFieldVal(control, "levelConfig");
                if (lc == null) { PvpDiag("拿不到 levelConfig"); return; }

                
                if (NetPvp.Active && !_pvpReachLogged)
                {
                    _pvpReachLogged = true;
                    Bootstrap.Log("对战换卡槽: 已进入注入窗口，阵营=" + NetSession.MyFaction +
                                  "，类型=" + lc.GetType().Name +
                                  "，有 packetBankList=" + (FindFieldInfo(lc, "packetBankList") != null));
                    Bootstrap.FlushLog();
                }

                
                
                
                
                if (NetPvp.Active && !_pvpMowerLogged)
                {
                    try
                    {
                        
                        
                        
                        
                        
                        string me;
                        if (PvpRemoveAllMowers(out me))
                        {
                            _pvpMowerLogged = true;
                            Bootstrap.Log("对战：已用 CommandManager.RemoveAllMowers() 删除小推车");
                            Bootstrap.FlushLog();
                        }
                        else
                        {
                            _pvpMowerLogged = true;
                            Bootstrap.Log("对战：删小推车失败 —— " + me);
                            Bootstrap.FlushLog();
                        }
                        var mf = FindFieldInfo(lc, "mowerUse");
                        if (mf == null) mf = FindFieldInfo(lc, "MowerUse");
                        if (mf != null && (mf.FieldType == typeof(bool) || mf.FieldType == typeof(Boolean)))
                        {
                            mf.SetValue(lc, false);
                            _pvpMowerLogged = true;
                            Bootstrap.Log("对战：已关闭小推车（MowerUse=false）");
                            Bootstrap.FlushLog();
                        }
                        else if (!_pvpMowerLogged)
                        {
                            _pvpMowerLogged = true;
                            Bootstrap.Log("对战：找不到 mowerUse 字段（类型=" + lc.GetType().Name + "）");
                            Bootstrap.FlushLog();
                        }
                    }
                    catch { }
                }

                
                
                
                
                if (PvpCardExperiment && NetPvp.Active && !_pvpPreSpawnDone)
                {
                    _pvpPreSpawnDone = true;
                    string e1;
                    if (PvpFillEntryArray(lc, "preSpawn", "PreSpawn", "packet", new string[] { NetPvp.TargetZombieKey }, out e1))
                    {
                        NetPvp.TargetPlacedByLevel = true;
                        Bootstrap.Log("对战：已用 PreSpawn 预置标靶僵尸 " + NetPvp.TargetZombieKey);
                    }
                    else Bootstrap.Log("对战：PreSpawn 预置标靶失败 —— " + e1);
                    Bootstrap.FlushLog();
                }

                
                
                
                
                
                
                
                
                
                
                
                
                if (PvpCardExperiment && NetPvp.Active && NetSession.MyFaction == NetFaction.Zombie
                    && !ReferenceEquals(_pvpBankLcRef, lc))
                {
                    _pvpBankLcRef = lc;
                    try
                    {
                        var listF = FindFieldInfo(lc, "packetBankList");
                        var bmF = FindFieldInfo(lc, "_packetBankMethod");
                        if (listF != null && listF.FieldType.IsArray)
                        {
                            var ids = NetPvp.ZombieTrayIds();
                            var elem = listF.FieldType.GetElementType();
                            var arr = System.Array.CreateInstance(elem, ids.Count);
                            int n = 0;
                            for (int i = 0; i < ids.Count; i++)
                            {
                                var cc = GetConfig(ids[i]);
                                if (cc == null) continue;
                                try { arr.SetValue(cc, n++); } catch { }
                            }
                            if (n > 0)
                            {
                                if (n != arr.Length)
                                {
                                    var trim = System.Array.CreateInstance(elem, n);
                                    System.Array.Copy(arr, trim, n);
                                    arr = trim;
                                }
                                listF.SetValue(lc, arr);
                                
                                if (bmF != null && bmF.FieldType.IsEnum)
                                {
                                    bool ok = false;
                                    try { bmF.SetValue(lc, Enum.Parse(bmF.FieldType, "PRESET", true)); ok = true; } catch { }
                                    if (!ok) { try { bmF.SetValue(lc, System.Enum.ToObject(bmF.FieldType, 2)); } catch { } }
                                }
                                if (!_pvpBankLogged)
                                {
                                    _pvpBankLogged = true;
                                    Bootstrap.Log("对战模式：僵尸方卡槽已换为僵尸卡 " + n + " 张（走原版卡槽）");
                                }
                            }
                            else if (!_pvpBankLogged)
                            {
                                _pvpBankLogged = true;
                                Bootstrap.Log("对战模式：僵尸方卡槽没配上（GetConfig 全为空，类型=" + lc.GetType().Name + "）");
                            }
                        }
                        else if (!_pvpBankLogged)
                        {
                            _pvpBankLogged = true;
                            Bootstrap.Log("对战模式：找不到 packetBankList（类型=" + lc.GetType().Name +
                                          "，字段=" + (listF != null) + "，是数组=" + (listF != null && listF.FieldType.IsArray) + "）");
                        }
                    }
                    catch (Exception ex) { Bootstrap.Log("对战换卡槽异常: " + ex.Message); }
                }

                var fd = FindPropOrFieldVal(lc, "featureData");
                if (!(fd is System.Collections.IDictionary fdDict)) return;
                bool oldStyle = lc.GetType().Name.Contains("TowerDefenseLevelConfig") && !lc.GetType().Name.Contains("New");
                bool isOld = lc.GetType().Name == "TowerDefenseLevelConfig";

                
                if (ModSettings.ForceFog && !fdDict.Contains("Fog"))
                {
                    object fogMgr = null;
                    try
                    {
                        var ft = FindType("TowerDefenseLevelFogManagerConfig");
                        if (ft != null) fogMgr = Activator.CreateInstance(ft);
                    }
                    catch { }
                    var fogData = new Godot.Collections.Dictionary();
                    fogData["Open"] = true; fogData["BeginColumn"] = 5; fogData["ExtraColumns"] = 10;
                    fogData["BlowReturnDelay"] = 25.0; fogData["BlowDistance"] = 1400.0;
                    fogData["BlowDuration"] = 1.5; fogData["ReturnDuration"] = 3.0;
                    fogData["EntryDuration"] = 3.0; fogData["EntryStartX"] = 1350.0;
                    if (fogMgr != null)
                    {
                        TrySetField(fogMgr, "open", true);
                        TrySetField(fogMgr, "beginColumn", 5);
                        TrySetField(fogMgr, "extraColumns", 10);
                        
                        if (isOld) TrySetField(lc, "fogManager", fogMgr);
                        
                        try
                        {
                            var ex = fogMgr.GetType().GetMethod("Export", Type.EmptyTypes);
                            if (ex != null) fdDict["Fog"] = ex.Invoke(fogMgr, null);
                            else fdDict["Fog"] = fogData;
                        }
                        catch { fdDict["Fog"] = fogData; }
                    }
                    else
                    {
                        fdDict["Fog"] = fogData;
                    }
                    Bootstrap.Log("强制迷雾: 已注入 Fog featureData");
                }

                
                if (ModSettings.CanChooseAll)
                {
                    
                    fdDict.Remove("ConveyorBelt");
                    fdDict.Remove("RainMode");
                    if (isOld)
                    {
                        var pm = FindFieldRec(lc.GetType(), "_packetBankMethod");
                        if (pm != null)
                        {
                            try { pm.SetValue(lc, Enum.Parse(pm.FieldType, "CHOOSE")); } catch { }
                        }
                    }
                    if (!fdDict.Contains("SeedBank"))
                    {
                        var sbData = new Godot.Collections.Dictionary();
                        sbData["Method"] = "CHOOSE";
                        sbData["PlantColumn"] = false;
                        sbData["ColdDownStart"] = true;
                        sbData["ColdDownUse"] = true;
                        var pkt = new Godot.Collections.Array();
                        foreach (var id in GetPacketIds(true))
                        {
                            var d = new Godot.Collections.Dictionary();
                            d["Name"] = id;
                            pkt.Add(d);
                        }
                        sbData["Packet"] = pkt;
                        fdDict["SeedBank"] = sbData;
                        var pbData = new Godot.Collections.Dictionary();
                        pbData["PacketBankName"] = "";
                        fdDict["PacketBank"] = pbData;
                        Bootstrap.Log("强制选卡: 已注入 SeedBank/PacketBank featureData（" + pkt.Count + " 张）");
                    }
                }

                
                
                
                
                if (ModSettings.GloveMode)
                {
                    if (!fdDict.Contains("Glove"))
                    {
                        fdDict["Glove"] = new Godot.Collections.Dictionary();
                        Bootstrap.Log("强制手套: 已注入 Glove featureData（原生手套）");
                    }
                    
                    try
                    {
                        var gsmType = FindType("GameSaveManager");
                        var gsm = gsmType?.GetField("Instance", BindingFlags.Public | BindingFlags.Static)?.GetValue(null);
                        if (gsm != null && gsmType != null)
                        {
                            var setFeat = gsmType.GetMethod("SetFeatureValue", new Type[] { typeof(string), typeof(Godot.Variant) });
                            if (setFeat != null)
                            {
                                setFeat.Invoke(gsm, new object[] { "Glove", Godot.Variant.From(1) });
                                Bootstrap.Log("强制手套: 已写存档 SetFeatureValue(Glove)=1");
                            }
                        }
                    }
                    catch { }
                }

                _forceLevelApplied = true;
            }
            catch (System.Exception ex) { Bootstrap.Log("强制关卡功能异常: " + ex.Message); }
        }

        
        
        
        static void ApplyIgnoreRedLine(Node root)
        {
            try
            {
                var tree = root.GetTree();
                Node start = tree != null && tree.Root != null ? tree.Root : root;
                RedLineWalk(start);
                
                var tdm = GetTdmInstance();
                if (tdm == null || _tdmType == null) return;
                try
                {
                    var mf = _tdmType.GetMethod("GetMapFeature", Type.EmptyTypes);
                    object mapFeat = mf != null ? mf.Invoke(tdm, null) : null;
                    if (mapFeat != null)
                    {
                        var sf = FindFieldRec(mapFeat.GetType(), "stripeRow");
                        if (sf != null && sf.FieldType == typeof(int))
                        {
                            int cur = (int)sf.GetValue(mapFeat);
                            if (cur != -1)
                            {
                                sf.SetValue(mapFeat, -1);
                                if (!_redLineLogged) { _redLineLogged = true; Bootstrap.Log("无视红线: stripeRow " + cur + " → -1（两边可种）"); }
                            }
                        }
                    }
                }
                catch { }
            }
            catch { }
        }

        static void RedLineWalk(Node node)
        {
            foreach (var child in node.GetChildren(true))
            {
                try
                {
                    if (child.GetType().Name == "WarningLine")
                    {
                        try { child.Set("process_mode", 3); } catch { }   
                    }
                }
                catch { }
                RedLineWalk(child);
            }
        }

        
        static System.Reflection.FieldInfo FindFieldRec(System.Type t, string name)
        {
            while (t != null && t != typeof(object))
            {
                var f = t.GetField(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (f != null) return f;
                t = t.BaseType;
            }
            return null;
        }

        
        static void TrySetField(object obj, string name, object val)
        {
            try
            {
                var f = FindFieldRec(obj.GetType(), name);
                if (f != null) f.SetValue(obj, val);
            }
            catch { }
        }

        
        
        static bool _squashDiag;
        static void ApplyPlantSquash(Node root)
        {
            try
            {
                if (root == null || !GodotObject.IsInstanceValid(root)) return;
                
                if (_squashCache.Count == 0 || ++_squashRefreshTimer >= 30)
                {
                    _squashRefreshTimer = 0;
                    _squashCache.Clear();
                    var tree = root.GetTree();
                    Node start = tree != null && tree.Root != null ? tree.Root : root;
                    CollectSquashRoles(start);
                    if (!_squashDiag)
                    {
                        _squashDiag = true;
                        int p = 0, z = 0;
                        foreach (var n in _squashCache)
                        {
                            try { if (ESP.GetCamp(n) == "Zombie") z++; else p++; } catch { }
                        }
                        Bootstrap.Log("Q弹/果冻: 角色缓存 植物=" + p + " 僵尸=" + z + " 果冻=" + ModSettings.JellyMode + " 缓存总数=" + _squashCache.Count);
                    }
                }
                ulong frame = Engine.GetProcessFrames();
                bool jelly = ModSettings.JellyMode;
                
                float period = jelly ? 12 : 30;
                float ph = (float)((frame % period) / (double)period) * Mathf.Pi * 2f;
                float sy = 1f - 0.5f * Mathf.Sin(ph);
                for (int i = 0; i < _squashCache.Count; i++)
                {
                    var n2 = _squashCache[i];
                    if (n2 == null || !GodotObject.IsInstanceValid(n2))
                    {
                        _squashCache.RemoveAt(i); i--; continue;
                    }
                    if (jelly)
                    {
                        
                        float sx = 1f + 0.35f * Mathf.Sin(ph * 2f);
                        n2.Scale = new Vector2(sx, sy);
                    }
                    else
                    {
                        n2.Scale = new Vector2(n2.Scale.X, sy);   
                    }
                }
            }
            catch { }
        }

        static void CollectSquashRoles(Node node)
        {
            foreach (var child in node.GetChildren(true))
            {
                try
                {
                    if (child is Node2D n2 && GodotObject.IsInstanceValid(n2))
                    {
                        var camp = ESP.GetCamp(n2);
                        if (camp == "Plant" || camp == "Zombie")
                            _squashCache.Add(n2);
                    }
                }
                catch { }
                CollectSquashRoles(child);
            }
        }

        
        
        
        
        
        
        
        
        
        
        
        static readonly System.Collections.Generic.Dictionary<Type, System.Reflection.FieldInfo[]> _cannonFieldCache = new();
        static readonly System.Collections.Generic.Dictionary<ulong, double> _cannonPrevRemain = new();
        static readonly System.Collections.Generic.List<object> _cannonBurstQueue = new();
        static int _cannonProjLog;
        static int _cannonBurstLog;

        static void ApplyCannonNoCooldown(Node root)
        {
            int count = 0;
            foreach (var n2 in _cachePlants)
            {
                if (n2 == null || !GodotObject.IsInstanceValid(n2)) continue;
                try { if (TryProcessCannon(n2)) count++; } catch { }
            }
            FlushCannonBurst();
            if (++_cannonLogTimer >= 240)
            {
                _cannonLogTimer = 0;
                Bootstrap.Log("炮类: 炮=" + count + " 无冷却=" + ModSettings.CannonNoCooldown
                    + " 多发=" + ModSettings.CannonMultiShot + " 换弹=" + (ModSettings.BulletType ?? ""));
            }
        }

        
        
        static bool TryProcessCannon(object obj)
        {
            try
            {
                var cc = FindFieldVal(obj, "_cannonComponent");
                if (cc == null) cc = FindFieldVal(obj, "cannonComponent");   
                if (cc == null)
                {
                    
                    var cm0 = FindFieldVal(obj, "componentManager");
                    if (cm0 != null) cc = FindComponentByTypeName(cm0, "CannonComponent");
                }
                if (cc == null) return false;
                if (cc is GodotObject g0 && !GodotObject.IsInstanceValid(g0)) return false;
                var t = cc.GetType();
                if (!_cannonFieldCache.TryGetValue(t, out var fs))
                {
                    fs = new System.Reflection.FieldInfo[]
                    {
                        t.GetField("_restTimerRunning", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance),
                        t.GetField("_restTimerRemaining", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance),
                        t.GetField("restTime", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance),
                        t.GetField("projectileData", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance),
                    };
                    _cannonFieldCache[t] = fs;
                }
                var runF = fs[0]; var remF = fs[1]; var restF = fs[2]; var pdF = fs[3];
                if (runF == null || remF == null) return false;

                bool running = runF.GetValue(cc) is bool rb && rb;
                double remaining = remF.GetValue(cc) is double rd ? rd : 0.0;
                double restTime = (restF != null && restF.GetValue(cc) is double rt) ? rt : 0.0;
                ulong cid = cc is GodotObject go ? go.GetInstanceId() : 0UL;

                
                
                bool justFired = false;
                if (cid != 0 && running && restTime > 0.01)
                {
                    if (_cannonPrevRemain.TryGetValue(cid, out var prev)
                        && remaining > prev + 0.02 && remaining >= restTime * 0.8)
                        justFired = true;
                    _cannonPrevRemain[cid] = remaining;
                }

                
                TryOverrideCannonProjectile(cc, pdF);

                
                if (justFired && ModSettings.CannonMultiShot > 1)
                {
                    int extra = ModSettings.CannonMultiShot - 1;
                    for (int i = 0; i < extra; i++) _cannonBurstQueue.Add(cc);
                    if (_cannonBurstLog++ % 20 == 0) Bootstrap.Log("炮类多发: 补发 " + extra + " 发");
                }

                
                if (ModSettings.CannonNoCooldown && running && remaining > 0.0)
                    remF.SetValue(cc, 0.0);

                return true;
            }
            catch { }
            return false;
        }

        
        
        
        
        
        
        
        
        
        
        
        
        
        static void TryOverrideCannonProjectile(object cc, System.Reflection.FieldInfo pdF)
        {
            try
            {
                var want = ModSettings.BulletType;
                if (string.IsNullOrEmpty(want)) return;
                if (pdF == null) return;
                var pd = pdF.GetValue(cc);
                if (pd == null) return;
                var pt = pd.GetType();
                var nameF = pt.GetField("projectileName", BindingFlags.Public | BindingFlags.Instance);
                if (nameF == null) return;
                var cur = nameF.GetValue(pd);
                string curS = cur != null ? cur.ToString() : null;
                if (curS == want) return;   
                nameF.SetValue(pd, new StringName(want));
                var inv = pt.GetMethod("InvalidateConfigCache", Type.EmptyTypes);
                if (inv != null) { try { inv.Invoke(pd, null); } catch { } }
                
                var bc = pt.GetMethod("BuildConfig", Type.EmptyTypes);
                if (bc != null)
                {
                    object built = null;
                    try { built = bc.Invoke(pd, null); } catch { built = null; }
                    if (built == null)
                    {
                        nameF.SetValue(pd, cur);
                        if (inv != null) { try { inv.Invoke(pd, null); } catch { } }
                        if (_cannonProjLog++ % 20 == 0) Bootstrap.Log("炮类换弹: " + want + " 不是合法炮弹，已还原");
                        return;
                    }
                }
                if (_cannonProjLog++ % 20 == 0) Bootstrap.Log("炮类换弹: " + curS + " → " + want);
            }
            catch { }
        }

        
        
        static void FlushCannonBurst()
        {
            if (_cannonBurstQueue.Count == 0) return;
            int n = Math.Min(2, _cannonBurstQueue.Count);
            for (int i = 0; i < n; i++)
            {
                object cc = _cannonBurstQueue[0];
                _cannonBurstQueue.RemoveAt(0);
                try
                {
                    if (cc is GodotObject g && !GodotObject.IsInstanceValid(g)) continue;
                    var t = cc.GetType();
                    var fa = t.GetMethod("FireAt", new Type[] { typeof(Vector2) });
                    if (fa == null) continue;
                    var tp = t.GetField("targetPos", BindingFlags.Public | BindingFlags.Instance);
                    Vector2 pos = (tp != null && tp.GetValue(cc) is Vector2 v) ? v : Vector2.Zero;
                    
                    var remF = t.GetField("_restTimerRemaining", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                    if (remF != null) remF.SetValue(cc, 0.0);
                    fa.Invoke(cc, new object[] { pos });
                }
                catch { }
            }
        }

        
        
        public static void AccelerateTimer(object comp, double delta)
        {
            Probe();
            try
            {
                
                if (++_accelCallCount >= 120)
                {
                    _accelCallCount = 0;
                    Bootstrap.Log("加速调用: comp=" + (comp != null ? comp.GetType().Name : "null") + " 植物=" + ModSettings.PlantAttackSpeed + " 僵尸=" + ModSettings.ZombieAttackSpeed);
                }
                var parent = FindFieldVal(comp, "parent");
                if (parent is Node2D n2)
                {
                    var camp = ESP.GetCamp(n2);
                    
                    
                    double mult;
                    if (camp == "Plant") mult = ModSettings.PlantAttackSpeed;
                    else if (camp == "Zombie") mult = ModSettings.ZombieAttackSpeed;
                    else return;
                    if (mult > 0.01 && Math.Abs(mult - 1.0) > 0.001)
                    {
                        double t = GetFieldVal(comp, "timer");
                        if (t > 0.0)
                        {
                            double nt = t - delta * (mult - 1.0);
                            SetFieldVal(comp, "timer", nt);
                            if (++_accelDiagTimer >= 120)
                            {
                                _accelDiagTimer = 0;
                                Bootstrap.Log("加速执行: " + parent.GetType().Name + " camp=" + (camp ?? "null") + " timer=" + t.ToString("0.00") + "->" + nt.ToString("0.00") + " mult=" + mult);
                            }
                        }
                        else if (++_accelDiagTimer >= 120)
                        {
                            _accelDiagTimer = 0;
                            string finfo = "notfound";
                            try { var fi = comp.GetType().GetField("timer", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance); if (fi != null) finfo = "found type=" + fi.FieldType.Name + " val=" + fi.GetValue(comp); } catch (System.Exception ex) { finfo = "err:" + ex.Message; }
                            Bootstrap.Log("加速失败: timer=" + t + " field=" + finfo + " comp=" + comp.GetType().Name);
                        }
                    }
                    if (!_ilAttackLogged || ++_ilAttackLogTimer >= 120)
                    {
                        if (_ilAttackLogTimer >= 120) _ilAttackLogTimer = 0;
                        _ilAttackLogged = true;
                        Bootstrap.Log("IL攻速触发: parent=" + parent.GetType().Name + " camp=" + (camp ?? "null") + " 植物=" + ModSettings.PlantAttackSpeed + " 僵尸=" + ModSettings.ZombieAttackSpeed);
                    }
                }
            }
            catch { }
        }

        
        
        
        
        public static void AccelerateFireTimer(object comp, double delta)
        {
            try
            {
                if (comp == null) return;
                float mult = ModSettings.PlantAttackSpeed;
                if (mult <= 0.01f || Math.Abs(mult - 1.0f) < 0.001f) return;
                var t = comp.GetType();
                var fi = t.GetField("timer", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (fi == null) return;
                bool isFloat = fi.FieldType == typeof(float);
                double cur = isFloat ? (float)fi.GetValue(comp) : (double)fi.GetValue(comp);
                if (cur <= 0.0) return;
                double nt = cur - delta * (mult - 1.0);
                fi.SetValue(comp, isFloat ? (object)(float)nt : (object)nt);
            }
            catch { }
        }

        
        
        
        
        public static void CannonNoCooldownTick(object comp)
        {
            try
            {
                if (!ModSettings.CannonNoCooldown || comp == null) return;
                var t = comp.GetType();
                var bf = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
                var rem = t.GetField("_restTimerRemaining", bf);
                if (rem != null && rem.FieldType == typeof(double)) rem.SetValue(comp, 0.0);
                var prem = t.GetField("_pausedRestTimerRemaining", bf);
                if (prem != null && prem.FieldType == typeof(double)) prem.SetValue(comp, 0.0);
            }
            catch { }
        }

        
        public static void ApplyAttackSpeedPatch(object comp)
        {
            Probe();
            try
            {
                if (++_attackTick % 3 != 0) return;   
                var parent = FindFieldVal(comp, "parent");
                if (parent is Node2D n2)
                {
                    var camp = ESP.GetCamp(n2);
                    if (camp == "Plant" && ModSettings.PlantAttackSpeed > 0.01f && ModSettings.PlantAttackSpeed != 1.0f)
                    {
                        double baseV = GetFieldVal(comp, "attackIntervalBase");
                        if (baseV <= 0.0) baseV = 1.5;
                        SetFieldVal(comp, "attackInterval", baseV / ModSettings.PlantAttackSpeed);
                    }
                    if (camp == "Zombie" && ModSettings.ZombieAttackSpeed > 0.01f && ModSettings.ZombieAttackSpeed != 1.0f)
                    {
                        double baseV = GetFieldVal(comp, "attackIntervalBase");
                        if (baseV <= 0.0) baseV = 1.5;
                        SetFieldVal(comp, "attackInterval", baseV / ModSettings.ZombieAttackSpeed);
                    }
                    if (!_ilAttackLogged || ++_ilAttackLogTimer >= 120)
                    {
                        if (_ilAttackLogTimer >= 120) _ilAttackLogTimer = 0;
                        _ilAttackLogged = true;
                        Bootstrap.Log("IL攻速触发: parent=" + parent.GetType().Name + " camp=" + (camp ?? "null") + " 植物=" + ModSettings.PlantAttackSpeed + " 僵尸=" + ModSettings.ZombieAttackSpeed);
                    }
                }
                else if (!_ilAttackLogged)
                {
                    _ilAttackLogged = true;
                    Bootstrap.Log("IL攻速: 找不到 parent " + (comp != null ? comp.GetType().Name : "null"));
                }
            }
            catch (System.Exception ex) { if (!_ilAttackLogged) { _ilAttackLogged = true; Bootstrap.Log("IL攻速异常: " + ex.Message); } }
        }

        
        
        public static double ScaleDamageInstance(object inst, double num)
        {
            if (ModSettings.PlantHP == 1.0f && ModSettings.ZombieHP == 1.0f &&
                !ModSettings.PlantInvincible && !ModSettings.ZombieInvincible)
                return num;
            double result = num;
            try
            {
                var character = FindFieldVal(inst, "character");
                if (character is Node2D n2)
                {
                    var camp = ESP.GetCamp(n2);
                    
                    if (camp == "Plant" && ModSettings.PlantInvincible) result = 0.0;
                    if (camp == "Zombie" && ModSettings.ZombieInvincible) result = 0.0;
                    if (++_ilScaleLogTimer >= 6000)
                    {
                        _ilScaleLogTimer = 0;
                        Bootstrap.Log("IL伤害缩放: camp=" + (camp ?? "null") + " 伤=" + num + "->" + result);
                    }
                }
            }
            catch { }
            return result;
        }

        
        
        public static bool IsDamageBlockedInstance(object inst)
        {
            if (!ModSettings.PlantInvincible && !ModSettings.ZombieInvincible)
                return false;
            try
            {
                var character = FindFieldVal(inst, "character");
                if (character is Node2D n2)
                {
                    var camp = ESP.GetCamp(n2);
                    if (camp == "Plant" && ModSettings.PlantInvincible) return true;
                    if (camp == "Zombie" && ModSettings.ZombieInvincible) return true;
                    if (++_ilBlockLogTimer >= 6000)
                    {
                        _ilBlockLogTimer = 0;
                        Bootstrap.Log("IL无敌屏蔽: camp=" + (camp ?? "null"));
                    }
                }
            }
            catch { }
            return false;
        }

        static double GetFieldVal(object o, string name)
        {
            try
            {
                var t = o.GetType();
                while (t != null)
                {
                    var fi = t.GetField(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                    if (fi != null) return (double)fi.GetValue(o);
                    t = t.BaseType;
                }
            }
            catch { }
            return 0.0;
        }

        static void SetFieldVal(object o, string name, double val)
        {
            try
            {
                var t = o.GetType();
                while (t != null)
                {
                    var fi = t.GetField(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                    if (fi != null) { fi.SetValue(o, val); return; }
                    t = t.BaseType;
                }
            }
            catch { }
        }
    }
}
