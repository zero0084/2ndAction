#if UNITY_EDITOR || DEVELOPMENT_BUILD
// 開発版(Editor / Development Build)だけ(NetAutoTest 本体と同じ)
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// 2026-12-05 依頼K: シールド/復活の状態表示の HOST/JOIN の一致(-netAutoSurvHud 1 [-netAutoShotDir <dir>])
//  両方がその場に立ち、同じ時刻に同じことをする:
//   10  Shield Lv9(3 枚)+ ONE MORE CHANCE Lv9 + PHOENIX Lv5 を付ける
//   12  SHK 行(本人: 膜/点/印、ほかの人: CardStateVar の bit と描いた膜/光)+ 撮影
//   13  各端末の事故(障害物の経路)で Shield を 1 枚使う → 15 SHK + 撮影
//   16  Shield を全部外す → 18 SHK + 撮影(ほかの人の膜が消える)
//   19  カードの短い無敵(1.5 秒)→ 19.5 SHK + 撮影(ほかの人には白い光)
//   22  終わり
public partial class NetAutoTest
{
    bool shkOn;
    readonly HashSet<string> shkDone = new HashSet<string>();
    static readonly System.Reflection.MethodInfo ShkGrantInv = typeof(GameManager).GetMethod("GrantCardInvincible", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);

    bool ParseSurvHudArg(string a, string next)
    {
        if (a == "-netAutoSurvHud") { shkOn = next == "1"; return true; }
        return false;
    }

    bool Shk(float at, string key) => runTime >= at && shkDone.Add(key);

    void ShkLog(GameManager gm, PlayerController pc, string tag)
    {
        var remote = new List<string>();
        foreach (var p in NetPlayer.All)
            if (p != null && p.IsSpawned && !p.IsOwner) remote.Add($"P{p.PlayerNumber}:bits={p.CardStateVar.Value & 3}");
        L($"SHK {tag} role={role} me=P{NetCombat.LocalPlayerNumber} shield={pc.ShieldCharges} cardInv={gm.CardInvincibleActive} myBits={gm.NetCardStateByte() & 3} film={ShieldFx.ShownFilm} dots={ShieldFx.ShownDots} remoteFilms={ShieldFx.RemoteFilms} remoteGlows={ShieldFx.RemoteGlows} remotes=[{string.Join(" ", remote)}] drawn=[{string.Join(" ", RunBuildHud.SurvivalDrawnLog)}]");
        if (!string.IsNullOrEmpty(shotDir)) ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(shotDir, $"shk_{tag}_{role}_P{NetCombat.LocalPlayerNumber}.png"));
    }

    void SurvHudTick(GameManager gm)
    {
        if (!shkOn || gm == null || !gm.HasStarted) return;
        var pc = PlayerController.Instance; if (pc == null) return;
        PlayerController.DebugRunOnlyScale = 0.0001f;
        bool hurtWindow = runTime >= 12.9f && runTime < 13.6f;
        SetPrivateProperty(gm, "InvincibleMode", !hurtWindow);
        if (Shk(9.5f, "setup"))
        {
            var tm = TerrainManager.Instance;
            if (tm != null) { tm.enemySpawnChance = 0f; tm.pitChanceBase = 0f; tm.pitChanceMax = 0f; tm.pitChanceRampPer1000m = 0f; }
            var os = FindFirstObjectByType<ObstacleSpawner>(); if (os != null) os.enabled = false;
            if (EncounterDirector.Instance != null) EncounterDirector.Instance.enabled = false;
            BossManager.SuppressGates = true;
            if (!NetCombat.Authority) pc.transform.position += Vector3.right * 2.5f; // 撮影で 2 人が重ならないよう JOIN を少し前へ(ほかの人の膜/光を見分けるため)
        }
        if (Shk(10f, "apply"))
        {
            QaCardProbe.Reset(gm);
            var shkCards = new[] { ("shield", 9), ("one_more_chance", 9), ("phoenix", 5) };
            foreach (var (id, lv) in shkCards)
            { var c = CardDatabase.FindBaseById(id); if (c != null) gm.ApplyCardEffectsStacked(c, lv); }
            gm.QaSetRunCardList(shkCards); // HUD の欄にも並べる(状態の印を描かせる)
            QaCardProbe.SetLives(gm, gm.maxLives);
            if (NetCombat.Authority) NetMatch.HostLocalHpChanged("qa-survhud"); else NetMatch.RequestSetMax(gm.maxLives, true);
        }
        if (Shk(12f, "s1")) ShkLog(gm, pc, "1_full");
        if (Shk(13f, "hit")) { SetPrivateField(pc, "hitInvincibleTimer", 0f); pc.TakeDamage(false, "Obstacle:QaAcc", CombatScale.HpPerHeart); }
        if (Shk(15f, "s2")) ShkLog(gm, pc, "2_blocked");
        if (Shk(16f, "strip")) pc.AddShieldCharges(-pc.ShieldCharges);
        if (Shk(18f, "s3")) ShkLog(gm, pc, "3_noShield");
        if (Shk(19f, "inv")) ShkGrantInv?.Invoke(gm, new object[] { 1.5f });
        if (Shk(19.5f, "s4")) ShkLog(gm, pc, "4_cardInvincible");
        if (Shk(22f, "end")) { L($"SHK finished role={role}"); Finish("survhud done"); }
    }
}
#endif
