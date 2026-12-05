using System;
using System.Reflection;
using Godot;

namespace PvzheMod
{
    public static partial class GameCheats
    {
        // ===== 刷怪倍数 =====
        static readonly System.Collections.Generic.Dictionary<string, double> _spawnOrigNums = new System.Collections.Generic.Dictionary<string, double>();
        static int _spawnMultLastWave = -1;
        static object _spawnMultCfg;

        /// <summary>刷怪倍数：把 wave 配置每波 spawn（小写字段）的 num（小写，Int32）从原始值 × 倍数。
        /// 结构（0.26 实测）：TowerDefenseManager.Instance.currentControl（字段）→ GetFeature("Wave")
        /// → TowerDefenseBattleFeatureWave.config = TowerDefenseLevelWaveManagerConfig → .wave(属性) = Array&lt;TowerDefenseLevelWaveConfig&gt;
        /// → 每波 .spawn(字段) = Array&lt;TowerDefenseLevelSpawnConfig&gt; → 每条 .num(Int32 字段)/.zombie/.line。
        /// 波次变化时应用（当前波+下一波），原始 num 首次保存，改倍数后后续波用新倍数。关卡切换重置。</summary>
        public static void ApplySpawnMultiplier()
        {
            try
            {
                int mult = ModSettings.SpawnMultiplier;
                if (mult <= 1) return;
                var tdm = GetTdmInstance();
                if (tdm == null || _tdmType == null) return;
                object control = FindFieldVal(tdm, "currentControl");   // 字段（官方 CommandManager IL 确认）
                if (control == null) control = FindPropOrFieldVal(tdm, "currentControl");
                if (control == null) return;
                object wave = null;
                // 1) GetFeature("Wave")（官方 TowerDefenseControlNew.GetFeature(StringName) 查 features 字典；用 FindMethodExact 避开泛型歧义）
                try
                {
                    var gf = FindMethodExact(control.GetType(), "GetFeature", new Type[] { typeof(Godot.StringName) });
                    if (gf != null) wave = gf.Invoke(control, new object[] { new Godot.StringName("Wave") });
                }
                catch { }
                // 2) 兜底：遍历 features 字典找 TowerDefenseBattleFeatureWave 值
                if (wave == null) wave = FindWaveFeatureInstance(control);
                if (wave == null)
                {
                    if (!_spawnMultLogged) { _spawnMultLogged = true; Bootstrap.Log("刷怪倍数: 未找到 Wave feature"); }
                    return;
                }
                var cfg = FindPropOrFieldVal(wave, "config");
                if (cfg == null) return;
                // 关卡切换：cfg 变化 → 重置上次波次
                if (!ReferenceEquals(_spawnMultCfg, cfg)) { _spawnMultCfg = cfg; _spawnMultLastWave = -1; _spawnOrigNums.Clear(); }
                int curWave = 0;
                var cw = FindFieldVal(wave, "currentWave");
                if (cw is int cwi) curWave = cwi;
                else if (cw is double cwd) curWave = (int)cwd;
                if (curWave == _spawnMultLastWave) return;   // 每波只应用一次
                _spawnMultLastWave = curWave;
                var waveArr = FindPropOrFieldVal(cfg, "wave");   // get_wave 属性
                if (!(waveArr is System.Collections.IEnumerable waveEnum)) return;
                int waveIdx = 0;
                foreach (var waveObj in waveEnum)
                {
                    if (waveObj == null) { waveIdx++; continue; }
                    // 只处理当前波和下一波（前面的已生成过，改也没意义）
                    if (waveIdx != curWave && waveIdx != curWave + 1) { waveIdx++; continue; }
                    // spawn 是小写字段（Array<TowerDefenseLevelSpawnConfig>）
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
                            // num 是小写 Int32 字段（0.26 实测），兜底大写 Num double
                            var numF = spawnObj.GetType().GetField("num", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                            if (numF == null) numF = spawnObj.GetType().GetField("Num", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                            double curVal = -1;
                            if (numF != null)
                            {
                                var v = numF.GetValue(spawnObj);
                                if (v is int iv) curVal = iv;
                                else if (v is double dv) curVal = dv;
                            }
                            if (curVal < 0)
                            {
                                var numP = spawnObj.GetType().GetProperty("num", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                                if (numP == null) numP = spawnObj.GetType().GetProperty("Num", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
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
                                    var numP2 = spawnObj.GetType().GetProperty("num", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                                    if (numP2 == null) numP2 = spawnObj.GetType().GetProperty("Num", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                                    if (numP2 != null) numP2.SetValue(spawnObj, (int)target);
                                }
                            }
                        }
                        catch { }
                        spIdx++;
                    }
                    waveIdx++;
                }
                if (!_spawnMultLogged) { _spawnMultLogged = true; Bootstrap.Log("刷怪倍数: " + mult + "x（每波应用，num 已缓存）"); }
            }
            catch (System.Exception ex) { Bootstrap.Log("刷怪倍数异常: " + ex.Message); }
        }

        /// <summary>遍历 TowerDefenseControlNew 的 features 字典，找类型为 TowerDefenseBattleFeatureWave 的实例
        /// （GetFeature("Wave") 失败时的兜底，不依赖 key 名）。</summary>
        static object FindWaveFeatureInstance(object control)
        {
            try
            {
                var t = control.GetType();
                while (t != null)
                {
                    foreach (var f in t.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance))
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
        static bool _spawnMultLogged;

        static bool TrySetCooldown(object obj)
        {
            try
            {
                var t = obj.GetType();
                if (t == null) return false;
                // 卡牌冷却：TowerDefenseInGamePacketShow 用 coldDownOpen / coldDownTimer
                if (t.Name.Contains("PacketShow"))
                {
                    var p = t.GetProperty("coldDownOpen", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                    if (p != null && p.PropertyType == typeof(bool) && (bool)p.GetValue(obj))
                    {
                        // 注意：.NET 9 下 PropertyInfo.SetValue 会 MissingMethodException，必须用 setter Invoke
                        var setter = p.GetSetMethod(true);
                        if (setter != null) setter.Invoke(obj, new object[] { false });
                    }
                    var tf = t.GetField("coldDownTimer", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                    if (tf != null && tf.FieldType == typeof(double) && (double)tf.GetValue(obj) > 0.0)
                        tf.SetValue(obj, 0.0);
                    return true;
                }
                // 旧逻辑（部分配置/其他组件）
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

        /// <summary>无限阳光：把 TowerDefenseManager 的阳光设为 9999。</summary>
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

    }
}
