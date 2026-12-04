#if UNITY_EDITOR || DEVELOPMENT_BUILD
// 開発版(Editor / Development Build)だけ(NetAutoTest 本体と同じ)
using System.Collections.Generic;
using UnityEngine;

// 2026-12-05 依頼I: 「コードを見ただけで PASS にしない」ための実動作の筋書き(-netAutoIFix <名前>)。
//  HOST と JOIN が同じ時刻に同じことをして、HOST 自身(1人用と同じ TryDamagePlayer / 当たり判定)と JOIN(申告 → HOST の確定)の結果を数で並べる。
//  -qaLegacyI / -qaLegacyH を付けると直す前の動き(比較用)。
//   dmg   : -netAutoIEvents "t:種類[:値],..." の被弾を順に起こす(種類は下の IExec)。各被弾の 1.8 秒後に
//           IDMG(HOST: 自分の減り / P2 の減り)と IDMGS(各端末の自分のカードの数え)を書く
//   after : dmg と同じ(被弾の後のカードの確認用の名前)
//   kb    : 止まった雑魚を HOST と JOIN が同じ種類の攻撃で叩き、HOST の画面での押された量を比べる(IKB)
//   elem  : ボスへカードの BREAK(ElementSystem.AddCardStagger。カードが呼ぶ入口)を HOST と JOIN が同じ量だけ入れ、HOST のゲージの増えを比べる(IELEM)
//   herd  : HERD SPLITTER を持って雑魚を主攻撃/カードの弾で倒す。撃破の数・押した数・周りの押された量(IHERD)
//   watch : 2 秒ごとに IWATCH(カードの数・選択の状態・距離・状態)。C1/C2/C3/C5 の既存の筋書きの引数と一緒に使う
public partial class NetAutoTest
{
    string ifix = "", ievents = "";
    bool iOwnHpEv; // 筋書きに DOWN させる出来事がある(KeepAlive の無敵/HP の補充を止める)
    bool IFixOwnsHp => ifix == "dmg" || ifix == "after" || iOwnHpEv || cjOn || shkOn; // 依頼J(-netAutoCardJ)も HP を筋書きが決める
    class IEv { public float T; public string Kind; public int Arg; public bool Done, Reported; public int HostLost, HostN, JoinLost, JoinN, HostShield, Noise; public string Tag => $"{T:F0}:{Kind}:{Arg}"; }
    readonly List<IEv> iev = new List<IEv>();
    float iWinUntil = -1f, iStandFrom = -1f, iWatchTimer, iHoldKmh = -1f;
    bool iInit;
    int iHostShield;

    bool ParseIFixArg(string a, string next)
    {
        if (a == "-netAutoIFix") { ifix = next ?? ""; return true; }
        if (a == "-netAutoIEvents") { ievents = next ?? ""; iOwnHpEv = ievents.Contains(":down") || ievents.Contains(":jdown") || ievents.Contains(":rhp"); return true; }
        return false;
    }

    static bool IsDamageKind(string k) => k == "band" || k == "fire" || k == "rock" || k == "scythe" || k == "obst" || k == "fall" || k == "contact" || k == "wall" || k == "hfix" || k == "melee";

    void IFixInit(GameManager gm)
    {
        iInit = true;
        foreach (var e in (ievents ?? "").Split(','))
        {
            var p = e.Split(':');
            if (p.Length < 2 || !float.TryParse(p[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float t)) continue;
            int v = 0; if (p.Length > 2) int.TryParse(p[2], out v);
            iev.Add(new IEv { T = t, Kind = p[1], Arg = v });
        }
        if (IFixOwnsHp || ifix == "kb" || ifix == "herd" || ifix == "elem" || ifix == "watch") GameManager.BlockExpGain = true; // 途中のレベルアップで別のカードが付かないように
        GameManager.QaDamageEvent += (reason, dmg, before, after) =>
        {
            var ev = ActiveEv(); if (ev == null) return;
            if (!Expected(ev.Kind, reason)) { ev.Noise++; L($"IDMG noise self ev={ev.Tag} reason={reason} hp {before}->{after}"); return; }
            ev.HostLost += before - after; ev.HostN++;
            L($"IDMG self role={role} ev={ev.Tag} reason={reason} dmg={dmg} hp {before}->{after}");
        };
        GameManager.QaShieldEvent += reason => { iHostShield++; var ev = ActiveEv(); if (ev != null) ev.HostShield++; };
        if (NetCombat.Authority)
            NetMatch.QaHostDamageEvent += (pn, source, amount, before, after) =>
            {
                var ev = ActiveEv(); if (ev == null) return;
                if (!Expected(ev.Kind, source)) { ev.Noise++; L($"IDMG noise remote P{pn} ev={ev.Tag} src={source} hp {before}->{after}"); return; }
                ev.JoinLost += before - after; ev.JoinN++;
                L($"IDMG remote P{pn} ev={ev.Tag} src={source} amount={amount} hp {before}->{after}");
            };
        L($"IFIX init role={role} scenario={ifix} events={iev.Count} legacyI={GameManager.QaLegacyI} legacyH={GameManager.QaLegacyH} cards={cardsArg}");
    }

    // HOST と JOIN の筋書きの時計は少しずれる(JOIN が先に被弾することがある)ので前後に広めに取り、出どころの文字で本物の出来事か確かめる
    IEv ActiveEv()
    {
        for (int i = iev.Count - 1; i >= 0; i--)
        {
            var e = iev[i];
            if (IsDamageKind(e.Kind) && runTime >= e.T - 1.0f && runTime <= e.T + 1.6f) return e;
        }
        return null;
    }
    static bool Expected(string kind, string src)
    {
        if (src == null) return false;
        switch (kind)
        {
            case "band": return src.Contains("QaBand") || src.Contains("NetTrackedHazard"); // 直す前(-qaLegacyI)は JOIN の出どころが申告の文字のまま
            case "fire": return src.Contains("QaFire") || src.Contains("Fireball");
            case "rock": return src.Contains("CaveBossFallRock");
            case "scythe": return src.Contains("QaScythe");
            case "hfix": return src.Contains("QaHFix");
            default: return src.Contains("QaAcc");
        }
    }

    bool iFlatDone;
    void IFixTick(GameManager gm)
    {
        // B7(after): 穴に落ちると落下の被弾と復帰の無敵が出来事に重なる → 穴を出さない(HOST/JOIN とも走り出す前に同じ設定)
        if (ifix == "after" && !iFlatDone && TerrainManager.Instance != null)
        {
            iFlatDone = true; var tm = TerrainManager.Instance;
            tm.pitChanceBase = 0f; tm.pitChanceMax = 0f; tm.pitChanceRampPer1000m = 0f;
            L("IFIX after: pits off");
        }
        if (ifix == "" || gm == null || !gm.HasStarted || (!cardsDone && !string.IsNullOrEmpty(cardsArg))) return;
        var pc = PlayerController.Instance;
        if (pc == null) return;
        if (!iInit) IFixInit(gm);
        if (IFixOwnsHp) SetPrivateProperty(gm, "InvincibleMode", !(runTime < iWinUntil));
        // JOIN の時計は HOST より少し遅れることがあり、HOST が書き換えた HP が JOIN の出来事の時刻より先に届く → 予定時刻の前後 1 秒も外す
        bool hpQuiet = runTime < iHpQuietUntil;
        if (!NetCombat.Authority) foreach (var e in iev) if ((e.Kind == "full" || e.Kind == "hp" || e.Kind == "max" || e.Kind == "rhp") && runTime >= e.T - 1.0f && runTime <= e.T + 1.0f) hpQuiet = true;
        if (!NetCombat.Authority && hpQuiet) SetPrivateField(gm, "netLastAuthHp", -1);
        // 火球の出来事の前後は自動操作と高速補助の攻撃を止める(主攻撃が火球を跳ね返すと当たらない)
        bool quiet = false;
        foreach (var e in iev) if (e.Kind == "fire" && runTime >= e.T - 0.6f && runTime <= e.T + 1.5f) quiet = true;
        if (quiet != iQuiet) { iQuiet = quiet; if (quiet) { iNoBot0 = noBot; iAssist0 = assistOff; iScale0 = PlayerController.DebugRunOnlyScale; noBot = true; assistOff = true; } else { noBot = iNoBot0; assistOff = iAssist0; PlayerController.DebugRunOnlyScale = iScale0; } }
        if (iQuiet) PlayerController.DebugRunOnlyScale = 0.0001f; // その場に立つ(操作を止めた間に障害物/敵へ走り込まない)
        if (iQuiet) { }
        else if (iStandFrom >= 0f && runTime >= iStandFrom) PlayerController.DebugRunOnlyScale = 0.0001f; // その場に立つ(押された量を測る)
        else if (iHoldKmh > 0f) // 走る速さをこの km/h に保つ(-netAutoCondHoldKmh と同じ方法。地形の間隔は変えない)
        {
            float cur = pc.AbilityRunSpeed / Mathf.Max(0.0001f, PlayerController.DebugRunOnlyScale);
            if (cur > 0.5f) PlayerController.DebugRunOnlyScale = Mathf.Clamp(iHoldKmh / GameManager.KmhPerMps / cur, 0.05f, 100f);
        }
        foreach (var e in iev)
        {
            if (!e.Done && runTime >= e.T) { e.Done = true; IExec(gm, pc, e); }
            if (e.Done && !e.Reported && runTime >= e.T + 1.8f) { e.Reported = true; IReport(gm, pc, e); }
        }
        // HOST との接続が切れた案内: 人と同じく少し読んでから「このまま走る」(-netAutoNatural と同じ)
        if (NetSession.Instance != null && NetSession.Instance.ConnectionLostPending && gm.HasStarted && !gm.IsGameOver)
        {
            if (iConnLostAt < 0f) { iConnLostAt = Time.unscaledTime; L($"ICUT connection lost banner t={runTime:F1} role={role} downed={pc.NetIsDowned} paused={NetDebugUI.ConnLostPausedNow}"); }
            else if (Time.unscaledTime - iConnLostAt > 2f) { L($"ICUT continue pressed t={runTime:F1} downed={pc.NetIsDowned}"); NetDebugUI.ContinueAfterConnectionLost(); iConnLostAt = -1f; }
        }
        if (iCutSeen < 0f && NetSession.Instance != null && NetSession.Instance.ConnectionLostPending) iCutSeen = runTime;
        if (iCutSeen >= 0f && !iCutEndLogged && (gm.IsGameOver || runTime > iCutSeen + 25f))
        {
            iCutEndLogged = true;
            L($"ICUT end t={runTime:F1} since={runTime - iCutSeen:F1}s role={role} gameOver={gm.IsGameOver} win={gm.IsWin} reason={gm.DeathReason} downed={pc.NetIsDowned} dist={NetMatch.OwnDistance(pc):F1} ts={Time.timeScale:F2} frame={Time.frameCount}");
        }
        // 選択の画面の開け閉め(C1〜C3): 開いた/閉じた時のカードの数
        bool open = gm.IsLocalChoiceOpen;
        if (open != iWasOpen)
        {
            iWasOpen = open;
            L($"ICHOICE {(open ? "open" : "close")} t={runTime:F1} role={role} cards={gm.UpgradeCount} pendingLv={gm.PendingLevelUpCount} bossQ={GetPrivateField(gm, "bossRewardDeferredPending")} kind={GetPrivateField(gm, "pendingChoiceKind")} state={StateOf()}");
        }
        if (gm.UpgradeCount != iCards) { L($"ICARDS t={runTime:F1} role={role} {iCards}->{gm.UpgradeCount} open={open} state={StateOf()}"); iCards = gm.UpgradeCount; }
        if (ifix == "kb") KbTick(gm, pc);
        else if (ifix == "elem") ElemTick(gm, pc);
        else if (ifix == "herd") HerdTick(gm, pc);
        else if (ifix == "watch")
        {
            iWatchTimer -= Time.unscaledDeltaTime;
            if (iWatchTimer <= 0f) { iWatchTimer = 2f; IWatch(gm, pc); }
        }
    }

    bool iQuiet, iNoBot0, iAssist0; float iScale0 = 1f, iHpQuietUntil = -1f;
    float iConnLostAt = -1f, iCutSeen = -1f; bool iCutEndLogged, iWasOpen; int iCards = -1;
    static string StateOf() { var me = NetMatch.Get(NetCombat.LocalPlayerNumber); return me != null ? me.State.ToString() : "-"; }

    void IWatch(GameManager gm, PlayerController pc)
    {
        var me = NetMatch.Get(NetCombat.LocalPlayerNumber);
        L($"IWATCH t={runTime:F1} role={role} cards={gm.UpgradeCount} pendingLv={gm.PendingLevelUpCount} open={gm.IsLocalChoiceOpen} seq={gm.IsRewardSequenceRunning} waiting={gm.IsRewardSequenceWaitingForSelection} " +
          $"bossQ={GetPrivateField(gm, "bossRewardDeferredPending")} state={(me != null ? me.State.ToString() : "-")} hp={(me != null ? me.Hp : gm.Lives)} dist={NetMatch.OwnDistance(pc):F1} gameOver={gm.IsGameOver} runOver={(NetMatch.Instance != null && NetMatch.Instance.RunOver)} " +
          $"netActive={NetMatch.Active} runState={NetRunLauncher.RunState} frame={Time.frameCount}");
    }

    // ---------------------------------------------------------------- 被弾の出来事
    void Window(float sec) { iWinUntil = Mathf.Max(iWinUntil, runTime + sec); if (IFixOwnsHp) SetPrivateProperty(GameManager.Instance, "InvincibleMode", false); }

    void LocalHit(GameManager gm, PlayerController pc, bool fall, string source, int amount)
    {
        SetPrivateProperty(gm, "InvincibleMode", false);
        pc.TakeDamage(fall, source, amount);
    }

    void IExec(GameManager gm, PlayerController pc, IEv e)
    {
        bool host = NetCombat.Authority;
        const int H = CombatScale.HpPerHeart;
        // JOIN: 試験が HP を書き換えた下がり(HOST の表から届く)は被弾ではない。その間は JOIN の被弾の後のカードの基準を外す(MapCardsJoinAuthHp)
        if (!host && (e.Kind == "full" || e.Kind == "hp" || e.Kind == "max" || e.Kind == "rhp")) iHpQuietUntil = runTime + 0.8f;
        switch (e.Kind)
        {
            case "max": // 最大HP(ハート)を揃えて満タン
            {
                int v = Mathf.Max(1, e.Arg) * H;
                gm.maxLives = v; SetPrivateProperty(gm, "Lives", v);
                if (host) NetMatch.HostLocalHpChanged("qa-max"); else NetMatch.RequestSetMax(v, true);
                break;
            }
            case "full":
            case "hp":
                if (host)
                {
                    int v = e.Kind == "full" ? gm.MaxLives : Mathf.Max(1, e.Arg) * H;
                    SetPrivateProperty(gm, "Lives", Mathf.Min(v, gm.MaxLives));
                    NetMatch.HostLocalHpChanged("qa-" + e.Kind);
                    NetMatch.QaSetRemoteHp(e.Kind == "full" ? 0 : v);
                }
                break;
            case "kmh": iHoldKmh = e.Arg; break;
            case "stand": iStandFrom = runTime; break;
            case "band":
                Window(1.2f);
                if (host) SpawnBand(e.Arg);
                break;
            case "fire":
                Window(1.2f);
                if (host) SpawnFireballs(e.Arg);
                break;
            case "rock": // HOST が直接決める被弾(洞窟の落石): 自分は 1人用の経路、相手は HostDamageRemoteInRange
            case "scythe": // 同じく(死神の大鎌の経路の出どころ。死神の規則は付けない)
                Window(1.2f);
                if (host)
                {
                    string src = e.Kind == "rock" ? "CaveBossFallRock" : "BossCombatPart:QaScythe";
                    int amt = BossManager.ScaleDamage(Mathf.Max(1, e.Arg) * 1);
                    LocalHit(gm, pc, false, src, amt);
                    NetMatch.HostDamageRemoteInRange(-1e9f, 1e9f, -1e9f, 1e9f, src, NetMatch.NewHostAttackKey(), amt);
                }
                break;
            case "downhost": // HOST だけ倒れる(1 ハートにしてから大きな被弾)
                if (host) { SetPrivateProperty(gm, "Lives", H); NetMatch.HostLocalHpChanged("qa-down"); Window(1.2f); LocalHit(gm, pc, false, "Obstacle:QaAccDown", H * 5); }
                break;
            case "rhp": if (host) NetMatch.QaSetRemoteHp(Mathf.Max(1, e.Arg) * H); break; // 他の人の HP を揃える(HOST の表)
            case "jdown": // JOIN だけ倒れる(先に rhp:1 で 1 ハートにしておく)
                if (!host) { Window(1.2f); LocalHit(gm, pc, false, "Obstacle:QaAccDown", H); }
                break;
            case "obst": Window(1.2f); LocalHit(gm, pc, false, "Obstacle:QaAcc", H); break;
            case "wall": Window(1.2f); LocalHit(gm, pc, false, "TerrainWall:QaAcc", H); break;
            case "contact": Window(1.2f); LocalHit(gm, pc, false, "Enemy:QaAcc", H); break;
            case "melee": Window(1.2f); LocalHit(gm, pc, false, "EnemyMelee:QaAcc", H); break;
            case "fall": Window(1.2f); LocalHit(gm, pc, true, "QaAccFall", H); break;
            case "hfix": Window(1.2f); LocalHit(gm, pc, false, "QaHFixN" + Mathf.Clamp(e.Arg, 1, 9), Mathf.Clamp(e.Arg, 1, 9) * H); break;
            case "sh": // Shield を 1 つ持たせる(持っていなければ)。B3: HOST が決める被弾に JOIN の Shield が効くか、を出来事の直前に揃えて確かめる
                if (pc.ShieldCharges <= 0) pc.AddShieldCharges(1);
                break;
            case "bkill": // HOST: 生きているボスを「P<arg> の攻撃」で倒す(報酬の受け取り手 = ラストヒットを決めて C1/C3 の条件を作る)
                if (host)
                    foreach (var wb in FindObjectsByType<WildBossBase>(FindObjectsSortMode.None))
                    {
                        if (wb == null || wb.IsDead) continue;
                        int amt = Mathf.Max(1, wb.Hp) + 1;
                        if (e.Arg <= 1) wb.TakeDamage(amt, wb.CenterWorld);
                        else wb.NetApplyRemoteHit(e.Arg, amt, wb.CenterWorld, PlayerAttackKind.Normal, false);
                        L($"IBKILL boss={wb.name} by=P{Mathf.Max(1, e.Arg)} dead={wb.IsDead} hp={wb.Hp}");
                    }
                break;
        }
        L($"IEV {e.Tag} role={role} kmh={pc.CurrentRunKmh:F0} dist={NetMatch.OwnDistance(pc):F0} hp={TableHp(gm)}/{gm.MaxLives} legacyI={GameManager.QaLegacyI}");
    }

    void IReport(GameManager gm, PlayerController pc, IEv e)
    {
        string own = $"tableHp={TableHp(gm)}/{gm.MaxLives} shield={pc.ShieldCharges}+{pc.TempShieldCount} phoenix={gm.PhoenixCharges} revives={GameManager.PhoenixRevives} netPhoenix={GameManager.NetPhoenixByHost} " +
                     $"heavy={GameManager.HeavyArmorSaves} revenge={MapCardRules.RevengeTriggers} revengeOn={pc.RevengeActive} lastChance={GameManager.LastChances} secondWind={GameManager.SecondWinds} secondRise={MapCardRules.SecondRises} " +
                     $"bastion={pc.TempShieldCountOf(PlayerController.TempShieldSource.LastBastion)} cdReduced={CardDefense.Reduced} hjConsumed={CardDefense.HostJudgedConsumed} shieldBlocks={GameManager.ShieldBlocks} inv={gm.CardInvincibleActive} joinAfter={GameManager.JoinAfterDamageCalls}";
        L($"IDMGS {e.Tag} role={role} {own}");
        if (NetCombat.Authority && IsDamageKind(e.Kind))
            L($"IDMG ev={e.Tag} host={e.HostLost}({e.HostN}) join={e.JoinLost}({e.JoinN}) noise={e.Noise} hostShield={e.HostShield} same={e.HostLost == e.JoinLost} kmh={pc.CurrentRunKmh:F0} legacyI={GameManager.QaLegacyI} " +
              $"fromRemoved={NetAttackSync.HitInfoFromRemoved} unknown={NetAttackSync.HitInfoUnknown} accJoin={NetMatch.JoinAccidentApplied} hjDef={NetMatch.HostJudgedDefenseApplied} joinClaimsReduced={CardDefense.JoinClaimsReduced}");
    }

    // 全員(HOST と他の人の分身)を覆う、ボスの地面の帯(TrackedHazard = 荒野のボスの柱と同じ部品)。消えるまで 0.45 秒
    void SpawnBand(int amount)
    {
        var pc = PlayerController.Instance;
        float x0 = pc.transform.position.x, x1 = x0, y0 = pc.transform.position.y;
        foreach (var p in NetPlayer.All)
            if (p != null && p.Avatar != null) { var ap = p.Avatar.transform.position; x0 = Mathf.Min(x0, ap.x); x1 = Mathf.Max(x1, ap.x); y0 = Mathf.Min(y0, ap.y); }
        float lead = pc.CurrentAutoRunSpeed * 0.6f;
        x0 -= 6f; x1 += 6f + lead;
        const float h = 18f;
        var hz = TrackedHazard.Create((x0 + x1) * 0.5f, x1 - x0, h, 0.25f, 0.2f, new Color(1f, 0.3f, 0.1f));
        hz.damageAmount = amount;
        hz.gameObject.name = "QaBand" + amount;
        var tp = hz.transform.position; tp.y = y0 - 4f + h * 0.5f; hz.transform.position = tp;
        L($"IBAND amount={amount} x={FloatingOrigin.ToLogical(x0):F1}..{FloatingOrigin.ToLogical(x1):F1} y={y0 - 4f:F1}..{y0 - 4f + h:F1}");
    }

    // 各プレイヤーに重ねた火球(当たると消える弾)
    void SpawnFireballs(int amount)
    {
        var pc = PlayerController.Instance;
        var list = new List<Vector3> { pc.transform.position };
        foreach (var p in NetPlayer.All) if (p != null && !p.IsOwner && p.Avatar != null) list.Add(p.Avatar.transform.position);
        foreach (var at in list)
        {
            // 体に重ねて出し(主攻撃で跳ね返されないうちに当たる)、0.25 秒で消す = JOIN の申告が届く頃には HOST の側で消えている(依頼Iの原因 a)
            var go = FireballController.Create(TerrainManager.Instance != null ? TerrainManager.Instance.squareSprite : null, at + new Vector3(0.3f, 0.8f, 0f), new Vector2(-2f, 0f)); // 体に重ねる(この間は自動操作/補助の攻撃を止めて跳ね返さない = IFixTick)
            go.name = "QaFire" + amount;
            var fb = go.GetComponent<FireballController>(); if (fb != null) fb.damageAmount = amount;
            Object.Destroy(go, 0.25f + Mathf.Clamp(NetPing.MaxMs / 1000f, 0f, 1f)); // 遅延ありでも JOIN の写しが出るだけの長さ(消えた後に申告が届く)
        }
    }

    // ---------------------------------------------------------------- B5 ノックバック
    readonly List<EnemyController> iMobs = new List<EnemyController>();
    readonly float[] kbX0 = new float[8];
    float kbHitAt = -1f; int kbRound; bool kbSpawned;
    static readonly float[] KbScale = { 1f, 0.3f, 0f };
    static readonly bool[] KbNoKb = { false, false, true };

    EnemyController SpawnDummy(float ahead, int hp)
    {
        var tm = TerrainManager.Instance; var pc = PlayerController.Instance; var def = EnemyDatabase.FindById("goblin");
        if (tm == null || pc == null || def == null) return null;
        float x = pc.transform.position.x + ahead;
        float? g = tm.GetHeightAt(x);
        var go = tm.SpawnEncounterEnemy(def, new Vector2(x, (g ?? pc.transform.position.y) + 0.6f), EnemyAiTier.T0, EnemyBehaviorKind.None);
        var en = go != null ? go.GetComponent<EnemyController>() : null;
        if (en == null) return null;
        en.ArenaDummy = true; // 接触ダメージ/攻撃なし(押される・倒れるはそのまま)
        en.maxHp = hp; en.ResetHpToMax();
        var sb = go.GetComponent<EnemySpecialBehavior>(); if (sb != null) sb.enabled = false;
        return en;
    }

    // この端末のプレイヤーの攻撃(主攻撃と同じ「PlayerAttack」の判定と PlayerAttackInfo)を、標的の位置に一瞬だけ出す
    static GameObject QaAttack(Vector3 at, float kbScale, bool noKb)
    {
        var go = new GameObject("QaAttack");
        go.tag = "PlayerAttack";
        go.transform.position = at;
        var rb = go.AddComponent<Rigidbody2D>(); rb.bodyType = RigidbodyType2D.Kinematic; rb.gravityScale = 0f;
        var col = go.AddComponent<BoxCollider2D>(); col.isTrigger = true; col.size = new Vector2(1.2f, 1.6f);
        var info = go.AddComponent<PlayerAttackInfo>();
        info.kind = PlayerAttackKind.Normal; info.knockbackScale = kbScale; info.suppressKnockback = noKb;
        Object.Destroy(go, 0.12f);
        return go;
    }

    // JOIN: HOST の雑魚の写しを、論理 X で近い物から(HOST の並べ方と同じ順)
    static List<EnemyController> LocalMobsSorted()
    {
        var l = new List<EnemyController>();
        var pc = PlayerController.Instance; float x0 = pc != null ? pc.transform.position.x : -1e9f;
        foreach (var e in Object.FindObjectsByType<EnemyController>(FindObjectsSortMode.None))
            if (e != null && e.isActiveAndEnabled && e.NetReplica && e.transform.position.x > x0 + 3f && e.transform.position.x < x0 + 45f) l.Add(e); // JOIN: HOST の雑魚の写し(名前は "Enemy")
        l.Sort((a, b) => a.transform.position.x.CompareTo(b.transform.position.x));
        return l;
    }

    void KbTick(GameManager gm, PlayerController pc)
    {
        if (iStandFrom < 0f && runTime >= 6f) iStandFrom = runTime;
        bool host = NetCombat.Authority;
        if (host && !kbSpawned && runTime >= 8f)
        {
            kbSpawned = true;
            if (TerrainManager.Instance != null) TerrainManager.Instance.ClearAllEnemies();
            foreach (float a in new[] { 7f, 14f, 21f }) { var m = SpawnDummy(a, 99999999); if (m != null) iMobs.Add(m); }
            L($"IKB spawned {iMobs.Count} dummies (A=HOST's target, B=JOIN's target, C=control) ids={string.Join(",", iMobs.ConvertAll(m => m.NetId.ToString()))}");
        }
        float hitT = 11f + kbRound * 4f;
        if (kbRound < 3 && kbHitAt < 0f && runTime >= hitT)
        {
            kbHitAt = runTime;
            var mobs = host ? iMobs : LocalMobsSorted();
            if (mobs.Count >= 2)
            {
                if (host) for (int i = 0; i < mobs.Count && i < kbX0.Length; i++) kbX0[i] = mobs[i] != null ? mobs[i].transform.position.x : 0f;
                var target = host ? mobs[0] : mobs[1];
                QaAttack(target.transform.position + Vector3.up * 0.6f, KbScale[kbRound], KbNoKb[kbRound]);
                L($"IKB hit round={kbRound} role={role} scale={KbScale[kbRound]} noKb={KbNoKb[kbRound]} target={target.name} legacyH={GameManager.QaLegacyH}");
            }
            else L($"IKB hit round={kbRound} role={role}: dummies not found ({mobs.Count})");
        }
        if (kbHitAt > 0f && runTime >= kbHitAt + 0.9f)
        {
            if (host && iMobs.Count >= 3)
            {
                float dA = iMobs[0].transform.position.x - kbX0[0], dB = iMobs[1].transform.position.x - kbX0[1], dC = iMobs[2].transform.position.x - kbX0[2];
                L($"IKB round={kbRound} scale={KbScale[kbRound]} noKb={KbNoKb[kbRound]} hostPush={dA - dC:F2} joinPush={dB - dC:F2} control={dC:F2} diff={Mathf.Abs((dA - dC) - (dB - dC)):F2} remoteKb={NetCombat.StatRemoteKbFlags} legacyH={GameManager.QaLegacyH}");
            }
            kbHitAt = -1f; kbRound++;
        }
    }

    // ---------------------------------------------------------------- B6 属性(カード)の BREAK
    //  HOST は 20/32 秒、JOIN は 26/38 秒に ElementSystem.AddCardStagger(ボス, 0.12)(カードが呼ぶ入口)。
    //  HOST は自分の分をその場で、JOIN の分は届いたフレーム(NetCardProxy.HostStagger が増えた時)にゲージの増えを測る
    int elemRound, elemHostSeen; float elemPrevF = -1f; bool elemPrevBroken;
    static readonly float[] ElemAt = { 20f, 26f, 32f, 38f };
    void ElemTick(GameManager gm, PlayerController pc)
    {
        bool host = NetCombat.Authority;
        WildBossBase boss = null;
        foreach (var b in Object.FindObjectsByType<WildBossBase>(FindObjectsSortMode.None)) if (b != null && b.isActiveAndEnabled) { boss = b; break; }
        if (boss == null) return;
        if (host && NetCardProxy.HostStagger != elemHostSeen)
        {
            elemHostSeen = NetCardProxy.HostStagger;
            L($"IELEM JOIN arrived n={elemHostSeen} gain={boss.StaggerFraction - elemPrevF:F3} f={elemPrevF:F3}->{boss.StaggerFraction:F3} brokenBefore={elemPrevBroken} broken={boss.Broken} legacyH={GameManager.QaLegacyH}");
        }
        if (elemRound < ElemAt.Length && runTime >= ElemAt[elemRound])
        {
            bool mine = (elemRound % 2 == 0) == host;
            if (mine)
            {
                float f0 = boss.StaggerFraction; bool b0 = boss.Broken;
                ElementSystem.AddCardStagger(boss, 0.12f);
                if (host) L($"IELEM HOST added gain={boss.StaggerFraction - f0:F3} f={f0:F3}->{boss.StaggerFraction:F3} brokenBefore={b0} broken={boss.Broken} legacyH={GameManager.QaLegacyH}");
                else L($"IELEM JOIN added (puppet view f={f0:F3}->{boss.StaggerFraction:F3}) sent={NetCardProxy.StaggerSent} legacyH={GameManager.QaLegacyH}");
            }
            elemRound++;
        }
        elemPrevF = boss.StaggerFraction; elemPrevBroken = boss.Broken;
    }

    // ---------------------------------------------------------------- B8 HERD SPLITTER の撃破
    int herdRound = -1; float herdAt = -1f; readonly float[] herdX0 = new float[16];
    int herdKills0H, herdKills0J, herdPush0, herdHostPush0;
    void HerdTick(GameManager gm, PlayerController pc)
    {
        if (iStandFrom < 0f && runTime >= 6f) iStandFrom = runTime;
        bool host = NetCombat.Authority;
        // 0 = 主攻撃で倒す(10s)/ 1 = カードの弾で倒す(18s)。各回: 倒す標的(HP 1)+ 周りの2体(倒れない)を HOST 用・JOIN 用に並べる
        float spawnT = 8f + (herdRound + 1) * 8f;
        if (herdRound < 1 && host && runTime >= spawnT && iMobs.Count == (herdRound + 1) * 6)
        {
            float b = 7f;
            if (TerrainManager.Instance != null) TerrainManager.Instance.ClearAllEnemies(); // 前の回の残り(倒れない2体)も片付ける(JOIN の写しの並びを毎回同じにする)
            foreach (float a in new[] { b, b + 1.2f, b + 2.4f, b + 9f, b + 10.2f, b + 11.4f })
            { var m = SpawnDummy(a, (a == b || a == b + 9f) ? 1 : 99999999); if (m != null) iMobs.Add(m); }
            L($"IHERD spawned round={herdRound + 1} total={iMobs.Count}");
        }
        float killT = spawnT + 2f;
        if (herdRound < 1 && herdAt < 0f && runTime >= killT)
        {
            herdRound++; herdAt = runTime;
            herdPush0 = CardWeapons.Pushes; herdHostPush0 = NetCardProxy.HostPush;
            herdKills0H = NetMatch.Get(1) != null ? NetMatch.Get(1).Kills : 0; herdKills0J = NetMatch.Get(2) != null ? NetMatch.Get(2).Kills : 0;
            var mobs = host ? iMobs.GetRange(herdRound * 6, 6) : LocalMobsSorted();
            if (host) for (int i = 0; i < 6; i++) herdX0[i] = mobs[i] != null ? mobs[i].transform.position.x : 0f;
            EnemyController target = null;
            if (host) target = mobs[0];
            else if (mobs.Count >= 6) target = mobs[3]; // JOIN 用の組の先頭(HP 1)
            else L($"IHERD join: replicas not found ({mobs.Count})");
            if (target != null)
            {
                Vector3 at = target.transform.position + Vector3.up * 0.6f;
                if (herdRound == 0) QaAttack(at, 1f, false);
                else
                {
                    var s = CardShot.Create("qa_herd", ShotMotion.Straight, null, at + new Vector3(-1.5f, 0f, 0f), Vector2.right, 25f, 0.6f, Vector2.one, new Vector2(0.8f, 0.8f), Color.white, 50f);
                    if (s != null) s.target = target;
                }
            }
            L($"IHERD kill round={herdRound} role={role} by={(herdRound == 0 ? "main" : "card")} target={(target != null ? target.name + "@" + FloatingOrigin.ToLogical(target.transform.position.x).ToString("F1") : "none")} herdLv={gm.Card.Get(EffectType.HordePathLevel)} legacyH={GameManager.QaLegacyH}");
        }
        if (herdAt > 0f && runTime >= herdAt + 1.5f)
        {
            var r1 = NetMatch.Get(1); var r2 = NetMatch.Get(2);
            if (host)
            {
                var mobs = iMobs.GetRange(herdRound * 6, 6);
                string mv = "";
                for (int i = 0; i < 6; i++) mv += (mobs[i] == null || !mobs[i].isActiveAndEnabled ? "dead" : (mobs[i].transform.position.x - herdX0[i]).ToString("F2")) + (i == 2 ? " | " : " ");
                L($"IHERD round={herdRound} host: kills P1 +{(r1 != null ? r1.Kills : 0) - herdKills0H} P2 +{(r2 != null ? r2.Kills : 0) - herdKills0J} ownPushes +{CardWeapons.Pushes - herdPush0} joinPushesApplied +{NetCardProxy.HostPush - herdHostPush0} moves(HOST group | JOIN group)=[{mv.Trim()}] legacyH={GameManager.QaLegacyH}");
            }
            else L($"IHERD round={herdRound} join: ownPushes(sent) +{CardWeapons.Pushes - herdPush0} pushSent={NetCardProxy.PushSent} kills(table) P2={(r2 != null ? r2.Kills : 0)}");
            herdAt = -1f;
        }
    }

    void IFixSummary()
    {
        if (ifix == "") return;
        L($"IFIX_SUMMARY role={role} scenario={ifix} legacyI={GameManager.QaLegacyI} legacyH={GameManager.QaLegacyH} fromRemoved={NetAttackSync.HitInfoFromRemoved} unknown={NetAttackSync.HitInfoUnknown} " +
          $"joinAccident={NetMatch.JoinAccidentApplied} joinFallTiered={NetMatch.JoinFallTiered} hjDefense={NetMatch.HostJudgedDefenseApplied} hjConsumed={CardDefense.HostJudgedConsumed} joinHeart={NetMatch.JoinHeartCardsApplied} " +
          $"joinPhoenix={NetMatch.JoinPhoenixRevives} hjShield={NetMatch.HostJudgedShieldBlocks} cards={gm_UpgradeCount()} remoteKb={NetCombat.StatRemoteKbFlags} stagSent={NetCardProxy.StaggerSent} hostStag={NetCardProxy.HostStagger} pushSent={NetCardProxy.PushSent} hostPush={NetCardProxy.HostPush}");
    }
    static int gm_UpgradeCount() => GameManager.Instance != null ? GameManager.Instance.UpgradeCount : -1;
}
#endif
