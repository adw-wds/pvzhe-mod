using System;
using System.Reflection;
using Godot;

namespace PvzheMod
{
    public static partial class GameCheats
    {
        
        
        
        
        
        
        
        
        
        
        
        
        
        
        
        
        
        
        
        static bool _lazyCharOn;
        static readonly System.Collections.Generic.HashSet<string> _lazyPending =
            new System.Collections.Generic.HashSet<string>(System.StringComparer.OrdinalIgnoreCase);
        static readonly System.Collections.Generic.Dictionary<string, string> _lazyNameToPath =
            new System.Collections.Generic.Dictionary<string, string>(System.StringComparer.OrdinalIgnoreCase);

        
        static object GetRmInstance()
        {
            try
            {
                var t = System.Type.GetType("ResourceManager") ?? FindTypeByName("ResourceManager");
                if (t == null) return null;
                var p = t.GetProperty("Instance", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
                if (p != null) return p.GetValue(null);
                var f = t.GetField("Instance", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
                return f?.GetValue(null);
            }
            catch { return null; }
        }

        static System.Type FindTypeByName(string name)
        {
            try
            {
                foreach (var asm in System.AppDomain.CurrentDomain.GetAssemblies())
                {
                    try
                    {
                        var t = asm.GetType(name, false);
                        if (t != null) return t;
                    }
                    catch { }
                }
            }
            catch { }
            return null;
        }

        
        static object RmMember(object rm, string name)
        {
            try
            {
                if (rm == null) return null;
                var t = rm.GetType();
                var p = t.GetProperty(name, System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static);
                if (p != null) return p.GetValue(rm);
                var f = t.GetField(name, System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static);
                return f?.GetValue(rm);
            }
            catch { return null; }
        }

        
        
        
        public static System.Collections.Generic.Dictionary<string, Resource> TryLazyCharacterSceneRoots(
            System.Collections.Generic.IReadOnlyList<string> paths, string category)
        {
            try
            {
                
                
                
                
                
                
                
                
                return null;

                if (category != "CharacterScene") return null;
                if (paths == null || paths.Count == 0) return null;

                
                
                
                
                
                
                if (!_lazyCharOn)
                {
                    _lazyCharOn = true;
                    try
                    {
                        var fa = FileAccess.Open("res://Asset/Config/Character/CharacterResource.json", FileAccess.ModeFlags.Read);
                        if (fa != null)
                        {
                            string txt = fa.GetAsText();
                            fa.Close();
                            var json = new Json();
                            if (json.Parse(txt) == Error.Ok)
                            {
                                foreach (var kv in json.Data.AsGodotDictionary())
                                {
                                    string name = kv.Key.AsString();
                                    if (string.IsNullOrEmpty(name)) continue;
                                    var body = kv.Value.AsGodotDictionary();
                                    if (body == null || !body.ContainsKey("Scene")) continue;
                                    string uid = body["Scene"].AsString();
                                    if (string.IsNullOrEmpty(uid)) continue;
                                    string path = uid;
                                    if (uid.StartsWith("uid://"))
                                    {
                                        try { path = ResourceUid.UidToPath(uid); } catch { }
                                    }
                                    if (string.IsNullOrEmpty(path)) continue;
                                    _lazyNameToPath[name] = path;
                                    _lazyPending.Add(name);
                                }
                            }
                        }
                    }
                    catch (System.Exception ex) { Bootstrap.Log("[角色懒加载] 读注册表异常: " + ex.Message); }
                    if (_lazyNameToPath.Count == 0)
                    {
                        _lazyCharOn = false;      
                        Bootstrap.Log("[角色懒加载] 取不到角色注册表，已放弃（走原本全量加载）");
                        return null;
                    }
                    Bootstrap.Log("[角色懒加载] 已启用，跳过启动加载的角色数=" + _lazyNameToPath.Count);
                }

                
                var d = new System.Collections.Generic.Dictionary<string, Resource>(System.StringComparer.OrdinalIgnoreCase);
                for (int i = 0; i < paths.Count; i++)
                {
                    string p = paths[i];
                    if (string.IsNullOrEmpty(p)) continue;
                    d[p] = new PackedScene();
                }
                return d;
            }
            catch (System.Exception ex)
            {
                _lazyCharOn = false;
                Bootstrap.Log("[角色懒加载] 构造占位失败，回退全量加载: " + ex.Message);
                return null;
            }
        }

        
        public static void EnsureCharacterSceneLoaded(string characterName)
        {
            try
            {
                if (!_lazyCharOn || string.IsNullOrEmpty(characterName)) return;
                if (!_lazyPending.Contains(characterName)) return;
                string path;
                if (!_lazyNameToPath.TryGetValue(characterName, out path) || string.IsNullOrEmpty(path)) return;

                var res = GD.Load(path) as PackedScene;
                if (res == null) { Bootstrap.Log("[角色懒加载] 加载失败: " + characterName + " @ " + path); return; }

                var rm = GetRmInstance();
                var dict = RmMember(rm, "TOWERDEFENSE_CHARCATERS") as System.Collections.IDictionary;
                if (dict == null) return;
                dict[characterName] = res;
                _lazyPending.Remove(characterName);
            }
            catch (System.Exception ex) { Bootstrap.Log("[角色懒加载] 异常（该角色回退为空场景）: " + ex.Message); }
        }

    }
}
