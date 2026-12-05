using System;
using System.Collections.Generic;
using Godot;
using PvzheMod;















public static class NetMirror
{
    const int TickMs = 120;          
    const int ResyncMs = 3000;       
    const int ResyncMax = 24;        
    const int SeenCap = 4096;        
    const int MaxPendingTries = 25;  

    sealed class Pending
    {
        public byte Kind;            
        public string PacketId;
        public int Gx, Gy;
        public int Tries;
        public ulong SyncId;         
        public bool HasWorld;        
        public float WX, WY;
    }

    
    static readonly Dictionary<ulong, byte> _seen = new();        
    static readonly Dictionary<ulong, byte> _deadSeen = new();    
    static readonly Dictionary<ulong, Node2D> _bySyncId = new();  
    static readonly Dictionary<ulong, ulong> _syncOf = new();     
    static readonly Dictionary<ulong, Node2D> _reported = new();  
    static readonly Dictionary<ulong, byte> _mirrored = new();    
    static readonly Dictionary<ulong, byte> _kindOf = new();      
    
    
    static readonly Dictionary<ulong, int> _born = new();
    static readonly List<Pending> _pending = new();

    static int _lastTickMs;
    static int _lastResyncMs;
    static int _lastZeroMs;
    static int _lastLogMs;
    static bool _stoppedLocalWaves;
    static string _stoppedLevel = "";

    
    public static int SentSpawns, RecvSpawns, SentDeads, RecvDeads, EchoSkips;
    
    public static int RejectedZombieSpawns;

    
    public static bool FreezeSpawnActive { get; private set; }

    
    
    

    public static void Reset()
    {
        _seen.Clear();
        _deadSeen.Clear();
        _bySyncId.Clear();
        _syncOf.Clear();
        _reported.Clear();
        _mirrored.Clear();
        _kindOf.Clear();
        _born.Clear();
        _pending.Clear();
        _lastTickMs = 0;
        _lastResyncMs = 0;
        _lastZeroMs = 0;
        FreezeSpawnActive = false;
        _stoppedLocalWaves = false;
        _stoppedLevel = "";
        NetBudget.Reset();
        GameCheats.NetWaveSpawnsRestore();   
    }

    
    public static void Tick(Node root)
    {
        try
        {
            if (!NetSession.InRoom || NetSession.State == NetState.Offline || !NetSession.Started)
            {
                if (FreezeSpawnActive) StopFreeze();
                return;
            }
            if (root == null) return;

            int now = (int)(Time.GetTicksMsec() & 0x7FFFFFFF);
            if (now - _lastTickMs < TickMs) return;
            _lastTickMs = now;
            TickCore(now);
        }
        catch (Exception ex)
        {
            NetLog.Warn("镜像 Tick 异常：" + ex.GetType().Name + " " + ex.Message);
        }
    }

    static void TickCore(int now)
    {
        bool isHost = NetSession.IsHost;

        
        
        
        if (!isHost)
        {
            FreezeSpawnActive = GameCheats.NetInBattle();
            if (FreezeSpawnActive)
            {
                string lv = GameCheats.NetGetLevelKey();
                if (lv == null) lv = "";
                if (!_stoppedLocalWaves || lv != _stoppedLevel)
                {
                    GameCheats.NetNoLocalWaves(false);      
                    if (GameCheats.NetNoLocalWaves(true))
                    {
                        _stoppedLocalWaves = true;
                        _stoppedLevel = lv;
                    }
                }
            }
        }
        else if (FreezeSpawnActive)
        {
            FreezeSpawnActive = false;
        }

        GameCheats.NetRefreshRoleCache();    

        ResolvePending();
        ReportLocal();
        ReportRemovals();

        
        if (now - _lastResyncMs >= ResyncMs)
        {
            _lastResyncMs = now;
            ResyncMine();
        }

        if (now - _lastLogMs >= 5000)
        {
            _lastLogMs = now;
            NetLog.Info(Describe());
        }
    }

    
    public static string Describe()
    {
        return "联机同步[" + (NetSession.IsHost ? "房主" : "客机") + "]: 发出=" + SentSpawns +
               " 收到=" + RecvSpawns + " 消失发出=" + SentDeads + " 消失收到=" + RecvDeads +
               " 拒收客机僵尸=" + RejectedZombieSpawns +
               " 待确认=" + _pending.Count + " 已镜像=" + _mirrored.Count + " 去重回声=" + EchoSkips +
               " 客机波次=" + (GameCheats.NetNoLocalWavesOn ? "已停用" : "正常") +
               " " + NetBudget.Describe();
    }

    
    
    
    
    
    public static bool IsMirroredEntity(Node n)
    {
        try
        {
            if (n == null) return false;
            ulong iid = n.GetInstanceId();
            if (_mirrored.ContainsKey(iid)) return true;
            ulong sid;
            if (_syncOf.TryGetValue(iid, out sid) && sid != 0) return true;
            
            
            if (n is Node2D n2)
            {
                string pid = GameCheats.NetGetNodePacketId(n2);
                if (!string.IsNullOrEmpty(pid) && MatchesPendingAny(pid)) return true;
            }
            return false;
        }
        catch { return false; }
    }

    
    static bool MatchesPendingAny(string packetId)
    {
        for (int i = 0; i < _pending.Count; i++)
            if (string.Equals(_pending[i].PacketId, packetId, StringComparison.Ordinal)) return true;
        return false;
    }

    static int NowMs() { return (int)(Time.GetTicksMsec() & 0x7FFFFFFF); }

    
    public static bool IsSyncedEntity(Node n)
    {
        try { return n != null && _reported.ContainsKey(n.GetInstanceId()); }
        catch { return false; }
    }

    
    public static void OnSnapshot(byte[] payload)
    {
        EchoSkips++;
    }

    
    public static void OnSync(byte[] payload)
    {
        try
        {
            if (payload == null || payload.Length < 1) return;
            var r = new BitReader(payload);
            byte sub = r.ReadByte();
            if (sub == NetProto.SyncSpawn) OnRemoteSpawn(r);
            else if (sub == NetProto.SyncDead) OnRemoteDead(r);
        }
        catch (Exception ex)
        {
            NetLog.Warn("镜像收包异常：" + ex.GetType().Name + " " + ex.Message);
        }
    }

    
    
    

    static bool SendSpawn(ulong syncId, byte kind, bool charm, string packetId, Vector2I grid, bool hasWorld, float wx, float wy)
    {
        if (syncId == 0) return false;
        if (!NetBudget.TryTake()) return false;   
        try
        {
            var w = new BitWriter();
            w.WriteByte(NetProto.SyncSpawn);
            w.WriteU32((uint)(syncId & 0xFFFFFFFFUL));
            w.WriteU32((uint)(syncId >> 32));
            w.WriteByte(kind);
            w.WriteByte((byte)((charm ? 1 : 0) | (hasWorld ? 2 : 0)));
            w.WriteStr(packetId);
            w.WriteI16((short)grid.X);
            w.WriteI16((short)grid.Y);
            
            w.WriteI16((short)ClampI16(wx));
            w.WriteI16((short)ClampI16(wy));
            NetSession.SendSync(w.ToArray());
            SentSpawns++;
            return true;
        }
        catch { return false; }
    }

    static int ClampI16(float v)
    {
        if (v < -32000f) return -32000;
        if (v > 32000f) return 32000;
        return (int)v;
    }

    
    
    static bool TryGetSyncPos(Node2D n, out string pid, out Vector2I grid, out float wx, out float wy)
    {
        pid = null; grid = new Vector2I(-1, -1); wx = 0f; wy = 0f;
        try
        {
            pid = GameCheats.NetGetNodePacketId(n);
            if (string.IsNullOrEmpty(pid)) return false;
            grid = GameCheats.NetGetNodeGridPos(n);
            if (!GameCheats.NetIsGridOnLawn(grid)) return false;
            var w = GameCheats.NetGetNodeWorldPos(n);
            if (w.X > -1e6f) { wx = w.X; wy = w.Y; }
            return true;
        }
        catch { return false; }
    }

    static bool SendDead(ulong syncId)
    {
        if (syncId == 0) return false;
        if (!NetBudget.TryTake()) return false;   
        try
        {
            var w = new BitWriter();
            w.WriteByte(NetProto.SyncDead);
            w.WriteU32((uint)(syncId & 0xFFFFFFFFUL));
            w.WriteU32((uint)(syncId >> 32));
            NetSession.SendSync(w.ToArray());
            SentDeads++;
            return true;
        }
        catch { return false; }
    }

    
    
    

    static void ReportLocal()
    {
        
        
        
        
        
        
        ReportList(GameCheats.GetPlantCache(), 1);
        if (NetSession.IsHost) ReportList(GameCheats.GetZombieCache(), 0);
    }

    static void ReportList(List<Node2D> list, byte kind)
    {
        if (list == null) return;
        for (int i = 0; i < list.Count; i++)
        {
            var n = list[i];
            if (n == null) continue;
            ulong iid;
            try { iid = n.GetInstanceId(); } catch { continue; }
            if (_mirrored.ContainsKey(iid)) continue;   
            if (_reported.ContainsKey(iid)) continue;   

            
            
            if (MatchesPending(kind, GameCheats.NetGetNodePacketId(n), GameCheats.NetGetNodeGridPos(n)))
            {
                EchoSkips++;
                continue;
            }

            string pid; Vector2I g; float wx, wy;
            if (!TryGetSyncPos(n, out pid, out g, out wx, out wy))
            {
                
                
                _reported[iid] = n;
                _syncOf[iid] = 0;
                continue;
            }

            
            ulong sid = ((ulong)NetSession.MyPlayerId << 32) | (iid & 0xFFFFFFFFUL);
            
            if (!SendSpawn(sid, kind, GameCheats.NetGetNodeCharmed(n), pid, g, true, wx, wy)) continue;
            _reported[iid] = n;
            _syncOf[iid] = sid;
            _kindOf[iid] = kind;
        }
    }

    
    
    static void ResyncMine()
    {
        int sent = 0;
        sent += ResyncList(GameCheats.GetPlantCache(), 1, sent);
        
        if (NetSession.IsHost && sent < ResyncMax) sent += ResyncList(GameCheats.GetZombieCache(), 0, sent);
    }

    static int ResyncList(List<Node2D> list, byte kind, int already)
    {
        if (list == null) return 0;
        int sent = 0;
        for (int i = 0; i < list.Count && already + sent < ResyncMax; i++)
        {
            var n = list[i];
            if (n == null) continue;
            ulong iid;
            try { iid = n.GetInstanceId(); } catch { continue; }
            if (_mirrored.ContainsKey(iid)) continue;       

            ulong sid;
            if (!_syncOf.TryGetValue(iid, out sid) || sid == 0) continue;

            string pid; Vector2I g; float wx, wy;
            if (!TryGetSyncPos(n, out pid, out g, out wx, out wy)) continue;

            
            if (!SendSpawn(sid, kind, GameCheats.NetGetNodeCharmed(n), pid, g, true, wx, wy)) break;
            sent++;
        }
        return sent;
    }

    
    static void ResyncZombies() { ResyncMine(); }

    
    
    

    
    
    
    
    
    static void ReportRemovals()
    {
        if (_reported.Count == 0) return;

        List<ulong> gone = null;
        int nowMs = NowMs();
        foreach (var kv in _reported)
        {
            bool alive = false;
            try { alive = kv.Value != null && GodotObject.IsInstanceValid(kv.Value); } catch { }
            if (alive) continue;
            
            
            
            int born;
            if (_born.TryGetValue(kv.Key, out born) && nowMs - born < 1200) continue;
            if (gone == null) gone = new List<ulong>();
            gone.Add(kv.Key);
        }
        if (gone == null) return;

        for (int i = 0; i < gone.Count; i++)
        {
            ulong iid = gone[i];
            ulong sid = 0;
            bool hasSid = _syncOf.TryGetValue(iid, out sid);
            
            
            
            bool needNotify = hasSid && sid != 0 && !_deadSeen.ContainsKey(sid);

            
            
            if (needNotify && !SendDead(sid)) continue;

            _reported.Remove(iid);
            _mirrored.Remove(iid);
            _kindOf.Remove(iid);
            _born.Remove(iid);
            if (hasSid) _syncOf.Remove(iid);
            if (sid != 0) _bySyncId.Remove(sid);
        }
    }

    
    
    

    static void OnRemoteSpawn(BitReader r)
    {
        uint lo = r.ReadU32();
        uint hi = r.ReadU32();
        ulong syncId = ((ulong)hi << 32) | lo;
        if (syncId == 0) return;

        byte kind = r.ReadByte();
        byte flags = r.ReadByte();
        string packetId = r.ReadStr();
        int gx = r.ReadI16();
        int gy = r.ReadI16();
        int wx = r.ReadI16();
        int wy = r.ReadI16();

        
        if (_seen.ContainsKey(syncId)) { EchoSkips++; return; }
        if (_deadSeen.ContainsKey(syncId)) return;          

        if (string.IsNullOrEmpty(packetId)) return;

        
        
        
        if (kind == 0 && NetSession.IsHost) { RejectedZombieSpawns++; return; }

        
        
        
        {
            var g = new Vector2I(gx, gy);
            if (!GameCheats.NetIsGridOnLawn(g)) return;
        }

        
        if (_seen.Count >= SeenCap) _seen.Clear();
        _seen[syncId] = 1;
        RecvSpawns++;

        bool charm = (flags & 1) != 0;
        bool hasWorld = (flags & 2) != 0;
        bool ok = GameCheats.NetSpawnEntity(packetId, new Vector2I(gx, gy), charm);
        if (!ok)
        {
            
            _seen.Remove(syncId);
            RecvSpawns--;
            return;
        }
        _pending.Add(new Pending
        {
            Kind = kind, PacketId = packetId, Gx = gx, Gy = gy, Tries = 0, SyncId = syncId,
            HasWorld = hasWorld, WX = wx, WY = wy
        });
    }

    static void OnRemoteDead(BitReader r)
    {
        uint lo = r.ReadU32();
        uint hi = r.ReadU32();
        ulong syncId = ((ulong)hi << 32) | lo;
        if (syncId == 0) return;

        if (_deadSeen.Count >= SeenCap) _deadSeen.Clear();
        _deadSeen[syncId] = 1;
        RecvDeads++;

        Node2D n;
        if (!_bySyncId.TryGetValue(syncId, out n)) return;   
        _bySyncId.Remove(syncId);
        if (n == null) return;

        ulong iid;
        try { iid = n.GetInstanceId(); } catch { return; }
        _reported.Remove(iid);
        _mirrored.Remove(iid);
        _syncOf.Remove(iid);
        _kindOf.Remove(iid);
        _born.Remove(iid);
        GameCheats.NetFreeEntity(n);
    }

    
    
    

    
    
    
    
    
    static void ResolvePending()
    {
        if (_pending.Count == 0) return;
        var plants = GameCheats.GetPlantCache();
        var zombies = GameCheats.GetZombieCache();

        for (int i = _pending.Count - 1; i >= 0; i--)
        {
            var p = _pending[i];
            var list = p.Kind == 1 ? plants : zombies;
            bool strict = p.Kind == 1 && p.Tries <= 8;
            Node2D found = null;

            if (list != null)
            {
                for (int k = 0; k < list.Count; k++)
                {
                    var n = list[k];
                    if (n == null) continue;
                    ulong iid;
                    try { iid = n.GetInstanceId(); } catch { continue; }
                    if (_mirrored.ContainsKey(iid) || _reported.ContainsKey(iid)) continue;
                    if (!string.Equals(GameCheats.NetGetNodePacketId(n), p.PacketId, StringComparison.Ordinal)) continue;
                    if (strict)
                    {
                        var g = GameCheats.NetGetNodeGridPos(n);
                        if (Math.Abs(g.X - p.Gx) > 1 || Math.Abs(g.Y - p.Gy) > 1) continue;
                    }
                    found = n;
                    break;
                }
            }

            if (found == null)
            {
                p.Tries++;
                if (p.Tries > MaxPendingTries) _pending.RemoveAt(i);
                continue;
            }

            ulong fid;
            try { fid = found.GetInstanceId(); } catch { _pending.RemoveAt(i); continue; }
            _mirrored[fid] = 1;
            _reported[fid] = found;
            _syncOf[fid] = p.SyncId;
            _kindOf[fid] = p.Kind;
            _bySyncId[p.SyncId] = found;
            _pending.RemoveAt(i);

            
            
            if (p.Kind == 0 && p.HasWorld)
                GameCheats.NetPlaceEntity(found, p.WX, p.WY, p.Gx, p.Gy);

            _born[fid] = NowMs();   
        }
    }

    
    static bool MatchesPending(byte kind, string packetId, Vector2I g)
    {
        for (int i = 0; i < _pending.Count; i++)
        {
            var p = _pending[i];
            if (p.Kind != kind) continue;
            if (!string.Equals(p.PacketId, packetId, StringComparison.Ordinal)) continue;
            
            if (kind == 1 && (Math.Abs(p.Gx - g.X) > 1 || Math.Abs(p.Gy - g.Y) > 1)) continue;
            return true;
        }
        return false;
    }

    static void StopFreeze()
    {
        FreezeSpawnActive = false;
        _lastZeroMs = 0;
        _stoppedLocalWaves = false;
        _stoppedLevel = "";
        GameCheats.NetNoLocalWaves(false);
        GameCheats.NetWaveSpawnsRestore();
    }
}
