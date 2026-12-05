using System;
using System.Collections.Generic;
using Godot;
















public static class NetBudget
{
    
    public const int PerSec = 38;

    static readonly Queue<int> _stamps = new Queue<int>();

    
    public static int Deferred;

    public static void Reset()
    {
        _stamps.Clear();
    }

    
    public static bool TryTake()
    {
        try
        {
            int now = (int)(Time.GetTicksMsec() & 0x7FFFFFFF);
            while (_stamps.Count > 0 && now - _stamps.Peek() >= 1000) _stamps.Dequeue();
            if (_stamps.Count >= PerSec) { Deferred++; return false; }
            _stamps.Enqueue(now);
            return true;
        }
        catch { return true; }   
    }

    public static int Used { get { return _stamps.Count; } }

    public static string Describe()
    {
        return "发送预算 " + _stamps.Count + "/" + PerSec + " 推迟=" + Deferred;
    }
}
