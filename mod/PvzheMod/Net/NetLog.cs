
public static class NetLog
{
    public static void Info(string s) { PvzheMod.Bootstrap.Log("联机: " + s); }
    public static void Warn(string s) { PvzheMod.Bootstrap.Log("联机(警告): " + s); }
    public static void Error(string s) { PvzheMod.Bootstrap.Log("联机(错误): " + s); }
}
