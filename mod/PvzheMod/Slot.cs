using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace PvzheMod
{
    /// <summary>老虎机（盲盒）出货策略：全阳光 / 自定义权重表 / 秒出。</summary>
    public static class Slot
    {
        public const int ModeOff = 0;
        public const int ModeAllSun = 1;
        public const int ModeCustom = 2;

        struct Entry
        {
            public string Id;
            public int Weight;
        }

        static readonly List<Entry> _pool = new List<Entry>();
        static string _poolRaw;
        static Random _rng = new Random();

        public static int Mode { get { return ModSettings.SlotMode; } }
        public static bool Instant { get { return ModSettings.SlotInstant; } }

        /// <summary>解析 "id@权重,id@权重"（权重缺省=1）。失败项跳过。</summary>
        public static void SetPool(string raw)
        {
            _poolRaw = raw ?? "";
            _pool.Clear();
            if (_poolRaw.Length > 0)
            {
                var parts = _poolRaw.Split(new char[] { ',', ';', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries);
                foreach (var p in parts)
                {
                    var t = p.Trim();
                    if (t.Length == 0) continue;
                    int at = t.LastIndexOf('@');
                    string id = at > 0 ? t.Substring(0, at).Trim() : t;
                    int w = 1;
                    if (at > 0) int.TryParse(t.Substring(at + 1).Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out w);
                    if (w < 1) w = 1;
                    if (id.Length == 0) continue;
                    _pool.Add(new Entry { Id = id, Weight = w });
                }
            }
            ModSettings.SlotPool = _poolRaw;
            try { ModSettings.Save(); } catch { }
        }

        public static string PoolRaw
        {
            get
            {
                if (_poolRaw == null) SetPool(ModSettings.SlotPool);
                return _poolRaw ?? "";
            }
        }

        public static int PoolCount
        {
            get
            {
                if (_poolRaw == null) SetPool(ModSettings.SlotPool);
                return _pool.Count;
            }
        }

        /// <summary>按权重抽一个自定义物品 id；池为空返回 null。</summary>
        public static string PickCustom()
        {
            if (_poolRaw == null) SetPool(ModSettings.SlotPool);
            if (_pool.Count == 0) return null;
            int total = 0;
            for (int i = 0; i < _pool.Count; i++) total += _pool[i].Weight;
            if (total <= 0) return _pool[0].Id;
            int r = _rng.Next(total);
            for (int i = 0; i < _pool.Count; i++)
            {
                r -= _pool[i].Weight;
                if (r < 0) return _pool[i].Id;
            }
            return _pool[_pool.Count - 1].Id;
        }

        /// <summary>池里该 id 的权重（找不到返回 1）。</summary>
        public static int WeightOf(string id)
        {
            if (_poolRaw == null) SetPool(ModSettings.SlotPool);
            for (int i = 0; i < _pool.Count; i++)
                if (string.Equals(_pool[i].Id, id, StringComparison.OrdinalIgnoreCase)) return _pool[i].Weight;
            return 1;
        }

        /// <summary>本次出货的阳光数量：固定值优先，否则区间随机。</summary>
        public static int RollSun()
        {
            int lo = ModSettings.SlotSunMin;
            int hi = ModSettings.SlotSunMax;
            if (lo > hi) { int t = lo; lo = hi; hi = t; }
            if (lo == hi) return lo;
            return _rng.Next(lo, hi + 1);
        }

        /// <summary>统一出口：返回 null = 不接管（走游戏原逻辑）。</summary>
        public static bool TryOverride(out string itemId, out int count)
        {
            itemId = null; count = 1;
            int m = ModSettings.SlotMode;
            if (m == ModeAllSun)
            {
                itemId = "Sun";
                count = RollSun();
                return true;
            }
            if (m == ModeCustom)
            {
                string pick = PickCustom();
                if (pick == null) return false;
                itemId = pick;
                count = ModSettings.SlotCount < 1 ? 1 : ModSettings.SlotCount;
                return true;
            }
            return false;
        }

        static object _feat;
        static int _lastSpin = -1;

        /// <summary>每帧接入点：传 TowerDefenseBattleFeatureSlotMachine 实例。</summary>
        public static void OnFeature(object feat)
        {
            if (feat == null) return;
            _feat = feat;
            try
            {
                var t = feat.GetType();
                const System.Reflection.BindingFlags F = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
                // ---- 秒出：把剩余旋转时间按住 0 ----
                if (ModSettings.SlotInstant)
                {
                    var fRem = t.GetField("_pendingSpinRemaining", F);
                    if (fRem != null) { try { fRem.SetValue(feat, 0.0); } catch { } }
                }
                // ---- 全阳光：每开一次箱，直接发阳光 ----
                if (ModSettings.SlotMode == ModeAllSun)
                {
                    var fSpin = t.GetField("spinNum", F);
                    if (fSpin != null)
                    {
                        int n = 0;
                        try { n = Convert.ToInt32(fSpin.GetValue(feat)); } catch { }
                        if (_lastSpin < 0) _lastSpin = n;          // 首次只记基准，不补发
                        else if (n > _lastSpin)
                        {
                            int times = n - _lastSpin;
                            _lastSpin = n;
                            int add = RollSun() * times;
                            try { GameCheats.AddSun(add); } catch { }
                        }
                    }
                }
            }
            catch { }
        }

        public static string StatusText()
        {
            var sb = new StringBuilder();
            sb.Append("mode=").Append(ModSettings.SlotMode);
            sb.Append("|instant=").Append(ModSettings.SlotInstant ? "1" : "0");
            sb.Append("|sun=").Append(ModSettings.SlotSunMin).Append('-').Append(ModSettings.SlotSunMax);
            sb.Append("|count=").Append(ModSettings.SlotCount);
            sb.Append("|pool=").Append(PoolCount);
            return sb.ToString();
        }
    }
}
