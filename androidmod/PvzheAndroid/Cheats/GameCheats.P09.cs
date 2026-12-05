using System;
using System.Reflection;
using Godot;

namespace PvzheMod
{
    public static partial class GameCheats
    {
        
        static readonly System.Collections.Generic.Dictionary<string, double> _spawnOrigNums = new System.Collections.Generic.Dictionary<string, double>();
        static int _spawnMultLastWave = -1;
        static object _spawnMultCfg;
        static bool _spawnMultLogged;

        
        
        static object FindWaveFeatureInstance(object control)
        {
            try
            {
                var t = control.GetType();
                while (t != null)
                {
                    foreach (var f in t.GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance))
                    {
                        var ft = f.FieldType;
                        if (!ft.IsGenericType) continue;
                        if (ft.GetGenericTypeDefinition() != typeof(System.Collections.Generic.Dictionary<,>)) continue;
                        var ga = ft.GetGenericArguments();
                        if (ga.Length != 2 || ga[1].Name != "TowerDefenseBattleFeature") continue;
                        var dict = f.GetValue(control);
                        if (dict == null) continue;
                        var valuesProp = ft.GetProperty("Values");
                        if (valuesProp == null) continue;
                        var vals = valuesProp.GetValue(dict) as System.Collections.IEnumerable;
                        if (vals == null) continue;
                        foreach (var v in vals)
                        {
                            if (v != null && v.GetType().Name == "TowerDefenseBattleFeatureWave") return v;
                        }
                    }
                    t = t.BaseType;
                }
            }
            catch { }
            return null;
        }

        
        
        public static void ApplySpawnMultiplier()
        {
            try
            {
                int mult = ModSettings.SpawnMultiplier;
                if (mult <= 1) return;
                var tdm = GetTdmInstance();
                if (tdm == null || _tdmType == null) return;
                object control = FindFieldVal(tdm, "currentControl");   
                if (control == null) control = FindPropOrFieldVal(tdm, "currentControl");
                if (control == null) return;
                object wave = null;
                
                try
                {
                    var gf = FindMethodExact(control.GetType(), "GetFeature", new Type[] { typeof(Godot.StringName) });
                    if (gf != null) wave = gf.Invoke(control, new object[] { new Godot.StringName("Wave") });
                }
                catch { }
                
                if (wave == null) wave = FindWaveFeatureInstance(control);
                if (wave == null)
                {
                    if (!_spawnMultLogged) { _spawnMultLogged = true; Bootstrap.Log("刷怪倍数: 未找到 Wave feature"); }
                    return;
                }
                var cfg = FindPropOrFieldVal(wave, "config");
                if (cfg == null) return;
                if (!ReferenceEquals(_spawnMultCfg, cfg)) { _spawnMultCfg = cfg; _spawnMultLastWave = -1; _spawnOrigNums.Clear(); }
                int curWave = 0;
                var cw = FindFieldVal(wave, "currentWave");
                if (cw is int cwi) curWave = cwi;
                else if (cw is double cwd) curWave = (int)cwd;
                if (curWave == _spawnMultLastWave) return;
                _spawnMultLastWave = curWave;
                var waveArr = FindPropOrFieldVal(cfg, "wave");   
                if (!(waveArr is System.Collections.IEnumerable waveEnum)) return;
                int waveIdx = 0;
                foreach (var waveObj in waveEnum)
                {
                    if (waveObj == null) { waveIdx++; continue; }
                    if (waveIdx != curWave && waveIdx != curWave + 1) { waveIdx++; continue; }
                    
                    var spawnList = FindFieldVal(waveObj, "spawn");
                    if (spawnList == null) spawnList = FindFieldVal(waveObj, "Spawn");
                    if (spawnList == null) spawnList = FindPropOrFieldVal(waveObj, "spawn");
                    if (!(spawnList is System.Collections.IEnumerable spawnEnum)) { waveIdx++; continue; }
                    int spIdx = 0;
                    foreach (var spawnObj in spawnEnum)
                    {
                        if (spawnObj == null) { spIdx++; continue; }
                        try
                        {
                            string key = waveIdx + "_" + spIdx;
                            
                            var numF = spawnObj.GetType().GetField("num", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                            if (numF == null) numF = spawnObj.GetType().GetField("Num", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                            double curVal = -1;
                            if (numF != null)
                            {
                                var v = numF.GetValue(spawnObj);
                                if (v is int iv) curVal = iv;
                                else if (v is double dv) curVal = dv;
                            }
                            if (curVal < 0)
                            {
                                var numP = spawnObj.GetType().GetProperty("num", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                                if (numP == null) numP = spawnObj.GetType().GetProperty("Num", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                                if (numP != null && numP.PropertyType == typeof(int)) curVal = (int)numP.GetValue(spawnObj);
                                else if (numP != null && numP.PropertyType == typeof(double)) curVal = (double)numP.GetValue(spawnObj);
                            }
                            if (curVal < 0) { spIdx++; continue; }
                            double orig;
                            if (!_spawnOrigNums.TryGetValue(key, out orig)) { orig = curVal; _spawnOrigNums[key] = orig; }
                            double target = Math.Round(orig * mult, 1);
                            if (Math.Abs(curVal - target) > 0.001)
                            {
                                if (numF != null && numF.FieldType == typeof(int)) numF.SetValue(spawnObj, (int)target);
                                else if (numF != null) numF.SetValue(spawnObj, target);
                                else
                                {
                                    var numP2 = spawnObj.GetType().GetProperty("num", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                                    if (numP2 == null) numP2 = spawnObj.GetType().GetProperty("Num", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                                    if (numP2 != null) numP2.SetValue(spawnObj, (int)target);
                                }
                            }
                        }
                        catch { }
                        spIdx++;
                    }
                    waveIdx++;
                }
                if (!_spawnMultLogged) { _spawnMultLogged = true; Bootstrap.Log("刷怪倍数: " + mult + "x（每波应用，原始值已缓存）"); }
            }
            catch { }
        }

    }
}
