using System;
using System.Reflection;
using Godot;

namespace PvzheMod
{
    public static partial class GameCheats
    {
        
        
        
        
        

        
        static object GetRmInstance()
        {
            try
            {
                var t = System.Type.GetType("ResourceManager") ?? LazyFindTypeByName("ResourceManager");
                if (t == null) return null;
                var p = t.GetProperty("Instance", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
                if (p != null) return p.GetValue(null);
                var f = t.GetField("Instance", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
                return f?.GetValue(null);
            }
            catch { return null; }
        }

        static System.Type LazyFindTypeByName(string name)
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
            return null;
        }

        
        
        
        
        
        
        public static bool RegisterCustomPacket(string packetId, object cfg, string characterName)
        {
            try
            {
                if (string.IsNullOrEmpty(packetId) || cfg == null) return false;
                var rm = GetRmInstance();
                if (rm == null) { Bootstrap.Log("自定义植物 注册: ResourceManager 不可用"); return false; }
                bool ok = false;

                
                foreach (var nm in new[] { "TOWERDEFENSE_PACKETS", "_packetConfigCache", "packetConfigs", "_packetConfigs", "PacketConfigs" })
                {
                    var d = RmMember(rm, nm) as System.Collections.IDictionary;
                    if (d == null) continue;
                    d[packetId] = cfg;
                    Bootstrap.Log("自定义植物 注册: packet 配置字典命中 " + nm + "（" + packetId + "）");
                    ok = true;
                    break;
                }
                if (!ok) Bootstrap.Log("自定义植物 注册: packet 配置字典未命中（候选 TOWERDEFENSE_PACKETS 等）");

                
                if (!string.IsNullOrEmpty(characterName))
                {
                    var map = RmMember(rm, "_characterNameByPacket") as System.Collections.IDictionary;
                    if (map != null)
                    {
                        map[packetId] = characterName;
                        Bootstrap.Log("自定义植物 注册: 角色名映射命中 _characterNameByPacket（" + packetId + " → " + characterName + "）");
                        ok = true;
                    }
                    else Bootstrap.Log("自定义植物 注册: 未找到 _characterNameByPacket，游戏仍会拿模板角色名");
                }
                return ok;
            }
            catch (System.Exception ex) { Bootstrap.Log("自定义植物 注册异常: " + ex.Message); return false; }
        }

        
        
        
        
        public static void SelfTestCustomScene(string characterName)
        {
            try
            {
                if (string.IsNullOrEmpty(characterName)) return;
                var rm = GetRmInstance();
                if (rm == null) { Bootstrap.Log("真二创自检: ResourceManager 不可用"); return; }
                var m = rm.GetType().GetMethod("GetCharacterScene", new System.Type[] { typeof(string) });
                if (m == null) { Bootstrap.Log("真二创自检: 找不到 GetCharacterScene(string)"); return; }

                Godot.PackedScene expect;
                bool has = CustomPlantManager.TryGetCustomScene(characterName, out expect);

                object got = null;
                string err = null;
                try { got = m.Invoke(rm, new object[] { characterName }); }
                catch (System.Exception ex)
                {
                    var inner = ex.InnerException ?? ex;
                    err = inner.GetType().Name + ": " + inner.Message;
                }

                var res = got as Godot.Resource;
                Bootstrap.Log("真二创自检: GetCharacterScene(\"" + characterName + "\") → "
                            + (got == null ? "null" : got.GetType().Name)
                            + " | 自建场景=" + (has ? "有" : "无")
                            + " | 同一实例=" + (has && ReferenceEquals(got, expect) ? "是 ★✓" : "否")
                            + " | ResourcePath=" + (res != null && !string.IsNullOrEmpty(res.ResourcePath) ? res.ResourcePath : "(空)")
                            + (err != null ? " | 异常=" + err : ""));
            }
            catch (System.Exception ex) { Bootstrap.Log("真二创自检异常: " + ex.Message); }
        }

        
        public static void EnsureCharacterSceneLoaded(string characterName)
        {
            try
            {
                
                
                
                
                if (!string.IsNullOrEmpty(characterName) && CustomPlantManager.CustomSceneCount > 0)
                {
                    var rmc = GetRmInstance();
                    var dictc = RmMember(rmc, "TOWERDEFENSE_CHARCATERS") as System.Collections.IDictionary;
                    if (dictc != null)
                    {
                        Godot.PackedScene cs;
                        if (CustomPlantManager.TryGetCustomScene(characterName, out cs))
                        {
                            dictc[characterName] = cs;
                            if (CustomPlantManager.MarkSceneInjected(characterName))
                                Bootstrap.Log("自定义植物 真二创: 自建场景已写入游戏字典 \"" + characterName + "\"");
                        }
                        else if (!dictc.Contains(characterName))
                        {
                            
                            CustomPlantManager.ProbeUnknownCharacter(characterName);
                        }
                    }
                }

            }
            catch (System.Exception ex) { Bootstrap.Log("自定义植物 场景写入异常: " + ex.Message); }
        }
        static bool _pwKick, _pwDone;
        static System.Collections.Generic.List<string> _pwPaths;
        static int _pwReqCursor, _pwLoaded, _pwFailed;
        static readonly System.Collections.Generic.List<Resource> _pwKeepAlive = new System.Collections.Generic.List<Resource>(1400);
        static ulong _pwT0;
        const int PwReqPerFrame = 32;      
        
        
        

        public static void TickPrewarmGameplayResources()
        {
            try
            {
                if (!_pwKick) { _pwKick = true; PwKickoff(); }
                if (_pwDone || _pwPaths == null || _pwPaths.Count == 0) return;
                PwPump();
            }
            catch (System.Exception ex)
            {
                _pwDone = true;
                Bootstrap.Log("[预加载] 异常，已停止（不影响功能）: " + ex.GetType().Name + ": " + ex.Message);
            }
        }

        static void PwKickoff()
        {
            _pwT0 = Time.GetTicksMsec();
            _pwPaths = new System.Collections.Generic.List<string>(1400);
            try
            {
                var fa = FileAccess.Open("res://Asset/Config/Character/FullGameplayResources.json", FileAccess.ModeFlags.Read);
                if (fa == null) { Bootstrap.Log("[预加载] 打不开 manifest，跳过"); _pwDone = true; return; }
                string txt = fa.GetAsText();
                fa.Close();
                var json = new Json();
                if (json.Parse(txt) != Error.Ok) { Bootstrap.Log("[预加载] manifest 解析失败，跳过"); _pwDone = true; return; }
                var d = json.Data.AsGodotDictionary();
                
                
                
                
                
                
                var keys = new string[] { "characterSceneRoots" };
                foreach (var key in keys)
                {
                    if (!d.ContainsKey(key)) continue;
                    try
                    {
                        foreach (var v in d[key].AsGodotArray())
                        {
                            string s = v.AsString();
                            if (!string.IsNullOrEmpty(s)) _pwPaths.Add(s);
                        }
                    }
                    catch { }
                }
            }
            catch (System.Exception ex)
            {
                Bootstrap.Log("[预加载] 读取异常，跳过: " + ex.Message);
                _pwDone = true;
                return;
            }
            if (_pwPaths.Count == 0) { _pwDone = true; return; }
            Bootstrap.Log("[预加载] 开始，待处理 root=" + _pwPaths.Count);
        }

        static void PwPump()
        {
            
            int reqEnd = _pwReqCursor + PwReqPerFrame;
            if (reqEnd > _pwPaths.Count) reqEnd = _pwPaths.Count;
            for (; _pwReqCursor < reqEnd; _pwReqCursor++)
            {
                try { ResourceLoader.LoadThreadedRequest(_pwPaths[_pwReqCursor], "", false); } catch { }
            }
            if (_pwReqCursor < _pwPaths.Count) return;   

            
            int pending = 0;
            for (int i = _pwPaths.Count - 1; i >= 0; i--)
            {
                ResourceLoader.ThreadLoadStatus st;
                try { st = ResourceLoader.LoadThreadedGetStatus(_pwPaths[i]); }
                catch { _pwPaths.RemoveAt(i); continue; }
                if (st == ResourceLoader.ThreadLoadStatus.InProgress) { pending++; continue; }
                if (st == ResourceLoader.ThreadLoadStatus.Loaded)
                {
                    
                    
                    try
                    {
                        var res = ResourceLoader.LoadThreadedGet(_pwPaths[i]);
                        if (res != null) { _pwKeepAlive.Add(res); _pwLoaded++; }
                    }
                    catch { }
                }
                else _pwFailed++;
                _pwPaths.RemoveAt(i);      
            }
            if (pending == 0)
            {
                _pwDone = true;
                Bootstrap.Log("[预加载] 完成 成功=" + _pwLoaded + " 失败=" + _pwFailed +
                    " 耗时=" + (Time.GetTicksMsec() - _pwT0) + "ms");
            }
        }

        
        
        
        
        
        
        
        static bool _loadingTrDone;
        public static void RegisterLoadingTranslations()
        {
            if (_loadingTrDone) return;
            _loadingTrDone = true;
            try
            {
                var t = new Translation();
                t.Locale = "zh_CN";
                void M(string k, string v) { try { t.AddMessage(k, v); } catch { } }
                
                M("LOAD_STARTUP", "正在启动");
                M("LOAD_MAP", "正在加载地图");
                M("LOAD_BGM", "正在索引背景音乐");
                M("LOAD_PROJECTILE", "正在加载子弹配置");
                M("LOAD_ARMOR", "正在加载护甲配置");
                M("LOAD_AUDIO", "正在加载音频");
                M("LOAD_CHARACTER_INDEX", "正在建立角色索引");
                M("LOAD_TALK", "正在加载对话");
                M("LOAD_TUTORIAL", "正在加载教程");
                M("LOAD_PACKETBANK", "正在加载卡包");
                M("LOAD_COLLECTABLE", "正在加载图鉴");
                M("LOAD_SHOVEL", "正在加载铲子");
                M("LOAD_MOWER", "正在加载小推车");
                M("LOAD_SHOP", "正在加载商店");
                M("LOAD_LEVEL", "正在加载关卡");
                
                M("LOAD_CHARACTER_SCENE_ROOTS", "正在加载角色资源");
                M("LOADING_FAILED", "加载失败");
                TranslationServer.AddTranslation(t);
                Bootstrap.Log("[加载文案] 已注册缺失的步骤翻译（含 LOAD_CHARACTER_SCENE_ROOTS）");
                
                
                
                
                
                try
                {
                    var tree = Engine.GetMainLoop() as SceneTree;
                    var cs = tree != null ? tree.CurrentScene : null;
                    if (cs != null && GodotObject.IsInstanceValid(cs))
                    {
                        var mi = cs.GetType().GetMethod("UpdateLoadingStepText",
                            System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                        if (mi != null)
                        {
                            var ps = mi.GetParameters();
                            object[] argv = new object[ps.Length];
                            for (int i = 0; i < ps.Length; i++)
                                argv[i] = (ps[i].ParameterType == typeof(int)) ? (object)0 : (ps[i].ParameterType == typeof(string) ? (object)"LOAD_STARTUP" : null);
                            mi.Invoke(cs, argv);
                        }
                    }
                }
                catch { }
            }
            catch (System.Exception ex) { Bootstrap.Log("[加载文案] 注册失败（不影响功能）: " + ex.Message); }
        }

    }
}
