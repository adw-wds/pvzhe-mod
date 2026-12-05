using System;
using Godot;
using PvzheMod;







public static class NetBattle
{
    
    public static string LevelKey = "";
    
    public static long Sun = -1;
    
    public static int Wave = -1;
    
    public static int ZombieCount = -1;
    
    public static bool HostInBattle;
    
    public static ulong LastSyncMs;

    static ulong _lastSendMs;
    
    static bool _wasInBattle;
    static ulong _leftBattleMs;

    
    public static void HostTick(ulong nowMs)
    {
        if (!NetSession.IsHost || NetSession.State == NetState.Offline) return;
        
        if (!NetSession.Started) { _wasInBattle = false; _leftBattleMs = 0; return; }
        if (nowMs - _lastSendMs < 1000) return;
        _lastSendMs = nowMs;

        
        
        
        
        
        bool loading = GameCheats.NetIsSceneLoading();
        bool inBattle = GameCheats.NetIsInBattleLevel();
        if (inBattle) { _wasInBattle = true; _leftBattleMs = 0; }
        else if (loading) { _leftBattleMs = 0; }
        else if (_wasInBattle)
        {
            if (_leftBattleMs == 0) _leftBattleMs = nowMs;
            else if (nowMs - _leftBattleMs > 12000)
            {
                _wasInBattle = false;
                _leftBattleMs = 0;
                NetLog.Info("房主已离开战斗，自动结束对局");
                NetSession.PostNotice("已离开战斗，对局自动结束（可直接开下一局）");
                NetSession.EndBattle();
                return;
            }
        }

        long sun = GameCheats.NetGetSun();
        int wave = GameCheats.NetGetWave();
        int zc = GameCheats.NetGetZombieCount();
        string key = GameCheats.NetGetLevelRef() ?? "";

        HostInBattle = !(sun < 0 && wave < 0 && zc < 0);
        LevelKey = key;
        Sun = sun;
        Wave = wave;
        ZombieCount = zc;
        LastSyncMs = nowMs;

        var w = new BitWriter();
        w.WriteByte((byte)(HostInBattle ? 1 : 0));
        w.WriteU32((uint)(sun < 0 ? 0 : sun));
        w.WriteU16((ushort)(wave < 0 ? 0 : wave));
        w.WriteU16((ushort)(zc < 0 ? 0 : zc));
        w.WriteStr(key);
        NetSession.BroadcastState(w.ToArray());
    }

    
    public static void OnStateSync(byte[] payload)
    {
        var r = new BitReader(payload);
        HostInBattle = r.ReadByte() != 0;
        Sun = r.ReadU32();
        Wave = r.ReadU16();
        ZombieCount = r.ReadU16();
        LevelKey = r.ReadStr();
        LastSyncMs = Time.GetTicksMsec();

        
        if (!NetSession.IsHost && HostInBattle && Wave >= 0) GameCheats.NetSetWaveIndex(Wave);

        
        
        
        
        
        
    }

    
    
    
    
    
    public static void OnBattleStart()
    {
        _lastSendMs = 0;
        LevelKey = NetSession.HostLevelKey ?? "";
        NetMirror.Reset();
        NetSun.Reset();
        NetLevelShare.Reset();

        
        
        NetSession.PostNotice((NetSession.IsHost ? "开始对局：" : "房主开始对局：") +
                             (string.IsNullOrEmpty(LevelKey) ? "(未指定关卡)" : LevelKey));

        if (string.IsNullOrEmpty(LevelKey))
        {
            NetSession.PostNotice("房主已开始对局（未指定关卡，各自跟随当前进度）");
            return;
        }

        
        
        if (NetSession.IsHost) NetLevelShare.StartPush(LevelKey);
        else if (NetLevelShare.BeginWait(LevelKey))
        {
            NetSession.PostNotice("正在接收房主的关卡文件（每日/在线关卡不在本机）…");
            return;
        }

        string cur = GameCheats.NetGetLevelKey() ?? "";
        if (SameLevel(cur, LevelKey))
        {
            NetSession.PostNotice("已在房主关卡内，开始实体同步");
            return;
        }

        
        if (GameCheats.EnterLevelByAnyKey(LevelKey))
            NetSession.PostNotice("正在进入房主关卡：" + LevelKey);
        else
            NetSession.PostNotice("房主关卡不在本机，无法自动进入：" + LevelKey);
    }

    
    public static void EnterFollowedLevel(string key)
    {
        try
        {
            if (string.IsNullOrEmpty(key)) return;
            string cur = GameCheats.NetGetLevelKey() ?? "";
            if (SameLevel(cur, key))
            {
                NetSession.PostNotice("已在房主关卡内，开始实体同步");
                return;
            }
            if (GameCheats.EnterLevelByAnyKey(key))
                NetSession.PostNotice("正在进入房主关卡：" + key);
            else
                NetSession.PostNotice("无法进入房主关卡：" + key);
        }
        catch { }
    }

    
    
    
    
    
    
    public static bool SameLevel(string a, string b)
    {
        if (string.IsNullOrEmpty(a) || string.IsNullOrEmpty(b)) return false;
        if (string.Equals(a, b, StringComparison.OrdinalIgnoreCase)) return true;

        bool aPath = a.IndexOf("res://", StringComparison.Ordinal) >= 0 || a.IndexOf("uid://", StringComparison.Ordinal) >= 0;
        bool bPath = b.IndexOf("res://", StringComparison.Ordinal) >= 0 || b.IndexOf("uid://", StringComparison.Ordinal) >= 0;

        
        if (aPath && a.EndsWith(b + ".tres", StringComparison.OrdinalIgnoreCase)) return true;
        if (bPath && b.EndsWith(a + ".tres", StringComparison.OrdinalIgnoreCase)) return true;
        
        if (aPath && a.IndexOf("/" + b, StringComparison.OrdinalIgnoreCase) >= 0) return true;
        if (bPath && b.IndexOf("/" + a, StringComparison.OrdinalIgnoreCase) >= 0) return true;
        return false;
    }

    
    public static void OnBattleEnd()
    {
        Reset();
        NetMirror.Reset();               
        NetSun.Reset();                  
        NetLevelShare.Reset();           
        NetGate.Reset();                 
        NetCursor.MarkBattleStarted();   
        GameCheats.BackToMenu();         
    }

    public static void Reset()
    {
        LevelKey = "";
        Sun = -1;
        Wave = -1;
        ZombieCount = -1;
        HostInBattle = false;
        LastSyncMs = 0;
        _lastSendMs = 0;
    }

    
    public static string Describe()
    {
        if (NetSession.State == NetState.Offline) return "";
        if (NetSession.IsHost)
            return "房主状态：" + (HostInBattle ? "战斗中" : "未开战") + " 关卡=" + (string.IsNullOrEmpty(LevelKey) ? "?" : LevelKey) +
                   " 阳光=" + (Sun < 0 ? "?" : Sun.ToString()) + " 波次=" + (Wave < 0 ? "?" : Wave.ToString()) +
                   " 僵尸=" + (ZombieCount < 0 ? "?" : ZombieCount.ToString());
        return "房主：" + (HostInBattle ? "战斗中" : "未开战") + " 关卡=" + (string.IsNullOrEmpty(LevelKey) ? "?" : LevelKey) +
               " 阳光=" + (Sun < 0 ? "?" : Sun.ToString()) + " 波次=" + (Wave < 0 ? "?" : Wave.ToString()) +
               " 僵尸=" + (ZombieCount < 0 ? "?" : ZombieCount.ToString());
    }
}
