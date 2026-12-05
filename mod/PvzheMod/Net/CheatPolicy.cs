using System;
using System.Collections.Generic;
using System.Reflection;







public static class CheatPolicy
{
    
    public static RoomSettings Current = new RoomSettings();
    
    public static bool CheatsLocked { get; private set; }
    
    public static uint BlockedMask { get; private set; }

    
    static readonly Dictionary<string, uint> Map = new Dictionary<string, uint>(StringComparer.Ordinal)
    {
        
        { "InfiniteSun", CheatBits.Resource },
        { "InfiniteCoin", CheatBits.Resource },
        { "CrystalInfinite", CheatBits.Resource },
        
        { "NoCooldown", CheatBits.FreeCard },
        { "CannonNoCooldown", CheatBits.FreeCard },
        { "ZeroCost", CheatBits.FreeCard },
        { "NoCostRise", CheatBits.FreeCard },
        
        { "PlantFullRange", CheatBits.PlantPower },
        { "PlantTriple", CheatBits.PlantPower },
        { "PlantColumn", CheatBits.PlantPower },
        
        { "PlantNoAttack", CheatBits.ZombieCtl },
        { "ZombieNoAttack", CheatBits.ZombieCtl },
        { "ZombieNoMove", CheatBits.ZombieCtl },
        { "NoZombieSpawn", CheatBits.ZombieCtl },
        { "BossNoBow", CheatBits.ZombieCtl },
        { "NoThrowImp", CheatBits.ZombieCtl },
        
        { "PlantInvincible", CheatBits.Invincible },
        { "ZombieInvincible", CheatBits.Invincible },
        { "IgnoreHouse", CheatBits.Invincible },
        { "IgnoreWarningLine", CheatBits.Invincible },
        { "IgnoreRedLine", CheatBits.Invincible },
        
        { "PlantAutoFire", CheatBits.AutoFire },
        
        { "TrickEnabled", CheatBits.Trick },
        { "TrickBox", CheatBits.Trick },
        { "TrickRain", CheatBits.Trick },
        { "TrickConveyor", CheatBits.Trick },
        { "TrickFixedOnly", CheatBits.Trick },
        
        { "VaseRandom", CheatBits.RandomEnv },
        { "SeedBankRandom", CheatBits.RandomEnv },
        { "SeedBankRandomZombie", CheatBits.RandomEnv },
        { "SeedBankEveryFrame", CheatBits.RandomEnv },
        { "ForceRain", CheatBits.RandomEnv },
        { "ForceFog", CheatBits.RandomEnv },
        { "ConveyorFast", CheatBits.RandomEnv },
        { "RainFast", CheatBits.RandomEnv },
        
        { "ZombieColor", CheatBits.Fun },
        { "ZombieDance", CheatBits.Fun },
        { "PlantSquash", CheatBits.Fun },
        { "JellyMode", CheatBits.Fun },
        { "BungiFastGrab", CheatBits.Fun },
        { "BungiIgnoreUmbrella", CheatBits.Fun },
        { "JackboxFastBomb", CheatBits.Fun },
        { "ZombiesFollowMouse", CheatBits.Fun },
        { "BungiSpawnJackbox", CheatBits.Fun },
        { "ShovelCherry", CheatBits.Fun },
        { "BloverClearAll", CheatBits.Fun },
        { "CharmPlant", CheatBits.Fun },
        { "CharmZombie", CheatBits.Fun },
        
        { "BulletTrack", CheatBits.BulletMods },
        { "BulletFollowMouse", CheatBits.BulletMods },
        { "BulletRandom", CheatBits.BulletMods },
        
        { "ClearCrater", CheatBits.Clear },
        { "FogESP", CheatBits.Clear },
        { "VaseESP", CheatBits.Clear },
        { "ESPEnabled", CheatBits.Clear },
        { "ESPZombie", CheatBits.Clear },
        { "ESPPlant", CheatBits.Clear },
        
        { "AlmanacAll", CheatBits.Info },
        { "IgnorePurple", CheatBits.Info },
        { "UnlockPackets", CheatBits.Info },
        { "CanChooseAll", CheatBits.Info },
        { "NoSleep", CheatBits.Info },
        { "ChomperFastSwallow", CheatBits.Info },
        { "InstantGrow", CheatBits.Info },
        
        { "GloveMode", CheatBits.Misc },
        { "WavePaused", CheatBits.Misc },
        { "EngineLowRes", CheatBits.Misc },
        
        { "ConsoleEnabled", CheatBits.Console },
        
        { "GlobalOverridesEnabled", CheatBits.Advanced },
        { "CustomLevelActive", CheatBits.Advanced },
        { "PerfMode", CheatBits.Advanced },
        
        { "PlantOverlap", CheatBits.PlantPower },
        { "IgnoreTerrain", CheatBits.PlantPower },
    };

    
    
    
    
    public static void Apply(RoomSettings s)
    {
        Current = s ?? new RoomSettings();
        if (NetSession.State == NetState.Offline)
        {
            CheatsLocked = false;
            BlockedMask = 0;
            return;
        }
        
        
        
        CheatsLocked = true;
        BlockedMask = CheatBits.All;
        
        TakeSnapshot();
        NetLog.Info("作弊策略更新：" + (NetSession.IsHost ? "房主" : "客机") +
                    "联机中强制关闭全部修改器");
    }

    
    public static void Reset()
    {
        RestoreSnapshot();
        Current = new RoomSettings();
        CheatsLocked = false;
        BlockedMask = 0;
    }

    public static bool IsBlocked(uint bit) => (BlockedMask & bit) != 0;

    
    public static bool Allowed(uint bit) => !IsBlocked(bit);

    
    static readonly Dictionary<string, object> NumDefaults = new Dictionary<string, object>(StringComparer.Ordinal)
    {
        { "PlantAttackSpeed", 1f }, { "ZombieAttackSpeed", 1f }, { "SpawnMultiplier", 1 },
        { "SunMultiplier", 1f }, { "PlantHP", 1f }, { "ZombieHP", 1f },
        { "PlantScale", 1f }, { "ZombieScale", 1f }, { "GameSpeed", 1f },
        { "CannonMultiShot", 1 },
    };

    
    static readonly string[] StrClear = { "BulletType", "TrickPool" };

    static readonly Dictionary<string, FieldInfo> _fields = new Dictionary<string, FieldInfo>(StringComparer.Ordinal);
    static Type _modSettingsType;
    static ulong _lastEnforceMs;
    static bool _warned;

    
    static readonly Dictionary<string, object> _snapBool = new Dictionary<string, object>(StringComparer.Ordinal);
    static readonly Dictionary<string, object> _snapNum = new Dictionary<string, object>(StringComparer.Ordinal);
    static readonly Dictionary<string, string> _snapStr = new Dictionary<string, string>(StringComparer.Ordinal);
    static bool _snapshotTaken;

    
    public static bool IsLockedForUi => CheatsLocked;
    
    public static int LockedCount => _snapBool.Count;

    static void ResolveModSettings()
    {
        if (_modSettingsType != null) return;
        foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
        {
            var t = asm.GetType("PvzheMod.ModSettings", false);
            if (t != null) { _modSettingsType = t; return; }
        }
    }

    static FieldInfo Field(string name)
    {
        ResolveModSettings();
        if (_modSettingsType == null) return null;
        if (!_fields.TryGetValue(name, out var f))
        {
            f = _modSettingsType.GetField(name, BindingFlags.Public | BindingFlags.Static);
            _fields[name] = f;
        }
        return f;
    }

    
    
    
    
    public static void TakeSnapshot()
    {
        if (_snapshotTaken) return;
        ResolveModSettings();
        if (_modSettingsType == null) return;
        _snapshotTaken = true;
        _snapBool.Clear(); _snapNum.Clear(); _snapStr.Clear();

        int n = 0;
        foreach (var kv in Map)
        {
            var f = Field(kv.Key);
            if (f == null || f.FieldType != typeof(bool)) continue;
            try { _snapBool[kv.Key] = f.GetValue(null); n++; } catch { }
        }
        foreach (var kv in NumDefaults)
        {
            var f = Field(kv.Key);
            if (f == null) continue;
            try { _snapNum[kv.Key] = f.GetValue(null); n++; } catch { }
        }
        for (int i = 0; i < StrClear.Length; i++)
        {
            var f = Field(StrClear[i]);
            if (f == null || f.FieldType != typeof(string)) continue;
            try { _snapStr[StrClear[i]] = (string)f.GetValue(null); n++; } catch { }
        }
        NetLog.Info("已暂存进房前的修改器状态（" + n + " 项），退出房间后原样恢复");
    }

    
    public static void RestoreSnapshot()
    {
        if (!_snapshotTaken) return;
        _snapshotTaken = false;
        int n = 0;
        foreach (var kv in _snapBool) { var f = Field(kv.Key); if (f != null) { try { f.SetValue(null, kv.Value); n++; } catch { } } }
        foreach (var kv in _snapNum) { var f = Field(kv.Key); if (f != null) { try { f.SetValue(null, kv.Value); n++; } catch { } } }
        foreach (var kv in _snapStr) { var f = Field(kv.Key); if (f != null) { try { f.SetValue(null, kv.Value); n++; } catch { } } }
        _snapBool.Clear(); _snapNum.Clear(); _snapStr.Clear();
        if (n > 0) NetLog.Info("已恢复进房前的修改器状态（" + n + " 项）");
    }

    
    
    
    
    public static void Tick(ulong nowMs)
    {
        if (BlockedMask == 0) return;
        
        if (nowMs - _lastEnforceMs < 250) return;
        _lastEnforceMs = nowMs;

        if (_modSettingsType == null)
        {
            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                var t = asm.GetType("PvzheMod.ModSettings", false);
                if (t != null) { _modSettingsType = t; break; }
            }
            if (_modSettingsType == null)
            {
                if (!_warned) { NetLog.Warn("找不到 ModSettings，作弊策略无法强制执行"); _warned = true; }
                return;
            }
        }

        int turnedOff = 0;
        foreach (var kv in Map)
        {
            if ((BlockedMask & kv.Value) == 0) continue;
            if (!_fields.TryGetValue(kv.Key, out var f))
            {
                f = _modSettingsType.GetField(kv.Key, BindingFlags.Public | BindingFlags.Static);
                _fields[kv.Key] = f;
            }
            if (f == null || f.FieldType != typeof(bool)) continue;
            try
            {
                if ((bool)f.GetValue(null))
                {
                    f.SetValue(null, false);
                    turnedOff++;
                }
            }
            catch { }
        }

        
        
        foreach (var kv in NumDefaults) turnedOff += ResetNumeric(kv.Key, kv.Value);
        
        for (int i = 0; i < StrClear.Length; i++) turnedOff += ClearString(StrClear[i]);

        if (turnedOff > 0) NetLog.Info("房主已禁用部分修改器：本次强制关闭 " + turnedOff + " 项");
    }

    
    static int ClearString(string name)
    {
        try
        {
            if (_modSettingsType == null) return 0;
            if (!_fields.TryGetValue(name, out FieldInfo f))
            {
                f = _modSettingsType.GetField(name, BindingFlags.Public | BindingFlags.Static);
                _fields[name] = f;
            }
            if (f == null || f.FieldType != typeof(string)) return 0;
            var cur = f.GetValue(null) as string;
            if (!string.IsNullOrEmpty(cur)) { f.SetValue(null, ""); return 1; }
        }
        catch { }
        return 0;
    }

    static int ResetNumeric(string name, object def)
    {
        try
        {
            if (_modSettingsType == null) return 0;
            var f = _modSettingsType.GetField(name, BindingFlags.Public | BindingFlags.Static);
            if (f == null) return 0;
            object cur = f.GetValue(null);
            if (cur == null) return 0;
            double d = Convert.ToDouble(cur);
            double target = Convert.ToDouble(def);
            if (Math.Abs(d - target) < 0.0001) return 0;
            f.SetValue(null, Convert.ChangeType(def, f.FieldType));
            return 1;
        }
        catch { return 0; }
    }
}
