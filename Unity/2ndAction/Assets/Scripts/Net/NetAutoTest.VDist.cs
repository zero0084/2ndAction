#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Text;
using UnityEngine;

// 2026-12-03 依頼G(マスター方針2通目): VERSUS の距離のずれの計測(開発版の自動試験だけ)。
//  VDIST 行 = この端末の「自分の個人の距離(own)・コース上の位置(raw)・HUD・この端末の順位表の各人の値・位置の同期で見えている他人の距離」。
//  2秒ごと + 出来事(ボス戦の始まり/終わり・1km 通過・時間切れ・順位表の確定)。utc は同じ PC の時計なので端末をまたいで並べられる。
//  判定は Docs/Multi_2026-12-03/G/vdist.py(通信の遅れの一時的な差 = 速さ × 遅れ と、止まっている時/確定後の差 = 計算の不一致を分ける)
public partial class NetAutoTest
{
    float vdistNext = -1f;
    bool vdistBoss, vdistTimeUp, vdistResult;
    int vdistKm = -1;

    void VDistTick()
    {
        var gm = GameManager.Instance;
        var pc = PlayerController.Instance;
        var m = NetMatch.Instance;
        if (gm == null || pc == null || m == null || !NetMatch.Active) return;
        string ev = null;
        bool boss = NetCombat.Authority ? (BossManager.Instance != null && BossManager.Instance.HoldsRun) : NetCombat.RemoteBossHold;
        if (boss != vdistBoss) { vdistBoss = boss; ev = boss ? "boss_on" : "boss_off"; }
        int km = (int)(gm.MaxDistanceExact / 1000.0);
        if (vdistKm < 0) vdistKm = km;
        else if (km > vdistKm) { vdistKm = km; ev = ev ?? $"km{km}"; }
        if (m.TimeUp && !vdistTimeUp) { vdistTimeUp = true; ev = "timeup"; }
        if (m.Results.Count > 0 && !vdistResult) { vdistResult = true; ev = "result"; }
        float now = Time.realtimeSinceStartup;
        if (ev == null && now < vdistNext) return;
        vdistNext = now + 2f;
        var sb = new StringBuilder();
        sb.Append($"VDIST ev={ev ?? "tick"} t={runTime:F2} me=P{NetCombat.LocalPlayerNumber} host={(NetCombat.Authority ? 1 : 0)} mode={NetRunLauncher.ActiveMode}");
        sb.Append($" own={NetMatch.OwnDistance(pc):F2} raw={pc.DistanceExact:F2} game={gm.MaxDistanceExact:F2} hud={gm.HudDistanceExact:F2} spd={pc.CurrentAutoRunSpeed:F2} boss={(boss ? 1 : 0)} segs={GameManager.MpBossSegmentCount} warps={gm.WarpExclusions}");
        sb.Append(" tbl=");
        foreach (var kv in m.Records) sb.Append($"P{kv.Key}:{kv.Value.Distance:F2}/{kv.Value.FinalDistance:F2}/{kv.Value.State},");
        sb.Append(" seen=");
        foreach (NetPlayer p in NetPlayer.All) if (p != null && !p.IsOwner) sb.Append($"P{p.PlayerNumber}:{p.RemoteDistance:F2}@{(now - p.LastSnapshotRealtime) * 1000f:F0}ms,");
        if (m.Results.Count > 0) { sb.Append(" res="); foreach (var r in m.Results) sb.Append($"P{r.Pn}:{r.Distance:F2}#{r.Rank},"); }
        L(sb.ToString());
    }
}
#endif
