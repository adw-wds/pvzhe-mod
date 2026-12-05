using System;
using System.Reflection;
using Godot;

namespace PvzheMod
{
    public static partial class GameCheats
    {
        
        static readonly System.Collections.Generic.List<Node2D> _animLockList = new();
        static int _animLockScanTimer;
        static void ApplyNoAttackAnimLock(Node root)
        {
            try
            {
                if (root == null || !GodotObject.IsInstanceValid(root)) return;
                if (++_animLockScanTimer >= 60)
                {
                    _animLockScanTimer = 0;
                    _animLockList.Clear();
                    var tree = root.GetTree();
                    Node start = tree != null && tree.Root != null ? tree.Root : root;
                    WalkAnimLock(start);
                }
                for (int i = _animLockList.Count - 1; i >= 0; i--)
                {
                    var n = _animLockList[i];
                    if (n == null || !GodotObject.IsInstanceValid(n)) { _animLockList.RemoveAt(i); continue; }
                    PauseSpriteAnim(n);
                }
            }
            catch { }
        }

        static void WalkAnimLock(Node node)
        {
            foreach (var child in node.GetChildren(true))
            {
                try
                {
                    if (child is Node2D n2 && GodotObject.IsInstanceValid(n2))
                    {
                        try
                        {
                            string camp = ESP.GetCamp(n2);
                            if (camp == "Zombie" || camp == "Plant") _animLockList.Add(n2);
                        }
                        catch { }
                    }
                }
                catch { }
                WalkAnimLock(child);
            }
        }

        
        static void PauseSpriteAnim(Node2D node)
        {
            try
            {
                var spr = FindFieldVal(node, "sprite");
                if (spr == null) return;
                var so = spr as GodotObject;
                if (so == null || !GodotObject.IsInstanceValid(so)) return;
                var f = spr.GetType().GetField("pause", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                if (f != null && f.FieldType == typeof(bool))
                {
                    if (!(bool)f.GetValue(spr)) f.SetValue(spr, true);
                }
            }
            catch { }
        }

        
        
        
        static System.Collections.Generic.HashSet<ulong> _fireConfigured = new();
        static int _fireCfgTimer;
        static bool _fireDiagNoZombie, _fireDiagFired, _fireDiagErr;
        static void ApplyPlantAutoFire(Node root)
        {
            if (!ModSettings.PlantAutoFire) return;
            try
            {
                var tree = root.GetTree();
                if (tree == null || tree.Root == null) return;
                if (_fireCompType == null) _fireCompType = FindType("FireComponent");
                if (_fireCompType == null) return;
                
                bool hasZombie = false;
                var zombies = new System.Collections.Generic.List<Node2D>();
                CollectZombies(tree.Root, zombies);
                hasZombie = zombies.Count > 0;
                
                if (++_fireCfgTimer >= 1800) { _fireCfgTimer = 0; _fireConfigured.Clear(); }
                WalkPlantFire(tree.Root, hasZombie);
            }
            catch { }
        }

        static readonly System.Collections.Generic.Dictionary<Type, System.Reflection.PropertyInfo> _fireNumProps = new();
        static readonly System.Collections.Generic.Dictionary<Type, System.Reflection.FieldInfo> _fireNumFields = new();

        
        static void CollectPlants(Node node, System.Collections.Generic.List<Node2D> list)
        {
            try
            {
                foreach (var child in node.GetChildren(true))
                {
                    if (child is Node2D n2 && GodotObject.IsInstanceValid(n2))
                    {
                        try { if (ESP.GetCamp(n2) == "Plant") list.Add(n2); } catch { }
                    }
                    CollectPlants(child, list);
                }
            }
            catch { }
        }

        
        
        static void ApplyCannonMultiShot(Node root)
        {
            try
            {
                var list = new System.Collections.Generic.List<Node2D>();
                CollectPlants(root, list);
                int want = ModSettings.CannonMultiShot;
                foreach (var n2 in list)
                {
                    if (n2 == null || !GodotObject.IsInstanceValid(n2)) continue;
                    var t = n2.GetType();
                    if (!_fireNumProps.TryGetValue(t, out var pi))
                    {
                        pi = t.GetProperty("fireNum", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);
                        _fireNumProps[t] = pi;
                        if (pi == null)
                        {
                            var fi = t.GetField("fireNum", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                            _fireNumFields[t] = fi;
                        }
                    }
                    if (pi != null)
                    {
                        var cur = pi.GetValue(n2);
                        if (cur is int ci && ci != want)
                        {
                            
                            var st = pi.GetSetMethod(true);
                            if (st != null) st.Invoke(n2, new object[] { want });
                            else pi.SetValue(n2, want);
                        }
                    }
                    else if (_fireNumFields.TryGetValue(t, out var fi) && fi != null)
                    {
                        var cur = fi.GetValue(n2);
                        if (cur is int ci && ci != want) fi.SetValue(n2, want);
                    }
                }
            }
            catch { }
        }

        static readonly System.Collections.Generic.Dictionary<Type, System.Collections.Generic.List<System.Reflection.PropertyInfo>> _rangeProps = new();

        
        static void ApplyPlantFullRange(Node root)
        {
            try
            {
                var list = new System.Collections.Generic.List<Node2D>();
                CollectPlants(root, list);
                foreach (var n2 in list)
                {
                    if (n2 == null || !GodotObject.IsInstanceValid(n2)) continue;
                    var t = n2.GetType();
                    if (!_rangeProps.TryGetValue(t, out var props))
                    {
                        props = new System.Collections.Generic.List<System.Reflection.PropertyInfo>();
                        foreach (var p in t.GetProperties(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance))
                        {
                            if (p.GetMethod == null || p.SetMethod == null) continue;
                            if (!p.Name.Contains("Range") && !p.Name.Contains("range")) continue;
                            if (p.PropertyType == typeof(float) || p.PropertyType == typeof(double) || p.PropertyType == typeof(int))
                                props.Add(p);
                        }
                        _rangeProps[t] = props;
                    }
                    foreach (var p in props)
                    {
                        try
                        {
                            
                            var st = p.GetSetMethod(true);
                            if (st == null) continue;
                            if (p.PropertyType == typeof(float)) st.Invoke(n2, new object[] { 9999f });
                            else if (p.PropertyType == typeof(double)) st.Invoke(n2, new object[] { 9999.0 });
                            else if (p.PropertyType == typeof(int)) st.Invoke(n2, new object[] { 9999 });
                        }
                        catch { }
                    }
                }
            }
            catch { }
        }

        
        public static int SpawnAllField(string type)
        {
            int done = 0;
            try
            {
                System.Collections.Generic.List<string> ids = null;
                if (type == "plant") ids = GetPacketIds(true);
                else if (type == "zombie") ids = GetPacketIds(false);
                else if (type == "grave")
                {
                    ids = new System.Collections.Generic.List<string>();
                    var all = GetPacketIds(true);
                    for (int i = 0; i < all.Count; i++)
                        if (all[i] != null && all[i].IndexOf("Grave", StringComparison.OrdinalIgnoreCase) >= 0) ids.Add(all[i]);
                    if (ids.Count == 0) { Bootstrap.Log("刷墓碑: 未找到墓碑 id，改用僵尸"); ids = GetPacketIds(false); }
                }
                else { ids = GetPacketIds(true); }   
                if (ids == null || ids.Count == 0) { Bootstrap.Log("刷全场" + type + ": 无可用 id"); return 0; }
                for (int x = 1; x <= 8; x++)
                {
                    for (int y = 1; y <= 5; y++)
                    {
                        string id = ids[_bulletRand.Next(ids.Count)];
                        var grid = new Vector2I(x, y);
                        bool ok = (type == "prop") ? SpawnPacketToScene(id, grid) : SpawnCharacter(id, grid);
                        if (ok) done++;
                    }
                }
                Bootstrap.Log("刷全场" + type + ": " + done + " 个");
            }
            catch (System.Exception ex) { Bootstrap.Log("刷全场" + type + " 异常: " + ex.Message); }
            return done;
        }

        
        public static int SpawnAllFieldWith(string id, bool isZombie)
        {
            int done = 0;
            try
            {
                if (string.IsNullOrEmpty(id)) return 0;
                for (int x = 1; x <= 8; x++)
                {
                    for (int y = 1; y <= 5; y++)
                    {
                        var grid = new Vector2I(x, y);
                        bool ok = isZombie ? SpawnCharacter(id, grid) : SpawnPacketToScene(id, grid);
                        if (ok) done++;
                    }
                }
                Bootstrap.Log("刷全场自选: " + id + (isZombie ? " 僵尸" : "") + " x" + done);
            }
            catch (System.Exception ex) { Bootstrap.Log("刷全场自选异常: " + ex.Message); }
            return done;
        }

        static void CollectZombies(Node node, System.Collections.Generic.List<Node2D> list)
        {
            try
            {
                foreach (var child in node.GetChildren(true))
                {
                    if (child is Node2D n2 && GodotObject.IsInstanceValid(n2))
                    {
                        try
                        {
                            if (ESP.GetCamp(n2) == "Zombie") list.Add(n2);
                        }
                        catch { }
                    }
                    CollectZombies(child, list);
                }
            }
            catch { }
        }

        static void WalkPlantFire(Node node, bool hasZombie)
        {
            foreach (var child in node.GetChildren(true))
            {
                if (child is Node2D n2 && GodotObject.IsInstanceValid(n2))
                {
                    try
                    {
                        if (ESP.GetCamp(n2) == "Plant") EnablePlantFullFire(n2, hasZombie);
                    }
                    catch { }
                }
                WalkPlantFire(child, hasZombie);
            }
        }

        
        static bool _fireDiagLogged;
        static void EnablePlantFullFire(Node2D plant, bool hasZombie)
        {
            try
            {
                var cm = FindFieldVal(plant, "componentManager");
                object comp = null;
                if (cm != null) comp = FindAttackComponent(cm, _fireCompType);
                if (comp == null) comp = FindFieldVal(plant, "fireComponent");
                if (comp == null)
                {
                    
                    if (!_fireDiagLogged)
                    {
                        _fireDiagLogged = true;
                        var sb = new System.Text.StringBuilder();
                        try
                        {
                            var dict = FindFieldVal(cm, "_runtimeByInstanceId");
                            if (dict is System.Collections.IDictionary idict)
                            {
                                foreach (System.Collections.DictionaryEntry e in idict)
                                    if (e.Value != null && sb.Length < 250) sb.Append(e.Value.GetType().Name).Append(" ");
                            }
                        }
                        catch { }
                        Bootstrap.Log("全图开火: 无FireComponent 植物=" + plant.GetType().Name + " cm=" + (cm != null) + " 组件=[" + sb + "]");
                    }
                    return;   
                }
                var ct = comp.GetType();
                
                var clf = ct.GetField("checkAllLine", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (clf != null && clf.FieldType == typeof(bool) && !(bool)clf.GetValue(comp)) clf.SetValue(comp, true);
                
                var chf = ct.GetField("checkHeight", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (chf != null && chf.FieldType == typeof(bool) && (bool)chf.GetValue(comp)) chf.SetValue(comp, false);
                
                var tf = ct.GetField("timer", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (tf != null && tf.FieldType == typeof(float))
                {
                    float v = (float)tf.GetValue(comp);
                    if (v > 0f) tf.SetValue(comp, 0f);
                }
                
                ulong id = plant.GetInstanceId();
                if (_fireConfigured.Add(id))
                {
                    var sl = ct.GetMethod("SetCheckLength", new Type[] { typeof(float) });
                    if (sl != null) sl.Invoke(comp, new object[] { 2000f });   
                    Bootstrap.Log("全图开火已配置: " + plant.GetType().Name);
                }
                
                if (hasZombie)
                {
                    try
                    {
                        var fen = ct.GetField("fireEventName", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                        string fe = fen != null && fen.FieldType == typeof(string) ? (string)fen.GetValue(comp) : null;
                        if (string.IsNullOrEmpty(fe)) fe = "fire";
                        var curFire = ct.GetField("currentFireEvent", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                        if (curFire != null && curFire.FieldType == typeof(string) && (string)curFire.GetValue(comp) != fe)
                            curFire.SetValue(comp, fe);
                        var fire = ct.GetMethod("Fire", Type.EmptyTypes);
                        if (fire != null) fire.Invoke(comp, null);
                        if (!_fireDiagFired) { _fireDiagFired = true; Bootstrap.Log("全图开火: 强制Fire成功 " + plant.GetType().Name); }
                    }
                    catch (Exception ex)
                    {
                        if (!_fireDiagErr) { _fireDiagErr = true; Bootstrap.Log("全图开火: Fire异常 " + plant.GetType().Name + " " + ex.Message); }
                    }
                }
                else if (!_fireDiagNoZombie)
                {
                    _fireDiagNoZombie = true;
                    Bootstrap.Log("全图开火: 场上无僵尸(CollectZombies=0) 植物=" + plant.GetType().Name + " — 有僵尸在场才会强制开火");
                }
            }
            catch { }
        }

        
        
        
        static void ApplyConveyorFast(Node root)
        {
            try
            {
                var tdm = GetTdmInstance();
                if (tdm == null || _tdmType == null) return;
                var gm = _tdmType.GetMethod("GetConveyorBeltFeature", Type.EmptyTypes);
                var feat = gm != null ? gm.Invoke(tdm, null) : null;
                if (feat == null) return;
                var cfg = FindFieldVal(feat, "config");
                if (cfg == null) return;
                var t = cfg.GetType();
                var f = t.GetField("interval", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (f == null) return;
                
                if (!ReferenceEquals(_convCfgRef, cfg)) { _convCfgRef = cfg; _convOrigSet = false; }
                if (ModSettings.ConveyorFast)
                {
                    if (!_convOrigSet) { _convOrigVal = f.GetValue(cfg); _convOrigSet = true; }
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
                    if (!_conveyorLogged) { _conveyorLogged = true; Bootstrap.Log("传送带加速: interval=" + f.GetValue(cfg)); }
                }
                else if (_convOrigSet)
                {
                    f.SetValue(cfg, _convOrigVal);   
                    _convOrigSet = false;
                    Bootstrap.Log("传送带加速已关闭，恢复 interval=" + _convOrigVal);
                }
            }
            catch { }
        }

        
        
        
        
        
        
        
        static void AutoRandomizeSeedBank(Node root)
        {
            try
            {
                var tdm = GetTdmInstance();
                if (tdm == null || _tdmType == null) return;
                object sb = null;
                try
                {
                    var gm = _tdmType.GetMethod("GetSeedBankFeature", Type.EmptyTypes);
                    var feat = gm != null ? gm.Invoke(tdm, null) : null;
                    if (feat != null) sb = FindFieldVal(feat, "seedBank");
                    if (sb == null)
                    {
                        var gm2 = _tdmType.GetMethod("GetSeedBank", Type.EmptyTypes);
                        sb = gm2 != null ? gm2.Invoke(tdm, null) : null;
                    }
                }
                catch { }
                if (sb == null) { _sbDone = false; return; }
                var listObj = FindFieldVal(sb, "packetList");
                if (!(listObj is System.Collections.IEnumerable en)) { _sbDone = false; return; }
                int count = 0;
                foreach (var _ in en) count++;
                if (count == 0) { _sbDone = false; _lastSbCount = 0; return; }
                if (count > _lastSbCount) { _lastSbCount = count; _sbDone = false; }   
                
                var target = TrickPoolIds();
                bool useTrick = target.Count > 0;
                if (!useTrick)
                {
                    
                    if (_sbDone)
                    {
                        int gap = ModSettings.SeedBankEveryFrame ? 1 : 10;
                        if (++_sbRetryTimer < gap) return;
                        _sbDone = false;
                        _sbRetryTimer = 0;
                    }
                    target = ModSettings.SeedBankRandomZombie ? GetPacketIds(false) : GetPacketIds(true);
                    if (target.Count == 0) { Bootstrap.Log("卡槽随机: 无卡池（" + (ModSettings.SeedBankRandomZombie ? "僵尸" : "植物") + "）"); return; }
                }
                var rnd = new Random();
                int changed = 0;
                int failed = 0;
                foreach (var packetShow in en)
                {
                    if (packetShow == null || !GodotObject.IsInstanceValid((GodotObject)packetShow)) { failed++; continue; }
                    
                    try
                    {
                        var sel = FindPropOrFieldVal(packetShow, "select");
                        if (sel is bool sl && sl) continue;
                    }
                    catch { }
                    
                    if (useTrick)
                    {
                        var ck = FindPropOrFieldVal(packetShow, "config");
                        var curKey = ck != null ? FindPropOrFieldVal(ck, "saveKey") as string : null;
                        if (curKey != null && target.Contains(curKey)) continue;
                    }
                    
                    string id = (ModSettings.TrickFixedOnly && useTrick) ? target[0] : target[rnd.Next(target.Count)];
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
                    var init = FindMethodByPrefix(packetShow.GetType(), "Init", new Type[] { dup.GetType(), typeof(bool) });
                    if (init == null) init = FindMethodByPrefix(packetShow.GetType(), "Init", new Type[] { dup.GetType() });
                    if (init == null) { failed++; continue; }
                    init.Invoke(packetShow, FillArgs(init, new object[] { dup, false }));
                    
                    var rp = FindMethodByPrefix(packetShow.GetType(), "RefreshPreview", Type.EmptyTypes);
                    if (rp != null) { try { rp.Invoke(packetShow, null); } catch { } }
                    var ub = FindMethodByPrefix(packetShow.GetType(), "UpdateBackgroundTexture", Type.EmptyTypes);
                    if (ub != null) { try { ub.Invoke(packetShow, null); } catch { } }
                    
                    var cfg2 = FindPropOrFieldVal(packetShow, "config");
                    var key = cfg2 != null ? FindPropOrFieldVal(cfg2, "saveKey") as string : null;
                    if (key == id) changed++;
                    else { failed++; Bootstrap.Log("卡槽随机: 卡未生效 期望=" + id + " 实际=" + key); }
                }
                if (changed == 0 && !useTrick) { _sbDone = false; _lastSbCount = 0; Bootstrap.Log("卡槽随机: 全部失败，稍后重试 (失败 " + failed + ")"); }
                else { _sbDone = true; _sbRetryTimer = 0; if (changed > 0) Bootstrap.Log("卡槽随机: 成功 " + changed + " 失败 " + failed + (useTrick ? " 张(目标池)" : " 张")); }
            }
            catch (System.Exception ex) { Bootstrap.Log("卡槽随机异常: " + ex.Message); }
        }

    }
}
