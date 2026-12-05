
public static class NetConstants
{
    
    
    
    
    
    
    public const ushort ProtoVer = 3;   
    public const int DirectPort = 22999;
    public const int RelayDefaultPort = 8231;
    
    public const int MaxFrame = 4096;
    public const int MaxChatBytes = 200;
    
    public const int MaxPlayers = 8;
    
    public const int MaxNickChars = 12;

    
    public const string ServerToken = "CHANGE_ME_RELAY_TOKEN";

    
    public const int RateLimitPerSec = 60;      
    public const int RateBurst = 120;           
    public const int MaxConnPerIp = 4;          
    
    public const int MaxConnPerMinPerIp = 15;   
    public const int MaxTotalConn = 400;        
    public const int MaxRoomOpsPerMinPerIp = 5; 
    public const int ConnRateWindowSec = 60;    
    public const int ViolationLimit = 20;       
    public const int ViolationWindowSec = 60;
    public const int IpCooldownSec = 300;       
    public const int HeartbeatTimeoutSec = 15;  
    public const int DefaultRoomTtlMinutes = 120;
    public const int RoomClosingSoonSec = 300;  
    public const int ScanIntervalMs = 5000;     
}


public static class NetProto
{
    
    public const byte EncPlain = 0;   
    public const byte EncLink = 1;    
    public const byte EncE2e = 2;     

    
    public const byte MsgAuthChallenge = 0x00;
    public const byte MsgRoomCreateReq = 0x01;
    public const byte MsgRoomCreateRes = 0x02;
    public const byte MsgRoomJoinReq = 0x03;
    public const byte MsgRoomJoinRes = 0x04;
    public const byte MsgRoomLeave = 0x05;
    public const byte MsgPeerJoined = 0x06;
    public const byte MsgPeerLeft = 0x07;
    public const byte MsgSetRoomSettings = 0x08;   
    public const byte MsgRoomSettings = 0x09;      
    public const byte MsgRoomClosed = 0x0A;        
    public const byte MsgRoomClosingSoon = 0x0B;   
    public const byte MsgKick = 0x0C;              
    public const byte MsgKeyExchange = 0x0D;       
    public const byte MsgRoomKeyWrap = 0x0E;       
    public const byte MsgAuthResponse = 0x0F;
    public const byte MsgSignalTo = 0x10;
    public const byte MsgSignalFrom = 0x11;
    public const byte MsgClientReport = 0x12;      
    public const byte MsgCorrectState = 0x13;      
    public const byte MsgStateSync = 0x18;         
    public const byte MsgBattleStart = 0x19;       
    public const byte MsgPlayerList = 0x1A;        
    public const byte MsgBattleEnd = 0x1B;         
    public const byte MsgEntitySnapshot = 0x1C;    
    public const byte MsgCursor = 0x1D;            
    public const byte MsgRoomListReq = 0x1E;       
    public const byte MsgRoomList = 0x1F;          
    public const byte MsgRelayData = 0x20;
    public const byte MsgRelayDataTo = 0x21;
    
    
    
    public const byte MsgStatsReq = 0x22;          
    public const byte MsgStatsRes = 0x23;          
    
    public const byte MsgSetFaction = 0x24;        
    

    
    
    
    
    
    
    
    
    
    
    
    
    public const byte SyncSpawn = 0x01;
    public const byte SyncDead = 0x02;
    public const byte SyncReady = 0x03;
    public const byte SyncSun = 0x04;
    public const byte SyncLevelFile = 0x05;
    public const byte SyncLevelAsk = 0x06;
    public const byte MsgPing = 0x30;
    public const byte MsgPong = 0x31;
    public const byte MsgChat = 0x40;
    public const byte MsgError = 0x7F;

    
    public const byte ErrProto = 1;
    public const byte ErrNoRoom = 2;
    public const byte ErrFull = 3;
    public const byte ErrBadCode = 4;
    public const byte ErrNotInRoom = 5;
    public const byte ErrAuth = 6;
    public const byte ErrBadPass = 7;
    public const byte ErrRateLimited = 8;
    public const byte ErrIpLimit = 9;
    public const byte ErrBattleStarted = 10;   
    public const byte ErrNotHost = 11;         
    
    public const byte ErrNotBattleMode = 12;   
    public const byte ErrFactionBalance = 13;  
    public const byte ErrFactionLocked = 14;   

    
    public const byte CloseExpired = 1;      
    public const byte CloseHostClosed = 2;   
    public const byte CloseEmpty = 3;        
    public const byte CloseShutdown = 4;     

    
    public const byte KickByHost = 1;
    public const byte KickCheat = 2;
    public const byte KickViolation = 3;

    
    public static byte[] Frame(byte type, byte enc, byte[] payload)
    {
        int total = 2 + (payload?.Length ?? 0);
        var o = new byte[4 + total];
        o[0] = (byte)total; o[1] = (byte)(total >> 8); o[2] = (byte)(total >> 16); o[3] = (byte)(total >> 24);
        o[4] = type;
        o[5] = enc;
        if (payload != null && payload.Length > 0) System.Array.Copy(payload, 0, o, 6, payload.Length);
        return o;
    }

    
    public static bool TryParseFrame(byte[] buf, out byte type, out byte enc, out byte[] payload, out int consumed)
    {
        type = 0; enc = 0; payload = null; consumed = 0;
        if (buf == null || buf.Length < 6) return false;
        uint total = (uint)(buf[0] | (buf[1] << 8) | (buf[2] << 16) | (buf[3] << 24));
        if (total < 2 || total > NetConstants.MaxFrame) return false;
        if (buf.Length < 4 + total) return false;
        type = buf[4];
        enc = buf[5];
        payload = new byte[total - 2];
        if (payload.Length > 0) System.Array.Copy(buf, 6, payload, 0, payload.Length);
        consumed = (int)(4 + total);
        return true;
    }
}
