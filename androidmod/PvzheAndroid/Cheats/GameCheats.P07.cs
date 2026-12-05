using System;
using System.Reflection;
using Godot;

namespace PvzheMod
{
    public static partial class GameCheats
    {
        
        static bool _gloveDown;
        static Node2D _glovePlant;
        static Vector2 _gloveOffset;
        static System.Reflection.MethodInfo _gloveMapGridPos;

        static void ApplyGlove(Node root)
        {
            try
            {
                if (root == null || !GodotObject.IsInstanceValid(root)) return;
                bool down = Input.IsMouseButtonPressed(MouseButton.Left);
                if (down && !_gloveDown)
                {
                    if (_glovePlant == null || !GodotObject.IsInstanceValid(_glovePlant))
                    {
                        _glovePlant = FindPlantAtMouse(root);
                        if (_glovePlant != null)
                            _gloveOffset = _glovePlant.GlobalPosition - _glovePlant.GetGlobalMousePosition();
                    }
                    else
                    {
                        PlaceGlove(root);
                    }
                }
                _gloveDown = down;
                if (_glovePlant != null && GodotObject.IsInstanceValid(_glovePlant))
                    _glovePlant.GlobalPosition = _glovePlant.GetGlobalMousePosition() + _gloveOffset;
            }
            catch { }
        }

        static Node2D FindPlantAtMouse(Node root)
        {
            try
            {
                var tree = root.GetTree();
                Node start = tree != null && tree.Root != null ? tree.Root : root;
                Node2D best = null;
                float bestD = 80f;
                WalkGloveFind(start, ref best, ref bestD);
                return best;
            }
            catch { return null; }
        }

        static void WalkGloveFind(Node node, ref Node2D best, ref float bestD)
        {
            foreach (var child in node.GetChildren(true))
            {
                try
                {
                    if (child is Node2D n2 && GodotObject.IsInstanceValid(n2))
                    {
                        try
                        {
                            if (ESP.GetCamp(n2) == "Plant")
                            {
                                float d = n2.GlobalPosition.DistanceTo(n2.GetGlobalMousePosition());
                                if (d < bestD) { bestD = d; best = n2; }
                            }
                        }
                        catch { }
                    }
                }
                catch { }
                WalkGloveFind(child, ref best, ref bestD);
            }
        }

        static void PlaceGlove(Node root)
        {
            try
            {
                var plant = _glovePlant;
                if (plant == null || !GodotObject.IsInstanceValid(plant)) { _glovePlant = null; return; }
                Vector2 pos = plant.GetGlobalMousePosition();
                var tdm = GetTdmInstance();
                if (tdm != null)
                {
                    try
                    {
                        if (_gloveMapGridPos == null)
                            _gloveMapGridPos = tdm.GetType().GetMethod("GetMapGridPos", new Type[] { typeof(Vector2) });
                        if (_gloveMapGridPos != null && _gloveMapGridPos.Invoke(tdm, new object[] { pos }) is Vector2I gridPos)
                        {
                            if (_getMapCellPlantPos == null)
                                _getMapCellPlantPos = tdm.GetType().GetMethod("GetMapCellPlantPos", new Type[] { typeof(Vector2I) });
                            if (_getMapCellPlantPos != null)
                                pos = (Vector2)_getMapCellPlantPos.Invoke(null, new object[] { gridPos });
                            TrySetPlantGrid(plant, gridPos);
                        }
                    }
                    catch { }
                }
                plant.GlobalPosition = pos;
                
                try
                {
                    var setM = plant.GetType().GetMethod("SetLogicalGlobalPosition", new Type[] { typeof(Vector2) });
                    if (setM != null) setM.Invoke(plant, new object[] { pos });
                }
                catch { }
                _glovePlant = null;
            }
            catch { _glovePlant = null; }
        }

        static void TrySetPlantGrid(Node2D plant, Vector2I gridPos)
        {
            try
            {
                var t = plant.GetType();
                
                Vector2I oldGrid = default;
                try
                {
                    var gf = t.GetField("_gridPos", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                    if (gf != null && gf.FieldType == typeof(Vector2I)) oldGrid = (Vector2I)gf.GetValue(plant);
                }
                catch { }
                
                foreach (var name in new[] { "_gridPos", "gridPos", "theGridPos", "cell", "gridPosition", "theRow", "theCol", "row", "col", "_row", "_col" })
                {
                    try
                    {
                        var f = t.GetField(name, System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                        if (f != null)
                        {
                            if (f.FieldType == typeof(Vector2I)) f.SetValue(plant, gridPos);
                            else if (f.FieldType == typeof(int))
                            {
                                if (name.Contains("ow") || name.Contains("Row") || name.Contains("row")) f.SetValue(plant, gridPos.Y);
                                else f.SetValue(plant, gridPos.X);
                            }
                        }
                    }
                    catch { }
                }
                
                if (oldGrid != gridPos)
                {
                    try
                    {
                        var om = t.GetMethod("OnGridPositionChanged", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
                        if (om != null) om.Invoke(plant, new object[] { oldGrid, gridPos });
                    }
                    catch { }
                }
                
                try
                {
                    var cm = t.GetMethod("CancelCellMoveTween", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
                    if (cm != null) cm.Invoke(plant, null);
                }
                catch { }
            }
            catch { }
        }

        static System.Random _bulletRand = new System.Random();
        static int _mouseTimer;
        static int _autofireTimer;

        
        
        
        static GodotObject _cachedBulletField;
        static int _bfFindTimer;
        static void ApplyBulletMouse(Node root)
        {
            try
            {
                var tree = root.GetTree();
                if (tree == null || tree.Root == null) return;
                if (_cachedBulletField == null || !GodotObject.IsInstanceValid(_cachedBulletField))
                {
                    if (++_bfFindTimer % 30 != 0) return;
                    _cachedBulletField = FindBulletField(tree.Root);
                    if (_cachedBulletField == null) return;
                }
                MoveBulletsToMouse(_cachedBulletField);
            }
            catch { }
        }

        static GodotObject FindBulletField(Node node)
        {
            try
            {
                foreach (var child in node.GetChildren(true))
                {
                    if (child == null || !GodotObject.IsInstanceValid(child)) continue;
                    if (child.GetType().Name == "BulletField") return child;
                    var r = FindBulletField(child);
                    if (r != null) return r;
                }
            }
            catch { }
            return null;
        }

        
        
        
        static int _bfRunTimer;
        static int _bfRerollTimer;
        static bool _bfFindDiag, _bfFoundDiag, _bfProcDiag, _bfRandomApiDiag, _bfRandomFailDiag;
        static void ApplyBulletModsRuntime(Node root)
        {
            if (++_bfRunTimer % 2 != 0) return;
            try
            {
                if (_cachedBulletField == null || !GodotObject.IsInstanceValid(_cachedBulletField))
                {
                    if (++_bfFindTimer % 30 != 0) return;
                    var tree = root != null ? root.GetTree() : null;
                    _cachedBulletField = tree != null && tree.Root != null ? FindBulletField(tree.Root) : null;
                    if (_cachedBulletField == null)
                    {
                        if (!_bfFindDiag) { _bfFindDiag = true; Bootstrap.Log("子弹mod: 未找到 BulletField（随机/追踪不会生效）"); }
                        return;
                    }
                    if (!_bfFoundDiag) { _bfFoundDiag = true; Bootstrap.Log("子弹mod: 找到 BulletField 类型=" + _cachedBulletField.GetType().Name); }
                }
                var bf = _cachedBulletField;
                if (_bfDataField == null)
                {
                    var t = bf.GetType();
                    _bfDataField = t.GetField("_data", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                    _bfCountField = t.GetField("_activeCount", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                    _bfIdxField = t.GetField("_activeIndices", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                    if (_bfDataField == null) return;
                }
                var arr = _bfDataField.GetValue(bf) as System.Array;
                if (arr == null) return;
                if (_lastAppliedKey == null || _lastAppliedKey.Length != arr.Length)
                    _lastAppliedKey = new string[arr.Length];   
                int count = 0;
                if (_bfCountField != null) { try { count = (int)_bfCountField.GetValue(bf); } catch { } }
                var idxs = _bfIdxField != null ? _bfIdxField.GetValue(bf) as int[] : null;
                int loop = (idxs != null) ? Math.Min(count, idxs.Length) : arr.Length;
                _bfRerollCounter++;    
                bool reroll = false;   
                for (int i = 0; i < loop; i++)
                {
                    int idx = (idxs != null) ? idxs[i] : i;
                    if (idx < 0 || idx >= arr.Length) continue;
                    SetBulletRuntime(arr, idx, reroll);
                }
            }
            catch { }
        }

        
        static void SetBulletRuntime(System.Array arr, int idx, bool reroll)
        {
            try
            {
                var boxed = arr.GetValue(idx);
                if (boxed == null) return;
                var bt = boxed.GetType();
                var af = bt.GetField("active", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (af == null) return;
                bool active = (bool)af.GetValue(boxed);
                
                if (!active)
                {
                    if (_lastAppliedKey != null && idx >= 0 && idx < _lastAppliedKey.Length) _lastAppliedKey[idx] = null;
                    return;
                }
                if (!_bfProcDiag)
                {
                    _bfProcDiag = true;
                    Bootstrap.Log("子弹mod: 处理活动子弹 idx=" + idx + " 追踪=" + ModSettings.BulletTrack + " 随机=" + ModSettings.BulletRandom + " 跟随鼠标=" + ModSettings.BulletFollowMouse + " 自定义=" + (ModSettings.BulletType.Length > 0));
                }
                
                
                bool changed = ApplyTrackRuntime(boxed, bt);
                var cf = bt.GetField("config", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (cf != null)
                {
                    object curCfg = cf.GetValue(boxed);
                    string curKey = GetCfgKey(curCfg);
                    string prev = (_lastAppliedKey != null && idx >= 0 && idx < _lastAppliedKey.Length) ? _lastAppliedKey[idx] : null;
                    bool needRandom = true;
                    if (prev != null)
                    {
                        if (prev.StartsWith("RETRY@"))
                        {
                            int t = -1;
                            try { t = int.Parse(prev.Substring(6)); } catch { }
                            needRandom = t < 0 || (_bfRerollCounter - t) >= REROLL_GAP;
                        }
                        else if (curKey == prev) needRandom = false;   
                    }
                    if (needRandom)
                    {
                        
                        
                        object newCfg = RandomProjectileConfig(curCfg);
                        if (!ReferenceEquals(newCfg, curCfg))
                        {
                            
                            object ch = null;
                            try
                            {
                                var fc = bt.GetField("fireCharacter", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                                if (fc != null) ch = fc.GetValue(boxed);
                            }
                            catch { }
                            if (TryChangeBulletViaApi(idx, newCfg, cf.FieldType, ch))
                            {
                                if (!_bfRandomApiDiag) { _bfRandomApiDiag = true; Bootstrap.Log("子弹mod: 随机/自定义换种类API成功"); }
                                if (_lastAppliedKey != null && idx >= 0 && idx < _lastAppliedKey.Length)
                                    _lastAppliedKey[idx] = GetCfgKey(newCfg) ?? curKey ?? "";
                                
                                boxed = arr.GetValue(idx);
                                if (boxed == null) return;
                                bt = boxed.GetType();
                                ApplyTrackRuntime(boxed, bt);
                                arr.SetValue(boxed, idx);
                                return;
                            }
                            if (!_bfRandomFailDiag) { _bfRandomFailDiag = true; Bootstrap.Log("子弹mod: 换种类API失败（回退只改大小），每" + REROLL_GAP + "周期重试"); }
                            
                            cf.SetValue(boxed, newCfg);
                            changed = true;
                            if (_lastAppliedKey != null && idx >= 0 && idx < _lastAppliedKey.Length)
                                _lastAppliedKey[idx] = "RETRY@" + _bfRerollCounter;   
                        }
                        else
                        {
                            
                            if (_lastAppliedKey != null && idx >= 0 && idx < _lastAppliedKey.Length)
                                _lastAppliedKey[idx] = curKey ?? "";
                        }
                    }
                }
                if (changed) arr.SetValue(boxed, idx);
            }
            catch { }
        }

        
        static string GetCfgKey(object cfg)
        {
            try
            {
                if (cfg == null) return null;
                var v = FindPropOrFieldVal(cfg, "name");
                if (v is string s && !string.IsNullOrEmpty(s)) return s;
                v = FindPropOrFieldVal(cfg, "saveKey");
                if (v is string s2 && !string.IsNullOrEmpty(s2)) return s2;
                return null;
            }
            catch { return null; }
        }

        
        static bool ApplyTrackRuntime(object boxed, Type bt)
        {
            bool changed = false;
            try
            {
                
                var tof = bt.GetField("trackOpen", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (tof != null && tof.FieldType == typeof(bool))
                {
                    bool cur = (bool)tof.GetValue(boxed);
                    bool target = ModSettings.BulletFollowMouse ? false : (ModSettings.BulletTrack ? true : cur);
                    if (cur != target) { tof.SetValue(boxed, target); changed = true; }
                }
                
                var tif = bt.GetField("trackSearchInterval", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (tif != null && ModSettings.BulletTrack && (int)tif.GetValue(boxed) != 1)
                { tif.SetValue(boxed, 1); changed = true; }
            }
            catch { }
            return changed;
        }

        static System.Reflection.MethodInfo _bfChangeMethod;   
        static System.Reflection.MethodInfo _bfChangeMethod2;  
        static bool _bfChangeDiag;
        static bool _bfInPlaceDiag;
        
        
        
        static bool TryChangeBulletViaApi(int idx, object newCfg, Type cfgType, object character)
        {
            try
            {
                if (_bfChangeMethod2 == null && _bfChangeMethod == null && _cachedBulletField != null && GodotObject.IsInstanceValid(_cachedBulletField))
                {
                    var bft = _cachedBulletField.GetType();
                    var charType = FindType("TowerDefenseCharacter");
                    
                    _bfChangeMethod2 = FindMethodExact(bft, "TryChangeBulletDataInPlace", new Type[] { typeof(int), cfgType });
                    _bfChangeMethod = FindMethodExact(bft, "ChangeBulletData", new Type[] { typeof(int), cfgType, charType, typeof(double?) });
                    if (!_bfChangeDiag)
                    {
                        _bfChangeDiag = true;
                        Bootstrap.Log("随机种类: API=" + (_bfChangeMethod2 != null ? "TryChangeBulletDataInPlace" : "无") + (_bfChangeMethod != null ? "+ChangeBulletData" : "") + " cfgType=" + cfgType.Name);
                    }
                }
                
                
                if (_bfChangeMethod2 != null)
                {
                    try
                    {
                        object ret2 = _bfChangeMethod2.Invoke(_cachedBulletField, new object[] { idx, newCfg });
                        if (!_bfInPlaceDiag)
                        {
                            _bfInPlaceDiag = true;
                            Bootstrap.Log("随机种类: inPlace结果=" + (ret2 != null ? ret2.ToString() : "null"));
                        }
                        
                        if (ret2 != null && ret2.ToString() == "Changed") return true;
                        if (IsBulletConfigNow(idx, newCfg)) return true;
                    }
                    catch { }
                }
                
                if (_bfChangeMethod != null && character != null)
                {
                    try
                    {
                        var ret = _bfChangeMethod.Invoke(_cachedBulletField, new object[] { idx, newCfg, character, null });
                        if (ret is int ri && ri == idx) return true;
                        if (IsBulletConfigNow(idx, newCfg)) return true;
                    }
                    catch { }
                }
            }
            catch (System.Exception ex)
            {
                if (!_bfChangeDiag) { _bfChangeDiag = true; Bootstrap.Log("随机种类异常: " + ex.Message); }
            }
            return false;
        }

        
        
        static bool IsBulletConfigNow(int idx, object newCfg)
        {
            try
            {
                if (_cachedBulletField == null || !GodotObject.IsInstanceValid(_cachedBulletField) || _bfDataField == null) return false;
                var arr = _bfDataField.GetValue(_cachedBulletField) as System.Array;
                if (arr == null || idx < 0 || idx >= arr.Length) return false;
                var boxed = arr.GetValue(idx);
                if (boxed == null) return false;
                var cf = boxed.GetType().GetField("config", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                if (cf == null) return false;
                var v = cf.GetValue(boxed);
                if (v == null) return false;
                if (ReferenceEquals(v, newCfg)) return true;
                
                var sk1 = FindPropOrFieldVal(v, "saveKey") as string;
                var sk2 = FindPropOrFieldVal(newCfg, "saveKey") as string;
                if (!string.IsNullOrEmpty(sk1) && sk1 == sk2) return true;
                return false;
            }
            catch { return false; }
        }

        static string[] _lastAppliedKey;   
        static int _bfRerollCounter;       
        const int REROLL_GAP = 30;         
        static System.Reflection.FieldInfo _bfDataField;
        static System.Reflection.FieldInfo _bfCountField;
        static System.Reflection.FieldInfo _bfIdxField;

        
        static void MoveBulletsToMouse(GodotObject bf)
        {
            try
            {
                if (_bfDataField == null)
                {
                    var t = bf.GetType();
                    _bfDataField = t.GetField("_data", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                    _bfCountField = t.GetField("_activeCount", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                    _bfIdxField = t.GetField("_activeIndices", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                    if (_bfDataField == null) { Bootstrap.Log("跟随鼠标: 找不到 BulletField._data " + t.FullName); return; }
                }
                var arr = _bfDataField.GetValue(bf) as System.Array;
                if (arr == null) return;
                Vector2 mouse;
                try
                {
                    mouse = ((Node2D)bf).GetGlobalMousePosition();
                }
                catch { return; }
                int count = 0;
                if (_bfCountField != null) { try { count = (int)_bfCountField.GetValue(bf); } catch { } }
                var idxs = _bfIdxField != null ? _bfIdxField.GetValue(bf) as int[] : null;
                if (idxs != null)
                {
                    for (int i = 0; i < count && i < idxs.Length; i++)
                    {
                        int idx = idxs[i];
                        if (idx < 0 || idx >= arr.Length) continue;
                        MoveBulletPos(arr, idx, mouse);
                    }
                }
                else
                {
                    for (int i = 0; i < arr.Length; i++)
                    {
                        object v = arr.GetValue(i);
                        if (v == null) continue;
                        try
                        {
                            var af = v.GetType().GetField("active", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                            if (af != null && !(bool)af.GetValue(v)) continue;
                        }
                        catch { continue; }
                        MoveBulletPos(arr, i, mouse);
                    }
                }
            }
            catch { }
        }

        
        
        public static void StopAllTracking()
        {
            try
            {
                var mt = Godot.Engine.GetMainLoop() as SceneTree;
                var root = mt != null ? mt.Root : null;
                if (root == null) return;
                WalkStopTracking(root);
            }
            catch { }
        }

        static void WalkStopTracking(Node node)
        {
            try
            {
                foreach (var child in node.GetChildren(true))
                {
                    if (child != null && GodotObject.IsInstanceValid(child))
                    {
                        try
                        {
                            if (child.GetType().Name == "BulletField") StopBulletTracking(child);
                        }
                        catch { }
                        WalkStopTracking(child);
                    }
                }
            }
            catch { }
        }

        static void StopBulletTracking(GodotObject bf)
        {
            try
            {
                if (_bfDataField == null)
                {
                    var t = bf.GetType();
                    _bfDataField = t.GetField("_data", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                    _bfCountField = t.GetField("_activeCount", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                    _bfIdxField = t.GetField("_activeIndices", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                    if (_bfDataField == null) return;
                }
                var arr = _bfDataField.GetValue(bf) as System.Array;
                if (arr == null) return;
                int count = 0;
                if (_bfCountField != null) { try { count = (int)_bfCountField.GetValue(bf); } catch { } }
                var idxs = _bfIdxField != null ? _bfIdxField.GetValue(bf) as int[] : null;
                if (idxs != null)
                {
                    for (int i = 0; i < count && i < idxs.Length; i++)
                    {
                        int idx = idxs[i];
                        if (idx < 0 || idx >= arr.Length) continue;
                        ClearTrack(arr, idx);
                    }
                }
                else
                {
                    for (int i = 0; i < arr.Length; i++)
                    {
                        object v = arr.GetValue(i);
                        if (v == null) continue;
                        try
                        {
                            var af = v.GetType().GetField("active", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                            if (af != null && !(bool)af.GetValue(v)) continue;
                        }
                        catch { continue; }
                        ClearTrack(arr, i);
                    }
                }
            }
            catch { }
        }

        static void ClearTrack(System.Array arr, int idx)
        {
            try
            {
                var boxed = arr.GetValue(idx);
                if (boxed == null) return;
                var bt = boxed.GetType();
                var tof = bt.GetField("trackOpen", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (tof != null && tof.FieldType == typeof(bool) && (bool)tof.GetValue(boxed))
                {
                    tof.SetValue(boxed, false);
                    arr.SetValue(boxed, idx);
                }
            }
            catch { }
        }

        static void MoveBulletPos(System.Array arr, int idx, Vector2 mouse)
        {
            try
            {
                var boxed = arr.GetValue(idx);
                if (boxed == null) return;
                var bt = boxed.GetType();
                var pf = bt.GetField("pos", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                var vf = bt.GetField("vel", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (pf == null || vf == null || pf.FieldType != typeof(Vector2) || vf.FieldType != typeof(Vector2)) return;
                var pos = (Vector2)pf.GetValue(boxed);
                
                var tof = bt.GetField("trackOpen", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (tof != null && tof.FieldType == typeof(bool) && (bool)tof.GetValue(boxed))
                    tof.SetValue(boxed, false);
                var vel = (Vector2)vf.GetValue(boxed);
                float speed = vel.Length();
                if (speed < 1f) speed = 300f;
                var dir = mouse - pos;
                if (dir.LengthSquared() <= 4f) return;   
                
                var nv = dir.Normalized() * speed;
                if (nv.DistanceSquaredTo(vel) > 1f)
                {
                    vf.SetValue(boxed, nv);
                    arr.SetValue(boxed, idx);
                }
            }
            catch { }
        }

        
        public static bool ShouldIgnorePlantLimit()
        {
            return ModSettings.PlantOverlap || ModSettings.IgnoreTerrain;
        }

        
        
        
        
        public static bool ShouldUnlockAll()
        {
            return ModSettings.IgnorePurple && !IsAlmanacOpen();
        }

        static int _almanacOpenTimer;
        static bool _almanacOpenCached;
        
        static bool IsAlmanacOpen()
        {
            if (++_almanacOpenTimer % 30 != 0) return _almanacOpenCached;
            _almanacOpenCached = false;
            try
            {
                if (_lastRoot != null && GodotObject.IsInstanceValid(_lastRoot)) _almanacOpenCached = FindAlmanacVisible(_lastRoot);
            }
            catch { }
            return _almanacOpenCached;
        }

        static bool FindAlmanacVisible(Node node)
        {
            foreach (var child in node.GetChildren(true))
            {
                try
                {
                    if (GodotObject.IsInstanceValid(child))
                    {
                        var cn = child.GetType().FullName ?? "";
                        if (cn.Contains("Almanac") && !cn.Contains("RuntimeTest"))
                        {
                            if (child is Godot.CanvasItem ci && ci.IsVisibleInTree()) return true;
                        }
                    }
                }
                catch { }
                if (FindAlmanacVisible(child)) return true;
            }
            return false;
        }

        
        public static bool ShouldVaseESP()
        {
            return ModSettings.VaseESP;
        }

        
        
        
        public static bool BulletModsActive() { return ModSettings.BulletFollowMouse || ModSettings.BulletTrack || ModSettings.BulletRandom || ModSettings.BulletType.Length > 0; }

        
        
        
        
        
        static int _trackTrue, _trackFalse, _trackLogTimer;
        public static bool ShouldTrackBullets(bool original)
        {
            bool r;
            if (ModSettings.BulletFollowMouse) r = false;   
            else if (ModSettings.BulletTrack) r = true;      
            else r = original;   
            if (r) _trackTrue++; else _trackFalse++;
            if (++_trackLogTimer >= 30)
            {
                _trackLogTimer = 0;
                Bootstrap.Log("子弹决策: 追踪=" + _trackTrue + " 直线=" + _trackFalse
                    + " (鼠=" + ModSettings.BulletFollowMouse + " 随=" + ModSettings.BulletRandom + " 追=" + ModSettings.BulletTrack + ")");
                _trackTrue = _trackFalse = 0;
            }
            return r;
        }

        
        
        
        static void AddPlantGridTypeAll()
        {
            try
            {
                var ids = GetPacketIds(true);
                if (ids == null || ids.Count == 0) return;
                int fixedCount = 0, already = 0, fail1 = 0, fail2 = 0, fail3 = 0, fail4 = 0;
                foreach (var id in ids)
                {
                    try
                    {
                        var cfg = GetConfig(id);
                        if (cfg == null) { fail1++; continue; }
                        var cc = GetCharConfig(cfg);
                        if (cc == null) { fail2++; continue; }
                        var pg = FindPropOrFieldVal(cc, "plantGridType");
                        if (pg == null) { fail3++; continue; }
                        bool has = false;
                        if (pg is System.Collections.IEnumerable en)
                            foreach (var e in en) if (e != null && e.ToString() == "PLANT") { has = true; break; }
                        if (has) { already++; continue; }
                        var ga = pg.GetType().GetGenericArguments();
                        object plantEnum = null;
                        if (ga.Length == 1)
                        {
                            try { plantEnum = Enum.Parse(ga[0], "PLANT"); } catch { }
                        }
                        if (plantEnum == null) { fail4++; continue; }
                        var addM = pg.GetType().GetMethod("Add", new Type[] { ga[0] });
                        if (addM != null) { addM.Invoke(pg, new object[] { plantEnum }); fixedCount++; }
                    }
                    catch { fail4++; }
                }
                Bootstrap.Log("紫卡种植: 修复=" + fixedCount + " 已有PLANT=" + already + " 失败(config=" + fail1 + ",cc=" + fail2 + ",pg=" + fail3 + ",add=" + fail4 + ")");
            }
            catch (System.Exception ex) { Bootstrap.Log("紫卡种植异常: " + ex.Message); }
        }

        
        
        
        
        static bool _unlockLogged;
        public static void ForceUnlockPackets(Node root)
        {
            try
            {
                var tree = root.GetTree();
                Node start = tree != null && tree.Root != null ? tree.Root : root;
                int n = 0;
                WalkUnlockPacket(start, ref n);
                if (n > 0 && !_unlockLogged) { _unlockLogged = true; Bootstrap.Log("卡牌解锁: 处理 " + n + " 张"); }
            }
            catch { }
        }

        static void WalkUnlockPacket(Node node, ref int n)
        {
            foreach (var child in node.GetChildren(true))
            {
                try
                {
                    if (child.GetType().Name == "TowerDefenseInGamePacketShow")
                    {
                        if (FindPropOrFieldVal(child, "_lock") is bool lb && lb)
                            SetPropOrField(child, "_lock", false);
                        n++;
                    }
                }
                catch { }
                WalkUnlockPacket(child, ref n);
            }
        }

        
        static object FindPropOrFieldVal(object obj, string name)
        {
            try
            {
                var t = obj.GetType();
                while (t != null)
                {
                    var p = t.GetProperty(name, System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                    if (p != null && p.GetIndexParameters().Length == 0) return p.GetValue(obj);
                    var f = t.GetField(name, System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                    if (f != null) return f.GetValue(obj);
                    t = t.BaseType;
                }
            }
            catch { }
            return null;
        }

        
        static object GetCharConfig(object cfg)
        {
            if (cfg == null) return null;
            
            
            var v = FindPropOrFieldVal(cfg, "characterConfig");
            if (v == null) v = FindPropOrFieldVal(cfg, "_characterConfig");
            return v;
        }

        
        static void SetPropOrField(object obj, string name, object value)
        {
            try
            {
                var t = obj.GetType();
                while (t != null)
                {
                    var p = t.GetProperty(name, System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                    if (p != null && p.GetIndexParameters().Length == 0)
                    {
                        var setter = p.GetSetMethod(true);
                        if (setter != null) { setter.Invoke(obj, new object[] { value }); return; }
                    }
                    var f = t.GetField(name, System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                    if (f != null) { f.SetValue(obj, value); return; }
                    t = t.BaseType;
                }
            }
            catch { }
        }


        
        public static int TrackIntervalOverride(int original)
        {
            return ModSettings.BulletTrack ? 1 : original;
        }

        
        
        public static float RandomizeSpeed(float speed)
        {
            if (!ModSettings.BulletRandom) return speed;
            return speed * (float)(0.7 + _bulletRand.NextDouble() * 0.6);
        }

        static string[] _projKeys;
        static bool _rpcLogged;
        static bool _rpcCalled;
        static int _rpcHit;

        static readonly string _bulletCachePath = "user://mod_bullets.txt";   
        
        
        static string[] _defaultProjKeys;
        static string[] GetDefaultProjKeys()
        {
            if (_defaultProjKeys != null) return _defaultProjKeys;
            var l = new System.Collections.Generic.List<string>(140);
            AddProjKeysA(l); AddProjKeysB(l); AddProjKeysC(l); AddProjKeysD(l);
            AddProjKeysE(l); AddProjKeysF(l); AddProjKeysG(l);
            _defaultProjKeys = l.ToArray();
            return _defaultProjKeys;
        }
        
        static void AddProjKeysA(System.Collections.Generic.List<string> l)
        {
            l.Add("PeaDefault"); l.Add("PeaTrack"); l.Add("FirePea"); l.Add("FirePeaTrack"); l.Add("FireZombiePea");
            l.Add("SnowPea"); l.Add("SnowPeaTrack"); l.Add("SnowPeaCatapult"); l.Add("SnowPeaFull"); l.Add("SnowPeaFullBody");
            l.Add("GoldPea"); l.Add("IceFirePea"); l.Add("IceFirePeaTrack"); l.Add("WhiteFirePea"); l.Add("MegaFirePea");
            l.Add("MegaFirePeaTrack"); l.Add("PeaVase"); l.Add("PeaArmorDefault"); l.Add("SnowPeaArmor"); l.Add("FirePeaArmor");
        }
        static void AddProjKeysB(System.Collections.Generic.List<string> l)
        {
            l.Add("IceFirePeaArmor"); l.Add("MegaFirePeaArmor"); l.Add("FirePeaSDefault"); l.Add("FirePeaUDefault"); l.Add("ZombiePeaDefault");
            l.Add("SpikeDefault"); l.Add("SpikeFull"); l.Add("SpikeTrack"); l.Add("SpikeTrackMini"); l.Add("SpikeCatapult");
            l.Add("IceSpike"); l.Add("PuffDefault"); l.Add("PuffBig"); l.Add("IcePuff"); l.Add("HypnoPuff");
            l.Add("ButterDefault"); l.Add("ButterCatapult"); l.Add("ButterTrack"); l.Add("KernalDefault"); l.Add("KernalCatapult");
        }
        static void AddProjKeysC(System.Collections.Generic.List<string> l)
        {
            l.Add("KernalLine"); l.Add("KernalTrack"); l.Add("MelonDefault"); l.Add("MelonLine"); l.Add("WinterMelonDefault");
            l.Add("WinterMelonLine"); l.Add("WinterMelonTrack"); l.Add("WinterMelonCustomTrack"); l.Add("WinterMelonXDefault"); l.Add("NutDefault");
            l.Add("GloomDefault"); l.Add("IceSwordFull"); l.Add("IceSpearDefault"); l.Add("SpikeMelonDefault"); l.Add("FireNoteTrack");
            l.Add("IceFireNoteTrack"); l.Add("MegaFireNote"); l.Add("CyberDefault"); l.Add("FireCyber"); l.Add("IceFireCyber");
        }
        static void AddProjKeysD(System.Collections.Generic.List<string> l)
        {
            l.Add("MegaFireCyber"); l.Add("PowDefault"); l.Add("FirePow"); l.Add("IceFirePow"); l.Add("MegaFirePow");
            l.Add("IceBallTrack"); l.Add("IceBallCatapult"); l.Add("CabbageLine"); l.Add("CabbageTrack"); l.Add("CabbageCatapult");
            l.Add("SunshroomDefault"); l.Add("SunshroomCustom0"); l.Add("SunshroomBig"); l.Add("SunshroomBigCustom0"); l.Add("MagnetDefault");
            l.Add("MagnetDisable"); l.Add("StarDefault"); l.Add("StarMedium"); l.Add("FireStar"); l.Add("FireStarMedium");
        }
        static void AddProjKeysE(System.Collections.Generic.List<string> l)
        {
            l.Add("SnowStar"); l.Add("PotatoStar"); l.Add("BigStarDefault"); l.Add("BigFireStar"); l.Add("FireStarF");
            l.Add("StarFull"); l.Add("ShootingStartsBigStarFull"); l.Add("StarBigCatGatlingPea"); l.Add("FireStarBigCatGatlingPea"); l.Add("SunDefault");
            l.Add("SunTrack"); l.Add("SunTrackExplode"); l.Add("AxeDefault"); l.Add("CabbageCobDefault"); l.Add("CabbageCobButter");
            l.Add("GarlicDefault"); l.Add("GarlicP"); l.Add("CatapultDefault"); l.Add("PotatoCobCannonCob"); l.Add("PumpkinCannonCob");
        }
        static void AddProjKeysF(System.Collections.Generic.List<string> l)
        {
            l.Add("DoomCobCannonCob"); l.Add("PeaCobCannonCob"); l.Add("CupidDefault"); l.Add("CaskButterDefault"); l.Add("CaskDefault");
            l.Add("MeteorStar"); l.Add("MeteorStarS"); l.Add("JalaCabbageDefault"); l.Add("JalaDefault"); l.Add("CoinSilver");
            l.Add("CoinGold"); l.Add("CoinDiamond"); l.Add("CoinSilverTrack"); l.Add("CoinGoldTrack"); l.Add("CoinDiamondTrack");
            l.Add("CoinSilverTrackPlantMarigoldG"); l.Add("CoinGoldTrackPlantMarigoldG"); l.Add("CoinDiamondTrackPlantMarigoldG"); l.Add("CactusKnifeFull"); l.Add("IcePieceFullBody");
        }
        static void AddProjKeysG(System.Collections.Generic.List<string> l)
        {
            l.Add("CoinTQTrackPlantMarigoldG"); l.Add("CoinYB1TrackPlantMarigoldG"); l.Add("CoinYB2TrackPlantMarigoldG"); l.Add("SnowBulletDefault"); l.Add("SnowBulletPower");
            l.Add("SmallPotatoDefault"); l.Add("CobCannonCob"); l.Add("IceCobCannonCob"); l.Add("CaskPeaDefault"); l.Add("PeaBombDefault"); l.Add("FirePeaBomb");
            l.Add("PowShroomDefault"); l.Add("ChestDefault"); l.Add("SpikeZTrack"); l.Add("StarCaltrop"); l.Add("BossDaveJackMissile");
            l.Add("GoldPeaDefault");
        }
        static void SaveCachedKeys(string[] keys)
        {
            try
            {
                var fa = Godot.FileAccess.Open(_bulletCachePath, Godot.FileAccess.ModeFlags.Write);
                if (fa != null)
                {
                    fa.StoreString(string.Join("\n", keys));
                    fa.Close();
                }
            }
            catch { }
        }
        static string[] LoadCachedKeys()
        {
            try
            {
                if (!Godot.FileAccess.FileExists(_bulletCachePath)) return new string[0];
                var fa = Godot.FileAccess.Open(_bulletCachePath, Godot.FileAccess.ModeFlags.Read);
                if (fa == null) return new string[0];
                string all = fa.GetAsText();
                fa.Close();
                return all.Split(new[] { "\r\n", "\n" }, System.StringSplitOptions.RemoveEmptyEntries);
            }
            catch { return new string[0]; }
        }
        
        public static string[] GetProjectileKeys()
        {
            try
            {
                if (_projKeys == null || _projKeys.Length == 0)
                {
                    CacheProjectileKeys();
                    if (_projKeys == null || _projKeys.Length == 0)
                        _projKeys = LoadCachedKeys();
                    if (_projKeys == null || _projKeys.Length == 0)
                        _projKeys = GetDefaultProjKeys();
                }
                return _projKeys ?? GetDefaultProjKeys();
            }
            catch { return GetDefaultProjKeys(); }
        }
        
        static System.Collections.Generic.Dictionary<string, string> _bulletZh;
        static System.Collections.Generic.Dictionary<string, string> GetBulletZh()
        {
            if (_bulletZh != null) return _bulletZh;
            var d = new System.Collections.Generic.Dictionary<string, string>(System.StringComparer.OrdinalIgnoreCase);
            AddBulletZhA(d); AddBulletZhB(d); AddBulletZhC(d); AddBulletZhD(d); AddBulletZhE(d);
            _bulletZh = d;
            return _bulletZh;
        }
        
        static void AddBulletZhA(System.Collections.Generic.Dictionary<string, string> d)
        {
            d["Pea"] = "豌豆"; d["Cob"] = "玉米"; d["Melon"] = "西瓜"; d["WinterMelon"] = "冰瓜"; d["Snow"] = "寒冰";
            d["Ice"] = "寒冰"; d["Fire"] = "火焰"; d["Star"] = "星星"; d["Butter"] = "黄油"; d["Ball"] = "弹球";
            d["Spore"] = "孢子"; d["Garlic"] = "大蒜"; d["Basketball"] = "篮球"; d["Gold"] = "金"; d["Zombie"] = "僵尸";
            d["Plant"] = "植物"; d["Track"] = "追踪"; d["Big"] = "大"; d["Small"] = "小"; d["Fast"] = "快速";
        }
        static void AddBulletZhB(System.Collections.Generic.Dictionary<string, string> d)
        {
            d["Slow"] = "减速"; d["Basic"] = "普通"; d["Default"] = "默认"; d["Normal"] = "普通"; d["Giant"] = "巨人";
            d["Coin"] = "金币"; d["Diamond"] = "钻石"; d["Marigold"] = "金盏花"; d["Cannon"] = "炮"; d["Medium"] = "中";
            d["Large"] = "大"; d["Sun"] = "阳光"; d["Potato"] = "土豆"; d["Mine"] = "地雷"; d["Cherry"] = "樱桃";
            d["Bomb"] = "炸弹"; d["Nut"] = "坚果"; d["Wall"] = "墙"; d["Kelp"] = "海草"; d["Puff"] = "烟雾";
        }
        static void AddBulletZhC(System.Collections.Generic.Dictionary<string, string> d)
        {
            d["Shroom"] = "蘑菇"; d["Mushroom"] = "蘑菇"; d["Fume"] = "烟雾"; d["Cactus"] = "仙人掌"; d["Petal"] = "花瓣";
            d["Seed"] = "种子"; d["Fruit"] = "果实"; d["Acid"] = "酸液"; d["Venom"] = "毒液"; d["Plasma"] = "等离子";
            d["Laser"] = "激光"; d["Lightning"] = "闪电"; d["Thunder"] = "雷电"; d["Wind"] = "风"; d["Leaf"] = "叶子";
            d["Bone"] = "骨头"; d["Note"] = "音符"; d["Hammer"] = "锤子"; d["Queen"] = "女王"; d["Wave"] = "波";
        }
        static void AddBulletZhD(System.Collections.Generic.Dictionary<string, string> d)
        {
            d["Split"] = "分裂"; d["Triple"] = "三连"; d["Double"] = "双发"; d["Twin"] = "双"; d["Chain"] = "连锁";
            d["Pierce"] = "穿透"; d["Homing"] = "追踪"; d["Fly"] = "飞行"; d["Magnet"] = "磁铁"; d["Shadow"] = "影";
            d["Blood"] = "血"; d["Dark"] = "暗"; d["Light"] = "光"; d["Holy"] = "圣光"; d["Tangle"] = "缠绕";
            d["Grape"] = "葡萄"; d["Apple"] = "苹果"; d["Egg"] = "蛋"; d["Pine"] = "松果"; d["Chili"] = "辣椒";
        }
        static void AddBulletZhE(System.Collections.Generic.Dictionary<string, string> d)
        {
            d["Doughnut"] = "甜甜圈"; d["Corn"] = "玉米"; d["Squash"] = "南瓜"; d["Pumpkin"] = "南瓜"; d["Repeater"] = "连发";
            d["SnowPea"] = "寒冰豌豆"; d["FirePea"] = "火豌豆"; d["Gatling"] = "机枪"; d["TwinSunflower"] = "双子向日葵"; d["Sunflower"] = "向日葵";
            d["CherryBomb"] = "樱桃炸弹"; d["Doom"] = "毁灭"; d["FumeShroom"] = "烟雾蘑菇";
            d["CobCannonCob"] = "玉米炮炮弹"; d["IceCobCannonCob"] = "寒冰玉米炮弹";
        }
        public static string TranslateBulletName(string key)
        {
            if (string.IsNullOrEmpty(key)) return key;
            if (GetBulletZh().TryGetValue(key, out var exact)) return exact;
            var sb = new System.Text.StringBuilder();
            var word = new System.Text.StringBuilder();
            for (int i = 0; i < key.Length; i++)
            {
                char c = key[i];
                if (i > 0 && char.IsUpper(c) && !char.IsUpper(key[i - 1]))
                    AppendBulletWord(sb, word);
                word.Append(c);
            }
            AppendBulletWord(sb, word);
            return sb.ToString();
        }
        static void AppendBulletWord(System.Text.StringBuilder sb, System.Text.StringBuilder word)
        {
            if (word.Length == 0) return;
            string p = word.ToString();
            if (GetBulletZh().TryGetValue(p, out var zh)) sb.Append(zh);
            else sb.Append(p);
            word.Clear();
        }

        static void CacheProjectileKeys()
        {
            try
            {
                if (_projKeys != null && _projKeys.Length > 0) return;   
                var rmType = FindType("ResourceManager");
                if (rmType == null) { if (!_rpcLogged) { _rpcLogged = true; Bootstrap.Log("随机子弹: 找不到 ResourceManager"); } }
                string[] keys = null;
                
                if (rmType != null)
                {
                    try
                    {
                        var pr = rmType.GetField("PROJECTILE_RESOURCE", BindingFlags.NonPublic | BindingFlags.Static);
                        var json = pr != null ? pr.GetValue(null) : null;
                        if (json != null)
                        {
                            var dataP = json.GetType().GetProperty("Data", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                            var data = dataP != null ? dataP.GetValue(json) : null;
                            if (data is System.Collections.IDictionary d)
                            {
                                keys = new string[d.Count];
                                int i = 0;
                                foreach (var k in d.Keys) { keys[i++] = k as string; }
                            }
                        }
                    }
                    catch { }
                }
                
                if (keys == null || keys.Length == 0)
                {
                    try
                    {
                        var instField = rmType != null ? rmType.GetField("Instance", BindingFlags.Public | BindingFlags.Static) : null;
                        var inst = instField != null ? instField.GetValue(null) : null;
                        var prop = rmType != null ? rmType.GetProperty("PROJECTILE_CONFIG", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance) : null;
                        var dict = prop != null ? prop.GetValue(inst) : null;
                        if (dict is System.Collections.Generic.Dictionary<string, Godot.Resource> gd)
                        {
                            keys = new string[gd.Count];
                            int i = 0;
                            foreach (var k in gd.Keys) { keys[i++] = k; }
                        }
                        else if (dict is System.Collections.IDictionary idict)
                        {
                            keys = new string[idict.Count];
                            int i = 0;
                            foreach (var k in idict.Keys) { keys[i++] = k as string; }
                        }
                    }
                    catch { }
                }
                
                if (keys == null || keys.Length == 0) keys = GetDefaultProjKeys();
                _projKeys = keys;
                if (_projKeys != null && _projKeys.Length > 0)
                {
                    if (!_rpcLogged) { _rpcLogged = true; Bootstrap.Log("随机子弹: 配置池=" + _projKeys.Length + " 全部=" + string.Join(",", _projKeys)); }
                    SaveCachedKeys(_projKeys);
                }
            }
            catch (System.Exception ex) { if (!_rpcLogged) { _rpcLogged = true; Bootstrap.Log("随机子弹异常: " + ex.Message); } }
        }

        
        
        
        static System.Reflection.MethodInfo _rpcGetCfg; 
        static bool _rpcHitLog;
        static object _projResData;   
        static System.Collections.Generic.Dictionary<string, object> _projPathCache = new();   
        
        static object LoadProjectileByPath(string name)
        {
            try
            {
                if (string.IsNullOrEmpty(name)) return null;
                if (_projPathCache.TryGetValue(name, out var hit)) return hit;
                if (_projResData == null)
                {
                    var rmType = FindType("ResourceManager");
                    var pr = rmType != null ? rmType.GetField("PROJECTILE_RESOURCE", BindingFlags.NonPublic | BindingFlags.Static) : null;
                    var json = pr != null ? pr.GetValue(null) : null;
                    _projResData = json != null ? json.GetType().GetProperty("Data", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)?.GetValue(json) : null;
                }
                object result = null;
                if (_projResData is System.Collections.IDictionary d && d.Contains(name))
                {
                    
                    object v = null;
                    try { v = d[name]; } catch { }
                    string path = v as string;
                    if (string.IsNullOrEmpty(path) && v != null) { try { path = v.ToString(); } catch { } }
                    if (!string.IsNullOrEmpty(path))
                        result = Godot.ResourceLoader.Load(path);
                }
                if (result != null) _projPathCache[name] = result;
                return result;
            }
            catch { return null; }
        }
        static System.Collections.Generic.Dictionary<string, object> _projDictCache = new();   
        static object GetProjCfgCached(string name)
        {
            try
            {
                if (string.IsNullOrEmpty(name)) return null;
                if (_projDictCache.TryGetValue(name, out var c)) return c;
                object r = null;
                if (_rpcGetCfg != null) r = _rpcGetCfg.Invoke(null, new object[] { name });
                _projDictCache[name] = r;
                return r;
            }
            catch { return null; }
        }
        public static object RandomProjectileConfig(object currentConfig)
        {
            if (!_rpcCalled)
            {
                _rpcCalled = true;
                Bootstrap.Log("随机子弹: RandomProjectileConfig 被调用 随机=" + ModSettings.BulletRandom + " 当前config=" + (currentConfig != null ? currentConfig.GetType().Name : "null"));
            }
            try
            {
                
                if (!string.IsNullOrEmpty(ModSettings.BulletType))
                {
                    if (_rpcGetCfg == null)
                    {
                        var tdmType = FindType("TowerDefenseManager");
                        _rpcGetCfg = tdmType != null ? tdmType.GetMethod("GetProjectileConfig", new Type[] { typeof(string) }) : null;
                        if (_rpcGetCfg == null) return currentConfig;
                    }
                    string bt = ModSettings.BulletType;
                    if (bt == "IceCobCannonCob") bt = "CobCannonCob";   
                    var fixedCfg = GetProjCfgCached(bt);
                    if (fixedCfg == null)
                        fixedCfg = LoadProjectileByPath(bt);   
                    if (fixedCfg != null)
                    {
                        _rpcHit++;
                        if (_rpcHit == 1)
                            Bootstrap.Log("自定义子弹: 生效 类型=" + ModSettings.BulletType + " 旧=" + (currentConfig != null ? currentConfig.GetType().Name : "null"));
                        return fixedCfg;
                    }
                    if (!_rpcHitLog) { _rpcHitLog = true; Bootstrap.Log("自定义子弹: 未找到类型=" + ModSettings.BulletType + "（字典+清单路径均失败）"); }
                    return currentConfig;
                }
                if (!ModSettings.BulletRandom) return currentConfig;
                if (_projKeys == null || _projKeys.Length == 0) { CacheProjectileKeys(); if (_projKeys == null || _projKeys.Length == 0) return currentConfig; }
                
                string name = PickRandomProjectileName();
                
                if (_rpcGetCfg == null)
                {
                    var tdmType = FindType("TowerDefenseManager");
                    _rpcGetCfg = tdmType != null ? tdmType.GetMethod("GetProjectileConfig", new Type[] { typeof(string) }) : null;
                    if (_rpcGetCfg == null) return currentConfig;
                }
                if (string.IsNullOrEmpty(name)) return currentConfig;
                var cfg = GetProjCfgCached(name);
                if (cfg == null) cfg = LoadProjectileByPath(name);   
                if (cfg != null)
                {
                    _rpcHit++;
                    if (_rpcHit == 1)
                        Bootstrap.Log("随机子弹: 换种类生效 新=" + name + " 旧=" + (currentConfig != null ? currentConfig.GetType().Name : "null"));
                }
                return cfg ?? currentConfig;
            }
            catch (System.Exception ex) { Bootstrap.Log("随机子弹换种类异常: " + ex.Message); return currentConfig; }
        }

        
        static string PickRandomProjectileName()
        {
            try
            {
                if (_projKeys == null || _projKeys.Length == 0) return "";
                for (int i = 0; i < 8; i++)
                {
                    var n = _projKeys[_bulletRand.Next(_projKeys.Length)];
                    if (string.IsNullOrEmpty(n)) continue;
                    if (n.Contains("Coin") || n.Contains("Sun") || n.Contains("Magnet") ||
                        n.Contains("Chest") || n.Contains("Token") || n.Contains("Silver") || n.Contains("Gold") ||
                        n.Contains("Catapult") || n.Contains("Cannon") || n.Contains("Cob") || n.Contains("Butter") ||
                        n.Contains("Kernal") || n.Contains("Spike") || n.Contains("Puff") ||
                        n.Contains("Squash") || n.Contains("Chomper") || n.Contains("Cabbage") || n.Contains("Doom") ||
                        n.Contains("Grenade") || n.Contains("Bomb") || n.Contains("Mine"))
                        continue;
                    return n;
                }
                return _projKeys[_bulletRand.Next(_projKeys.Length)];
            }
            catch { return _projKeys != null && _projKeys.Length > 0 ? _projKeys[0] : ""; }
        }

        
        
        
        public static Godot.Vector2 RandomizeVel(Godot.Vector2 vel)
        {
            if (!ModSettings.BulletRandom) return vel;
            float len = vel.Length();
            if (len < 1f) return vel;
            float ang = (float)((_bulletRand.NextDouble() * 2.0 - 1.0) * 0.44);   
            float nx = vel.X * Mathf.Cos(ang) - vel.Y * Mathf.Sin(ang);
            float ny = vel.X * Mathf.Sin(ang) + vel.Y * Mathf.Cos(ang);
            return new Godot.Vector2(nx, ny).Normalized() * len * (float)(0.7 + _bulletRand.NextDouble() * 0.6);
        }

        static bool _bulkPlanting;
        static System.Reflection.MethodInfo _plantColumnMethod;

        
        
        
        
        public static bool ShouldNoCostRise() { return ModSettings.NoCostRise; }
        
        public static bool ShouldZeroCost() { return ModSettings.ZeroCost; }
        
        public static bool ShouldForceChoose() { return ModSettings.CanChooseAll; }
        
        public static bool ShouldBossNoBow() { return ModSettings.BossNoBow; }
        
        public static bool ShouldNoThrowImp() { return ModSettings.NoThrowImp; }
        
        public static bool ShouldInstantGrow() { return ModSettings.InstantGrow; }

        static int _noZombieTimer;
        static int _multiTimer;
        static int _fullRangeTimer;
        static int _spawnMultTimer;
        static int _crystalTimer;
        static Node _lastRoot;
        static int _cannonTimer;
        static int _cannonLogTimer;
        static int _houseTimer;
        static bool _houseLogged;
        static int _warningTimer;
        static bool _warningLineLogged;
        static int _squashTimer;
        static readonly System.Collections.Generic.List<Node2D> _squashCache = new();
        static int _squashRefreshTimer;
        
        static void RemoveAllZombies(Node root)
        {
            try
            {
                var list = new System.Collections.Generic.List<Node2D>();
                CollectZombies(root, list);
                for (int i = 0; i < list.Count; i++)
                {
                    var n2 = list[i];
                    if (n2 == null || !GodotObject.IsInstanceValid(n2)) continue;
                    try { n2.QueueFree(); } catch { }
                }
            }
            catch { }
        }

        
        
        
        
        static void RemoveZombiesForNoSpawn(Node root)
        {
            try
            {
                if (!NetMirror.FreezeSpawnActive) { RemoveAllZombies(root); return; }
                var list = new System.Collections.Generic.List<Node2D>();
                CollectZombies(root, list);
                int n = 0;
                for (int i = 0; i < list.Count; i++)
                {
                    var n2 = list[i];
                    if (n2 == null || !GodotObject.IsInstanceValid(n2)) continue;
                    if (NetMirror.IsMirroredEntity(n2)) continue;   
                    try { n2.QueueFree(); n++; } catch { }
                }
                if (n > 0 && !_netPurgeLogged)
                {
                    _netPurgeLogged = true;
                    Bootstrap.Log("联机镜像: 客机已开始清理本地刷的僵尸（房主同步来的会保留）");
                }
            }
            catch { }
        }

        static bool _netPurgeLogged;

        
        public static int KillAllPlants()
        {
            int n = 0;
            try
            {
                var root = _lastRoot;
                if (root == null || !GodotObject.IsInstanceValid(root)) return 0;
                var list = new System.Collections.Generic.List<Node2D>();
                CollectPlants(root, list);
                for (int i = 0; i < list.Count; i++)
                {
                    var p = list[i];
                    if (p == null || !GodotObject.IsInstanceValid(p)) continue;
                    try { p.QueueFree(); n++; } catch { }
                }
                Bootstrap.Log("一键植物死亡: " + n + " 个");
            }
            catch (System.Exception ex) { Bootstrap.Log("一键植物死亡异常: " + ex.Message); }
            return n;
        }

    }
}
