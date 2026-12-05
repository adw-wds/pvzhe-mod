using System;
using Godot;
using PvzheMod;
















public static class NetSun
{
    
    const int SendMs = 200;
    
    const int ResyncMs = 3000;
    
    const long CorrectThreshold = 25;

    static long _base = -1;      
    static long _pending;        
    static int _lastSendMs;
    static int _lastResyncMs;

    public static int SentDeltas, RecvDeltas, Corrections;
    public static long LastDelta;

    public static void Reset()
    {
        _base = -1;
        _pending = 0;
        _lastSendMs = 0;
        _lastResyncMs = 0;
    }

    
    public static void Tick()
    {
        try
        {
            if (!NetSession.InRoom || NetSession.State == NetState.Offline || !NetSession.Started)
            {
                Reset();
                return;
            }

            long cur = GameCheats.NetGetSun();
            if (cur < 0) { _base = -1; _pending = 0; return; }   

            if (_base < 0) { _base = cur; _lastSendMs = 0; return; }   

            long d = cur - _base;
            if (d != 0) { _pending += d; _base = cur; }

            int now = (int)(Time.GetTicksMsec() & 0x7FFFFFFF);

            if (_pending != 0 && now - _lastSendMs >= SendMs)
            {
                
                if (SendDelta(_pending))
                {
                    _lastSendMs = now;
                    _pending = 0;
                }
            }

            if (now - _lastResyncMs >= ResyncMs)
            {
                if (SendAbsolute(cur)) _lastResyncMs = now;
            }
        }
        catch { }
    }

    public static string Describe()
    {
        return "阳光共享: 本地=" + _base + " 待上报=" + _pending +
               " 发出增量=" + SentDeltas + " 收到增量=" + RecvDeltas + " 纠偏=" + Corrections;
    }

    

    static bool SendDelta(long d)
    {
        if (d == 0) return true;
        if (!NetBudget.TryTake()) return false;
        try
        {
            var w = new BitWriter();
            w.WriteByte(NetProto.SyncSun);
            w.WriteByte(0);                                   
            w.WriteU32(unchecked((uint)(int)d));
            NetSession.SendSync(w.ToArray());
            SentDeltas++;
            LastDelta = d;
            return true;
        }
        catch { return true; }
    }

    static bool SendAbsolute(long v)
    {
        if (!NetBudget.TryTake()) return false;
        try
        {
            var w = new BitWriter();
            w.WriteByte(NetProto.SyncSun);
            w.WriteByte(1);                                   
            w.WriteU32(unchecked((uint)(int)v));
            NetSession.SendSync(w.ToArray());
            return true;
        }
        catch { return true; }
    }

    

    
    public static void OnRemote(BitReader r)
    {
        try
        {
            byte mode = r.ReadByte();
            long v = unchecked((int)r.ReadU32());

            long cur = GameCheats.NetGetSun();
            if (cur < 0) return;                              

            if (mode == 0)
            {
                
                if (v == 0) return;
                long t = cur + v;
                if (t < 0) t = 0;
                GameCheats.NetSetSun(t);
                _base = t;
                RecvDeltas++;
            }
            else
            {
                
                long target = v + _pending;
                if (target < 0) target = 0;
                long diff = cur - target;
                if (diff < 0) diff = -diff;
                if (diff > CorrectThreshold)
                {
                    GameCheats.NetSetSun(target);
                    _base = target;
                    Corrections++;
                }
            }
        }
        catch { }
    }
}
