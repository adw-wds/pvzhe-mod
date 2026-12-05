using System.Collections.Generic;





public class RoomInfo
{
    public string Code = "";
    public string HostNick = "";
    public byte Players;
    public byte Max;
    public bool Started;
    public bool NeedPass;
    
    public bool AllowCheats = true;
    
    public ushort TtlMinutesLeft;

    public bool Joinable { get { return !Started && Players < Max; } }
}


public static class RoomListCodec
{
    public const byte FlagStarted = 1;
    public const byte FlagNeedPass = 2;
    public const byte FlagNoCheats = 4;
    public const ushort TtlUnlimited = 0xFFFF;

    
    public const int MaxRoomsPerFrame = 48;

    public static byte[] Write(List<RoomInfo> rooms)
    {
        var w = new BitWriter();
        int n = rooms?.Count ?? 0;
        if (n > MaxRoomsPerFrame) n = MaxRoomsPerFrame;
        w.WriteByte((byte)n);
        for (int i = 0; i < n; i++)
        {
            var r = rooms[i] ?? new RoomInfo();
            w.WriteStr(r.Code ?? "");
            w.WriteStr(PeerListCodec.Shorten(r.HostNick));
            w.WriteByte(r.Players);
            w.WriteByte(r.Max);
            byte flags = 0;
            if (r.Started) flags |= FlagStarted;
            if (r.NeedPass) flags |= FlagNeedPass;
            if (!r.AllowCheats) flags |= FlagNoCheats;
            w.WriteByte(flags);
            w.WriteU16(r.TtlMinutesLeft);
        }
        return w.ToArray();
    }

    public static List<RoomInfo> Read(byte[] payload)
    {
        var list = new List<RoomInfo>();
        var r = new BitReader(payload);
        int n = r.ReadByte();
        for (int i = 0; i < n; i++)
        {
            var info = new RoomInfo();
            info.Code = r.ReadStr();
            info.HostNick = r.ReadStr();
            info.Players = r.ReadByte();
            info.Max = r.ReadByte();
            byte flags = r.ReadByte();
            info.Started = (flags & FlagStarted) != 0;
            info.NeedPass = (flags & FlagNeedPass) != 0;
            info.AllowCheats = (flags & FlagNoCheats) == 0;
            info.TtlMinutesLeft = r.ReadU16();
            list.Add(info);
        }
        return list;
    }
}
