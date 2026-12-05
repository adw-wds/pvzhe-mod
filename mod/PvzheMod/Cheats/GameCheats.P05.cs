using System;
using System.Reflection;
using Godot;

namespace PvzheMod
{
    public static partial class GameCheats
    {
        
        
        
        
        
        
        
        
        
        
        
        
        
        static bool _prewarmDisabled;          
        static ulong _prewarmLastMs;
        
        
        
        
        
        
        
        public static void PrewarmResourceRoots(System.Collections.Generic.IReadOnlyList<string> paths)
        {
            return;
        }

        
        static bool IsSceneLoadingFast(Node root)
        {
            try
            {
                var tree = root.GetTree();
                var cs = tree != null ? tree.CurrentScene : null;
                if (cs != null && GodotObject.IsInstanceValid(cs))
                {
                    var n = cs.GetType().Name;
                    if (n.IndexOf("Loading", StringComparison.OrdinalIgnoreCase) >= 0) return true;
                    if (n.IndexOf("Menu", StringComparison.OrdinalIgnoreCase) >= 0) return false;
                    if (n.IndexOf("TowerDefense", StringComparison.OrdinalIgnoreCase) >= 0) return false;
                }
            }
            catch { }
            return false;
        }

        static int _projCacheTimer;
        static int _noZombieTimer;
        
        static void RemoveAllZombies(Node root)
        {
            try
            {
                for (int i = 0; i < _cacheZombies.Count; i++)
                {
                    var n2 = _cacheZombies[i];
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
                int n = 0;
                for (int i = 0; i < _cacheZombies.Count; i++)
                {
                    var n2 = _cacheZombies[i];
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
            
            
            
            int interval = _bfLoopLast > 20000 ? 30
                         : _bfLoopLast > 8000  ? 12
                         : _bfLoopLast > 3000  ? 6 : 2;
            if (++_bfRunTimer % interval != 0) return;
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
                _bfLoopLast = loop;    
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
                var af = BfField(bt, "active");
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
                
                
                string perType = null;
                if (ModSettings.PerEntityBullet.Length > 0 || ModSettings.PerPacketBullet.Length > 0)
                {
                    try
                    {
                        var pfc = BfField(bt, "fireCharacter");
                        var owner = pfc != null ? pfc.GetValue(boxed) as Godot.GodotObject : null;
                        if (owner != null && GodotObject.IsInstanceValid(owner))
                        {
                            if (ModSettings.PerEntityBullet.Length > 0)
                                perType = ModSettings.GetPerEntityBullet((long)owner.GetInstanceId());
                            if (perType == null && ModSettings.PerPacketBullet.Length > 0)
                                perType = ResolvePacketBulletFor(owner);
                        }
                    }
                    catch { }
                }
                bool needCfg = perType != null || ModSettings.BulletRandom || !string.IsNullOrEmpty(ModSettings.BulletType);
                var cf = needCfg ? BfField(bt, "config") : null;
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
                        
                        
                        object newCfg;
                        if (perType != null && perType != "*")
                            newCfg = GetProjectileConfigByName(perType);   
                        else if (perType == "*")
                            newCfg = RandomAnyProjectileConfig(curCfg);    
                        else
                            newCfg = RandomProjectileConfig(curCfg);
                        if (newCfg == null) newCfg = curCfg;
                        if (!ReferenceEquals(newCfg, curCfg))
                        {
                            
                            object ch = null;
                            try
                            {
                                var fc = BfField(bt, "fireCharacter");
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
                
                
                var t = cfg.GetType();
                var v = BfMemberGet(BfMember(t, "name"), cfg);
                if (v is string s && !string.IsNullOrEmpty(s)) return s;
                v = BfMemberGet(BfMember(t, "saveKey"), cfg);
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
                
                var tof = BfField(bt, "trackOpen");
                if (tof != null && tof.FieldType == typeof(bool))
                {
                    bool cur = (bool)tof.GetValue(boxed);
                    bool target = ModSettings.BulletFollowMouse ? false : (ModSettings.BulletTrack ? true : cur);
                    if (cur != target) { tof.SetValue(boxed, target); changed = true; }
                }
                
                var tif = BfField(bt, "trackSearchInterval");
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
                var cf = boxed.GetType().GetField("config", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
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

        
        
        
        
        
        
        
        
        
        static readonly System.Collections.Generic.Dictionary<Type, System.Collections.Generic.Dictionary<string, System.Reflection.FieldInfo>> _bfFieldCache
            = new System.Collections.Generic.Dictionary<Type, System.Collections.Generic.Dictionary<string, System.Reflection.FieldInfo>>();
        static readonly System.Collections.Generic.Dictionary<Type, System.Collections.Generic.Dictionary<string, System.Reflection.MemberInfo>> _bfMemberCache
            = new System.Collections.Generic.Dictionary<Type, System.Collections.Generic.Dictionary<string, System.Reflection.MemberInfo>>();
        static int _bfLoopLast;            

        const System.Reflection.BindingFlags BF_ALL =
            System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;

        
        static System.Reflection.FieldInfo BfField(Type t, string name)
        {
            if (t == null) return null;
            System.Collections.Generic.Dictionary<string, System.Reflection.FieldInfo> m;
            if (!_bfFieldCache.TryGetValue(t, out m))
            {
                m = new System.Collections.Generic.Dictionary<string, System.Reflection.FieldInfo>(System.StringComparer.Ordinal);
                _bfFieldCache[t] = m;
            }
            System.Reflection.FieldInfo fi;
            if (m.TryGetValue(name, out fi)) return fi;      
            try
            {
                for (var ct = t; ct != null && fi == null; ct = ct.BaseType) fi = ct.GetField(name, BF_ALL);
            }
            catch { }
            m[name] = fi;      
            return fi;
        }

        
        static System.Reflection.MemberInfo BfMember(Type t, string name)
        {
            if (t == null) return null;
            System.Collections.Generic.Dictionary<string, System.Reflection.MemberInfo> m;
            if (!_bfMemberCache.TryGetValue(t, out m))
            {
                m = new System.Collections.Generic.Dictionary<string, System.Reflection.MemberInfo>(System.StringComparer.Ordinal);
                _bfMemberCache[t] = m;
            }
            System.Reflection.MemberInfo mi;
            if (m.TryGetValue(name, out mi)) return mi;      
            try
            {
                for (var ct = t; ct != null && mi == null; ct = ct.BaseType)
                {
                    var p = ct.GetProperty(name, BF_ALL);
                    if (p != null && p.GetIndexParameters().Length == 0) { mi = p; break; }
                    var f = ct.GetField(name, BF_ALL);
                    if (f != null) { mi = f; break; }
                }
            }
            catch { }
            m[name] = mi;
            return mi;
        }

        static object BfMemberGet(System.Reflection.MemberInfo mi, object obj)
        {
            if (mi == null || obj == null) return null;
            try
            {
                var p = mi as System.Reflection.PropertyInfo;
                if (p != null) return p.GetValue(obj);
                var f = mi as System.Reflection.FieldInfo;
                if (f != null) return f.GetValue(obj);
            }
            catch { }
            return null;
        }

        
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
                var root = GetTreeRoot();
                if (root != null) _almanacOpenCached = FindAlmanacVisible(root);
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

        
        
        
        public static bool ShouldTrackBullets(bool original)
        {
            if (ModSettings.BulletFollowMouse) return false;   
            if (ModSettings.BulletTrack) return true;          
            return original;                                    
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


        
        static object GetCharConfig(object cfg)
        {
            if (cfg == null) return null;
            
            
            var v = FindPropOrFieldVal(cfg, "characterConfig");
            if (v == null) v = FindPropOrFieldVal(cfg, "_characterConfig");
            return v;
        }

        
        
        
        
        public static int TrackIntervalOverride(int original, bool finalTrackOpen, bool originalTrackOpen)
        {
            if (finalTrackOpen != originalTrackOpen) return 1;
            return original;
        }

        
        
        public static float RandomizeSpeed(float speed)
        {
            if (!ModSettings.BulletRandom) return speed;
            return speed * (float)(0.7 + _bulletRand.NextDouble() * 0.6);
        }

        static string[] _projKeys;
        static bool _rpcLogged;
        static bool _rpcCalled;

        
        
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
                        _projKeys = _defaultProjKeys;   
                }
                return _projKeys ?? _defaultProjKeys;
            }
            catch { return _defaultProjKeys; }
        }

        
        public static void RegisterProjectileKey(string name)
        {
            try
            {
                if (string.IsNullOrEmpty(name)) return;
                if (_projKeys == null || _projKeys.Length == 0) { CacheProjectileKeys(); }
                if (_projKeys == null || _projKeys.Length == 0) { _projKeys = new string[] { name }; return; }
                foreach (var k in _projKeys)
                    if (string.Equals(k, name, StringComparison.OrdinalIgnoreCase)) return;   
                var nk = new string[_projKeys.Length + 1];
                Array.Copy(_projKeys, nk, _projKeys.Length);
                nk[_projKeys.Length] = name;
                _projKeys = nk;
            }
            catch { }
        }

        
        public static void UnregisterProjectileKey(string name)
        {
            try
            {
                if (_projKeys == null || _projKeys.Length == 0 || string.IsNullOrEmpty(name)) return;
                int idx = -1;
                for (int i = 0; i < _projKeys.Length; i++)
                    if (string.Equals(_projKeys[i], name, StringComparison.OrdinalIgnoreCase)) { idx = i; break; }
                if (idx < 0) return;
                var nk = new string[_projKeys.Length - 1];
                for (int i = 0, j = 0; i < _projKeys.Length; i++)
                    if (i != idx) nk[j++] = _projKeys[i];
                _projKeys = nk;
            }
            catch { }
        }

        static readonly string _bulletCachePath = "user://mod_bullets.txt";   
        
        static readonly string[] _defaultProjKeys = new string[]
        {
            "PeaDefault", "PeaTrack", "FirePea", "FirePeaTrack", "FireZombiePea", "SnowPea", "SnowPeaTrack", "SnowPeaCatapult", "SnowPeaFull", "SnowPeaFullBody",
            "GoldPea", "IceFirePea", "IceFirePeaTrack", "WhiteFirePea", "MegaFirePea", "MegaFirePeaTrack", "PeaVase", "PeaArmorDefault", "SnowPeaArmor", "FirePeaArmor",
            "IceFirePeaArmor", "MegaFirePeaArmor", "FirePeaSDefault", "FirePeaUDefault", "ZombiePeaDefault", "SpikeDefault", "SpikeFull", "SpikeTrack", "SpikeTrackMini", "SpikeCatapult",
            "IceSpike", "PuffDefault", "PuffBig", "IcePuff", "HypnoPuff", "ButterDefault", "ButterCatapult", "ButterTrack", "KernalDefault", "KernalCatapult",
            "KernalLine", "KernalTrack", "MelonDefault", "MelonLine", "WinterMelonDefault", "WinterMelonLine", "WinterMelonTrack", "WinterMelonCustomTrack", "WinterMelonXDefault", "NutDefault",
            "GloomDefault", "IceSwordFull", "IceSpearDefault", "SpikeMelonDefault", "FireNoteTrack", "IceFireNoteTrack", "MegaFireNote", "CyberDefault", "FireCyber", "IceFireCyber",
            "MegaFireCyber", "PowDefault", "FirePow", "IceFirePow", "MegaFirePow", "IceBallTrack", "IceBallCatapult", "CabbageLine", "CabbageTrack", "CabbageCatapult",
            "SunshroomDefault", "SunshroomCustom0", "SunshroomBig", "SunshroomBigCustom0", "MagnetDefault", "MagnetDisable", "StarDefault", "StarMedium", "FireStar", "FireStarMedium",
            "SnowStar", "PotatoStar", "BigStarDefault", "BigFireStar", "FireStarF", "StarFull", "ShootingStartsBigStarFull", "StarBigCatGatlingPea", "FireStarBigCatGatlingPea", "SunDefault",
            "SunTrack", "SunTrackExplode", "AxeDefault", "CabbageCobDefault", "CabbageCobButter", "GarlicDefault", "GarlicP", "CatapultDefault", "PotatoCobCannonCob", "PumpkinCannonCob",
            "DoomCobCannonCob", "PeaCobCannonCob", "CupidDefault", "CaskButterDefault", "CaskDefault", "MeteorStar", "MeteorStarS", "JalaCabbageDefault", "JalaDefault", "CoinSilver",
            "CoinGold", "CoinDiamond", "CoinSilverTrack", "CoinGoldTrack", "CoinDiamondTrack", "CoinSilverTrackPlantMarigoldG", "CoinGoldTrackPlantMarigoldG", "CoinDiamondTrackPlantMarigoldG", "CactusKnifeFull", "IcePieceFullBody",
            "CoinTQTrackPlantMarigoldG", "CoinYB1TrackPlantMarigoldG", "CoinYB2TrackPlantMarigoldG", "SnowBulletDefault", "SnowBulletPower", "SmallPotatoDefault", "CobCannonCob", "IceCobCannonCob", "CaskPeaDefault", "PeaBombDefault", "FirePeaBomb",
            "PowShroomDefault", "ChestDefault", "SpikeZTrack", "StarCaltrop", "BossDaveJackMissile", "GoldPeaDefault"
        };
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

        
        static readonly System.Collections.Generic.Dictionary<string, string> _bulletZh = new(System.StringComparer.OrdinalIgnoreCase)
        {
            { "Pea", "豌豆" }, { "Cob", "玉米" }, { "Melon", "西瓜" }, { "WinterMelon", "冰瓜" },
            { "Snow", "寒冰" }, { "Ice", "寒冰" }, { "Fire", "火焰" }, { "Star", "星星" },
            { "Butter", "黄油" }, { "Ball", "弹球" }, { "Spore", "孢子" }, { "Garlic", "大蒜" },
            { "Basketball", "篮球" }, { "Gold", "金" }, { "Zombie", "僵尸" }, { "Plant", "植物" },
            { "Track", "追踪" }, { "Big", "大" }, { "Small", "小" }, { "Fast", "快速" },
            { "Slow", "减速" }, { "Basic", "普通" }, { "Default", "默认" }, { "Normal", "普通" },
            { "Giant", "巨人" }, { "Coin", "金币" }, { "Diamond", "钻石" }, { "Marigold", "金盏花" },
            { "Cannon", "炮" }, { "Medium", "中" }, { "Large", "大" }, { "Sun", "阳光" },
            { "Potato", "土豆" }, { "Mine", "地雷" }, { "Cherry", "樱桃" }, { "Bomb", "炸弹" },
            { "Nut", "坚果" }, { "Wall", "墙" }, { "Kelp", "海草" }, { "Puff", "烟雾" },
            { "Shroom", "蘑菇" }, { "Mushroom", "蘑菇" }, { "Fume", "烟雾" }, { "Cactus", "仙人掌" },
            { "Petal", "花瓣" }, { "Seed", "种子" }, { "Fruit", "果实" }, { "Acid", "酸液" },
            { "Venom", "毒液" }, { "Plasma", "等离子" }, { "Laser", "激光" }, { "Lightning", "闪电" },
            { "Thunder", "雷电" }, { "Wind", "风" }, { "Leaf", "叶子" }, { "Bone", "骨头" },
            { "Note", "音符" }, { "Hammer", "锤子" }, { "Queen", "女王" }, { "Wave", "波" },
            { "Split", "分裂" }, { "Triple", "三连" }, { "Double", "双发" }, { "Twin", "双" },
            { "Chain", "连锁" }, { "Pierce", "穿透" }, { "Homing", "追踪" }, { "Fly", "飞行" },
            { "Magnet", "磁铁" }, { "Shadow", "影" }, { "Blood", "血" }, { "Dark", "暗" },
            { "Light", "光" }, { "Holy", "圣光" }, { "Tangle", "缠绕" }, { "Grape", "葡萄" },
            { "Apple", "苹果" }, { "Egg", "蛋" }, { "Pine", "松果" }, { "Chili", "辣椒" },
            { "Doughnut", "甜甜圈" }, { "Corn", "玉米" }, { "Squash", "南瓜" }, { "Pumpkin", "南瓜" },
            { "Repeater", "连发" }, { "SnowPea", "寒冰豌豆" }, { "FirePea", "火豌豆" }, { "Gatling", "机枪" },
            { "TwinSunflower", "双子向日葵" }, { "Sunflower", "向日葵" }, { "CherryBomb", "樱桃炸弹" },
            { "Doom", "毁灭" }, { "FumeShroom", "烟雾蘑菇" },   
            { "CobCannonCob", "玉米炮炮弹" }, { "IceCobCannonCob", "寒冰玉米炮弹" },
        };
        public static string TranslateBulletName(string key)
        {
            if (string.IsNullOrEmpty(key)) return key;
            
            if (_bulletZh.TryGetValue(key, out var exact)) return exact;
            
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
            if (_bulletZh.TryGetValue(p, out var zh)) sb.Append(zh);
            else sb.Append(p);
            word.Clear();
        }

        
        public static bool ShouldNoCostRise() { return ModSettings.NoCostRise; }

        
        public static bool ShouldZeroCost() { return ModSettings.ZeroCost; }

        
        
        public static bool ShouldForceChoose() { return ModSettings.CanChooseAll; }

        
        public static bool ShouldBossNoBow() { return ModSettings.BossNoBow; }

        
        public static bool ShouldNoThrowImp() { return ModSettings.NoThrowImp; }

        
        public static bool ShouldInstantGrow() { return ModSettings.InstantGrow; }
        static int _rpcHit;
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
                
                if (keys == null || keys.Length == 0) keys = _defaultProjKeys;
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
        
        static bool _pktBulletMissLogged;
        static string ResolvePacketBulletFor(Godot.GodotObject owner)
        {
            try
            {
                string sk = ReadPacketSaveKeyOf(owner as Godot.Node);
                if (sk != null)
                {
                    var r = ModSettings.GetPerPacketBullet(sk);
                    if (r != null) return r;
                }
                string cls = owner.GetType().Name;
                if (cls.StartsWith("TowerDefense", StringComparison.Ordinal)) cls = cls.Substring("TowerDefense".Length);
                var r2 = ModSettings.GetPerPacketBullet(cls);
                if (r2 != null) return r2;
                if (!_pktBulletMissLogged)
                {
                    _pktBulletMissLogged = true;
                    Bootstrap.Log("种类子弹: 未匹配 类名=" + cls + " saveKey=" + (sk ?? "null"));
                }
            }
            catch { }
            return null;
        }

        
        static string ReadPacketSaveKeyOf(Godot.Node n)
        {
            try
            {
                if (n == null) return null;
                var t = n.GetType();
                while (t != null)
                {
                    foreach (var f in t.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance))
                    {
                        if (f.FieldType.Name.IndexOf("PacketConfig", StringComparison.Ordinal) < 0) continue;
                        object cfg = null;
                        try { cfg = f.GetValue(n); } catch { }
                        if (cfg == null) continue;
                        var ct = cfg.GetType();
                        var sk = ct.GetField("saveKey", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                        if (sk != null)
                        {
                            var v = sk.GetValue(cfg);
                            if (v != null) return v.ToString();
                        }
                        var sp = ct.GetProperty("saveKey", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                        if (sp != null)
                        {
                            var v = sp.GetValue(cfg, null);
                            if (v != null) return v.ToString();
                        }
                    }
                    t = t.BaseType;
                }
            }
            catch { }
            return null;
        }

        
        static object GetProjectileConfigByName(string name)
        {
            try
            {
                if (string.IsNullOrEmpty(name)) return null;
                if (_rpcGetCfg == null)
                {
                    var tdmType = FindType("TowerDefenseManager");
                    _rpcGetCfg = tdmType != null ? tdmType.GetMethod("GetProjectileConfig", new Type[] { typeof(string) }) : null;
                }
                string n = name == "IceCobCannonCob" ? "CobCannonCob" : name;
                object c = GetProjCfgCached(n);
                if (c == null) c = LoadProjectileByPath(n);
                return c;
            }
            catch { return null; }
        }

        
        public static object RandomAnyProjectileConfig(object currentConfig)
        {
            try
            {
                if (_projKeys == null || _projKeys.Length == 0)
                {
                    CacheProjectileKeys();
                    if (_projKeys == null || _projKeys.Length == 0) return currentConfig;
                }
                var c = GetProjectileConfigByName(PickRandomProjectileName());
                return c ?? currentConfig;
            }
            catch { return currentConfig; }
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

    }
}
