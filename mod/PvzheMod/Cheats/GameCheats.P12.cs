using System;
using System.Reflection;
using Godot;

namespace PvzheMod
{
    public static partial class GameCheats
    {
        

        
        
        
        
        public static void CompleteMode(string mode)
        {
            int done = 0;
            try
            {
                var gsmType = FindType("GameSaveManager");
                if (gsmType == null) { Bootstrap.Log("通关" + mode + ": 找不到 GameSaveManager"); return; }
                var inst = gsmType.GetField("Instance", BindingFlags.Public | BindingFlags.Static)?.GetValue(null);
                if (inst == null) { Bootstrap.Log("通关" + mode + ": GameSaveManager.Instance 为空"); return; }
                var getVal = gsmType.GetMethod("GetLevelValue", new Type[] { typeof(string) });
                var setVal = gsmType.GetMethod("SetLevelValue", new Type[] { typeof(string), typeof(Godot.Collections.Dictionary) });
                if (getVal == null || setVal == null) { Bootstrap.Log("通关" + mode + ": GetLevelValue/SetLevelValue 缺失"); return; }
                
                var getDict = gsmType.GetMethod("GetLevelDictionary", Type.EmptyTypes);
                var dict = getDict != null ? getDict.Invoke(inst, null) : null;
                if (dict is Godot.Collections.Dictionary gd)
                {
                    foreach (var from in gd.Keys)
                    {
                        if (from.VariantType == Variant.Type.Nil) continue;
                        string key = from.ToString();
                        if (!KeyMatchesMode(key, mode)) continue;
                        done += SetLevelFinish(inst, getVal, setVal, key, true, true, true);
                    }
                }
                
                var officialKeys = LoadOfficialLevelKeys();
                foreach (var key in officialKeys)
                {
                    if (string.IsNullOrEmpty(key) || !KeyMatchesMode(key, mode)) continue;
                    done += SetLevelFinish(inst, getVal, setVal, key, true, true, true);
                }
                var save = gsmType.GetMethod("SaveGameConfig", Type.EmptyTypes);
                save?.Invoke(inst, null);
                Bootstrap.Log("通关" + mode + ": " + done + " 关");
            }
            catch (System.Exception ex) { Bootstrap.Log("通关" + mode + " 异常: " + ex.Message); }
        }

        
        
        static bool KeyMatchesMode(string key, string mode)
        {
            try
            {
                switch (mode)
                {
                    case "Adventure": return key.StartsWith("Level") && !key.StartsWith("TryLevel");
                    case "Challenge": return key.StartsWith("Challenge");
                    case "MiniGame": return key.StartsWith("MiniGames") || key.StartsWith("Shooting") || key.StartsWith("Try");
                    case "PuzzleGame": return key.StartsWith("Vase") || key.StartsWith("IZM") && !key.StartsWith("IZM2");
                    case "Survival": return key.StartsWith("Survival");
                    case "IZM2": return key.StartsWith("IZM2");
                }
            }
            catch { }
            return false;
        }

        
        static System.Collections.Generic.List<string> LoadOfficialLevelKeys()
        {
            var keys = new System.Collections.Generic.List<string>();
            try
            {
                var fa = Godot.FileAccess.Open("res://Asset/Config/Level/LevelResource.json", Godot.FileAccess.ModeFlags.Read);
                if (fa == null) { Bootstrap.Log("关卡注册表: 打开 LevelResource.json 失败"); return keys; }
                string jsonText = fa.GetAsText();
                fa.Close();
                var json = new Godot.Json();
                if (json.Parse(jsonText, false) != Godot.Error.Ok) { Bootstrap.Log("关卡注册表: LevelResource.json 解析失败"); return keys; }
                CollectSaveKeys(json.Data, keys);
            }
            catch (System.Exception ex) { Bootstrap.Log("关卡注册表异常: " + ex.Message); }
            return keys;
        }

        
        static int SetLevelFinish(object gsm, System.Reflection.MethodInfo getVal, System.Reflection.MethodInfo setVal, string key, bool mower, bool difficult, bool finish)
        {
            try
            {
                Godot.Collections.Dictionary levelValue = null;
                try { levelValue = getVal.Invoke(gsm, new object[] { key }) as Godot.Collections.Dictionary; } catch { }
                if (levelValue == null) levelValue = new Godot.Collections.Dictionary();
                if (!levelValue.ContainsKey("Key")) levelValue["Key"] = new Godot.Collections.Dictionary();
                if (finish) { try { levelValue["Key"].AsGodotDictionary()["Finish"] = 1; } catch { } }
                if (mower) levelValue["Mower"] = true;
                if (difficult) levelValue["Difficult"] = true;
                if (levelValue.ContainsKey("Star")) levelValue["Star"] = 3;
                levelValue["Reward"] = true;
                try { setVal.Invoke(gsm, new object[] { key, levelValue }); return 1; } catch { }
            }
            catch { }
            return 0;
        }

        
        
        public static void GetShopAllItems()
        {
            try
            {
                ForceUnlockPackets(GetTreeRoot());
                UnlockAllFeatures();
                var gsmType = FindType("GameSaveManager");
                if (gsmType != null)
                {
                    var inst = gsmType.GetField("Instance", BindingFlags.Public | BindingFlags.Static)?.GetValue(null);
                    if (inst != null)
                    {
                        var save = gsmType.GetMethod("SaveGameConfig", Type.EmptyTypes);
                        save?.Invoke(inst, null);
                    }
                }
                Bootstrap.Log("商店全部物品: 全卡包+全功能解锁完成");
            }
            catch (System.Exception ex) { Bootstrap.Log("商店全部物品异常: " + ex.Message); }
        }

        
        public static void ResetAllBrains()
        {
            try
            {
                var tdm = GetTdmInstance();
                if (tdm == null || _tdmType == null) return;
                object control = null;
                try { var cp = _tdmType.GetProperty("CurrentControl", BindingFlags.Public | BindingFlags.Static); if (cp != null) control = cp.GetValue(null); } catch { }
                if (control == null) { Bootstrap.Log("重置脑子: 无当前关卡"); return; }
                var gf = FindMethodExact(control.GetType(), "GetFeature", new Type[] { typeof(Godot.StringName) });
                var brain = gf != null ? gf.Invoke(control, new object[] { new Godot.StringName("Brain") }) : null;
                if (brain == null || !GodotObject.IsInstanceValid(brain as GodotObject)) { Bootstrap.Log("重置脑子: 无 Brain feature"); return; }
                var bl = FindFieldVal(brain, "brainLine");
                if (bl is System.Collections.IList blist)
                {
                    for (int i = 0; i < blist.Count; i++)
                    {
                        if (blist[i] is Godot.Node n && GodotObject.IsInstanceValid(n)) { try { n.QueueFree(); } catch { } }
                    }
                    try { blist.Clear(); } catch { }
                }
                var cm = FindMethodByPrefix(brain.GetType(), "CreateBrain", new Type[] { typeof(int), typeof(int) });
                if (cm == null) return;
                int gridNum = 5;
                try
                {
                    var mfM = _tdmType.GetMethod("GetMapFeature", Type.EmptyTypes);
                    object mapFeat = mfM != null ? mfM.Invoke(null, null) : null;
                    if (mapFeat != null)
                    {
                        var cfg = FindPropOrFieldVal(mapFeat, "config");
                        var gn = FindPropOrFieldVal(cfg, "gridNum");
                        if (gn is Godot.Vector2I gv && gv.Y > 0 && gv.Y <= 20) gridNum = gv.Y;
                    }
                }
                catch { }
                var getLineUse = _tdmType.GetMethod("GetMapLineUse", new Type[] { typeof(int) });
                int done = 0;
                for (int j = 1; j <= gridNum; j++)
                {
                    bool lineUse = false;
                    try { if (getLineUse != null) lineUse = (bool)getLineUse.Invoke(tdm, new object[] { j }); } catch { }
                    if (!lineUse) continue;
                    try { cm.Invoke(brain, new object[] { j, -1 }); done++; } catch { }
                }
                Bootstrap.Log("重置脑子: " + done + " 行");
            }
            catch (System.Exception ex) { Bootstrap.Log("重置脑子异常: " + ex.Message); }
        }

        
        
        public static void ToggleScreenEffect(string name, bool add)
        {
            try
            {
                var tdm = GetTdmInstance();
                if (tdm == null || _tdmType == null) return;
                object control = null;
                
                try { var cp = _tdmType.GetProperty("CurrentControl", BindingFlags.Public | BindingFlags.Static); if (cp != null) control = cp.GetValue(null); } catch { }
                if (control == null) control = FindFieldVal(tdm, "currentControl");
                if (control == null) { Bootstrap.Log("屏幕效果: 无当前关卡"); return; }
                
                var gf = FindMethodExact(control.GetType(), "GetFeature", new Type[] { typeof(Godot.StringName) });
                var se = gf != null ? gf.Invoke(control, new object[] { new Godot.StringName("ScreenEffect") }) : null;
                if (se == null) { Bootstrap.Log("屏幕效果: 无 ScreenEffect feature"); return; }
                var hasM = FindMethodByPrefix(se.GetType(), "HasScreenEffect", new Type[] { typeof(string) });
                var addM = FindMethodByPrefix(se.GetType(), "AddScreenEffect", new Type[] { typeof(string) });
                var delM = FindMethodByPrefix(se.GetType(), "DeleteScreenEffect", new Type[] { typeof(string) });
                if (hasM == null) return;
                bool exists = (bool)hasM.Invoke(se, new object[] { name });
                if (add && !exists && addM != null) { addM.Invoke(se, new object[] { name }); Bootstrap.Log("屏幕效果: 已添加 " + name); }
                else if (!add && exists && delM != null) { delM.Invoke(se, new object[] { name }); Bootstrap.Log("屏幕效果: 已移除 " + name); }
                else Bootstrap.Log("屏幕效果: " + name + (add ? " 已存在" : " 不存在"));
                
                if (!add) DeleteScreenEffectNodes(name);
            }
            catch (System.Exception ex) { Bootstrap.Log("屏幕效果异常: " + ex.Message); }
        }

        
        static void DeleteScreenEffectNodes(string name)
        {
            try
            {
                var root = GetTreeRoot();
                if (root == null) return;
                string prefix = name == "Storm" ? "ScreenEffectStorm" : "ScreenEffectRain";
                WalkDeleteEffect(root, prefix);
            }
            catch { }
        }

        static void WalkDeleteEffect(Node node, string prefix)
        {
            foreach (var child in node.GetChildren(true))
            {
                try
                {
                    if (child.GetType().Name.StartsWith(prefix)) child.QueueFree();
                }
                catch { }
                WalkDeleteEffect(child, prefix);
            }
        }

        
        
        public static void ApplyWavePaused()
        {
            try
            {
                if (!ModSettings.WavePaused) return;
                var cm = FindType("CommandManager");
                if (cm == null) return;
                var inst = cm.GetField("Instance", BindingFlags.Public | BindingFlags.Static)?.GetValue(null);
                if (inst == null) return;
                var f = cm.GetField("debugWavePaused", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (f != null && f.FieldType == typeof(bool) && !(bool)f.GetValue(inst))
                    f.SetValue(inst, true);
            }
            catch { }
        }

    }
}
