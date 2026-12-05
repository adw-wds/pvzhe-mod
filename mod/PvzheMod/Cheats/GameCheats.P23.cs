using System;
using System.Reflection;
using Godot;

namespace PvzheMod
{
    public static partial class GameCheats
    {
        
        
        
        

        static int _trickTimer;
        static int _trickCvTimer;
        static readonly System.Collections.Generic.Dictionary<string, object> _trickFeatRef = new();
        static readonly System.Collections.Generic.Dictionary<string, string> _trickApplied = new();

        
        static System.Collections.Generic.List<string> TrickPoolIds()
        {
            var r = new System.Collections.Generic.List<string>();
            string raw = ModSettings.TrickPool ?? "";
            foreach (var part in raw.Split(new[] { ',', ' ', ';', '|', '\r', '\n', '\t', '，', '、' }, System.StringSplitOptions.RemoveEmptyEntries))
            {
                string s = part.Trim();
                if (s.Length > 0 && !r.Contains(s)) r.Add(s);
            }
            return r;
        }

        
        static bool TrickBoxOn => ModSettings.TrickEnabled || ModSettings.TrickBox;
        static bool TrickRainOn => ModSettings.TrickEnabled || ModSettings.TrickRain;
        static bool TrickConveyorOn => ModSettings.TrickEnabled || ModSettings.TrickConveyor;
        static bool TrickAnyOn => ModSettings.TrickEnabled || ModSettings.TrickBox || ModSettings.TrickRain || ModSettings.TrickConveyor;

        
        static readonly System.Collections.Generic.Dictionary<string, object> _trickPoolFeat = new();
        static readonly System.Collections.Generic.Dictionary<string, System.Collections.Generic.List<object>> _trickPoolBackup = new();
        static readonly System.Collections.Generic.Dictionary<string, System.Collections.Generic.List<System.Collections.Generic.KeyValuePair<string, object>>> _trickLookupBackup = new();

        
        static void RestoreTrickPool(string featKey)
        {
            try
            {
                if (!_trickPoolFeat.TryGetValue(featKey, out var feat) || feat == null) return;
                bool slot = featKey == "SlotMachine";
                var fld = feat.GetType().GetField(slot ? "_slotItems" : "_packetList", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (fld != null && fld.GetValue(feat) is System.Collections.IList il)
                {
                    il.Clear();
                    if (_trickPoolBackup.TryGetValue(featKey, out var items))
                        foreach (var it in items) { try { il.Add(it); } catch { } }
                }
                if (slot)
                {
                    var lk = FindFieldVal(feat, "_slotItemLookup");
                    if (lk is System.Collections.IDictionary dic)
                    {
                        dic.Clear();
                        if (_trickLookupBackup.TryGetValue(featKey, out var kvs))
                            foreach (var kv in kvs) { try { dic[kv.Key] = kv.Value; } catch { } }
                    }
                }
                Bootstrap.Log("篡改: 已还原 " + featKey + " 原始池");
            }
            catch { }
            _trickPoolFeat.Remove(featKey);
            _trickPoolBackup.Remove(featKey);
            _trickLookupBackup.Remove(featKey);
        }

        
        static void ApplyTrickFeatures(Node root)
        {
            try
            {
                bool on = TrickAnyOn;
                if (!on)
                {
                    
                    RestoreTrickPool("SlotMachine");
                    RestoreTrickPool("RainMode");
                    _trickFeatRef.Clear(); _trickApplied.Clear(); return;
                }
                var ids = TrickPoolIds();
                if (ids.Count == 0)
                {
                    RestoreTrickPool("SlotMachine");
                    RestoreTrickPool("RainMode");
                    _trickFeatRef.Clear(); _trickApplied.Clear(); return;   
                }
                var tdm = GetTdmInstance();
                if (tdm == null || _tdmType == null) return;
                object control = GetBattleControl(tdm);
                if (control == null) return;   
                string sig = string.Join(",", ids) + (ModSettings.TrickFixedOnly ? "|F" : "|R");
                if (TrickBoxOn) TrickLockPool(control, "SlotMachine", ids, sig, true);
                if (TrickRainOn) TrickLockPool(control, "RainMode", ids, sig, false);
                
                Slot.OnFeature(GetControlFeature(control, "SlotMachine"));
            }
            catch { }
        }

        
        static object GetBattleControl(object tdm)
        {
            try
            {
                var cf = _tdmType.GetField("currentControl", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)
                      ?? _tdmType.GetField("currentControl", BindingFlags.Public | BindingFlags.Static);
                return cf != null ? cf.GetValue(tdm) : null;
            }
            catch { return null; }
        }

        
        static object GetControlFeature(object control, string key)
        {
            try
            {
                if (control == null) return null;
                var d = FindFieldVal(control, "featureDictionary");
                if (d is System.Collections.IDictionary idic)
                {
                    foreach (System.Collections.DictionaryEntry e in idic)
                    {
                        string k = e.Key != null ? e.Key.ToString() : "";
                        if (k.Equals(key, StringComparison.OrdinalIgnoreCase)) return e.Value;
                    }
                }
            }
            catch { }
            return null;
        }

        
        static void TrickLockPool(object control, string featKey, System.Collections.Generic.List<string> ids, string sig, bool slotMachine)
        {
            try
            {
                object feat = GetControlFeature(control, featKey);
                if (feat == null) return;   
                if (_trickFeatRef.TryGetValue(featKey, out var lf) && ReferenceEquals(lf, feat)
                    && _trickApplied.TryGetValue(featKey, out var ls) && ls == sig) return;
                string poolField = slotMachine ? "_slotItems" : "_packetList";
                var fld = feat.GetType().GetField(poolField, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (fld == null) { Bootstrap.Log("篡改: " + featKey + " 找不到池字段 " + poolField); return; }
                object list = fld.GetValue(feat);
                if (!(list is System.Collections.IList il)) { Bootstrap.Log("篡改: " + featKey + " 池不是 IList"); return; }
                var add = list.GetType().GetMethod("Add");
                Type elemType = add != null && add.GetParameters().Length == 1 ? add.GetParameters()[0].ParameterType : null;
                if (elemType == null) { Bootstrap.Log("篡改: " + featKey + " 取不到元素类型"); return; }
                
                if (!_trickPoolFeat.TryGetValue(featKey, out var pf) || !ReferenceEquals(pf, feat))
                {
                    _trickPoolFeat[featKey] = feat;
                    var orig = new System.Collections.Generic.List<object>();
                    foreach (var o in il) orig.Add(o);
                    _trickPoolBackup[featKey] = orig;
                    var lkb = new System.Collections.Generic.List<System.Collections.Generic.KeyValuePair<string, object>>();
                    if (slotMachine)
                    {
                        var lk0 = FindFieldVal(feat, "_slotItemLookup");
                        if (lk0 is System.Collections.IDictionary d0)
                            foreach (System.Collections.DictionaryEntry e0 in d0)
                                lkb.Add(new System.Collections.Generic.KeyValuePair<string, object>(e0.Key != null ? e0.Key.ToString() : "", e0.Value));
                    }
                    _trickLookupBackup[featKey] = lkb;
                    Bootstrap.Log("篡改: 已快照 " + featKey + " 原始池 " + orig.Count + " 项");
                }
                il.Clear();
                var lookup = slotMachine ? FindFieldVal(feat, "_slotItemLookup") : null;
                if (lookup != null)
                {
                    var lkClear = lookup.GetType().GetMethod("Clear");
                    if (lkClear != null) { try { lkClear.Invoke(lookup, null); } catch { } }
                }
                int n = 0;
                foreach (var id in ids)
                {
                    object item = slotMachine ? MakeSlotItem(elemType, id) : MakeRainPacket(elemType, id);
                    if (item == null) continue;
                    try { il.Add(item); n++; } catch { }
                    if (lookup != null)
                    {
                        var lkAdd = lookup.GetType().GetMethod("Add");
                        if (lkAdd != null) { try { lkAdd.Invoke(lookup, new object[] { id, item }); } catch { } }
                    }
                }
                if (n > 0)
                {
                    _trickFeatRef[featKey] = feat;
                    _trickApplied[featKey] = sig;
                    Bootstrap.Log("篡改: " + featKey + " 已锁定 " + n + " 张目标卡（池=" + string.Join(",", ids) + "）");
                }
                else
                {
                    
                    RestoreTrickPool(featKey);
                    Bootstrap.Log("篡改: " + featKey + " 重建失败（0 张），已回滚原池");
                }
            }
            catch { }
        }

        
        static object MakeSlotItem(Type elemType, string id)
        {
            try
            {
                object item = Activator.CreateInstance(elemType, true);
                SetPropOrField(item, "Key", id);
                if (!((FindPropOrFieldVal(item, "Key") as string) == id)) { Bootstrap.Log("篡改: SlotItem.Key 写入失败 " + id); return null; }
                SetPropOrField(item, "DisplayKey", id);
                var tf = elemType.GetField("Type", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (tf != null) tf.SetValue(item, Enum.ToObject(tf.FieldType, 0));
                var af = elemType.GetField("Amount", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (af != null) af.SetValue(item, Slot.Mode == Slot.ModeCustom && ModSettings.SlotCount > 1 ? ModSettings.SlotCount : 1);
                var wf = elemType.GetField("Weight", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                
                int weight = 1;
                if (Slot.Mode == Slot.ModeCustom) weight = Slot.WeightOf(id);
                if (wf != null) wf.SetValue(item, weight);
                return item;
            }
            catch { return null; }
        }

        
        static object MakeRainPacket(Type elemType, string id)
        {
            try
            {
                object obj = Activator.CreateInstance(elemType, true);
                SetPropOrField(obj, "name", id);
                SetPropOrField(obj, "weight", 1);
                TrySetField(obj, "maxNum", -1);
                TrySetField(obj, "minNum", -1);
                SetFieldVal(obj, "maxMagnification", 1.0);
                SetFieldVal(obj, "minMagnification", 1.0);
                return obj;
            }
            catch { return null; }
        }

        
        
        static void AutoTrickConveyorSlots(Node root)
        {
            try
            {
                if (!TrickConveyorOn) return;
                var ids = TrickPoolIds();
                if (ids.Count == 0) return;
                var tdm = GetTdmInstance();
                if (tdm == null || _tdmType == null) return;
                object control = GetBattleControl(tdm);
                if (control == null) return;
                object feat = GetControlFeature(control, "ConveyorBelt");
                if (feat == null) return;
                var mgr = FindFieldVal(feat, "conveyorBeltManager");
                if (mgr == null) return;
                var gp = FindMethodByPrefix(mgr.GetType(), "GetPacketChildren", new Type[] { typeof(bool) });
                if (gp == null) return;
                bool mobile = false;
                try { var mb = FindPropOrFieldVal(mgr, "isMobileUI"); if (mb is bool m) mobile = m; } catch { }
                object children = gp.Invoke(mgr, new object[] { mobile });
                if (!(children is System.Collections.IEnumerable enu)) return;
                var rnd = new Random();
                foreach (var child in enu)
                {
                    try
                    {
                        if (child == null || !GodotObject.IsInstanceValid(child as GodotObject)) continue;
                        
                        try { var sel = FindPropOrFieldVal(child, "select"); if (sel is bool sl && sl) continue; } catch { }
                        var ck = FindPropOrFieldVal(child, "config");
                        var cur = ck != null ? FindPropOrFieldVal(ck, "saveKey") as string : null;
                        if (cur != null && ids.Contains(cur)) continue;
                        string id = ModSettings.TrickFixedOnly ? ids[0] : ids[rnd.Next(ids.Count)];
                        ReplacePacketShowContent(child, id);
                    }
                    catch { }
                }
            }
            catch { }
        }

        
        static void ReplacePacketShowContent(object packetShow, string id)
        {
            try
            {
                var cfg = GetConfig(id);
                if (cfg == null) return;
                object dup = null;
                try
                {
                    var dm = cfg.GetType().GetMethod("Duplicate", new Type[] { typeof(bool) });
                    if (dm != null) dup = dm.Invoke(cfg, new object[] { true });
                }
                catch { }
                if (dup == null) dup = cfg;
                var init = FindMethodByPrefix(packetShow.GetType(), "Init", new Type[] { dup.GetType(), typeof(bool) });
                if (init == null) init = FindMethodByPrefix(packetShow.GetType(), "Init", new Type[] { dup.GetType() });
                if (init == null) return;
                init.Invoke(packetShow, FillArgs(init, new object[] { dup, false }));
                var rp = FindMethodByPrefix(packetShow.GetType(), "RefreshPreview", Type.EmptyTypes);
                if (rp != null) { try { rp.Invoke(packetShow, null); } catch { } }
                var ub = FindMethodByPrefix(packetShow.GetType(), "UpdateBackgroundTexture", Type.EmptyTypes);
                if (ub != null) { try { ub.Invoke(packetShow, null); } catch { } }
            }
            catch { }
        }

        
        public static bool TrickReloadFile()
        {
            try
            {
                string p = @"mod\trickpool.txt";
                if (!Godot.FileAccess.FileExists(p)) return false;
                var fa = Godot.FileAccess.Open(p, Godot.FileAccess.ModeFlags.Read);
                if (fa == null) return false;
                string all = fa.GetAsText();
                fa.Close();
                ModSettings.TrickPool = (all ?? "").Trim();
                Bootstrap.Log("篡改: 目标卡池已从文件加载 " + ModSettings.TrickPool.Length + " 字符");
                return true;
            }
            catch { return false; }
        }

        
        
        
        public static bool OnPresentBoxExplode(object box)
        {
            try
            {
                if (!TrickBoxOn) return false;
                var ids = TrickPoolIds();
                if (ids.Count == 0) return false;
                string id = ModSettings.TrickFixedOnly ? ids[0] : ids[new Random().Next(ids.Count)];
                var cfg = GetConfig(id);
                if (cfg == null) return false;
                var cell = FindPropOrFieldVal(box, "cell");
                var gp = FindPropOrFieldVal(box, "gridPos");
                if (cell == null || !(gp is Vector2I g)) { Bootstrap.Log("篡改: 礼盒取不到格子，走原逻辑"); return false; }
                
                bool ok = false;
                bool isZombie = !id.StartsWith("Plant", StringComparison.OrdinalIgnoreCase);
                try
                {
                    if (isZombie)
                    {
                        SpawnCharacter(id, g, false);
                        ok = true;
                    }
                    else
                    {
                        object dup = cfg;
                        try
                        {
                            var dm = cfg.GetType().GetMethod("Duplicate", new Type[] { typeof(bool) });
                            if (dm != null) { var d = dm.Invoke(cfg, new object[] { true }); if (d != null) dup = d; }
                        }
                        catch { }
                        var p1 = FindMethodByPrefix(dup.GetType(), "Plant", new Type[] { typeof(Vector2I), typeof(bool), typeof(bool) });
                        if (p1 != null) { p1.Invoke(dup, FillArgs(p1, new object[] { g, true, true })); ok = true; }
                        else
                        {
                            var p0 = FindMethodByPrefix(dup.GetType(), "Plant", new Type[] { typeof(Vector2I) });
                            if (p0 != null) { p0.Invoke(dup, new object[] { g }); ok = true; }
                        }
                    }
                }
                catch (Exception ex) { Bootstrap.Log("篡改: 礼盒产出异常 " + id + " → " + ex.Message); ok = false; }
                if (!ok) { Bootstrap.Log("篡改: 礼盒产出失败 " + id + "，走原逻辑"); return false; }
                
                try
                {
                    MethodInfo rm = null;
                    foreach (var m in cell.GetType().GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance))
                        if (m.Name == "RemoveCharacter" && m.GetParameters().Length == 1) { rm = m; break; }
                    if (rm != null) rm.Invoke(cell, new object[] { box });
                }
                catch { }
                try { if (box is Godot.Node n0) n0.QueueFree(); } catch { }
                Bootstrap.Log("篡改: 礼盒开出 " + id + " @" + g);
                return true;
            }
            catch { return false; }
        }

        
        
        public static bool OnRandomPacketPlantExplode(object plant)
        {
            try
            {
                if (!TrickBoxOn) return false;
                var ids = TrickPoolIds();
                if (ids.Count == 0) return false;
                string id = ModSettings.TrickFixedOnly ? ids[0] : ids[new Random().Next(ids.Count)];
                var cfg = GetConfig(id);
                if (cfg == null) { Bootstrap.Log("篡改: 抽卡植物目标卡无效 " + id + "，走原逻辑"); return false; }
                string tn = plant != null ? plant.GetType().Name : "";
                
                bool toSlot = tn.IndexOf("LuckyBlover", StringComparison.OrdinalIgnoreCase) >= 0;
                if (toSlot)
                {
                    var tdm = GetTdmInstance();
                    if (tdm == null) { Bootstrap.Log("篡改: 抽卡植物无 TDM 实例，走原逻辑"); return false; }
                    System.Reflection.MethodInfo ap = null;
                    foreach (var m in tdm.GetType().GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance))
                        if (m.Name == "AddPacket" && m.GetParameters().Length == 2) { ap = m; break; }
                    if (ap == null) { Bootstrap.Log("篡改: 抽卡植物找不到 AddPacket，走原逻辑"); return false; }
                    try { ap.Invoke(tdm, FillArgs(ap, new object[] { id, null })); }
                    catch (System.Exception ex) { Bootstrap.Log("篡改: 抽卡植物给卡异常 " + id + " → " + ex.Message); return false; }
                }
                else
                {
                    
                    System.Reflection.MethodInfo sp = null;
                    foreach (var m in plant.GetType().GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance))
                        if (m.Name == "SpawnPacket" && m.GetParameters().Length == 7) { sp = m; break; }
                    if (sp == null) { Bootstrap.Log("篡改: 抽卡植物找不到 SpawnPacket，走原逻辑"); return false; }
                    try { sp.Invoke(plant, FillArgs(sp, new object[] { cfg, GetLogicalPos(plant), 15.0, false, false, true })); }
                    catch (System.Exception ex) { Bootstrap.Log("篡改: 抽卡植物掉卡异常 " + id + " → " + ex.Message); return false; }
                }
                try { if (plant is Godot.Node pn) pn.QueueFree(); } catch { }
                Bootstrap.Log("篡改: 抽卡植物给出 " + id + (toSlot ? "（已入卡槽）" : "（掉落卡牌）"));
                return true;
            }
            catch { return false; }
        }

        
        static Godot.Vector2 GetLogicalPos(object n)
        {
            try
            {
                var m = n.GetType().GetMethod("GetLogicalGlobalPosition", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance, null, Type.EmptyTypes, null);
                if (m != null && m.Invoke(n, null) is Godot.Vector2 v) return v;
            }
            catch { }
            try { if (n is Godot.Node2D n2) return n2.GlobalPosition; } catch { }
            return Godot.Vector2.Zero;
        }

        static bool _enginePerfDone;

        
        
        public static void ApplyEnginePerfNow()
        {
            try
            {
                
                if (Engine.MaxFps <= 0 || Engine.MaxFps > 60) Engine.MaxFps = 60;
                try
                {
                    var vs = DisplayServer.WindowGetVsyncMode();
                    if (vs != DisplayServer.VSyncMode.Enabled && vs != DisplayServer.VSyncMode.Adaptive)
                        DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Enabled);
                }
                catch { }
                if (ModSettings.EngineLowRes)
                {
                    var sz = DisplayServer.WindowGetSize();
                    if (sz.X > 1400)
                    {
                        float k = 1280f / sz.X;
                        DisplayServer.WindowSetSize(new Vector2I((int)System.Math.Round(sz.X * k), (int)System.Math.Round(sz.Y * k)));
                    }
                }
            }
            catch { }
        }

        static void ApplyEnginePerfOnce()
        {
            if (_enginePerfDone) return;
            _enginePerfDone = true;
            ApplyEnginePerfNow();
        }

        
        static void RandomEnvDiag(Node root)
        {
            try
            {
                int vaseCount = 0, sbCount = 0;
                var tree = root != null ? root.GetTree() : null;
                if (tree != null)
                {
                    var g = tree.GetNodesInGroup("Vase");
                    vaseCount = g.Count;
                }
                try
                {
                    var tdm = GetTdmInstance();
                    if (tdm != null && _tdmType != null)
                    {
                        object sb = null;
                        var gm = _tdmType.GetMethod("GetSeedBankFeature", Type.EmptyTypes);
                        var feat = gm != null ? gm.Invoke(tdm, null) : null;
                        if (feat != null) sb = FindFieldVal(feat, "seedBank");
                        if (sb == null) { var gm2 = _tdmType.GetMethod("GetSeedBank", Type.EmptyTypes); sb = gm2 != null ? gm2.Invoke(tdm, null) : null; }
                        if (sb != null && FindFieldVal(sb, "packetList") is System.Collections.IEnumerable en)
                            foreach (var _ in en) sbCount++;
                    }
                }
                catch { }
                Bootstrap.Log("随机环境诊断: Vase罐子=" + vaseCount + " 卡槽卡=" + sbCount);
            }
            catch { }
        }

        
        
        static void AutoRandomizeVases(Node root)
        {
            try
            {
                var tree = root != null ? root.GetTree() : null;
                if (tree == null) return;
                Godot.Collections.Array<Node> vases = tree.GetNodesInGroup("Vase");
                int count = vases.Count;
                if (count == 0) { _vaseDone = false; _lastVaseCount = 0; return; }
                if (count > _lastVaseCount) { _lastVaseCount = count; _vaseDone = false; }   
                if (_vaseDone) return;
                RandomizeVases(root, true, vases);
                _vaseDone = true;
                Bootstrap.Log("罐子自动随机: 完成 " + count + " 个");
            }
            catch (System.Exception ex) { Bootstrap.Log("罐子自动随机异常: " + ex.Message); }
        }

        static System.Collections.Generic.List<string> _vasePool;
        static Random _rndVase = new Random();

        
        static void EnsureVasePool()
        {
            if (_vasePool != null && _vasePool.Count > 0) return;
            _vasePool = new System.Collections.Generic.List<string>();
            foreach (var id in GetPacketIds(true)) if (id != null && !id.Contains("Vase")) _vasePool.Add(id);
            foreach (var id in GetPacketIds(false)) if (id != null && !id.Contains("Vase")) _vasePool.Add(id);
        }

        
        static void RandomizeOneVase(Node vaseNode)
        {
            if (vaseNode == null || !GodotObject.IsInstanceValid(vaseNode)) return;
            EnsureVasePool();
            if (_vasePool.Count == 0) return;
            var id = _vasePool[_rndVase.Next(_vasePool.Count)];
            var cfg = GetConfig(id);
            if (cfg == null) return;
            object dup = null;
            try
            {
                var dm = cfg.GetType().GetMethod("Duplicate", new Type[] { typeof(bool) });
                if (dm != null) dup = dm.Invoke(cfg, new object[] { true });
            }
            catch { }
            if (dup == null) dup = cfg;
            SetPropOrField(vaseNode, "packetConfig", dup);
            SetPropOrField(vaseNode, "packetName", id);
        }

        
        
        
        
        public static void OnVaseAboutToBreak(object comp)
        {
            try
            {
                if (!ModSettings.VaseRandom) return;
                if (!ModSettings.VaseRerollOnBreak) return;
                if (comp == null) return;
                var vase = FindFieldVal(comp, "parent");   
                if (vase == null) return;
                RandomizeOneVase(vase as Node);
            }
            catch { }
        }

        static System.Collections.Generic.List<string> _packetPool;
        static Random _rndPacket = new Random();

        
        static void EnsurePacketPool()
        {
            if (_packetPool != null && _packetPool.Count > 0) return;
            _packetPool = new System.Collections.Generic.List<string>();
            foreach (var id in GetPacketIds(true)) if (id != null) _packetPool.Add(id);
        }

        
        static void RandomizeOnePacket(object packetShow)
        {
            try
            {
                if (packetShow == null || !GodotObject.IsInstanceValid((GodotObject)packetShow)) return;
                EnsurePacketPool();
                if (_packetPool.Count == 0) return;
                var id = _packetPool[_rndPacket.Next(_packetPool.Count)];
                var cfg = GetConfig(id);
                if (cfg == null) return;
                object dup = null;
                try
                {
                    var dm = cfg.GetType().GetMethod("Duplicate", new Type[] { typeof(bool) });
                    if (dm != null) dup = dm.Invoke(cfg, new object[] { true });
                }
                catch { }
                if (dup == null) dup = cfg;
                var init = FindMethodByPrefix(packetShow.GetType(), "Init", new Type[] { dup.GetType(), typeof(bool) });
                if (init == null) init = FindMethodByPrefix(packetShow.GetType(), "Init", new Type[] { dup.GetType() });
                if (init == null) return;
                init.Invoke(packetShow, FillArgs(init, new object[] { dup, false }));
            }
            catch { }
        }

        
        
        
        public static string PacketShowId(object packetShow)
        {
            try
            {
                if (packetShow == null) return null;
                string pn = null;
                var cfg = FindPropOrFieldVal(packetShow, "config");
                if (cfg != null)
                {
                    pn = FindPropOrFieldVal(cfg, "saveKey") as string;
                    if (string.IsNullOrEmpty(pn)) pn = FindPropOrFieldVal(cfg, "packetName") as string;
                    if (string.IsNullOrEmpty(pn)) pn = FindPropOrFieldVal(cfg, "id") as string;
                }
                if (string.IsNullOrEmpty(pn)) pn = FindPropOrFieldVal(packetShow, "originalSaveKey") as string;
                if (string.IsNullOrEmpty(pn)) pn = FindPropOrFieldVal(packetShow, "saveKey") as string;
                return pn;
            }
            catch { return null; }
        }

        
        
        
        static bool IsPvpBannedPlant(string packetId)
        {
            return NetPvp.IsBannedCard(packetId, false);
        }

        
        
        
        
        
        
        
        public static bool ShouldBlockThisPlant(object packetShow)
        {
            try
            {
                if (!NetSession.InRoom || !NetSession.IsBattleMode) return false;
                
                
                
                
                
                bool zombieSide = NetSession.MyFaction == NetFaction.Zombie;
                string id = PacketShowId(packetShow);
                if (!IsBannedCard2(id, zombieSide)) return false;
                if (!_pvpBanLogged)
                {
                    _pvpBanLogged = true;
                    Bootstrap.Log("对战模式：已拦截禁卡 " + id);
                }
                return true;
            }
            catch { return false; }
        }
        
        static bool IsBannedCard2(string id, bool zombieSide)
        {
            return NetPvp.IsBannedCard(id, zombieSide);
        }
        static bool _pvpBanLogged;
        
        static bool _pvpZoneLogged;
        
        static bool _pvpFactionCardLogged;

        
        
        
        
        
        
        public static bool ShouldBlockPlantAt(object packetShow, Vector2I gridPos)
        {
            try
            {
                if (!NetSession.InRoom || !NetSession.IsBattleMode) return false;
                
                
                
                bool zombieSide = NetSession.MyFaction == NetFaction.Zombie;
                string cardId = PacketShowId(packetShow);
                
                if (IsBannedCard2(cardId, zombieSide))
                {
                    if (!_pvpBanLogged) { _pvpBanLogged = true; Bootstrap.Log("对战模式：已拦截禁卡"); }
                    return true;
                }
                
                
                
                if (IsZombieCardId(cardId) != zombieSide)
                {
                    if (!_pvpFactionCardLogged)
                    {
                        _pvpFactionCardLogged = true;
                        Bootstrap.Log("对战模式：已拦截跨阵营的卡 " + cardId +
                                      (zombieSide ? "（僵尸方只能放僵尸）" : "（植物方只能种植物）"));
                    }
                    return true;
                }
                
                if (zombieSide)
                {
                    if (gridPos.X < NetPvp.ZombieMinColumn)
                    {
                        if (!_pvpZoneLogged)
                        {
                            _pvpZoneLogged = true;
                            Bootstrap.Log("对战模式：僵尸只能放右半场（第 " + NetPvp.ZombieMinColumn + " 列及以右）");
                        }
                        return true;
                    }
                }
                else if (gridPos.X > NetPvp.PlantMaxColumn)
                {
                    if (!_pvpZoneLogged)
                    {
                        _pvpZoneLogged = true;
                        Bootstrap.Log("对战模式：植物只能种左半场（1.." + NetPvp.PlantMaxColumn + " 列）");
                    }
                    return true;
                }
                return false;
            }
            catch { return false; }
        }

        
        
        public static void OnPacketAboutToPlant(object packetShow)
        {
            try
            {
                
                if (ModSettings.BloverClearAll && packetShow != null && GodotObject.IsInstanceValid((GodotObject)packetShow))
                {
                    try
                    {
                        
                        
                        string pn = null;
                        var cfg = FindPropOrFieldVal(packetShow, "config");
                        if (cfg != null)
                        {
                            pn = FindPropOrFieldVal(cfg, "saveKey") as string;
                            if (string.IsNullOrEmpty(pn)) pn = FindPropOrFieldVal(cfg, "packetName") as string;
                            if (string.IsNullOrEmpty(pn)) pn = FindPropOrFieldVal(cfg, "id") as string;
                        }
                        if (string.IsNullOrEmpty(pn)) pn = FindPropOrFieldVal(packetShow, "originalSaveKey") as string;
                        if (string.IsNullOrEmpty(pn)) pn = FindPropOrFieldVal(packetShow, "saveKey") as string;
                        if (!string.IsNullOrEmpty(pn) && pn.IndexOf("Blover", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            var tree = (packetShow as Godot.Node)?.GetTree();
                            if (tree != null && tree.Root != null)
                            {
                                RefreshRoleCache(tree.Root);
                                RemoveAllZombies(tree.Root);
                                Bootstrap.Log("三叶草吹飞: 已吹飞所有僵尸 (" + pn + ")");
                            }
                        }
                    }
                    catch { }
                }
                if (!ModSettings.SeedBankRandom) return;
                if (packetShow == null) return;
                
                
                
            }
            catch { }
        }

        
        
        
        
        
        public static void RandomizeVases(Node root, bool forceShow = false, Godot.Collections.Array<Node> vases = null)
        {
            try
            {
                if (vases == null)
                {
                    var tree = root != null ? root.GetTree() : null;
                    if (tree == null) return;
                    vases = tree.GetNodesInGroup("Vase");
                }
                if (vases.Count == 0) { Bootstrap.Log("罐子随机: 未找到罐子（Vase 组为空）"); return; }
                EnsureVasePool();
                if (_vasePool.Count == 0) { Bootstrap.Log("罐子随机: 无可用卡池"); return; }
                int changed = 0;
                int failed = 0;
                foreach (Node vaseNode in vases)
                {
                    if (vaseNode == null || !GodotObject.IsInstanceValid(vaseNode)) { failed++; continue; }
                    var id = _vasePool[_rndVase.Next(_vasePool.Count)];
                    var cfg = GetConfig(id);
                    if (cfg == null) { failed++; continue; }
                    object dup = null;
                    try
                    {
                        var dm = cfg.GetType().GetMethod("Duplicate", new Type[] { typeof(bool) });
                        if (dm != null) dup = dm.Invoke(cfg, new object[] { true });
                    }
                    catch { }
                    if (dup == null) dup = cfg;
                    SetPropOrField(vaseNode, "packetConfig", dup);
                    SetPropOrField(vaseNode, "packetName", id);
                    if (forceShow)
                    {
                        
                        var refresh = FindMethodByPrefix(vaseNode.GetType(), "RefreshPacketShowFromConfig", Type.EmptyTypes);
                        if (refresh != null) { try { refresh.Invoke(vaseNode, null); } catch { } }
                        SetPropOrField(vaseNode, "showPacket", true);
                    }
                    
                    var verify = FindPropOrFieldVal(vaseNode, "packetName") as string;
                    if (verify == id) changed++;
                    else failed++;
                }
                Bootstrap.Log("罐子随机: 成功 " + changed + " 失败 " + failed + (forceShow ? "（已显示）" : ""));
            }
            catch (System.Exception ex) { Bootstrap.Log("罐子随机异常: " + ex.Message); }
        }

        
        
        static void ApplyRainFast(Node root)
        {
            try
            {
                if (!ModSettings.RainFast && !_rainOrigSet) return;   
                var tdm = GetTdmInstance();
                if (tdm == null || _tdmType == null) return;
                var gm = _tdmType.GetMethod("GetRainModeFeature", Type.EmptyTypes);
                var feat = gm != null ? gm.Invoke(tdm, null) : null;
                if (feat == null) return;
                var cfg = FindFieldVal(feat, "config");
                if (cfg == null) return;
                var f = cfg.GetType().GetField("interval", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (f == null) return;
                if (!ReferenceEquals(_rainCfgRef, cfg)) { _rainCfgRef = cfg; _rainOrigSet = false; }
                if (ModSettings.RainFast)
                {
                    if (!_rainOrigSet) { _rainOrigVal = f.GetValue(cfg); _rainOrigSet = true; }
                    if (f.FieldType == typeof(double))
                    {
                        double cur = (double)f.GetValue(cfg);
                        if (cur > 0.3) f.SetValue(cfg, 0.3);
                    }
                    else if (f.FieldType == typeof(float))
                    {
                        float cur = (float)f.GetValue(cfg);
                        if (cur > 0.3f) f.SetValue(cfg, 0.3f);
                    }
                    if (!_rainLogged) { _rainLogged = true; Bootstrap.Log("种子雨加速: interval=" + f.GetValue(cfg)); }
                }
                else if (_rainOrigSet)
                {
                    f.SetValue(cfg, _rainOrigVal);   
                    _rainOrigSet = false;
                    Bootstrap.Log("种子雨加速已关闭，恢复 interval=" + _rainOrigVal);
                }
            }
            catch { }
        }

        
        public static void CharmAll(Node root, string camp)
        {
            try
            {
                var tree = root.GetTree();
                Node start = tree != null && tree.Root != null ? tree.Root : root;
                int n = 0;
                CharmWalk(start, camp, ref n);
                Bootstrap.Log("魅惑" + camp + ": 已魅惑 " + n + " 个");
            }
            catch { }
        }

        static void CharmWalk(Node node, string camp, ref int n)
        {
            foreach (var child in node.GetChildren(true))
            {
                try
                {
                    if (child is Node2D n2 && GodotObject.IsInstanceValid(n2) && ESP.GetCamp(n2) == camp)
                    {
                        if (!BuffHas(n2, "Hypnoses")) { InvokeHypnoses(n2); n++; }
                    }
                }
                catch { }
                CharmWalk(child, camp, ref n);
            }
        }

        
        public static void UncharmAll(Node root)
        {
            try
            {
                var tree = root.GetTree();
                Node start = tree != null && tree.Root != null ? tree.Root : root;
                int n = 0;
                UncharmWalk(start, ref n);
                Bootstrap.Log("还原魅惑: 已还原 " + n + " 个");
            }
            catch { }
        }

        static void UncharmWalk(Node node, ref int n)
        {
            foreach (var child in node.GetChildren(true))
            {
                try
                {
                    if (child is Node2D n2 && GodotObject.IsInstanceValid(n2) && BuffHas(n2, "Hypnoses"))
                    {
                        InvokeHypnoses(n2);   
                        n++;
                    }
                }
                catch { }
                UncharmWalk(child, ref n);
            }
        }

        
        static bool BuffHas(Node2D n, string buffName)
        {
            try
            {
                var m = n.GetType().GetMethod("BuffGet", new Type[] { typeof(string) });
                if (m != null)
                {
                    var r = m.Invoke(n, new object[] { buffName });
                    return r != null;
                }
            }
            catch { }
            return false;
        }

        
        
        static void InvokeHypnoses(Node2D n)
        {
            try
            {
                var mi = FindMethodByPrefix(n.GetType(), "Hypnoses", new Type[] { typeof(double) });
                if (mi != null) mi.Invoke(n, FillArgs(mi, new object[] { -1.0 }));
                else if (!_asLogged) { _asLogged = true; Bootstrap.Log("魅惑buff失败: 找不到 Hypnoses 方法 " + n.GetType().Name); }
            }
            catch (System.Exception ex) { if (!_asLogged) { _asLogged = true; Bootstrap.Log("魅惑buff异常: " + ex.Message); } }
        }

        
        static void ApplyCharm(Node2D n)
        {
            try
            {
                var inst = FindFieldVal(n, "instance");
                if (inst == null || !GodotObject.IsInstanceValid((GodotObject)inst)) return;
                var t = inst.GetType();
                var hf = t.GetField("hypnoses", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (hf != null && hf.FieldType == typeof(bool) && !(bool)hf.GetValue(inst))
                {
                    hf.SetValue(inst, true);
                    if (!_charmLogged) { _charmLogged = true; Bootstrap.Log("魅惑已生效"); }
                }
            }
            catch { }
        }

        static readonly System.Collections.Generic.Dictionary<ulong, double> _zombieAtkOrig = new();
        static bool _zombieAtkLogged;
        
        
        static void ApplyZombieAttackSpeed(Node2D n, float mult)
        {
            try
            {
                if (mult <= 0.01f) mult = 0.01f;
                var acField = n.GetType().GetField("attackComponent", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (acField == null) return;
                var ac = acField.GetValue(n);
                if (ac == null || !GodotObject.IsInstanceValid((GodotObject)ac)) return;
                var t = ac.GetType();
                var baseField = t.GetField("attackIntervalBase", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                var intField = t.GetField("attackInterval", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (baseField == null || intField == null || baseField.FieldType != typeof(double) || intField.FieldType != typeof(double)) return;
                ulong id = n.GetInstanceId();
                
                if (Math.Abs(mult - 1.0f) < 0.001f)
                {
                    if (_zombieAtkOrig.TryGetValue(id, out double o0))
                    {
                        double cb0 = (double)baseField.GetValue(ac);
                        if (Math.Abs(cb0 - o0) > 0.001) baseField.SetValue(ac, o0);
                        double ci0 = (double)intField.GetValue(ac);
                        if (Math.Abs(ci0 - o0) > 0.001) intField.SetValue(ac, o0);
                        _zombieAtkOrig.Remove(id);
                    }
                    return;
                }
                double curB = (double)baseField.GetValue(ac);
                double curI = (double)intField.GetValue(ac);
                if (curB <= 0.0 && curI <= 0.0) return;
                double orig;
                if (!_zombieAtkOrig.TryGetValue(id, out orig)) { orig = curB > 0.0 ? curB : curI; _zombieAtkOrig[id] = orig; }
                else
                {
                    
                    double expected = orig / mult;
                    if (Math.Abs(curB - expected) > 0.001 && Math.Abs(curB - orig) > 0.001) { orig = curB; _zombieAtkOrig[id] = orig; }
                }
                double target = Math.Round(orig / mult, 3);
                if (Math.Abs(curB - target) > 0.001) baseField.SetValue(ac, target);
                if (Math.Abs(curI - target) > 0.001) intField.SetValue(ac, target);
            }
            catch (System.Exception ex) { if (!_zombieAtkLogged) { _zombieAtkLogged = true; Bootstrap.Log("僵尸攻速异常: " + ex.Message); } }
        }

        
        sealed class PlantFireState
        {
            public double fire;
            public float offset;
            public float anime;
            public float restore;
            public int checkMax;
            public bool fireDirect;
        }
        static readonly System.Collections.Generic.Dictionary<ulong, PlantFireState> _plantFireOrig = new();
        static bool _plantFireLogged;
        static bool _fcDiag;   
        
        
        
        
        
        static void ApplyAttackSpeed(Node2D n, float mult)
        {
            try
            {
                if (mult <= 0.01f) mult = 0.01f;
                
                
                
                if (_plantFireOrig.Count == 0) return;
                ulong id = n.GetInstanceId();
                
                object comp = FindPlantFireComponent(n);
                System.Reflection.FieldInfo fi = null, fb = null, fo = null, fa = null, fr = null, fx = null, fd = null;
                if (comp != null)
                {
                    var t = comp.GetType();
                    System.Reflection.BindingFlags bf = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
                    fi = t.GetField("fireInterval", bf);
                    fb = t.GetField("fireIntervalBase", bf);
                    fo = t.GetField("fireIntervalOffset", bf);
                    fa = t.GetField("fireAnimeTimeScale", bf);
                    fr = t.GetField("restoreTime", bf);
                    fx = t.GetField("checkIntervalMax", bf);
                    fd = t.GetField("fireDirect", bf);
                }
                
                var nfp = n.GetType().GetProperty("fireInterval", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                bool hasF = fi != null && fi.FieldType == typeof(float);
                bool hasD = nfp != null && nfp.PropertyType == typeof(double);
                bool hasO = fo != null && fo.FieldType == typeof(float);
                bool hasA = fa != null && fa.FieldType == typeof(float);
                bool hasR = fr != null && fr.FieldType == typeof(float);
                bool hasX = fx != null && fx.FieldType == typeof(int);
                bool hasG = fd != null && fd.FieldType == typeof(bool);
                if (!hasF && !hasD) { if (!_fcDiag) { _fcDiag = true; Bootstrap.Log("植物射速: 无 fireInterval 控制点 植物=" + n.GetType().Name); } return; }
                double cur = hasF ? (double)(float)fi.GetValue(comp) : (double)nfp.GetValue(n);
                if (cur <= 0.0) return;
                PlantFireState st;
                if (!_plantFireOrig.TryGetValue(id, out st))
                {
                    st = new PlantFireState();
                    st.fire = cur;
                    st.offset = hasO ? (float)fo.GetValue(comp) : 0f;
                    st.anime = hasA ? (float)fa.GetValue(comp) : 1f;
                    st.restore = hasR ? (float)fr.GetValue(comp) : 0f;
                    st.checkMax = hasX ? (int)fx.GetValue(comp) : 0;
                    st.fireDirect = hasG ? (bool)fd.GetValue(comp) : false;
                    _plantFireOrig[id] = st;
                }
                
                if (Math.Abs(mult - 1.0f) < 0.001f)
                {
                    if (hasF) { fi.SetValue(comp, (float)st.fire); if (fb != null && fb.FieldType == typeof(float)) fb.SetValue(comp, (float)st.fire); }
                    if (hasD) SetFireIntervalVal(n, nfp, st.fire);
                    if (hasO) fo.SetValue(comp, st.offset);
                    if (hasA) fa.SetValue(comp, st.anime);
                    if (hasR) fr.SetValue(comp, st.restore);
                    if (hasX) fx.SetValue(comp, st.checkMax);
                    if (hasG) fd.SetValue(comp, st.fireDirect);
                    _plantFireOrig.Remove(id);
                    return;
                }
                
                {
                    double expected = st.fire / mult;
                    if (Math.Abs(cur - expected) > 0.001 && Math.Abs(cur - st.fire) > 0.001) st.fire = cur;
                }
                double target = Math.Round(st.fire / mult, 3);
                bool changed = false;
                if (hasF && Math.Abs((float)fi.GetValue(comp) - (float)target) > 0.001f) { fi.SetValue(comp, (float)target); if (fb != null && fb.FieldType == typeof(float)) fb.SetValue(comp, (float)target); changed = true; }
                if (hasD && Math.Abs((double)nfp.GetValue(n) - target) > 0.001) { SetFireIntervalVal(n, nfp, target); changed = true; }
                
                if (hasO && Math.Abs((float)fo.GetValue(comp)) > 0.0001f) { fo.SetValue(comp, 0f); changed = true; }
                if (hasA)
                {
                    float ta = Math.Max(1f, mult);
                    if (Math.Abs((float)fa.GetValue(comp) - ta) > 0.01f) { fa.SetValue(comp, ta); changed = true; }
                }
                if (hasR && Math.Abs((float)fr.GetValue(comp)) > 0.0001f) { fr.SetValue(comp, 0f); changed = true; }
                if (hasX && (int)fx.GetValue(comp) != 0) { fx.SetValue(comp, 0); changed = true; }
                
                if (hasG && !(bool)fd.GetValue(comp)) { fd.SetValue(comp, true); changed = true; }
                if (changed && !_plantFireLogged) { _plantFireLogged = true; Bootstrap.Log("植物射速: " + n.GetType().Name + " fireInterval " + cur.ToString("0.00") + "->" + target.ToString("0.00") + " offset=" + (hasO ? st.offset.ToString("0.00") : "n/a") + " mult=" + mult + " 源=" + (hasF ? "FireComponent" : "") + (hasD ? "+节点" : "")); }
            }
            catch (System.Exception ex) { if (!_asLogged) { _asLogged = true; Bootstrap.Log("攻速异常: " + ex.Message); } }
        }

        
        static object FindPlantFireComponent(Node2D n)
        {
            try
            {
                if (_fireCompType == null) _fireCompType = FindType("FireComponent");
                if (_fireCompType == null) { if (!_fcDiag) { _fcDiag = true; Bootstrap.Log("植物射速: 找不到 FireComponent 类型"); } return null; }
                var cm = FindFieldVal(n, "componentManager");
                if (cm != null)
                {
                    var c = FindAttackComponent(cm, _fireCompType);
                    if (c != null) return c;
                    
                    c = FindComponentByTypeName(cm, "FireComponent");
                    if (c != null) return c;
                }
                var f = FindFieldVal(n, "fireComponent");
                if (f == null) f = FindFieldVal(n, "_fireComponent");
                if (f != null && GodotObject.IsInstanceValid((GodotObject)f)) return f;
                foreach (var child in n.GetChildren(true))
                {
                    try
                    {
                        if (child != null && GodotObject.IsInstanceValid(child))
                        {
                            if (_fireCompType.IsInstanceOfType(child)) return child;
                            var sub = FindFireComponentRec(child);
                            if (sub != null) return sub;
                        }
                    }
                    catch { }
                }
                if (!_fcDiag) { _fcDiag = true; Bootstrap.Log("植物射速: 找不到 FireComponent 植物=" + n.GetType().Name + " cm=" + (cm != null)); }
            }
            catch { }
            return null;
        }

        
        static object FindFireComponentRec(Node node)
        {
            try
            {
                foreach (var c in node.GetChildren(true))
                {
                    if (c == null || !GodotObject.IsInstanceValid(c)) continue;
                    if (_fireCompType.IsInstanceOfType(c)) return c;
                    var sub = FindFireComponentRec(c);
                    if (sub != null) return sub;
                }
            }
            catch { }
            return null;
        }

        
        static void SetFireIntervalVal(object n, System.Reflection.PropertyInfo fp, double val)
        {
            try
            {
                var setter = fp.GetSetMethod(true);
                if (setter != null) setter.Invoke(n, new object[] { val });
                else fp.SetValue(n, val);
            }
            catch { }
        }

        static bool _chompLogged;
        
        static void ApplyChomperFastSwallow(Node2D n)
        {
            try
            {
                if (!n.GetType().Name.Contains("Chomper")) return;
                var cf = n.GetType().GetField("_chomperComponent", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (cf == null) cf = n.GetType().GetField("chomperComponent", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (cf == null) return;
                var comp = cf.GetValue(n);
                if (comp == null) return;
                var t = comp.GetType();
                var chewT = t.GetField("chewTimer", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                var curT = t.GetField("currentChewTime", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (chewT == null || curT == null) return;
                float cur = (float)curT.GetValue(comp);
                float now = (float)chewT.GetValue(comp);
                if (now < cur) chewT.SetValue(comp, cur + 1f);   
            }
            catch (System.Exception ex) { if (!_chompLogged) { _chompLogged = true; Bootstrap.Log("大嘴花异常: " + ex.Message); } }
        }

        
        static object FindAttackComponent(object cm, Type attackType)
        {
            try
            {
                var dict = FindFieldVal(cm, "_runtimeByInstanceId");
                if (dict is System.Collections.IDictionary idict)
                {
                    foreach (System.Collections.DictionaryEntry e in idict)
                    {
                        if (e.Value != null && attackType.IsInstanceOfType(e.Value))
                            return e.Value;
                    }
                }
            }
            catch { }
            try
            {
                var gr = cm.GetType().GetMethod("GetRuntime", Type.EmptyTypes);
                if (gr != null) return gr.MakeGenericMethod(attackType).Invoke(cm, null);
            }
            catch { }
            return null;
        }

        
        
        static object FindComponentByTypeName(object cm, string typeName)
        {
            try
            {
                string[] fields = { "_runtimeByInstanceId", "componentDictionary", "componentList", "_componentSet", "_attachments", "_ownerGameplayActivationRuntimes" };
                foreach (var fn in fields)
                {
                    var v = FindFieldVal(cm, fn);
                    if (v == null) continue;
                    if (v is System.Collections.IDictionary d)
                    {
                        foreach (System.Collections.DictionaryEntry e in d)
                            if (IsTypeNamed(e.Value, typeName)) return e.Value;
                    }
                    else if (v is System.Collections.IEnumerable en && !(v is string))
                    {
                        foreach (var o in en)
                            if (IsTypeNamed(o, typeName)) return o;
                    }
                }
            }
            catch { }
            return null;
        }

        static bool IsTypeNamed(object o, string typeName)
        {
            try
            {
                if (o == null) return false;
                if (o is GodotObject g && !GodotObject.IsInstanceValid(g)) return false;
                return o.GetType().Name == typeName;
            }
            catch { return false; }
        }

        
        static void ApplyHP(Node2D n, float mult, bool invincible)
        {
            try
            {
                var inst = FindFieldVal(n, "instance");
                if (inst == null || !GodotObject.IsInstanceValid((GodotObject)inst)) return;
                var t = inst.GetType();
                if (mult != 1.0f)
                {
                    var sp = t.GetProperty("hitpointScale", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                    if (sp != null && sp.PropertyType == typeof(double))
                    {
                        double cur = (double)sp.GetValue(inst);
                        double target = Math.Max(1.0, (double)mult);
                        if (Math.Abs(cur - target) > 0.01)
                        {
                            var setter = sp.GetSetMethod(true);
                            if (setter != null) setter.Invoke(inst, new object[] { target });
                        }
                    }
                }
                
            }
            catch (System.Exception ex) { if (!_hpLogged) { _hpLogged = true; Bootstrap.Log("血量异常: " + ex.Message); } }
        }

        
        static object FindFieldVal(object obj, string name)
        {
            try
            {
                var t = obj.GetType();
                while (t != null)
                {
                    var f = t.GetField(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                    if (f != null) return f.GetValue(obj);
                    t = t.BaseType;
                }
            }
            catch { }
            return null;
        }

    }
}
