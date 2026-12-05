using System;
using System.Collections.Generic;



















public sealed class NetSecureSession
{
    
    public const uint DirClientToServer = 0x43325331;   
    public const uint DirServerToClient = 0x53324331;   
    
    public uint SendPrefix = DirClientToServer;
    
    public uint RecvPrefix = DirServerToClient;

    const string InfoLink = "pvzhe-link-v3";
    const string InfoRoomKey = "pvzhe-roomkey-v3";
    const string InfoAuth = "pvzhe-auth-v3";
    static readonly byte[] AadWrap = System.Text.Encoding.ASCII.GetBytes("pvzhe-w");

    byte[] _myPriv;
    byte[] _myPub;
    byte[] _peerPub;
    byte[] _linkKey;

    byte[] _roomKey;

    ulong _txSeq;
    ushort _myPlayerId;
    readonly Dictionary<ushort, ulong> _maxSeq = new Dictionary<ushort, ulong>();

    

    
    public bool Handshaken => _linkKey != null;
    public byte[] MyPublicKey => _myPub;
    public byte[] PeerPublicKey => _peerPub;
    public byte[] LinkKey => _linkKey;

    public bool HasRoomKey => _roomKey != null;

    
    public ushort MyPlayerId
    {
        get => _myPlayerId;
        set { _myPlayerId = value; }
    }

    
    public string RoomFingerprint
    {
        get
        {
            if (_roomKey == null) return "";
            var h = NetSha256.Hash(_roomKey);
            string s = NetSha256.Hex(h).Substring(0, 8).ToUpperInvariant();
            return s.Substring(0, 4) + "-" + s.Substring(4, 4);
        }
    }

    
    public string LinkFingerprint
    {
        get
        {
            if (_linkKey == null) return "";
            return NetSha256.Hex(NetSha256.Hash(_linkKey)).Substring(0, 8).ToUpperInvariant();
        }
    }

    public void Reset()
    {
        _myPriv = null; _myPub = null; _peerPub = null; _linkKey = null;
        _roomKey = null; _txSeq = 0; _maxSeq.Clear();
    }

    
    public void ResetRoom()
    {
        _roomKey = null;
        _maxSeq.Clear();
    }

    

    
    
    
    public byte[] BeginHandshake()
    {
        _myPriv = NetX25519.GeneratePrivate();
        _myPub = NetX25519.PublicFrom(_myPriv);
        return _myPub;
    }

    
    
    
    public bool CompleteHandshake(byte[] peerPub, byte[] challengeNonce)
    {
        if (peerPub == null || peerPub.Length != 32) return false;
        if (_myPriv == null) BeginHandshake();

        var shared = NetX25519.SharedSecret(_myPriv, peerPub);
        
        if (NetSha256.Hex(shared) == NetSha256.Hex(new byte[32])) return false;

        _peerPub = peerPub;
        _linkKey = NetSha256.HkdfStr(shared, challengeNonce, InfoLink, 32);
        return true;
    }

    
    public byte[] AuthMac(byte[] challengeNonce)
    {
        if (_linkKey == null) return null;
        var info = System.Text.Encoding.UTF8.GetBytes(InfoAuth);
        var buf = new byte[info.Length + (challengeNonce != null ? challengeNonce.Length : 0)];
        Array.Copy(info, 0, buf, 0, info.Length);
        if (challengeNonce != null && challengeNonce.Length > 0)
            Array.Copy(challengeNonce, 0, buf, info.Length, challengeNonce.Length);
        return NetSha256.Hmac(_linkKey, buf);
    }

    
    public bool VerifyAuthMac(byte[] challengeNonce, byte[] mac)
    {
        var want = AuthMac(challengeNonce);
        if (want == null || mac == null) return false;
        return NetSha256.FixedEquals(want, mac);
    }

    

    
    public byte[] CreateRoomKey()
    {
        _roomKey = NetX25519.RandomBytes(32);
        _maxSeq.Clear();
        return _roomKey;
    }

    
    public void SetRoomKey(byte[] key)
    {
        _roomKey = key;
        _maxSeq.Clear();
    }

    
    
    
    
    public byte[] WrapRoomKeyFor(byte[] memberPub)
    {
        if (_roomKey == null || memberPub == null || memberPub.Length != 32) return null;
        if (_myPriv == null) return null;

        var shared = NetX25519.SharedSecret(_myPriv, memberPub);
        var kek = NetSha256.HkdfStr(shared, null, InfoRoomKey, 32);

        var nonce = NetX25519.RandomBytes(12);
        var sealedKey = new NetAesGcm(kek).Seal(nonce, AadWrap, _roomKey);

        var outb = new byte[12 + sealedKey.Length];
        Array.Copy(nonce, 0, outb, 0, 12);
        Array.Copy(sealedKey, 0, outb, 12, sealedKey.Length);
        return outb;
    }

    
    public bool UnwrapRoomKeyFrom(byte[] hostPub, byte[] wrapped)
    {
        if (wrapped == null || wrapped.Length != 60) return false;
        if (hostPub == null || hostPub.Length != 32) return false;
        if (_myPriv == null) return false;

        var shared = NetX25519.SharedSecret(_myPriv, hostPub);
        var kek = NetSha256.HkdfStr(shared, null, InfoRoomKey, 32);

        var nonce = new byte[12];
        Array.Copy(wrapped, 0, nonce, 0, 12);
        var body = new byte[wrapped.Length - 12];
        Array.Copy(wrapped, 12, body, 0, body.Length);

        var key = new NetAesGcm(kek).Open(nonce, AadWrap, body);
        if (key == null || key.Length != 32) return false;
        _roomKey = key;
        _maxSeq.Clear();
        return true;
    }

    

    static byte[] MakeLinkNonce(uint prefix, ulong seq)
    {
        var n = new byte[12];
        n[0] = (byte)(prefix >> 24); n[1] = (byte)(prefix >> 16);
        n[2] = (byte)(prefix >> 8); n[3] = (byte)prefix;
        for (int i = 0; i < 8; i++) n[4 + i] = (byte)(seq >> (56 - 8 * i));
        return n;
    }

    static byte[] MakeE2eNonce(ushort senderId, ulong seq)
    {
        var n = new byte[12];
        n[0] = (byte)(senderId >> 8); n[1] = (byte)senderId;
        n[2] = 0; n[3] = 0;
        for (int i = 0; i < 8; i++) n[4 + i] = (byte)(seq >> (56 - 8 * i));
        return n;
    }

    static void WriteU64(byte[] b, int off, ulong v)
    {
        for (int i = 0; i < 8; i++) b[off + i] = (byte)(v >> (56 - 8 * i));
    }

    static ulong ReadU64(byte[] b, int off)
    {
        ulong v = 0;
        for (int i = 0; i < 8; i++) v = (v << 8) | b[off + i];
        return v;
    }

    
    public byte[] SealLink(byte type, byte[] plain)
    {
        if (_linkKey == null) return null;
        ulong seq = ++_txSeq;
        var nonce = MakeLinkNonce(SendPrefix, seq);
        var aad = new byte[2];
        aad[0] = type; aad[1] = NetProto.EncLink;
        var sealedBody = new NetAesGcm(_linkKey).Seal(nonce, aad, plain ?? new byte[0]);

        var outb = new byte[8 + sealedBody.Length];
        WriteU64(outb, 0, seq);
        Array.Copy(sealedBody, 0, outb, 8, sealedBody.Length);
        return outb;
    }

    
    public byte[] OpenLink(byte type, byte[] body)
    {
        if (_linkKey == null || body == null || body.Length < 8 + 16) return null;
        ulong seq = ReadU64(body, 0);
        if (seq == 0) return null;
        var nonce = MakeLinkNonce(RecvPrefix, seq);
        var aad = new byte[2];
        aad[0] = type; aad[1] = NetProto.EncLink;

        var cipher = new byte[body.Length - 8];
        Array.Copy(body, 8, cipher, 0, cipher.Length);
        return new NetAesGcm(_linkKey).Open(nonce, aad, cipher);
    }

    
    public byte[] SealE2e(ushort senderId, byte type, byte[] plain)
    {
        if (_roomKey == null) return null;
        
        if (senderId == 0) return null;
        ulong seq = ++_txSeq;
        var nonce = MakeE2eNonce(senderId, seq);
        var aad = new byte[2];
        aad[0] = type; aad[1] = NetProto.EncE2e;
        var sealedBody = new NetAesGcm(_roomKey).Seal(nonce, aad, plain ?? new byte[0]);

        var outb = new byte[10 + sealedBody.Length];
        outb[0] = (byte)(senderId >> 8);
        outb[1] = (byte)senderId;
        WriteU64(outb, 2, seq);
        Array.Copy(sealedBody, 0, outb, 10, sealedBody.Length);
        return outb;
    }

    
    public byte[] OpenE2e(byte type, byte[] body, out ushort senderId)
    {
        senderId = 0;
        if (_roomKey == null || body == null || body.Length < 10 + 16) return null;

        senderId = (ushort)((body[0] << 8) | body[1]);
        ulong seq = ReadU64(body, 2);
        if (seq == 0) return null;

        
        if (_maxSeq.TryGetValue(senderId, out ulong seen) && seq <= seen) return null;

        var nonce = MakeE2eNonce(senderId, seq);
        var aad = new byte[2];
        aad[0] = type; aad[1] = NetProto.EncE2e;

        var cipher = new byte[body.Length - 10];
        Array.Copy(body, 10, cipher, 0, cipher.Length);
        var plain = new NetAesGcm(_roomKey).Open(nonce, aad, cipher);
        if (plain == null) return null;

        _maxSeq[senderId] = seq;
        return plain;
    }

    
    public static ushort PeekSenderId(byte[] body)
        => (body != null && body.Length >= 10) ? (ushort)((body[0] << 8) | body[1]) : (ushort)0;

    
    
    
    
    
    
    public static byte EncFor(byte type)
    {
        switch (type)
        {
            case NetProto.MsgStateSync:
            case NetProto.MsgEntitySnapshot:
            case NetProto.MsgCursor:
            case NetProto.MsgChat:
            case NetProto.MsgRelayData:
                return NetProto.EncE2e;
            default:
                return NetProto.EncLink;
        }
    }

    
    public static bool IsBlindForwardType(byte type)
    {
        switch (type)
        {
            case NetProto.MsgStateSync:
            case NetProto.MsgEntitySnapshot:
            case NetProto.MsgCursor:
            case NetProto.MsgChat:
            case NetProto.MsgRelayData:
                return true;
            default:
                return false;
        }
    }

    
    public byte[] SealFrame(byte type, byte[] payload)
    {
        byte enc = EncFor(type);
        return enc == NetProto.EncE2e
            ? SealE2e(_myPlayerId, type, payload)
            : SealLink(type, payload);
    }

    
    public byte[] OpenFrame(byte type, byte enc, byte[] body)
    {
        if (enc == NetProto.EncPlain) return body;
        if (enc == NetProto.EncE2e) return OpenE2e(type, body, out ushort _);
        if (enc == NetProto.EncLink) return OpenLink(type, body);
        return null;
    }
}
