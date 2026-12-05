using System;
using System.Collections.Generic;
using Godot;


public static class NetSession
{
    
    public static string RelayAddr = "localhost";
    public static int RelayPort = NetConstants.RelayDefaultPort;

    
    
    
    public static readonly string[] RegionNames = { "香港1区", "香港2区", "日本1区" };
    public static readonly string[] RegionAddrs = { "localhost", "localhost", "localhost" };
    
    public static readonly bool[] RegionReady = { true, false, false };

    public static int RegionCount { get { return RegionNames.Length; } }

    
    public static int RegionIndex()
    {
        string a = RelayAddr ?? "";
        for (int i = 0; i < RegionAddrs.Length; i++) if (RegionAddrs[i] == a) return i;
        return -1;
    }

    
    public static string CurrentRegionName()
    {
        int i = RegionIndex();
        if (i >= 0) return RegionNames[i];
        return string.IsNullOrEmpty(RelayAddr) ? "未知" : "自定义";
    }

    
    public static bool SetRegionByName(string nameOrAddr)
    {
        if (string.IsNullOrEmpty(nameOrAddr)) return false;
        string s = nameOrAddr.Trim();
        for (int i = 0; i < RegionNames.Length; i++)
        {
            if (RegionNames[i] != s) continue;
            if (!RegionReady[i]) return false;
            RelayAddr = RegionAddrs[i];
            return true;
        }
        RelayAddr = s;   
        return false;
    }

    
    public static bool SetRegionByIndex(int i)
    {
        if (i < 0 || i >= RegionNames.Length) return false;
        if (!RegionReady[i]) return false;
        RelayAddr = RegionAddrs[i];
        return true;
    }

    
    public static string RegionListText()
    {
        string s = "";
        for (int i = 0; i < RegionNames.Length; i++)
        {
            if (i > 0) s += ";";
            s += RegionNames[i] + ":" + (RegionReady[i] ? 1 : 0);
        }
        return s;
    }

    public static NetState State { get; private set; } = NetState.Offline;
    public static bool IsHost { get; private set; }
    public static string RoomCode { get; private set; } = "";
    public static string MyNick { get; private set; } = "玩家";
    public static ushort MyPlayerId { get; private set; }
    
    public static int PeerCount => Players.Count;
    
    public static readonly List<PeerInfo> Players = new List<PeerInfo>();
    
    public static readonly List<RoomInfo> RoomList = new List<RoomInfo>();
    
    public const int LobbyIdleMs = 30000;
    
    public static bool Started { get; private set; }
    
    public static uint BattleId { get; private set; }
    
    public static string HostLevelKey { get; private set; } = "";
    
    public static RoomSettings Settings { get; private set; } = new RoomSettings();
    
    public static int TtlMinutesLeft { get; private set; } = -1;

    
    
    public static bool IsBattleMode { get { return Settings != null && Settings.BattleMode; } }
    
    public static bool IsBalanceTeams { get { return Settings != null && Settings.BalanceTeams; } }

    
    public static byte MyFaction
    {
        get
        {
            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];
                if (p != null && p.Id == MyPlayerId) return p.Faction;
            }
            return NetFaction.None;
        }
    }

    
    public static int CountFaction(byte faction)
    {
        int n = 0;
        for (int i = 0; i < Players.Count; i++)
        {
            var p = Players[i];
            if (p != null && p.Faction == faction) n++;
        }
        return n;
    }

    
    
    
    public static bool SetFaction(byte faction)
    {
        if (!InRoom) { LastError = "不在房间中"; Notice(LastError); return false; }
        if (_t == null) { LastError = "连接已断开"; Notice(LastError); return false; }
        if (!IsBattleMode) { LastError = "该房间不是对战模式"; Notice(LastError); return false; }
        _t.Send(NetProto.MsgSetFaction, new BitWriter().WriteByte(faction).ToArray());
        LastError = "";
        return true;
    }

    
    
    
    static void EnsureFactionAssigned()
    {
        if (!InRoom || Started) return;
        if (!IsBattleMode) return;
        if (MyPlayerId == 0) return;
        if (MyFaction != NetFaction.None) return;
        int pc = CountFaction(NetFaction.Plant);
        int zc = CountFaction(NetFaction.Zombie);
        SetFaction(pc <= zc ? NetFaction.Plant : NetFaction.Zombie);
    }
    
    public static string LevelOverrideKey = "";
    
    public static string LevelOverrideName = "";
    
    public static string LastNotice = "";
    public static string LastError = "";
    public static string PeerDirectAddr = "";
    public const int DirectTimeoutMs = 3000;

    
    
    static RelayTransport _t;
    static DirectTransport _direct;
    static ulong _lastPingMs;
    static ulong _signalingStartMs;
    static bool _directTried;
    static uint _pingSeq;
    
    static ulong _pingSentMs;
    
    public static int PingMs { get; private set; } = -1;

    
    
    public const int StatsIntervalMs = 15_000;
    static ulong _lastStatsMs;
    
    
    public static int LiveCount { get; private set; }
    
    public static int TodayCount { get; private set; }
    static bool _wantRoomList;             
    static int _factionTimer;              
    
    static ulong _lostMs;
    static ulong _lobbyLastActiveMs;       
    static int _pendingAction;          
    static string _pendingCode = "", _pendingPass = "";

    public static event Action<string> OnChat;
    public static event Action<NetState> OnStateChanged;
    public static event Action OnSettingsChanged;
    public static event Action<string> OnNotice;
    
    public static event Action OnRoomList;

    static void SetState(NetState s)
    {
        if (!NetSessionCore.CanTransition(State, s)) { NetLog.Warn("非法状态转换 " + State + " -> " + s); return; }
        State = s;
        NetLog.Info("状态 -> " + s);
        try { OnStateChanged?.Invoke(s); } catch { }
    }

    
    
    
    
    static void ForceRoomState(NetState s)
    {
        if (State == s) return;
        if (NetSessionCore.CanTransition(State, s)) { SetState(s); return; }
        var old = State;
        State = s;
        NetLog.Warn("状态强制纠错 " + old + " -> " + s);
        try { OnStateChanged?.Invoke(s); } catch { }
    }

    static void Notice(string s)
    {
        LastNotice = s;
        NetLog.Info(s);
        try { OnNotice?.Invoke(s); } catch { }
    }

    
    public static void PostNotice(string s) { Notice(s); }

    
    
    public static bool InRoom
    {
        get { return State == NetState.Signaling || State == NetState.Direct || State == NetState.Relay || State == NetState.Playing || State == NetState.Reconnecting; }
    }

    
    public static bool InLobby { get { return State == NetState.Lobby; } }

    
    public static bool EnsureLobby()
    {
        if (InRoom || State == NetState.Lobby) return true;
        if (State == NetState.Ended) SetState(NetState.Offline);
        if (State != NetState.Offline) return false;

        var rt = new RelayTransport(RelayAddr, RelayPort);
        if (!rt.Connect()) { LastError = "无法连接中继 " + RelayAddr + ":" + RelayPort; Notice(LastError); return false; }
        _t = rt;
        IsHost = false;
        _pendingAction = 0;
        _pendingCode = ""; _pendingPass = "";
        _wantRoomList = true;
        _directTried = false;
        _direct = null;
        _lobbyLastActiveMs = Time.GetTicksMsec();
        
        
        _lastStatsMs = 0;
        _lastPingMs = 0;
        LiveCount = 0;
        TodayCount = 0;
        SetState(NetState.Lobby);
        return true;
    }

    
    public static void RequestRoomList()
    {
        _lobbyLastActiveMs = Time.GetTicksMsec();
        if (InRoom) return;
        if (State == NetState.Offline || State == NetState.Ended) { EnsureLobby(); return; }   
        if (_t == null) return;
        
        if (!Authenticated) { _wantRoomList = true; return; }   
        _t.Send(NetProto.MsgRoomListReq, new byte[0]);
    }

    
    public static void CloseLobby()
    {
        if (InRoom) return;
        try { _t?.Close(); } catch { }
        _t = null;
        _direct = null;
        _wantRoomList = false;
        if (State != NetState.Offline) SetState(NetState.Offline);
    }

    public static bool CreateRoom(string nick, RoomSettings initial = null)
    {
        if (InRoom) { LastError = "已在房间中，请先离开房间"; Notice(LastError); return false; }
        IsHost = true;
        MyNick = PeerListCodec.Shorten(string.IsNullOrEmpty(nick) ? "房主" : nick);
        var want = initial ?? new RoomSettings();

        
        if (State == NetState.Lobby && _t != null && Authenticated)
        {
            Settings = want;
            _directTried = false;
            _t.Send(NetProto.MsgRoomCreateReq, new BitWriter().WriteByte((byte)Settings.MaxPlayers).WriteStr(MyNick).ToArray());
            _signalingStartMs = Time.GetTicksMsec();
            SetState(NetState.Signaling);
            return true;
        }

        Leave();
        
        
        
        if (State == NetState.Ended) SetState(NetState.Offline);
        Settings = want;
        var rt = new RelayTransport(RelayAddr, RelayPort);
        if (!rt.Connect()) { LastError = "无法连接中继 " + RelayAddr + ":" + RelayPort; Notice(LastError); return false; }
        _t = rt;
        SetState(NetState.Signaling);
        _pendingAction = 1;
        _pendingCode = ""; _pendingPass = "";
        _directTried = false;
        return true;
    }

    public static bool JoinRoom(string code, string nick, string password = "")
    {
        if (InRoom) { LastError = "已在房间中，请先离开房间"; Notice(LastError); return false; }
        IsHost = false;
        MyNick = PeerListCodec.Shorten(string.IsNullOrEmpty(nick) ? "玩家" : nick);
        string wantCode = (code ?? "").Trim();
        string wantPass = password ?? "";

        
        if (State == NetState.Lobby && _t != null && Authenticated)
        {
            RoomCode = wantCode;
            _pendingCode = wantCode; _pendingPass = wantPass;
            _t.Send(NetProto.MsgRoomJoinReq, new BitWriter().WriteStr(wantCode).WriteStr(MyNick).WriteStr(wantPass).ToArray());
            _signalingStartMs = Time.GetTicksMsec();
            SetState(NetState.Signaling);
            return true;
        }

        Leave();
        if (State == NetState.Ended) SetState(NetState.Offline);   
        RoomCode = wantCode;
        _pendingCode = wantCode;
        _pendingPass = wantPass;
        _directTried = false;
        var rt = new RelayTransport(RelayAddr, RelayPort);
        if (!rt.Connect()) { LastError = "无法连接中继 " + RelayAddr + ":" + RelayPort; Notice(LastError); return false; }
        _t = rt;
        SetState(NetState.Signaling);
        _pendingAction = 2;
        return true;
    }

    public static void Leave()
    {
        try { if (_t != null && State != NetState.Offline && State != NetState.Ended) _t.Send(NetProto.MsgRoomLeave, new byte[0]); } catch { }
        try { _t?.Close(); } catch { }
        try { _direct?.Close(); } catch { }
        _t = null;
        _direct = null;
        RoomCode = "";
        MyPlayerId = 0;
        Players.Clear();
        Started = false;
        BattleId = 0;
        HostLevelKey = "";
        _wantRoomList = false;
        NetCursor.Reset();
        _pendingAction = 0;
        TtlMinutesLeft = -1;
        Settings = new RoomSettings();
        LevelOverrideKey = "";
        LevelOverrideName = "";
        CheatPolicy.Reset();
        NetBattle.Reset();
        NetLevelShare.Reset();       
        _lastKeyDistributeMask = 0;
        if (State != NetState.Offline && State != NetState.Ended) SetState(NetState.Ended);
    }

    
    public static void Reset()
    {
        Leave();
        if (State == NetState.Ended) SetState(NetState.Offline);
    }

    

    
    static int _lastKeyDistributeMask;

    
    static byte[] HostPublicKey()
    {
        for (int i = 0; i < Players.Count; i++)
        {
            var p = Players[i];
            if (p != null && p.IsHost && p.PublicKey != null && p.PublicKey.Length == 32) return p.PublicKey;
        }
        return null;
    }

    
    public static string RoomKeyFingerprint
        => _t != null && _t.Secure != null ? _t.Secure.RoomFingerprint : "";

    
    public static bool E2eReady => _t != null && _t.Secure != null && _t.Secure.HasRoomKey;

    
    
    
    
    static void DistributeRoomKey()
    {
        if (!IsHost || _t == null || State == NetState.Offline) return;
        var sec = _t.Secure;
        if (sec == null) return;
        if (!sec.HasRoomKey) sec.CreateRoomKey();

        int mask = 0;
        for (int i = 0; i < Players.Count; i++)
        {
            var p = Players[i];
            if (p == null || p.Id == MyPlayerId) continue;
            if (p.PublicKey == null || p.PublicKey.Length != 32) continue;
            mask |= 1 << (p.Id & 31);
        }
        if (mask == 0 || mask == _lastKeyDistributeMask) return;
        _lastKeyDistributeMask = mask;

        int sent = 0;
        for (int i = 0; i < Players.Count; i++)
        {
            var p = Players[i];
            if (p == null || p.Id == MyPlayerId) continue;
            if (p.PublicKey == null || p.PublicKey.Length != 32) continue;
            var wrapped = sec.WrapRoomKeyFor(p.PublicKey);
            if (wrapped == null) continue;
            try { _t.Send(NetProto.MsgRoomKeyWrap, wrapped); sent++; } catch { }
        }
        if (sent > 0)
            NetLog.Info("房间密钥已分发 " + sent + " 份（指纹 " + sec.RoomFingerprint + "）");
    }
    public static void SendRoomSettings(RoomSettings s)
    {
        if (!IsHost || _t == null) return;
        Settings = s ?? new RoomSettings();
        _t.Send(NetProto.MsgSetRoomSettings, RoomSettingsCodec.Write(Settings));
        
        CheatPolicy.Apply(Settings);
        try { OnSettingsChanged?.Invoke(); } catch { }
    }

    public static void KickPlayer(ushort id)
    {
        if (!IsHost || _t == null) return;
        _t.Send(NetProto.MsgKick, new BitWriter().WriteU16(id).ToArray());
    }

    public static void RequestCloseRoom()
    {
        if (!IsHost || _t == null) return;
        _t.Send(NetProto.MsgRoomClosed, new byte[0]);
    }

    
    public static void BroadcastState(byte[] payload)
    {
        if (!IsHost || _t == null) return;
        _t.Send(NetProto.MsgStateSync, payload);
    }

    
    public static void BroadcastEntities(byte[] payload)
    {
        if (!IsHost || _t == null) return;
        _t.Send(NetProto.MsgEntitySnapshot, payload);
    }

    
    public static void BroadcastRelayData(byte[] payload)
    {
        if (!IsHost || _t == null) return;
        _t.Send(NetProto.MsgRelayData, payload);
    }

    
    
    public static void SendSync(byte[] payload)
    {
        if (!InRoom) return;
        var t = Active();
        if (t == null) return;
        t.Send(NetProto.MsgRelayData, payload);
    }

    
    public static bool StartBattle(string levelKey)
    {
        if (!IsHost) { Notice("只有房主可以开始对局"); return false; }
        if (!InRoom || _t == null) { Notice("未在房间中，无法开始对局"); return false; }
        if (Started) { Notice("对局已开始，不能重复开始"); return false; }
        _t.Send(NetProto.MsgBattleStart, new BitWriter().WriteStr(levelKey ?? "").ToArray());
        return true;
    }

    
    public static void EndBattle()
    {
        if (!IsHost || _t == null || !Started) return;
        _t.Send(NetProto.MsgBattleEnd, new byte[0]);
    }

    
    
    
    
    
    public static void SendCursor(int fx, int fy)
    {
        if (!InRoom) return;
        var t = Active();
        if (t == null) return;
        t.Send(NetProto.MsgCursor,
            new BitWriter().WriteU16(MyPlayerId)
                          .WriteU32(unchecked((uint)fx))
                          .WriteU32(unchecked((uint)fy)).ToArray());
    }

    public static void SendChat(string text)
    {
        if (string.IsNullOrEmpty(text)) return;
        if (text.Length > NetConstants.MaxChatBytes) text = text.Substring(0, NetConstants.MaxChatBytes);
        var t = Active();
        if (t == null) { NetLog.Warn("未联机，无法发送聊天"); return; }
        t.Send(NetProto.MsgChat, new BitWriter().WriteStr(text).ToArray());
    }

    
    static RelayTransport Active()
    {
        return _t;
    }

    public static string ChannelName()
    {
        return _t != null ? "中继" : "无";
    }

    public static bool Authenticated
    {
        get { return _t != null && _t.Authenticated; }
    }

    
    public static void Tick(Node root)
    {
        if (_t == null) return;
        _t.Poll();

        
        if (_pendingAction != 0 && Authenticated)
        {
            int act = _pendingAction;
            _pendingAction = 0;
            if (act == 1)
                _t.Send(NetProto.MsgRoomCreateReq, new BitWriter().WriteByte((byte)Settings.MaxPlayers).WriteStr(MyNick).ToArray());
            else
                _t.Send(NetProto.MsgRoomJoinReq, new BitWriter().WriteStr(_pendingCode).WriteStr(MyNick).WriteStr(_pendingPass).ToArray());
            _signalingStartMs = Time.GetTicksMsec();
        }

        foreach (var kv in _t.Drain())
        {
            var r = new BitReader(kv.Value);
            switch (kv.Key)
            {
                case NetProto.MsgRoomCreateRes:
                {
                    byte ok = r.ReadByte();
                    uint roomId = r.ReadU32();
                    ushort pid = r.ReadU16();
                    RoomCode = r.ReadStr();
                    if (ok == 0)
                    {
                        MyPlayerId = pid;
                        LastError = "";
                        Notice("房间已创建 code=" + RoomCode + " roomId=" + roomId + " myId=" + pid);
                        ForceRoomState(NetState.Signaling);   
                        
                        CheatPolicy.Apply(Settings ?? new RoomSettings());
                        
                        
                        
                        
                        SendRoomSettings(Settings ?? new RoomSettings());
                    }
                    else { LastError = "建房失败 code=" + ok; Notice(LastError); SetState(NetState.Ended); }
                    break;
                }
                case NetProto.MsgRoomJoinRes:
                {
                    byte ok = r.ReadByte();
                    ushort pid = r.ReadU16();
                    RoomCode = r.ReadStr();
                    if (ok == 0)
                    {
                        MyPlayerId = pid;
                        LastError = "";
                        
                        Notice("加入成功：房间 " + RoomCode);
                        ForceRoomState(NetState.Signaling);   
                    }
                    else
                    {
                        LastError = ok == NetProto.ErrBadPass ? "房间口令错误" : (ok == NetProto.ErrFull ? "房间已满或禁止中途加入" : "加入失败 code=" + ok);
                        Notice(LastError);
                        SetState(NetState.Ended);
                    }
                    break;
                }
                case NetProto.MsgRoomSettings:
                {
                    Settings = RoomSettingsCodec.Read(kv.Value);
                    TtlMinutesLeft = Settings.TtlMinutes;
                    CheatPolicy.Apply(Settings);
                    try { OnSettingsChanged?.Invoke(); } catch { }
                    break;
                }
                case NetProto.MsgPeerJoined:
                {
                    ushort id = r.ReadU16();
                    string nick = r.ReadStr();
                    Notice("玩家加入 id=" + id + " " + nick);
                    break;
                }
                case NetProto.MsgPeerLeft:
                {
                    ushort id = r.ReadU16();
                    Notice("玩家离开 id=" + id);
                    break;
                }
                case NetProto.MsgChat:
                {
                    string s = r.ReadStr();
                    NetLog.Info("[聊天] " + s);
                    try { OnChat?.Invoke(s); } catch { }
                    break;
                }
                case NetProto.MsgRoomClosingSoon:
                {
                    TtlMinutesLeft = r.ReadByte();
                    Notice("房主设定的存活时间即将结束：" + TtlMinutesLeft + " 分钟后房间自动销毁");
                    break;
                }
                case NetProto.MsgRoomClosed:
                {
                    byte reason = r.ReadByte();
                    string why = r.ReadStr();
                    Notice("房间已销毁：" + why);
                    CheatPolicy.Reset();
                    SetState(NetState.Ended);
                    break;
                }
                case NetProto.MsgKick:
                {
                    byte reason = r.ReadByte();
                    string why = r.ReadStr();
                    Notice("你已被移出房间：" + why);
                    CheatPolicy.Reset();
                    SetState(NetState.Ended);
                    break;
                }
                case NetProto.MsgStateSync:
                {
                    NetBattle.OnStateSync(kv.Value);
                    break;
                }
                case NetProto.MsgEntitySnapshot:
                {
                    NetMirror.OnSnapshot(kv.Value);
                    break;
                }
                case NetProto.MsgRelayData:
                {
                    
                    byte sub = (kv.Value != null && kv.Value.Length > 0) ? kv.Value[0] : (byte)0;
                    if (sub == NetProto.SyncReady)
                    {
                        var rr = new BitReader(kv.Value);
                        rr.ReadByte();
                        ushort rid = rr.ReadU16();
                        bool rdy = rr.ReadByte() != 0;
                        NetGate.OnReady(rid, rdy);
                    }
                    else if (sub == NetProto.SyncSun)
                    {
                        var sr = new BitReader(kv.Value);
                        sr.ReadByte();
                        NetSun.OnRemote(sr);
                    }
                    else if (sub == NetProto.SyncLevelFile)
                    {
                        var lr = new BitReader(kv.Value);
                        lr.ReadByte();
                        NetLevelShare.OnRemote(lr);
                    }
                    else if (sub == NetProto.SyncLevelAsk)
                    {
                        var ar = new BitReader(kv.Value);
                        ar.ReadByte();
                        NetLevelShare.OnRemoteAsk(ar);
                    }
                    else
                    {
                        NetMirror.OnSync(kv.Value);
                    }
                    break;
                }
                case NetProto.MsgPong:
                {
                    
                    uint seq = r.ReadU32();
                    if (seq == _pingSeq && _pingSentMs > 0)
                    {
                        ulong nowMs = Time.GetTicksMsec();
                        if (nowMs >= _pingSentMs)
                        {
                            long rtt = (long)(nowMs - _pingSentMs);
                            if (rtt >= 0 && rtt < 60000) PingMs = (int)rtt;
                        }
                    }
                    break;
                }
                case NetProto.MsgStatsRes:
                {
                    
                    LiveCount = (int)r.ReadU32();
                    TodayCount = (int)r.ReadU32();
                    break;
                }
                case NetProto.MsgPlayerList:
                {
                    var list = PeerListCodec.Read(kv.Value);
                    int before = Players.Count;
                    Players.Clear();
                    Players.AddRange(list);
                    if (IsHost) DistributeRoomKey();
                    
                    
                    if (IsHost && list.Count > before && Started && HostLevelKey.Length > 0)
                        NetLevelShare.StartPush(HostLevelKey);
                    break;
                }
                case NetProto.MsgRoomKeyWrap:
                {
                    
                    if (IsHost || !InRoom || _t == null) break;
                    byte[] hostPub = HostPublicKey();
                    if (hostPub == null) { NetLog.Warn("尚未拿到房主公钥，忽略房间密钥包裹"); break; }
                    if (_t.Secure.UnwrapRoomKeyFrom(hostPub, kv.Value))
                    {
                        
                        Notice("加入成功，已开启加密联机");
                    }
                    else
                    {
                        NetLog.Warn("房间密钥包裹解开失败（可能不是发给本机）");
                    }
                    break;
                }
                case NetProto.MsgRoomList:
                {
                    var list = RoomListCodec.Read(kv.Value);
                    RoomList.Clear();
                    RoomList.AddRange(list);
                    if (State == NetState.Lobby) _lobbyLastActiveMs = Time.GetTicksMsec();
                    try { OnRoomList?.Invoke(); } catch { }
                    break;
                }
                case NetProto.MsgBattleStart:
                {
                    BattleId = r.ReadU32();
                    HostLevelKey = r.ReadStr();
                    Started = true;
                    NetCursor.MarkBattleStarted();
                    NetBattle.OnBattleStart();
                    break;
                }
                case NetProto.MsgBattleEnd:
                {
                    BattleId = r.ReadU32();
                    Started = false;
                    NetBattle.OnBattleEnd();
                    Notice("房主已结束对局");
                    break;
                }
                case NetProto.MsgCursor:
                {
                    ushort cid = r.ReadU16();
                    int fx = unchecked((int)r.ReadU32());
                    int fy = unchecked((int)r.ReadU32());
                    NetCursor.OnRemoteCursor(cid, fx, fy);
                    break;
                }
                case NetProto.MsgSignalFrom:
                {
                    ushort from = r.ReadU16();
                    string addr = r.ReadStr();
                    PeerDirectAddr = addr;
                    NetLog.Info("收到信令 from=" + from + " addr=" + addr);
                    break;
                }
                case NetProto.MsgError:
                {
                    byte code = r.ReadByte();
                    string msg = r.ReadStr();
                    LastError = "中继错误 " + code + "：" + msg;
                    NetLog.Warn(LastError);
                    break;
                }
            }
        }

        
        ulong now = Time.GetTicksMsec();
        if (State == NetState.Signaling && !_directTried && !string.IsNullOrEmpty(PeerDirectAddr))
        {
            _directTried = true;
            try { _direct?.Close(); } catch { }
            _direct = new DirectTransport();
            if (_direct.ConnectToHost(PeerDirectAddr))
                NetLog.Info("尝试直连 " + PeerDirectAddr + ":" + NetConstants.DirectPort);
            else { _direct = null; }
        }
        if (State == NetState.Signaling && _direct != null && _direct.IsConnected)
        {
            SetState(NetState.Direct);
            NetLog.Info("直连已建立，切换为直连通道");
        }
        else if (State == NetState.Signaling && now - _signalingStartMs >= DirectTimeoutMs)
        {
            ForceRoomState(NetSessionCore.NextOnDirectTimeout(State, relayAvailable: _t != null));
            if (State == NetState.Relay)
            {
                NetLog.Info("直连未建立，使用中继通道");
                try { _direct?.Close(); } catch { }
                _direct = null;
            }
        }

        
        
        if (State == NetState.Ended && _t != null && _pendingAction == 0)
        {
            bool alive = false;
            try { alive = _t.IsConnected; } catch { }
            if (alive)
            {
                NetLog.Warn("状态自愈：连接仍在线，Ended -> Lobby");
                ForceRoomState(NetState.Lobby);
            }
        }

        
        if (_wantRoomList && Authenticated && !InRoom && _t != null)
        {
            _wantRoomList = false;
            _t.Send(NetProto.MsgRoomListReq, new byte[0]);
        }

        
        
        if (State == NetState.Relay && _t != null && ++_factionTimer >= 300)
        {
            _factionTimer = 0;
            EnsureFactionAssigned();
        }
        if (State == NetState.Lobby && _t != null && now - _lobbyLastActiveMs > LobbyIdleMs)
        {
            NetLog.Info("大厅空闲超时，断开中继连接");
            CloseLobby();
        }

        
        
        
        if (Authenticated && now - _lastPingMs >= 1000)
        {
            _lastPingMs = now;
            _pingSentMs = now;
            _t.Send(NetProto.MsgPing, new BitWriter().WriteU32(++_pingSeq).ToArray());
        }

        
        
        
        
        if (Authenticated && now - _lastStatsMs >= StatsIntervalMs)
        {
            _lastStatsMs = now;
            _t.Send(NetProto.MsgStatsReq, new byte[0]);
        }

        
        
        if (Authenticated && (State == NetState.Relay || State == NetState.Playing) && _t != null)
        {
            bool alive = false;
            try { alive = _t.IsConnected; } catch { }
            if (alive) _lostMs = 0;
            else if (_lostMs == 0) _lostMs = now;
            else if (now - _lostMs > 2000)
            {
                _lostMs = 0;
                NetLog.Warn("掉线：与中继的连接已断开 State=" + State + " " + NetBudget.Describe());
                Notice("与中继的连接已断开（网络中断，或被服务端限流踢出）");
                Leave();
            }
        }

        
        CheatPolicy.Tick(now);

        
        NetBattle.HostTick(now);
    }
}
