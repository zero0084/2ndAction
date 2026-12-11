using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Text;
using UnityEngine;

// LAN の部屋の自動発見(2026-10-05)。ゲームの同期(NGO/UTP)とは別の、小さな UDP の知らせだけを扱う。
//  ・HOST: 部屋の情報(RoomId/名前/モード/人数/最大/版/ポート/状態)を 1 秒ごとに LAN へブロードキャスト(255.255.255.255 と
//    各ネットワークの「その網の全員」宛て。テザリングの親機の網にも届くように)。探している側の「誰かいますか」にもすぐ答える。
//  ・探す側: 知らせを受けて部屋の一覧を作る(差出人の IP を接続先にする)。lostSeconds 秒聞こえなければ一覧から消す。
//  ・Android: 受信には MulticastLock が要る端末が多い → 探している間/知らせている間だけ取り、止めたら必ず放す(LanMulticastLock)。
//  ・Unity Android(IL2CPP)でそのまま動く System.Net.Sockets の UDP だけ(Java の NSD/mDNS は使わない = ネイティブのプラグイン不要)。
//  ・ソケットは非ブロッキングで、メインスレッドの Update から 0.1 秒ごとに読む(スレッドを使わない)。
public enum ConnectionType { Local, Online } // ONLINE は将来(今は LOCAL = 同じ LAN だけ)

public class LanRoom
{
    public string roomId, roomName, gameVersion, address;
    public MultiplayerGameMode mode;
    public int players, maxPlayers, protocol;
    public ushort port;
    public bool inProgress;
    public float lastSeen;
    public bool Full => players >= maxPlayers;
    public bool VersionOk => protocol == LanDiscovery.MultiplayerProtocolVersion;
    public bool Joinable => VersionOk && !Full && !inProgress;
    public string StateLabel => !VersionOk ? "VERSION MISMATCH" : inProgress ? "IN PROGRESS" : Full ? "FULL" : "OPEN";
}

public class LanDiscovery : MonoBehaviour
{
    static readonly System.Collections.Generic.Dictionary<string, string> roomCerts = new System.Collections.Generic.Dictionary<string, string>(); // 2026-11-25: 部屋の ID → 最初に届いた証明書
    public static int CertConflicts { get; private set; }
    public const int MultiplayerProtocolVersion = 26;  // 2026-12-06 VERSUS の決着(残り1人で WIN・B 案の順位): 26 = 表の各人に FinalRank(byte)・SyncVersusFinal(15)。
    // 24: 2026-12-05 依頼I: 24 = JOIN の被弾(申告に速さ・HOST が 1人用と同じ量/出どころ・NetPlayer.DefenseVar)。23 = 依頼H(高速の上限 260m/s・JOIN のカードの写し等)
    // 22:  // 2026-12-03 依頼G: 22 = VERSUS の位置の同期の距離が「個人の距離(ゲームの距離、ボス戦中も数える)」になり、ボス戦の区間を作らない(旧版と混ぜると順位の物差しが食い違う)。  // 2026-12-03 第2: 21 = VERSUS の死神の時間が 5/10/なし の3択(旧版の HOST は 20/30 分を配れる = 同じ部屋で死神の時間の意味が食い違うので混ぜない。確認用 APK 462 とも混ぜない)。  // 2026-12-03: 20 = VERSUS の試合時間の上限(表の見出しに上限の秒・JOIN の時間切れの距離の申告 ReqTimeUp)。旧版は見出しの長さが違うので混ぜない。  // 2026-12-02: 19 = 被弾の申告に JOIN の新しいカードの軽減の倍率(カード200枚化)。旧版は読まないので混ぜない。  // 2026-11-28 第3: 18 = HOST の脱出成功で続けている全員をクリア(SyncHostClear)・死神に倒された協力の人は脱落(状態の意味が変わるので混ぜない)。 2026-11-28: 17 = 撃破の知らせに分配の人数(HOST が確定)・退出/切断の確定で分配の人数を減らす・大きく遅れた人の合流補助。 2026-11-27: 16 = ボス戦の止める合図に関門の位置(距離を数えない区間)を足した・止まる所は HOST が決めた共通の位置(旧版と混ぜると距離と並び方が食い違う)。 2026-11-25: 15 = セキュリティ監査の受信値の検証(送り手/範囲/回数)。送る内容は 14 と同じだが、検証の無い 14 の端末と同じ部屋にしない。 // 2026-11-24: 14 = ボスを倒した時点で全員の足止めを解く・一時停止のメニューは本人だけ止まる・協力のチーム走行距離・ボス報酬の知らせに番号(旧版と混ぜると止まり方と報酬の知らせが食い違う)。 2026-11-07: 13 = 攻撃の申告に空中の印(KindAir 0x40)・参加者のキャラの崩しの倍率を HOST で掛ける(双剣士)・マップ専用カード(JOIN の血の盾/1ラン1回)。旧版は 0x40 を種類と読むので混ぜない。 2026-11-05: 12 = CO-OP の長押し復活(FRONT から HP)・脱出の報告・VERSUS の死神の乱入時間(Run 開始の通知/表の見出し/部屋の設定)と順位ボーナス(結果の行)。 2026-10-28: 11 = ボスの技ごとの1枚絵(BossPose)を JOIN へ(竜/魔人は FramesSet 10〜、天空は SpriteIdx。旧版は絵の番号を知らないので混ぜない)。 2026-10-27: 10 = 13・14人目(ルカ/ペンタトゥットゥルー星人。旧版は知らないキャラを表示できないので、版の違う端末と部屋を混ぜない)。2026-10-19: 9 = LOCAL の通信を DTLS で暗号化(LanSecurity)・部屋の案内に HOST の証明書・部屋の名前は汎用(ROOM xxxx)。2026-10-16: 8 = 協力のラッシュの完走報酬を参加者全員へ(SyncRushReward)。2026-10-15: 7 = WANTED の Lv(NetPlayer)と賞金首の印(OpWanted)・協力のボスラッシュ。6 = 撃破の知らせに WANTED の賞金
    public const int PreviousProtocolVersion = 8;   // 2026-10-12: 4 = 位置/敵の状態を詰めた形・位置の中継を送り先ごとに1件へまとめる(3: 中継を HOST が送り先ごとに行う)
    //   // 2026-10-08: 2 = コードネーム(NetPlayer.CodenameVar)を追加   // 部屋の知らせ+ゲームの同期の版(違えば一覧で VERSION MISMATCH、接続も断る)
    // 知らせに載せる版(開発ビルドだけ -lanProtocol N で変えて、版違いの表示を確かめられる)
    public static int AdvertisedProtocol
    {
        get
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            var a = Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++) if (a[i] == "-lanProtocol" && int.TryParse(a[i + 1], out int v)) return v;
#endif
            return MultiplayerProtocolVersion;
        }
    }
    public const int DiscoveryPort = 47777;
    const string Magic = "OMMLAN";
    public static float AdvertiseInterval = 1.0f;     // 知らせる間隔(毎フレームではない)
    public static float LostSeconds = 3.5f;           // これだけ聞こえなければ一覧から消す
    public static float ProbeInterval = 1.5f;

    public static LanDiscovery Instance { get; private set; }
    public static bool Advertising { get; private set; }
    public static bool Discovering { get; private set; }
    public static readonly List<LanRoom> Rooms = new List<LanRoom>();
    public static float DiscoveryStartedAt { get; private set; }
    public static string LastError { get; private set; } = "";
    public static int PacketsSent { get; private set; }
    public static int PacketsReceived { get; private set; }

    // HOST の部屋(一度決めたら同じ部屋の間は変えない)
    public static string RoomId { get; private set; } = "";
    public static string RoomName
    {
        get { var n = SaveStore.GetString("net.roomName", ""); return string.IsNullOrEmpty(n) ? DefaultRoomName() : n; }
        set { SaveStore.SetString("net.roomName", value ?? ""); SaveStore.Save(); }
    }

    Socket sock;
    float advTimer, probeTimer, pollTimer;
    readonly byte[] buf = new byte[4096]; // 2026-10-19: 案内に HOST の証明書(約1.1KB)が入る

    public static void Ensure(GameObject host)
    {
        if (Instance == null && host != null) host.AddComponent<LanDiscovery>();
    }

    void Awake() { Instance = this; }

    // 2026-10-19: 部屋の名前は個人の情報を含まない汎用の名前「ROOM xxxx」(xxxx = 部屋ごとの番号)。
    // 以前はコードネーム+'s Room で、暗号化していない案内として LAN の全員へ1秒ごとに流れていた(ONLINE の公開の部屋一覧にも)。
    // コードネームは、つないだ後の暗号化した通信の中だけで送る(NetPlayer.CodenameVar)
    static string shortCode;
    static string DefaultRoomName()
    {
        if (!string.IsNullOrEmpty(RoomId)) return "ROOM " + RoomId.Substring(0, 4).ToUpperInvariant();
        if (string.IsNullOrEmpty(shortCode)) shortCode = Guid.NewGuid().ToString("N").Substring(0, 4).ToUpperInvariant();
        return "ROOM " + shortCode;
    }

    // ---- HOST ----
    public static void StartAdvertising()
    {
        if (Instance == null) return;
        if (!PlatformCaps.SupportsLocalPlay) { Debug.Log("[LAN] local play is not available on this platform"); return; } // 2026-12-11: iOS(入口も出さない。念のため)
        if (string.IsNullOrEmpty(RoomId)) RoomId = Guid.NewGuid().ToString("N").Substring(0, 8);
        LanSecurity.Prewarm();
        if (!Advertising) Debug.Log($"[LAN] Advertising room {RoomId} '{RoomName}' {NetRunLauncher.SelectedMode} port {NetSession.Instance?.LastPort}");
        Advertising = true;
        Instance.advTimer = 0f;
        Instance.Refresh();
    }

    public static void StopAdvertising(string why)
    {
        if (!Advertising) return;
        Advertising = false;
        Debug.Log($"[LAN] Advertising stopped ({why})");
        RoomId = "";
        if (Instance != null) Instance.Refresh();
    }

    // ---- 探す側 ----
    public static void StartDiscovery()
    {
        if (Instance == null) return;
        if (!PlatformCaps.SupportsLocalPlay) { Debug.Log("[LAN] local play is not available on this platform"); return; } // 2026-12-11: iOS
        Rooms.Clear();
        DiscoveryStartedAt = Time.unscaledTime;
        if (!Discovering) Debug.Log("[LAN] Discovery started");
        Discovering = true;
        Instance.probeTimer = 0f;
        Instance.Refresh();
    }

    public static void StopDiscovery(string why)
    {
        if (!Discovering) return;
        Discovering = false;
        Rooms.Clear();
        Debug.Log($"[LAN] Discovery stopped ({why})");
        if (Instance != null) Instance.Refresh();
    }

    // 再検索(一覧を空にしてすぐに問い合わせる)
    public static void Rescan()
    {
        if (!Discovering) { StartDiscovery(); return; }
        Rooms.Clear();
        DiscoveryStartedAt = Time.unscaledTime;
        if (Instance != null) Instance.probeTimer = 0f;
        Debug.Log("[LAN] Discovery rescan");
    }

    // 必要な時だけソケット/MulticastLock を持つ
    void Refresh()
    {
        bool need = Advertising || Discovering || Time.unscaledTime < fetchUntil;
        if (need && sock == null) Open();
        else if (!need && sock != null) Close();
        LanMulticastLock.Set(need);
    }

    void Open()
    {
        try
        {
            sock = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
            sock.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
            sock.EnableBroadcast = true;
            sock.Blocking = false;
            sock.Bind(new IPEndPoint(IPAddress.Any, DiscoveryPort));
            LastError = "";
        }
        catch (Exception e)
        {
            // 同じ端末で2つ動かす(Windows のテスト)と、2つ目は受信用のポートを取れないことがある → 送信だけの臨時ポートで続ける
            LastError = e.Message;
            Debug.LogWarning($"[LAN] bind {DiscoveryPort} failed ({e.Message}) - using an ephemeral port");
            try
            {
                sock?.Close();
                sock = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp) { EnableBroadcast = true, Blocking = false };
                sock.Bind(new IPEndPoint(IPAddress.Any, 0));
            }
            catch (Exception e2) { LastError = e2.Message; Debug.LogWarning("[LAN] socket failed: " + e2.Message); sock = null; }
        }
    }

    void Close()
    {
        try { sock?.Close(); } catch { }
        sock = null;
    }

    void OnDisable() { Close(); LanMulticastLock.Set(false); }
    void OnApplicationQuit() { StopAdvertising("quit"); StopDiscovery("quit"); Close(); LanMulticastLock.Set(false); }
    void OnApplicationPause(bool paused)
    {
        // バックグラウンドの間は知らせない/探さない(MulticastLock も放す)。戻ったら再開
        if (paused) { Close(); LanMulticastLock.Set(false); }
        else Refresh();
    }

    void Update()
    {
        if (sock == null) return;
        float dt = Time.unscaledDeltaTime;
        if (fetchUntil > 0f && Time.unscaledTime >= fetchUntil) { fetchUntil = 0f; Refresh(); if (sock == null) return; }
        if (Advertising)
        {
            advTimer -= dt;
            if (advTimer <= 0f) { advTimer = AdvertiseInterval; Broadcast(Encode(), "advertise"); }
        }
        if (Discovering)
        {
            probeTimer -= dt;
            if (probeTimer <= 0f) { probeTimer = ProbeInterval; Broadcast(Encoding.UTF8.GetBytes(Magic + "?|" + MultiplayerProtocolVersion), "probe"); }
            for (int i = Rooms.Count - 1; i >= 0; i--)
                if (Time.unscaledTime - Rooms[i].lastSeen > LostSeconds)
                {
                    Debug.Log($"[LAN] Room lost {Rooms[i].roomId} '{Rooms[i].roomName}' {Rooms[i].address}");
                    Rooms.RemoveAt(i);
                }
        }
        pollTimer -= dt;
        if (pollTimer <= 0f) { pollTimer = 0.1f; Poll(); }
    }

    void Poll()
    {
        for (int n = 0; n < 32 && sock != null; n++)
        {
            int len;
            EndPoint from = new IPEndPoint(IPAddress.Any, 0);
            try
            {
                if (sock.Available <= 0) return;
                len = sock.ReceiveFrom(buf, ref from);
            }
            catch (SocketException) { return; }
            catch (ObjectDisposedException) { return; }
            if (len <= 0) continue;
            PacketsReceived++;
            string msg;
            try { msg = Encoding.UTF8.GetString(buf, 0, len); } catch { continue; }
            var ip = ((IPEndPoint)from).Address.ToString();
            if (msg.StartsWith(Magic + "?|"))
            {
                // 誰かが探している → 部屋を持っていればすぐ答える(その人へ直接)
                if (Advertising) SendTo(Encode(), (IPEndPoint)from);
                continue;
            }
            if ((Discovering || fetchUntil > 0f) && msg.StartsWith(Magic + "|")) OnRoomPacket(msg, ip);
        }
    }

    // 版9〜: OMMLAN|v|roomId|mode|players|max|inProgress|port|gameVersion|cert|name(cert = HOST の証明書の base64。秘密鍵は入れない)
    // 版8まで: OMMLAN|v|roomId|mode|players|max|inProgress|port|gameVersion|name
    byte[] Encode()
    {
        var ns = NetSession.Instance;
        int players = Mathf.Max(1, NetSession.ConnectedPlayerCount);
        bool inProgress = NetRunLauncher.IsMultiplayerRun || NetRunLauncher.RunState != NetRunState.None;
        string name = RoomName.Replace("|", "/");
        string cert = LanSecurity.Enabled ? LanSecurity.HostCertB64 : "-";
        string s = $"{Magic}|{AdvertisedProtocol}|{RoomId}|{(int)NetRunLauncher.SelectedMode}|{players}|{NetSession.MaxPlayers}|{(inProgress ? 1 : 0)}|{(ns != null ? ns.LastPort : NetSession.DefaultPort)}|{Application.version}|{cert}|{name}";
        return Encoding.UTF8.GetBytes(s);
    }

    // IP を直接入れて参加する時(開発用の ADVANCED / 自動テスト): その HOST へ直接問い合わせて、部屋の案内(証明書)を受け取る
    float fetchUntil;
    string fetchIp;
    public static void RequestRoomInfo(string ip, float seconds = 3f)
    {
        if (Instance == null || string.IsNullOrEmpty(ip)) return;
        Instance.fetchUntil = Time.unscaledTime + seconds;
        Instance.fetchIp = ip;
        Instance.Refresh();
        if (Instance.sock == null) return;
        byte[] probe = Encoding.UTF8.GetBytes(Magic + "?|" + MultiplayerProtocolVersion);
        try
        {
            if (IPAddress.TryParse(ip, out var addr)) { Instance.sock.SendTo(probe, new IPEndPoint(addr, DiscoveryPort)); PacketsSent++; }
        }
        catch (Exception e) { Debug.LogWarning("[LAN] room info request failed: " + e.Message); }
        // 同じ端末の HOST(127.0.0.1)へは、同じポートを持つ自分のソケットが受け取ってしまうことがあるので、一斉送信でも尋ねる
        if (IPAddress.TryParse(ip, out var a2) && IPAddress.IsLoopback(a2)) Instance.Broadcast(probe, "room info");
    }

    void OnRoomPacket(string msg, string ip)
    {
        var p = msg.Split('|');
        if (p.Length < 10) return;
        if (!int.TryParse(p[1], out int ver)) return;
        string id = p[2];
        if (id == RoomId && Advertising) return; // 自分の部屋
        int.TryParse(p[3], out int mode); int.TryParse(p[4], out int players); int.TryParse(p[5], out int max);
        ushort.TryParse(p[7], out ushort port);
        int nameAt = 9;
        if (ver >= 9 && p.Length >= 11)
        {
            nameAt = 10;
            if (p[9] != "-")
            {
                // 2026-11-25 セキュリティ監査: 一度覚えた部屋(roomId)の証明書が、別の証明書に変わった案内は使わない(同じ Wi-Fi での偽の案内による
                //  すり替え。HOST が起動し直すと部屋の ID も新しくなるので、正しい部屋はこれで困らない)
                if (roomCerts.TryGetValue(id, out var pinned) && pinned != p[9]) { CertConflicts++; if (CertConflicts <= 3) Debug.LogWarning($"[LAN] room {id}: a different certificate was announced - ignored"); return; }
                if (!roomCerts.ContainsKey(id) && roomCerts.Count < 256) roomCerts[id] = p[9];
                LanSecurity.RememberHostCert(ip, p[9]);
                // 同じ端末の HOST へ IP(127.0.0.1)で参加する時: 返事は端末の LAN の IP から届くので、尋ねた宛先の証明書としても覚える
                if (fetchUntil > 0f && !string.IsNullOrEmpty(fetchIp) && fetchIp != ip && IPAddress.TryParse(fetchIp, out var fa) && IPAddress.IsLoopback(fa))
                    LanSecurity.RememberHostCert(fetchIp, p[9]);
            }
        }
        string name = string.Join("|", p, nameAt, p.Length - nameAt);
        if (name.Length > 64) name = name.Substring(0, 64); // 2026-11-25: 部屋の名前の長さ
        var r = Rooms.Find(x => x.roomId == id);
        bool isNew = r == null;
        if (isNew && Rooms.Count >= 64) return; // 2026-11-25: 一覧の数の上限(大量の偽の案内)
        if (isNew) { r = new LanRoom { roomId = id }; Rooms.Add(r); }
        bool changed = !isNew && (r.players != players || r.inProgress != (p[6] == "1") || (int)r.mode != mode || r.roomName != name);
        r.protocol = ver; r.mode = (MultiplayerGameMode)Mathf.Clamp(mode, 0, 1); r.players = players; r.maxPlayers = Mathf.Max(1, max);
        r.inProgress = p[6] == "1"; r.port = port == 0 ? NetSession.DefaultPort : port; r.gameVersion = p[8]; r.roomName = name;
        r.address = ip; r.lastSeen = Time.unscaledTime;
        if (isNew) Debug.Log($"[LAN] Room found {id} '{name}' {r.mode} {players}/{r.maxPlayers} {ip}:{r.port} v{ver} {r.StateLabel}");
        else if (changed) Debug.Log($"[LAN] Room updated {id} '{name}' {r.mode} {players}/{r.maxPlayers} {r.StateLabel}");
    }

    void Broadcast(byte[] data, string what)
    {
        if (sock == null) return;
        foreach (var ep in BroadcastTargets())
        {
            try { sock.SendTo(data, ep); PacketsSent++; }
            catch (Exception e) { if (Time.unscaledTime - lastSendWarn > 10f) { lastSendWarn = Time.unscaledTime; Debug.LogWarning($"[LAN] send {what} to {ep} failed: {e.Message}"); } }
        }
    }
    float lastSendWarn = -99f;

    void SendTo(byte[] data, IPEndPoint to)
    {
        try { sock.SendTo(data, new IPEndPoint(to.Address, DiscoveryPort)); if (to.Port != DiscoveryPort) sock.SendTo(data, to); PacketsSent++; }
        catch { }
    }

    // 255.255.255.255 + 各ネットワークの「その網の全員」宛て(テザリングの親機は 255.255.255.255 を自分の網へ出さない端末がある)
    List<IPEndPoint> targets;
    float targetsAt = -99f;
    List<IPEndPoint> BroadcastTargets()
    {
        if (targets != null && Time.unscaledTime - targetsAt < 5f) return targets;
        targetsAt = Time.unscaledTime;
        targets = new List<IPEndPoint> { new IPEndPoint(IPAddress.Broadcast, DiscoveryPort) };
        try
        {
            foreach (var ni in System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces())
            {
                if (ni.OperationalStatus != System.Net.NetworkInformation.OperationalStatus.Up) continue;
                foreach (var ua in ni.GetIPProperties().UnicastAddresses)
                {
                    if (ua.Address.AddressFamily != AddressFamily.InterNetwork || IPAddress.IsLoopback(ua.Address)) continue;
                    byte[] a = ua.Address.GetAddressBytes();
                    byte[] m = ua.IPv4Mask != null ? ua.IPv4Mask.GetAddressBytes() : new byte[] { 255, 255, 255, 0 };
                    var b = new byte[4];
                    for (int i = 0; i < 4; i++) b[i] = (byte)(a[i] | ~m[i]);
                    var ep = new IPEndPoint(new IPAddress(b), DiscoveryPort);
                    if (!targets.Exists(t => t.Address.Equals(ep.Address))) targets.Add(ep);
                }
            }
        }
        catch (Exception e) { Debug.LogWarning("[LAN] interface list failed: " + e.Message); }
        // 同じ PC の 2 プロセス(Windows のテスト)にも届くように
        targets.Add(new IPEndPoint(IPAddress.Loopback, DiscoveryPort));
        return targets;
    }
}
