using System;
using System.Text.RegularExpressions;

namespace PvzheMod.Mod;










public sealed class ModPatchDecl
{
    public string Hook = "";
    public string Kind = "";
    public string TargetType = "";
    public string TargetMethod = "";
    public bool PassArgs;
    public int ArgCount;
    public int Seq = ModSeqFloor;
    public bool Required;
    public int ConstI;
    public string Note = "";

    
    public const int ModSeqFloor = 100;

    
    public const int MaxArgs = 8;

    static readonly Regex HookRx = new Regex("^[a-z0-9._-]{1,64}$", RegexOptions.Compiled);

    static readonly string[] KnownKinds =
    {
        "BeforeCall", "AfterCall",
        "GateReturnTrue", "GateReturnFalse", "GateReturnZero", "GateReturnConst",
    };

    
    public string Validate()
    {
        if (string.IsNullOrEmpty(Hook)) return "[PvzMod] 声明补丁缺少 hook";
        if (!HookRx.IsMatch(Hook)) return "[PvzMod] hook 名非法（只允许 a-z0-9._- ，≤64）: " + Hook;

        var kind = NormalizeKind(Kind);
        if (kind == null) return "[PvzMod] 未知 kind: " + Kind;

        if (string.IsNullOrEmpty(TargetType)) return "[PvzMod] 声明补丁缺少 targetType";
        if (string.IsNullOrEmpty(TargetMethod)) return "[PvzMod] 声明补丁缺少 targetMethod";

        if (Seq < ModSeqFloor)
            return "[PvzMod] seq 必须 ≥" + ModSeqFloor + "（0-" + (ModSeqFloor - 1) + " 是内置保留区）: " + Seq;

        if (PassArgs)
        {
            if (kind != "BeforeCall" && kind != "AfterCall")
                return "[PvzMod] " + kind + " 不支持 passArgs（只有 BeforeCall/AfterCall 支持）";
            if (ArgCount < 0 || ArgCount > MaxArgs)
                return "[PvzMod] argCount 必须在 0.." + MaxArgs + ": " + ArgCount;
        }
        else if (ArgCount != 0)
        {
            return "[PvzMod] passArgs=false 时不应指定 argCount";
        }

        return null;
    }

    
    public static string NormalizeKind(string raw)
    {
        if (string.IsNullOrEmpty(raw)) return null;
        for (var i = 0; i < KnownKinds.Length; i++)
            if (string.Equals(KnownKinds[i], raw, StringComparison.OrdinalIgnoreCase))
                return KnownKinds[i];
        return null;
    }
}
