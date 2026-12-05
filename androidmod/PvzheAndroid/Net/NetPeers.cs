using System.Collections.Generic;


public class PeerInfo
{
    public ushort Id;
    public string Nick = "";
    
    public byte Color;
    public bool IsHost;
    
    public byte[] PublicKey;
    
    public byte Faction;

    public PeerInfo Clone()
    {
        return new PeerInfo { Id = Id, Nick = Nick, Color = Color, IsHost = IsHost, PublicKey = PublicKey, Faction = Faction };
    }
}


public static class NetFaction
{
    public const byte None = 0;
    public const byte Plant = 1;
    public const byte Zombie = 2;

    public static string Name(byte f)
    {
        if (f == Plant) return "植物方";
        if (f == Zombie) return "僵尸方";
        return "未选";
    }
}


public static class PeerListCodec
{
    public const byte FlagHost = 1;
    
    
    public const byte FactionMask = 0x06;
    public const int FactionShift = 1;

    public static byte[] Write(List<PeerInfo> players)
    {
        var w = new BitWriter();
        int n = players?.Count ?? 0;
        if (n > NetConstants.MaxPlayers) n = NetConstants.MaxPlayers;
        w.WriteByte((byte)n);
        for (int i = 0; i < n; i++)
        {
            var p = players[i] ?? new PeerInfo();
            w.WriteU16(p.Id);
            byte fl = (byte)(p.IsHost ? FlagHost : 0);
            fl |= (byte)((p.Faction & 0x03) << FactionShift);
            w.WriteByte(fl);
            w.WriteByte(p.Color);
            int kl = (p.PublicKey != null && p.PublicKey.Length == 32) ? 32 : 0;
            w.WriteByte((byte)kl);
            if (kl > 0) w.WriteBytes(p.PublicKey);
            w.WriteStr(Shorten(p.Nick));
        }
        return w.ToArray();
    }

    public static List<PeerInfo> Read(byte[] payload)
    {
        var list = new List<PeerInfo>();
        var r = new BitReader(payload);
        int n = r.ReadByte();
        for (int i = 0; i < n; i++)
        {
            var p = new PeerInfo();
            p.Id = r.ReadU16();
            byte flags = r.ReadByte();
            p.Color = r.ReadByte();
            int kl = r.ReadByte();
            if (kl > 0) p.PublicKey = r.ReadBytes(kl);
            p.Nick = r.ReadStr();
            p.IsHost = (flags & FlagHost) != 0;
            p.Faction = (byte)((flags & FactionMask) >> FactionShift);
            list.Add(p);
        }
        return list;
    }

    
    public static string Shorten(string nick)
    {
        if (string.IsNullOrEmpty(nick)) return "玩家";
        string s = nick.Trim();
        if (s.Length > NetConstants.MaxNickChars) s = s.Substring(0, NetConstants.MaxNickChars);
        return s;
    }
}


public static class PeerColors
{
    
    public static readonly uint[] Palette = {
        0xFF6B6B, 
        0x4DACFF, 
        0x06D6A0, 
        0xFFD166, 
        0xC77DFF, 
        0xFF9F1C, 
        0x2EC4B6, 
        0xF72585  
    };

    public const int Count = 8;

    
    public static void GetRgb(byte slot, out float r, out float g, out float b)
    {
        uint c = Palette[slot % Count];
        r = ((c >> 16) & 0xFF) / 255f;
        g = ((c >> 8) & 0xFF) / 255f;
        b = (c & 0xFF) / 255f;
    }
}
