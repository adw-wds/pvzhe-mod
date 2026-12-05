
public class RoomSettings
{
    
    
    public const byte MaxTtlMinutes = 120;

    public byte MaxPlayers = 4;
    
    public bool AllowCheats = true;
    
    
    
    public uint CheatMask = RoomSettingsCodec.MaskBits;
    
    public byte TtlMinutes = 120;
    public bool AllowLateJoin = true;
    
    public bool AuthoritySync = true;
    
    
    
    
    
    
    
    public bool BattleMode;
    
    public bool BalanceTeams = true;
    public string Password = "";
    public string IpWhitelist = "";

    public RoomSettings Clone()
    {
        return new RoomSettings
        {
            MaxPlayers = MaxPlayers,
            AllowCheats = AllowCheats,
            CheatMask = CheatMask,
            TtlMinutes = TtlMinutes,
            AllowLateJoin = AllowLateJoin,
            AuthoritySync = AuthoritySync,
            BattleMode = BattleMode,
            BalanceTeams = BalanceTeams,
            Password = Password ?? "",
            IpWhitelist = IpWhitelist ?? ""
        };
    }
}


public static class CheatBits
{
    public const uint Resource = 1u << 0;    
    public const uint FreeCard = 1u << 1;    
    public const uint PlantPower = 1u << 2;  
    public const uint ZombieCtl = 1u << 3;   
    public const uint Invincible = 1u << 4;  
    public const uint AutoFire = 1u << 5;    
    public const uint Trick = 1u << 6;       
    public const uint RandomEnv = 1u << 7;   
    public const uint Fun = 1u << 8;         
    public const uint BulletMods = 1u << 9;  
    public const uint Clear = 1u << 10;      
    public const uint Info = 1u << 11;       
    public const uint Misc = 1u << 12;       
    public const uint Console = 1u << 13;    
    public const uint Advanced = 1u << 14;   
    
    public const uint All = 0x3FFFFFFFu;
}


public static class CheatNames
{
    public static readonly uint[] Order = {
        CheatBits.Resource, CheatBits.FreeCard, CheatBits.PlantPower, CheatBits.ZombieCtl,
        CheatBits.Invincible, CheatBits.AutoFire, CheatBits.Trick, CheatBits.RandomEnv,
        CheatBits.Fun, CheatBits.BulletMods, CheatBits.Clear, CheatBits.Info,
        CheatBits.Misc, CheatBits.Console, CheatBits.Advanced
    };

    public static string Of(uint bit)
    {
        if (bit == CheatBits.Resource) return "资源无限";
        if (bit == CheatBits.FreeCard) return "卡牌便利";
        if (bit == CheatBits.PlantPower) return "植物强化";
        if (bit == CheatBits.ZombieCtl) return "僵尸控制";
        if (bit == CheatBits.Invincible) return "无敌免失败";
        if (bit == CheatBits.AutoFire) return "自动开火";
        if (bit == CheatBits.Trick) return "刷出物篡改";
        if (bit == CheatBits.RandomEnv) return "随机环境";
        if (bit == CheatBits.Fun) return "趣味作弊";
        if (bit == CheatBits.BulletMods) return "子弹强化";
        if (bit == CheatBits.Clear) return "清理与透视";
        if (bit == CheatBits.Info) return "情报与解锁";
        if (bit == CheatBits.Misc) return "其他便捷";
        if (bit == CheatBits.Console) return "原生控制台";
        if (bit == CheatBits.Advanced) return "高级覆盖";
        return "未知";
    }
}






public static class RoomSettingsCodec
{
    
    public const uint ModeBattle = 1u << 30;
    
    public const uint ModeBalance = 1u << 31;
    
    public const uint MaskBits = 0x3FFFFFFFu;

    public static byte[] Write(RoomSettings s, byte flags = 0)
    {
        s = s ?? new RoomSettings();
        var w = new BitWriter();
        w.WriteByte(flags);
        w.WriteByte(s.MaxPlayers);
        w.WriteByte((byte)(s.AllowCheats ? 1 : 0));
        
        uint mask = (s.CheatMask & MaskBits);
        if (s.BattleMode) mask |= ModeBattle;
        if (s.BalanceTeams) mask |= ModeBalance;
        w.WriteU32(mask);
        w.WriteByte(s.TtlMinutes);
        w.WriteByte((byte)(s.AllowLateJoin ? 1 : 0));
        w.WriteByte((byte)(s.AuthoritySync ? 1 : 0));
        w.WriteStr(s.Password ?? "");
        w.WriteStr(s.IpWhitelist ?? "");
        return w.ToArray();
    }

    public static RoomSettings Read(byte[] payload)
    {
        var s = new RoomSettings();
        var r = new BitReader(payload);
        r.ReadByte();                                  
        s.MaxPlayers = r.ReadByte();
        s.AllowCheats = r.ReadByte() != 0;
        uint mask = r.ReadU32();
        s.BattleMode = (mask & ModeBattle) != 0;
        s.BalanceTeams = (mask & ModeBalance) != 0;
        s.CheatMask = mask & MaskBits;
        s.TtlMinutes = r.ReadByte();
        s.AllowLateJoin = r.ReadByte() != 0;
        s.AuthoritySync = r.ReadByte() != 0;
        s.Password = r.ReadStr();
        s.IpWhitelist = r.ReadStr();
        return s;
    }
}


public static class RoomSettingsFlags
{
    public const byte Full = 0;        
    public const byte Patch = 1;       
}
