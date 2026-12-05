
public enum NetState { Offline, Lobby, Signaling, Direct, Relay, Playing, Reconnecting, Ended }

public static class NetSessionCore
{
    
    public static bool CanTransition(NetState from, NetState to)
    {
        switch (from)
        {
            case NetState.Offline: return to == NetState.Lobby || to == NetState.Signaling;
            case NetState.Lobby: return to == NetState.Signaling || to == NetState.Ended || to == NetState.Offline;
            case NetState.Signaling: return to == NetState.Direct || to == NetState.Relay || to == NetState.Lobby || to == NetState.Ended || to == NetState.Offline;
            case NetState.Direct:
            case NetState.Relay: return to == NetState.Playing || to == NetState.Reconnecting || to == NetState.Ended || to == NetState.Offline;
            case NetState.Playing: return to == NetState.Reconnecting || to == NetState.Ended || to == NetState.Offline;
            case NetState.Reconnecting: return to == NetState.Playing || to == NetState.Ended || to == NetState.Offline;
            case NetState.Ended: return to == NetState.Offline || to == NetState.Lobby || to == NetState.Signaling;
            default: return false;
        }
    }

    
    public static NetState NextOnDirectTimeout(NetState cur, bool relayAvailable)
        => relayAvailable ? NetState.Relay : NetState.Ended;

    
    public static NetState NextOnDirectEstablished(NetState cur) => NetState.Direct;
}
