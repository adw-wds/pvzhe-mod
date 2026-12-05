using System;
using System.Reflection;
using Godot;

namespace PvzheMod
{
    public static partial class GameCheats
    {
        

        static string _jackboxId;
        static bool _jackboxIdLogged;
        
        static string FindJackboxId()
        {
            if (_jackboxId != null) return _jackboxId;
            _jackboxId = "";
            try
            {
                var ids = GetPacketIds(false);
                foreach (var id in ids)
                {
                    if (id != null && id.IndexOf("Jackbox", System.StringComparison.OrdinalIgnoreCase) >= 0) { _jackboxId = id; return id; }
                }
            }
            catch { }
            if (_jackboxId.Length == 0 && !_jackboxIdLogged)
            {
                _jackboxIdLogged = true;
                Bootstrap.Log("小丑: 未找到 Jackbox 卡 id");
            }
            return _jackboxId;
        }

        static bool _bjBungiLogged, _bjJackLogged, _bjGrabLogged, _bjBombLogged;
        static bool _bungiAutoGrab;   
        static System.Collections.Generic.List<Vector2I> _bungiGridQueue = new();   
        static int _bungiDiagTimer;   
        static int _bjAutoTimer;
        static int _bjTimer;
        static System.Reflection.MethodInfo _setLogPos;   
        static System.Reflection.MethodInfo _getSprite;   
        static System.Reflection.FieldInfo _shadowField;  
        
        static void ApplyBungiJackboxCheats(Node root)
        {
            try
            {
                bool fastGrab = ModSettings.BungiFastGrab;
                bool noUmbrella = ModSettings.BungiIgnoreUmbrella;
                bool fastBomb = ModSettings.JackboxFastBomb;
                bool followMouse = ModSettings.ZombiesFollowMouse;
                if (!_bjFollowLogged) { _bjFollowLogged = true; Bootstrap.Log("吸附: 僵尸缓存=" + _zombieCache.Count + " followMouse=" + followMouse); }
                bool spawnJack = ModSettings.BungiSpawnJackbox;
                if (!(fastGrab || noUmbrella || fastBomb || followMouse || spawnJack)) return;
                if (++_bjTimer % 15 != 0) return;   
                if (root == null || !GodotObject.IsInstanceValid(root)) return;
                var tree = root.GetTree();
                Node start = tree != null && tree.Root != null ? tree.Root : root;
                var zs = new System.Collections.Generic.List<Node2D>();
                var ps = new System.Collections.Generic.List<Node2D>();
                CollectZombies(start, zs);
                CollectPlants(start, ps);
                Vector2 mouse = default;
                if (followMouse && zs.Count > 0)
                {
                    try
                    {
                        mouse = zs[0].GetGlobalMousePosition();
                        
                        var vr = root.GetViewport().GetVisibleRect().Size;
                        if (vr.X > 0) mouse.X = Mathf.Clamp(mouse.X, 30f, vr.X - 30f);
                        if (vr.Y > 0) mouse.Y = Mathf.Clamp(mouse.Y, 30f, vr.Y - 30f);
                    }
                    catch { followMouse = false; }
                }
                for (int i = 0; i < zs.Count; i++)
                {
                    var n2 = zs[i];
                    if (n2 == null || !GodotObject.IsInstanceValid(n2)) continue;
                    var tName = n2.GetType().Name;
                    bool isBungi = tName.IndexOf("Bungi", StringComparison.Ordinal) >= 0;
                    bool isJackbox = tName.IndexOf("Jackbox", StringComparison.Ordinal) >= 0;
                    
                    if (isBungi && !_bjBungiLogged) { _bjBungiLogged = true; Bootstrap.Log("飞贼小丑: 发现飞贼类型=" + tName + " 总僵尸=" + zs.Count); }
                    if (isJackbox && !_bjJackLogged) { _bjJackLogged = true; Bootstrap.Log("飞贼小丑: 发现小丑类型=" + tName + " 总僵尸=" + zs.Count); }
                    
                    if (followMouse && !(isJackbox && fastBomb))
                    {
                        
                        if (_setLogPos == null)
                            _setLogPos = n2.GetType().GetMethod("SetLogicalGlobalPosition", new Type[] { typeof(Vector2) });
                        var newPos = n2.GlobalPosition.Lerp(mouse, 0.35f);
                        if (_setLogPos != null) _setLogPos.Invoke(n2, new object[] { newPos });
                        n2.GlobalPosition = newPos;
                        
                        if (_getSprite == null)
                            _getSprite = n2.GetType().GetMethod("get_sprite", Type.EmptyTypes);
                        if (_getSprite != null)
                        {
                            var sp = _getSprite.Invoke(n2, null);
                            if (sp is Godot.Node2D sp2 && GodotObject.IsInstanceValid(sp2)) sp2.GlobalPosition = newPos;
                        }
                        
                        if (_shadowField == null)
                            _shadowField = n2.GetType().GetField("shadowSprite", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                        if (_shadowField != null)
                        {
                            var sh = _shadowField.GetValue(n2);
                            if (sh is Godot.Node2D sh2 && GodotObject.IsInstanceValid(sh2)) sh2.GlobalPosition = newPos;
                        }
                    }
                    if (isBungi && (fastGrab || noUmbrella || spawnJack))
                    {
                        if (noUmbrella) SetPropOrField(n2, "canBlock", false);
                        if (fastGrab || spawnJack) TryBungiGrab(n2, spawnJack, ps);
                    }
                    if (isJackbox && fastBomb) TryJackboxBomb(n2, zs, ps);
                }
            }
            catch (System.Exception ex) { Bootstrap.Log("飞贼小丑异常: " + ex.Message); }
        }

        
        
        static void ApplyBungiAutoGrab(Node root)
        {
            try
            {
                if (!_bungiAutoGrab) return;
                if (++_bjAutoTimer % 15 != 0) return;   
                if (root == null || !GodotObject.IsInstanceValid(root)) return;
                var tree = root.GetTree();
                Node start = tree != null && tree.Root != null ? tree.Root : root;
                var zs = new System.Collections.Generic.List<Node2D>();
                CollectZombies(start, zs);
                bool any = false;
                for (int i = 0; i < zs.Count; i++)
                {
                    var z = zs[i];
                    if (z == null || !GodotObject.IsInstanceValid(z)) continue;
                    if (z.GetType().Name.IndexOf("Bungi", StringComparison.Ordinal) < 0) continue;
                    var hasPlant = FindFieldVal(z, "hasPlant");
                    if (hasPlant is bool hp && hp) continue;
                    
                    if (_bungiGridQueue.Count > 0)
                    {
                        var g = _bungiGridQueue[0];
                        _bungiGridQueue.RemoveAt(0);
                        SpreadBungiToGrid(z, g);
                    }
                    
                    if (ModSettings.BungiFastGrab)
                    {
                        SetPropOrField(z, "waitGrab", true);
                        SetPropOrField(z, "waitTimer", 3.0);
                    }
                    any = true;
                }
                if (!any && _bungiGridQueue.Count == 0) _bungiAutoGrab = false;
                
                if (_bungiAutoGrab && ++_bungiDiagTimer % 120 == 0)
                {
                    for (int i = 0; i < zs.Count; i++)
                    {
                        var z2 = zs[i];
                        if (z2 == null || !GodotObject.IsInstanceValid(z2)) continue;
                        if (z2.GetType().Name.IndexOf("Bungi", StringComparison.Ordinal) < 0) continue;
                        try
                        {
                            Bootstrap.Log("飞贼诊断: " + z2.Name + " grid=" + FindPropOrFieldVal(z2, "gridPos") +
                                " pos=" + z2.GlobalPosition + " z=" + FindPropOrFieldVal(z2, "z") +
                                " ground=" + FindPropOrFieldVal(z2, "isGround") + " wait=" + FindPropOrFieldVal(z2, "waitGrab") +
                                " has=" + FindPropOrFieldVal(z2, "hasPlant"));
                        }
                        catch { }
                    }
                }
            }
            catch { }
        }

        
        
        static void SpreadBungiToGrid(Node2D z, Vector2I grid)
        {
            try
            {
                
                SetPropOrField(z, "gridPos", grid);
                if (_getMapCellPlantPos == null && _tdmType != null)
                    _getMapCellPlantPos = _tdmType.GetMethod("GetMapCellPlantPos", new Type[] { typeof(Vector2I) });
                if (_getMapCellPlantPos == null) return;
                var pos = (Vector2)_getMapCellPlantPos.Invoke(null, new object[] { grid });
                if (_setLogPos == null)
                    _setLogPos = z.GetType().GetMethod("SetLogicalGlobalPosition", new Type[] { typeof(Vector2) });
                if (_setLogPos != null) _setLogPos.Invoke(z, new object[] { pos });
                z.GlobalPosition = pos;
            }
            catch { }
        }

        
        static void TryBungiGrab(Node2D bungi, bool spawnJack, System.Collections.Generic.List<Node2D> ps)
        {
            try
            {
                var hasPlant = FindFieldVal(bungi, "hasPlant");
                if (hasPlant is bool hp && hp) return;
                Node2D target = null;
                double best = double.MaxValue;
                for (int i = 0; i < ps.Count; i++)
                {
                    var p = ps[i];
                    if (p == null || !GodotObject.IsInstanceValid(p)) continue;
                    var tn = p.GetType().Name;
                    if (tn.IndexOf("Mower", StringComparison.OrdinalIgnoreCase) >= 0 || tn.IndexOf("Car", StringComparison.OrdinalIgnoreCase) >= 0) continue;   
                    double d = (p.GlobalPosition - bungi.GlobalPosition).LengthSquared();
                    if (d < best) { best = d; target = p; }
                }
                if (target == null) return;
                if (!_bjGrabLogged)
                {
                    _bjGrabLogged = true;
                    Bootstrap.Log("飞贼秒偷: 触发 " + bungi.GetType().Name + " 偷 " + target.GetType().Name + " 植物数=" + ps.Count);
                }
                
                
                
                SetPropOrField(bungi, "waitGrab", true);
                SetPropOrField(bungi, "waitTimer", 3.0);
                if (spawnJack) SpawnFastJackboxAt(bungi);
            }
            catch { }
        }

        
        static void SpawnFastJackboxAt(Node2D bungi)
        {
            try
            {
                string id = FindJackboxId();
                if (id.Length == 0) return;
                var grid = FindPropOrFieldVal(bungi, "gridPos");
                if (grid is Vector2I gp && gp.X >= 1)
                {
                    SpawnCharacter(id, gp);
                    Bootstrap.Log("飞贼小丑: 偷后在 " + gp + " 生成 " + id);
                }
            }
            catch { }
        }

        
        static void TryJackboxBomb(Node2D jack, System.Collections.Generic.List<Node2D> zs, System.Collections.Generic.List<Node2D> ps)
        {
            try
            {
                var over = FindFieldVal(jack, "over");
                if (over is bool ov && ov) return;
                string camp = ESP.GetCamp(jack);
                bool friendly = camp != "Zombie";   
                var targets = friendly ? zs : ps;
                Vector2 jp = jack.GlobalPosition;
                Node2D target = null;
                double best = double.MaxValue;
                for (int i = 0; i < targets.Count; i++)
                {
                    var t = targets[i];
                    if (t == null || !GodotObject.IsInstanceValid(t) || t == (Node2D)jack) continue;
                    double d = (t.GlobalPosition - jp).LengthSquared();
                    if (d < best) { best = d; target = t; }
                }
                if (!_bjBombLogged)
                {
                    _bjBombLogged = true;
                    var ceM = jack.GetType().GetMethod("CreateEffect", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                    Bootstrap.Log("小丑秒炸: 触发 " + jack.GetType().Name + " camp=" + (camp ?? "null") + " 目标=" + (target != null ? target.GetType().Name : "无") + " CreateEffect=" + (ceM != null) + " 植物数=" + ps.Count + " 僵尸数=" + zs.Count);
                }
                if (target != null)
                {
                    
                    jack.GlobalPosition = target.GlobalPosition + new Vector2(-20f, 0f);
                }
                try
                {
                    var ce = jack.GetType().GetMethod("CreateEffect", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                    if (ce != null) ce.Invoke(jack, null);
                }
                catch { }
                try { jack.QueueFree(); } catch { }
            }
            catch { }
        }

        
        public static void BungiGrabAllField()
        {
            int n = 0;
            try
            {
                var root = _lastRoot;
                if (root == null || !GodotObject.IsInstanceValid(root)) return;
                var tree = root.GetTree();
                Node start = tree != null && tree.Root != null ? tree.Root : root;
                var zs = new System.Collections.Generic.List<Node2D>();
                var ps = new System.Collections.Generic.List<Node2D>();
                CollectZombies(start, zs);
                CollectPlants(start, ps);
                foreach (var z in zs)
                {
                    if (z == null || !GodotObject.IsInstanceValid(z)) continue;
                    if (z.GetType().Name.IndexOf("Bungi", StringComparison.Ordinal) >= 0)
                    {
                        TryBungiGrab(z, ModSettings.BungiSpawnJackbox, ps);
                        n++;
                    }
                }
                Bootstrap.Log("飞贼偷取全场: 触发 " + n + " 个飞贼");
            }
            catch (System.Exception ex) { Bootstrap.Log("飞贼偷全场异常: " + ex.Message); }
        }

        
        public static int SpawnBungiAllField()
        {
            int done = 0;
            try
            {
                var ids = GetPacketIds(false);
                string bungiId = null;
                for (int i = 0; i < ids.Count; i++)
                    if (ids[i] != null && ids[i].IndexOf("Bungi", StringComparison.OrdinalIgnoreCase) >= 0) { bungiId = ids[i]; break; }
                if (bungiId == null) { Bootstrap.Log("全图生成飞贼: 未找到飞贼 id"); return 0; }
                
                int cols = 8, rows = 5;
                try
                {
                    var tdm = GetTdmInstance();
                    if (tdm != null)
                    {
                        var m = tdm.GetType().GetMethod("GetMapGridNum", Type.EmptyTypes);
                        if (m != null && m.Invoke(tdm, null) is Vector2I gv && gv.X > 0 && gv.X <= 40 && gv.Y > 0 && gv.Y <= 40)
                        { cols = gv.X; rows = gv.Y; }
                    }
                }
                catch { }
                for (int x = 1; x <= cols; x++)
                    for (int y = 1; y <= rows; y++)
                    {
                        var grid = new Vector2I(x, y);
                        if (SpawnCharacter(bungiId, grid)) done++;
                    }
                if (done > 0)
                {
                    _bungiGridQueue.Clear();
                    for (int gx = 1; gx <= cols; gx++)
                        for (int gy = 1; gy <= rows; gy++)
                            _bungiGridQueue.Add(new Vector2I(gx, gy));
                    _bungiAutoGrab = true;   
                }
                Bootstrap.Log("全图生成飞贼: " + bungiId + " x" + done + " (地图 " + cols + "x" + rows + ")");
            }
            catch (System.Exception ex) { Bootstrap.Log("全图生成飞贼异常: " + ex.Message); }
            return done;
        }

        
        static void ClearCraters(Node root)
        {
            try
            {
                var tree = root.GetTree();
                if (tree == null) return;
                foreach (var n in tree.GetNodesInGroup("Crater"))
                {
                    try { if (GodotObject.IsInstanceValid(n)) n.QueueFree(); } catch { }
                }
            }
            catch { }
        }

        
        static void ApplyNoCooldown(Node root)
        {
            int count = 0;
            var tree = root.GetTree();
            Node start = tree != null && tree.Root != null ? tree.Root : root;
            WalkSetCooldown(start, ref count);
            if (++_ncLogTimer >= 120)
            {
                _ncLogTimer = 0;
                Bootstrap.Log("无冷却扫描: 卡牌节点=" + count);
            }
        }

        static void WalkSetCooldown(Node node, ref int count)
        {
            foreach (var child in node.GetChildren(true))
            {
                if (TrySetCooldown(child)) count++;
                WalkSetCooldown(child, ref count);
            }
        }

        
        public static void KillAllZombies(Node root)
        {
            try
            {
                if (root == null || !GodotObject.IsInstanceValid(root)) return;
                
                var tree = root.GetTree();
                Node start = tree != null && tree.Root != null ? tree.Root : root;
                KillWalk(start);
                Bootstrap.Log("杀光僵尸: 已执行");
            }
            catch { }
        }

        static void KillWalk(Node node)
        {
            foreach (var child in node.GetChildren(true))
            {
                if (child is Node2D n2 && GodotObject.IsInstanceValid(n2))
                {
                    var camp = ESP.GetCamp(n2);
                    if (camp == "Zombie")
                        n2.QueueFree();
                }
                KillWalk(child);
            }
        }

        static bool TrySetCooldown(object obj)
        {
            try
            {
                var t = obj.GetType();
                if (t == null) return false;
                
                if (t.Name.Contains("PacketShow"))
                {
                    var p = t.GetProperty("coldDownOpen", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                    if (p != null && p.PropertyType == typeof(bool) && (bool)p.GetValue(obj))
                    {
                        
                        var setter = p.GetSetMethod(true);
                        if (setter != null) setter.Invoke(obj, new object[] { false });
                    }
                    var tf = t.GetField("coldDownTimer", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                    if (tf != null && tf.FieldType == typeof(double) && (double)tf.GetValue(obj) > 0.0)
                        tf.SetValue(obj, 0.0);
                    return true;
                }
                
                var f = t.GetField("overridePacketCooldown", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (f != null && f.FieldType == typeof(double))
                {
                    f.SetValue(obj, 0.0);
                    var fs = t.GetField("overrideStartingCooldown", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                    if (fs != null && fs.FieldType == typeof(double)) fs.SetValue(obj, 0.0);
                }
            }
            catch { }
            return false;
        }

        
        static void ApplySun()
        {
            try
            {
                var tdm = GetTdmInstance();
                if (tdm == null) return;
                if (_getSun == null) _getSun = tdm.GetType().GetMethod("GetSun", Type.EmptyTypes);
                if (_setSun == null) _setSun = tdm.GetType().GetMethod("SetSun", new Type[] { typeof(long) });
                if (_getSun == null || _setSun == null) return;
                long cur = (long)_getSun.Invoke(tdm, null);
                if (cur < 9999) _setSun.Invoke(tdm, new object[] { 9999L });
            }
            catch (System.Exception ex) { Bootstrap.Log("无限阳光异常: " + ex.GetType().Name + ": " + ex.Message); }
        }

        
        public static long AddSun(long delta)
        {
            try
            {
                var tdm = GetTdmInstance();
                if (tdm == null) return -1;
                if (_getSun == null) _getSun = tdm.GetType().GetMethod("GetSun", Type.EmptyTypes);
                if (_setSun == null) _setSun = tdm.GetType().GetMethod("SetSun", new Type[] { typeof(long) });
                if (_getSun == null || _setSun == null) return -1;
                long cur = (long)_getSun.Invoke(tdm, null);
                long next = System.Math.Max(0, cur + delta);
                _setSun.Invoke(tdm, new object[] { next });
                return next;
            }
            catch (System.Exception ex) { Bootstrap.Log("加减阳光异常: " + ex.Message); return -1; }
        }

        
        public static long GetSunCount()
        {
            try
            {
                var tdm = GetTdmInstance();
                if (tdm == null) return -1;
                if (_getSun == null) _getSun = tdm.GetType().GetMethod("GetSun", Type.EmptyTypes);
                if (_getSun == null) return -1;
                return (long)_getSun.Invoke(tdm, null);
            }
            catch { return -1; }
        }

        
        static object GetTdmInstance()
        {
            try
            {
                if (_tdmType == null)
                {
                    foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
                    {
                        if (asm.GetName().Name == "PlantsVsZombies")
                        {
                            _tdmType = asm.GetType("TowerDefenseManager");
                            if (_tdmType != null)
                            {
                                _instanceProp = _tdmType.GetProperty("Instance",
                                    BindingFlags.Public | BindingFlags.Static);
                                break;
                            }
                        }
                    }
                }
                if (_tdmType == null || _instanceProp == null) return null;
                return _instanceProp.GetValue(null);
            }
            catch { return null; }
        }

        
        static void ApplyCoin(Node root)
        {
            try
            {
                var tree = root.GetTree();
                if (tree == null || tree.Root == null) return;
                var found = tree.Root.FindChildren("*", "CoinBank", true, false);
                foreach (var n in found)
                {
                    if (!GodotObject.IsInstanceValid(n)) continue;
                    if (_coinSetNum == null)
                        _coinSetNum = n.GetType().GetMethod("SetNum", new Type[] { typeof(long) });
                    if (_coinSetNum != null)
                        _coinSetNum.Invoke(n, new object[] { 1000000000L });   
                }
            }
            catch (System.Exception ex) { Bootstrap.Log("无限金币异常: " + ex.GetType().Name + ": " + ex.Message); }
        }

    }
}
