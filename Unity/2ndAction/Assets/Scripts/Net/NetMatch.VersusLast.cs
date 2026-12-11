using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

// 2026-12-06 マスター依頼(仕様: Docs/VersusRules_2026-12-06/SPEC.md、エステルの意見つき)
//  ① マルチも死神に捕まったら終わり(シングルと同じ): 大鎌の一撃が届いたら HP・シールド・軽減・PHOENIX に関係なくその場で脱落。
//     CO-OP は救助できない脱落(死神による脱落と同じ)、VERSUS は脱落。判定は HOST(ReaperBase.CaptureStrike → HostReaperCapture)。
//     大鎌の当たり判定での普通のダメージは無くした(見た目だけ。捕捉 = 脱落に一本化)。
//  ② VERSUS は 2 人以上で始めた試合で、残っている人が 1 人になったらその時点で終わり。残った人が WIN・1位。12 分の TIME UP は今のまま。
//  ③ 順位は B 案(生き残り優先): 脱落した(切断した)その場で順位が決まる = 「その時に残っている人数 + 1」。同じ瞬間の脱落は距離の順。
//     試合の終わりに残っている人(TIME UP なら複数)は距離の順で上から。1位が残っている人なら WIN(全員同時の脱落は WIN なし)。
//     切断した人にも順位は付くが、MILE のボーナスは付けない(今までどおり Eligible = false)。
//  ④ 脱落した人には、その場で自分の順位の RESULT を出す(観戦を続けるか、JOIN は終了して RESULT へ。HOST は部屋を保つので試合の終わりまで)。
//     順位が決まった時に HOST が本人へ MILE のボーナスの割合を送る(SyncVersusFinal)。
//  ・開発版の -vsLegacyRules で前の決まり(距離の順・全員が脱落するまで続く・死神は普通の被弾)に戻せる(比べる試験用)
public partial class NetMatch
{
    const byte SyncVersusFinal = 15; // 版 26: HOST → 本人: VERSUS で順位が決まった(脱落の時点)

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    static int legacyRulesFlag = -1;
    public static bool LegacyVersusRules
    {
        get
        {
            if (legacyRulesFlag < 0) legacyRulesFlag = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-vsLegacyRules") >= 0 ? 1 : 0;
            return legacyRulesFlag == 1;
        }
    }
#else
    public const bool LegacyVersusRules = false;
#endif

    // 確認用
    public static int ReaperCaptures { get; private set; }
    public static int ReaperCaptureSkippedChoosing { get; private set; }
    public const float ChoiceProtectSeconds = 6f;
    public static int LastStandingWinPn { get; private set; }

    // ---- 本人の端末: 脱落した時点の順位と MILE のボーナス(HOST が決めたもの) ----
    public VersusPay EarlyPay { get; private set; }
    bool elimPanelMinimized;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
    static float qaAutoFinishElim = -2f;
#endif
    float elimPanelShownAt = -1f;

    void OnSceneResetVersusLast()
    {
        EarlyPay = null; elimPanelMinimized = false; elimPanelShownAt = -1f;
        ReaperCaptures = 0; ReaperCaptureSkippedChoosing = 0; LastStandingWinPn = 0;
    }

    // ===================================================================== //
    // ① 死神の捕捉(HOST)
    // ===================================================================== //

    // HOST の死神が標的に大鎌を届かせた。標的(HOST 自身 / 他の端末の人の分身)を脱落させる。届かせた時に true
    public static bool HostReaperCapture(Transform target, string source)
    {
        if (Instance == null || !NetCombat.Authority || target == null || TimeUpFrozen || Instance.runOver) return false;
        Rec rec = null;
        var pc = PlayerController.Instance;
        bool local = pc != null && target == pc.transform;
        if (local) rec = Instance.GetOrCreate(NetCombat.LocalPlayerNumber, NetworkManager.ServerClientId);
        else
        {
            foreach (NetPlayer p in NetPlayer.All)
                if (p != null && !p.IsOwner && p.Avatar != null && p.Avatar.transform == target) { rec = Get(p.PlayerNumber); break; }
        }
        if (rec == null || rec.State != PState.Alive) return false;
        // カードを選び始めてから 6 秒(と閉じた直後 1 秒)は捕まえない: シングルは選択中に時間が止まって死神も止まるが、マルチは世界が止まらず
        //  その場で止まっている人が一方的に捕まるため。死神は次の振りでまた狙う。
        //  選択の画面を開いたままにして死神から逃げ続けられないよう、保護は選び始めから ChoiceProtectSeconds だけ(エステルの指摘)
        float nowRt = Time.realtimeSinceStartup;
        if ((rec.Choosing && nowRt - rec.ChoosingSince < ChoiceProtectSeconds) || (!rec.Choosing && nowRt - rec.ChoiceEndedAt < 1f)) { ReaperCaptureSkippedChoosing++; Instance.Log($"P{rec.Pn} reaper capture skipped (choosing card)"); return false; }
        var gm = GameManager.Instance;
        if (local && gm != null && gm.InvincibleMode) return false; // 開発版の無敵(シングルの ReapPlayer と同じ)
        ReaperCaptures++;
        rec.ReaperFatal = true;
        int before = rec.Hp;
        rec.Hp = 0;
        Instance.Log($"P{rec.Pn} CAPTURED by the reaper -> out (hp {before} -> 0, src={source})");
        if (!local) Instance.SendHitResult(rec, -1, true, false, 1f, 0f, source);
        Instance.OnPlayerHpZero(rec, source + "(reaper capture)");
        Instance.dirty = true;
        Instance.SendTable();
        return true;
    }

    // ===================================================================== //
    // ②③ 順位と決着(HOST、毎フレーム)
    // ===================================================================== //

    static readonly List<Rec> newlyOut = new List<Rec>();

    // 脱落/切断した人の順位を決める(まだ決まっていない人だけ)。同じフレームの脱落は距離の順
    void HostAssignVersusRanks()
    {
        if (Mode != MultiplayerGameMode.Versus || LegacyVersusRules || recs.Count < 2) return;
        newlyOut.Clear();
        int inPlay = 0;
        foreach (var r in recs.Values)
        {
            if (r.State == PState.Alive || r.State == PState.Down || r.State == PState.Escaped) inPlay++;
            else if (r.FinalRank == 0) newlyOut.Add(r);
        }
        if (newlyOut.Count == 0) return;
        newlyOut.Sort((a, b) => a.FinalDistance != b.FinalDistance ? b.FinalDistance.CompareTo(a.FinalDistance) : a.Pn.CompareTo(b.Pn));
        for (int i = 0; i < newlyOut.Count; i++)
        {
            Rec r = newlyOut[i];
            r.FinalRank = inPlay + 1 + i;
            Log($"VERSUS RANK P{r.Pn} = {r.FinalRank}/{recs.Count} ({r.State}{(r.ReaperFatal ? ", reaper" : "")}) at {r.FinalDistance:F1}m");
            if (r.State == PState.Eliminated) HostSendVersusFinal(r);
        }
        dirty = true;
    }

    // 残りが 1 人(以下)になったら試合を終える。true = 終えた
    bool HostCheckLastStanding()
    {
        if (Mode != MultiplayerGameMode.Versus || LegacyVersusRules || runOver || recs.Count < 2) return false;
        int alive = 0; Rec last = null;
        foreach (var r in recs.Values) if (r.State == PState.Alive || r.State == PState.Down) { alive++; last = r; }
        if (alive > 1) return false;
        if (alive == 1)
        {
            LastStandingWinPn = last.Pn;
            Log($"VERSUS LAST PLAYER STANDING: P{last.Pn} at {last.Distance:F1}m -> WIN");
            HostEndRun("HOST: VERSUS last player standing");
        }
        else HostEndRun();
        return true;
    }

    int VersusPlayersTotal => recs.Count;

    void VersusBonusFor(Rec rec, int rank, int players, out float rankBonus, out float reaperBonus)
    {
        rankBonus = Rules.RankBonus(rank, players);
        reaperBonus = rec != null && rec.ReaperReached ? Rules.reaperBonus : 0f;
        float total = Mathf.Min(Rules.maxTotalBonus, rankBonus + reaperBonus);
        if (rankBonus + reaperBonus > total) reaperBonus = Mathf.Max(0f, total - rankBonus); // 上限は REAPER の方を削る(ComputeVersusPay と同じ)
    }

    // 脱落した本人へ、決まった順位と MILE のボーナスを知らせる(HOST 自身はそのまま入れる)
    void HostSendVersusFinal(Rec rec)
    {
        int players = VersusPlayersTotal;
        VersusBonusFor(rec, rec.FinalRank, players, out float rb, out float pb);
        Log($"VERSUS FINAL -> P{rec.Pn} rank {rec.FinalRank}/{players} +{rb * 100f:F1}% +REAPER {pb * 100f:F1}%");
        if (rec.Pn == NetCombat.LocalPlayerNumber) { SetEarlyPay(rec.FinalRank, players, rb, pb, rec.ReaperReached); return; }
        SendToClients(w =>
        {
            w.WriteValueSafe(SyncVersusFinal);
            w.WriteValueSafe((byte)rec.Pn); w.WriteValueSafe((byte)rec.FinalRank); w.WriteValueSafe((byte)players);
            w.WriteValueSafe(rb); w.WriteValueSafe(pb); w.WriteValueSafe(rec.ReaperReached);
        }, rec.ClientId);
    }

    void OnVersusFinalClient(FastBufferReader r)
    {
        r.ReadValueSafe(out byte pn); r.ReadValueSafe(out byte rank); r.ReadValueSafe(out byte players);
        r.ReadValueSafe(out float rb); r.ReadValueSafe(out float pb); r.ReadValueSafe(out bool reaper);
        if (pn != NetCombat.LocalPlayerNumber) return;
        SetEarlyPay(rank, players, rb, pb, reaper);
    }

    void SetEarlyPay(int rank, int players, float rb, float pb, bool reaper)
    {
        EarlyPay = new VersusPay
        {
            Rank = rank, Players = players, Eligible = true, ReaperReached = reaper,
            RankBonus = NetSecurity.ClampFinite(rb, 0f, NetSecurity.MaxVersusBonus), ReaperBonus = NetSecurity.ClampFinite(pb, 0f, NetSecurity.MaxVersusBonus),
        };
        elimPanelMinimized = false; elimPanelShownAt = Time.realtimeSinceStartup;
        Log($"VERSUS FINAL (this device) rank {rank}/{players} +{EarlyPay.RankBonus * 100f:F1}% +REAPER {EarlyPay.ReaperBonus * 100f:F1}%");
    }

    // 結果の表(B 案)。HOST の BuildResults から(VERSUS・新しい決まりの時)
    void SortResultsVersusB()
    {
        // 順位が決まっている人(脱落/切断)はその順位。残っている人は 脱出 → 生存 の順、その中は距離の順で上から
        var open = new List<ResultRow>();
        foreach (var row in results) { Rec rec = Get(row.Pn); if (rec == null || rec.FinalRank <= 0) open.Add(row); else row.Rank = rec.FinalRank; }
        open.Sort((a, b) =>
        {
            int ta = a.State == PState.Escaped ? 0 : 1, tb = b.State == PState.Escaped ? 0 : 1;
            if (ta != tb) return ta.CompareTo(tb);
            return a.Distance != b.Distance ? b.Distance.CompareTo(a.Distance) : a.Pn.CompareTo(b.Pn);
        });
        for (int i = 0; i < open.Count; i++) open[i].Rank = i + 1;
        results.Sort((a, b) => a.Rank != b.Rank ? a.Rank.CompareTo(b.Rank) : b.Distance.CompareTo(a.Distance));
        // 念のため(順位の重なり/抜け): 並びのまま 1..n に振り直す
        for (int i = 0; i < results.Count; i++)
            if (results[i].Rank != i + 1) { Log($"VERSUS RESULT rank fix P{results[i].Pn} {results[i].Rank} -> {i + 1}"); results[i].Rank = i + 1; }
    }

    // RESULT の WIN: 1位が最後まで残っていた人(全員が同時に脱落した時は WIN なし)
    public static bool ResultIsVersusWin(ResultRow r) => !LegacyVersusRules && Mode == MultiplayerGameMode.Versus && r != null && r.Rank == 1 && (r.State == PState.Alive || r.State == PState.Down || r.State == PState.Escaped);
    // 試合の結果に残っていた人がいる(= 残り1人の決着。TIME UP は呼ぶ側で先に分ける)
    bool ResultsHaveSurvivor()
    {
        if (Mode != MultiplayerGameMode.Versus || LegacyVersusRules) return false;
        foreach (var r in results) if (r.State == PState.Alive || r.State == PState.Down) return true;
        return false;
    }

    public static bool LocalVersusWin
    {
        get
        {
            var m = Instance;
            if (m == null || !m.runOver) return false;
            foreach (var r in m.results) if (r.Pn == NetCombat.LocalPlayerNumber) return ResultIsVersusWin(r);
            return false;
        }
    }

    // ===================================================================== //
    // ④ 脱落した本人の RESULT(その場で。観戦 / 終了して RESULT へ)
    // ===================================================================== //

    public static string RankText(int rank, int players) => Loc.Ready(LocPendingReview.VsRankOf) ? Loc.F(LocPendingReview.VsRankOf, rank, players) : $"#{rank} / {players}";

    int RunnersLeft()
    {
        int n = 0;
        foreach (var r in recs.Values) if (r.State == PState.Alive || r.State == PState.Down) n++;
        return n;
    }

    public static Rect LastElimPanelRect { get; private set; } // 確認用

    void DrawVersusElimPanel(GameManager gm, Rec me, float k)
    {
        LastElimPanelRect = Rect.zero;
        if (EarlyPay == null || gm == null) { DrawCenterNote("ELIMINATED", ReaperOutSub(me), k, 0.62f, new Color(1f, 0.55f, 0.5f)); return; }
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        // 試験用: -vsAutoFinishElim <秒> で、脱落の RESULT を出して N 秒後に「終了して RESULT へ」を押したことにする(JOIN だけ)
        if (qaAutoFinishElim < -1f) { int i = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-vsAutoFinishElim"); var a = System.Environment.GetCommandLineArgs(); qaAutoFinishElim = i >= 0 && i + 1 < a.Length && float.TryParse(a[i + 1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float v) ? v : -1f; }
        if (qaAutoFinishElim >= 0f && !NetCombat.Authority && Event.current.type == EventType.Repaint && Time.realtimeSinceStartup - elimPanelShownAt >= qaAutoFinishElim) { FinishEliminatedNow(gm, "qa -vsAutoFinishElim"); return; }
#endif
        Rect safe = StableSafeArea.Rect;
        float top = Screen.height - (safe.y + safe.height);
        if (elimPanelMinimized)
        {
            // 観戦中: 小さな札(タップで RESULT を開き直す)
            float bw = 220f * k, bh = 48f * k;
            Rect b = new Rect(safe.x + (safe.width - bw) * 0.5f, top + safe.height - bh - 18f * k, bw, bh);
            HudStyle.Panel(b, 0.7f);
            HudStyle.Text(b, RankText(EarlyPay.Rank, EarlyPay.Players) + "   RESULT", HudStyle.ValueStyle(Mathf.RoundToInt(17f * k), TextAnchor.MiddleCenter), UiTheme.GoldText);
            if (PadNav.Button(b) | GUI.Button(b, GUIContent.none, GUIStyle.none)) { elimPanelMinimized = false; Log("VERSUS elim panel reopened"); }
            LastElimPanelRect = b;
            return;
        }
        float w = Mathf.Min(420f * k, safe.width - 32f * k), h = 230f * k;
        Rect r = new Rect(safe.x + (safe.width - w) * 0.5f, top + (safe.height - h) * 0.5f, w, h);
        LastElimPanelRect = r;
        HudStyle.Panel(r, 0.82f);
        float y = r.y + 10f * k;
        HudStyle.Text(new Rect(r.x, y, w, 22f * k), "VERSUS", HudStyle.LabelStyle(Mathf.RoundToInt(15f * k), TextAnchor.MiddleCenter), UiTheme.TextSub);
        y += 22f * k;
        HudStyle.Text(new Rect(r.x, y, w, 46f * k), RankText(EarlyPay.Rank, EarlyPay.Players), HudStyle.ValueStyle(Mathf.RoundToInt(38f * k), TextAnchor.MiddleCenter), UiTheme.GoldText);
        y += 48f * k;
        string why = me.ReaperFatal ? (Loc.Ready(LocPendingReview.VsOutByReaper) ? Loc.T(LocPendingReview.VsOutByReaper) : "CAUGHT BY THE REAPER")
                                    : (Loc.Ready(LocPendingReview.VsOut) ? Loc.T(LocPendingReview.VsOut) : "ELIMINATED");
        HudStyle.Text(new Rect(r.x, y, w, 24f * k), why + "   " + System.Math.Floor(me.FinalDistance).ToString("N0") + " m", HudStyle.ValueStyle(Mathf.RoundToInt(18f * k), TextAnchor.MiddleCenter), new Color(1f, 0.6f, 0.55f));
        y += 26f * k;
        int left = RunnersLeft();
        string runners = Loc.Ready(LocPendingReview.VsRunnersLeft) ? Loc.F(LocPendingReview.VsRunnersLeft, left) : $"{left} RUNNING";
        HudStyle.Text(new Rect(r.x, y, w, 22f * k), runners, HudStyle.LabelStyle(Mathf.RoundToInt(15f * k), TextAnchor.MiddleCenter), Color.white);
        y += 30f * k;
        // ボタン: 観戦する / (JOIN) 終了して RESULT へ。HOST は部屋を保つので試合の終わりまで(説明の一行)
        bool host = NetCombat.Authority;
        float gap = 12f * k, bh2 = 44f * k;
        float bw2 = host ? w - 40f * k : (w - 40f * k - gap) * 0.5f;
        Rect watch = new Rect(r.x + 20f * k, y, bw2, bh2);
        HudStyle.Panel(watch, 0.9f);
        string watchTxt = Loc.Ready(LocPendingReview.VsSpectate) ? Loc.T(LocPendingReview.VsSpectate) : "SPECTATE";
        HudStyle.Text(watch, watchTxt, HudStyle.ValueStyle(Mathf.RoundToInt(17f * k), TextAnchor.MiddleCenter), Color.white);
        if (PadNav.Button(watch) | GUI.Button(watch, GUIContent.none, GUIStyle.none)) { elimPanelMinimized = true; Log("VERSUS elim panel -> spectate"); }
        if (!host)
        {
            Rect fin = new Rect(watch.xMax + gap, y, bw2, bh2);
            HudStyle.Panel(fin, 0.9f);
            UiKit.Fill(new Rect(fin.x, fin.yMax - 3f * k, fin.width, 3f * k), UiTheme.GoldText);
            string finTxt = Loc.Ready(LocPendingReview.VsFinishToResult) ? Loc.T(LocPendingReview.VsFinishToResult) : "RESULT";
            HudStyle.Text(fin, finTxt, HudStyle.ValueStyle(Mathf.RoundToInt(17f * k), TextAnchor.MiddleCenter), UiTheme.GoldText);
            if (PadNav.Button(fin) | GUI.Button(fin, GUIContent.none, GUIStyle.none)) FinishEliminatedNow(gm, "button");
        }
        else
        {
            string note = Loc.Ready(LocPendingReview.VsHostStays) ? Loc.T(LocPendingReview.VsHostStays) : "";
            if (note.Length > 0) HudStyle.Text(new Rect(r.x, y + bh2 + 4f * k, w, 20f * k), note, HudStyle.LabelStyle(Mathf.RoundToInt(13f * k), TextAnchor.MiddleCenter), UiTheme.TextSub);
        }
    }

    // JOIN の脱落した本人: ここで終わって RESULT へ(脱落までの MILE + 決まった順位のボーナスを持ち帰る)。HOST は呼ばない(部屋を保つ)
    public void FinishEliminatedNow(GameManager gm, string via)
    {
        if (gm == null || gm.IsGameOver || EarlyPay == null || NetCombat.Authority) return;
        Log($"VERSUS eliminated player finishes now via {via}: rank {EarlyPay.Rank}/{EarlyPay.Players}");
        gm.NetSetVersusPay(EarlyPay.Rank, EarlyPay.Players, EarlyPay.RankBonus, EarlyPay.ReaperBonus);
        gm.NetForceGameOver("VERSUS ELIMINATED (result)");
    }

    // 2026-12-11 初回アップデート: HOST との接続が切れた時、VERSUS で脱落済み(EarlyPay = HOST が決めた順位とボーナスを受け取り済み)の本人は
    //  その場で RESULT へ(持ち帰りは「終了して RESULT へ」と同じ)。それ以外(CO-OP・走っている人・順位をまだ受け取っていない)は false = 今までどおり
    public static int HostLostElimFinishes { get; private set; } // 確認用
    public static bool FinishEliminatedAfterHostLost(GameManager gm, string via)
    {
        var m = Instance;
        if (m == null || gm == null || !gm.HasStarted || gm.IsGameOver || m.EarlyPay == null) return false;
        if (Mode != MultiplayerGameMode.Versus || LegacyVersusRules || NetCombat.Authority) return false;
        m.FinishEliminatedNow(gm, "host lost (" + via + ")");
        if (gm.IsGameOver) HostLostElimFinishes++;
        return gm.IsGameOver;
    }

    // RESULT の一覧(試合が続いている間 = 早く終えた人の画面): 決まった順位 + まだ走っている人
    void VersusLiveLines(List<ResultLine> into)
    {
        int local = NetCombat.LocalPlayerNumber;
        var fixedRows = new List<Rec>(); var running = new List<Rec>();
        foreach (var r in recs.Values) { if (r.FinalRank > 0) fixedRows.Add(r); else running.Add(r); }
        running.Sort((a, b) => b.Distance.CompareTo(a.Distance));
        fixedRows.Sort((a, b) => a.FinalRank.CompareTo(b.FinalRank));
        foreach (var r in running)
            into.Add(new ResultLine { text = $"--  {NetPlayer.TagOf(r.Pn)}   {System.Math.Floor(r.Distance):N0} m   RUNNING", self = r.Pn == local });
        foreach (var r in fixedRows)
            into.Add(new ResultLine { text = $"#{r.FinalRank}  {NetPlayer.TagOf(r.Pn)}   {System.Math.Floor(r.FinalDistance):N0} m   " + (r.State == PState.Out ? "(DISCONNECTED)" : r.ReaperFatal ? "OUT  REAPER" : "OUT"), self = r.Pn == local });
    }
}
