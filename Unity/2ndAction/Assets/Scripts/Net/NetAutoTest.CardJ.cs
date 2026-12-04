#if UNITY_EDITOR || DEVELOPMENT_BUILD
// 開発版(Editor / Development Build)だけ(NetAutoTest 本体と同じ)
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// 2026-12-05 依頼J: 全200枚の HOST / JOIN の実測(-netAutoCardJ <id,id,...|all> [-netAutoCardJLvs 1,5,9] [-netAutoCardJFrom id] [-netAutoCardJCount N] [-netAutoCardJSide both|host|join])
//  HOST と JOIN が同じ時刻に同じカード・同じ Lv を持ち、同じことをする(1枠 15 秒、その場に立ったまま):
//   0.0  カードを外して基本値へ → そのカードだけ付ける(両方)。最大HPを揃える
//   0.4  CJSTATE: 付けた後の能力値の差(各端末)
//   1.0  HOST: 各プレイヤーの前に硬いダミー(接触/攻撃なし)
//   1.5〜6.5 両方が前へ攻撃し続ける。HOST は NetCombat.QaDamageBy で「攻撃した人ごと」の与ダメージ/回数を数える → CJDMG
//   7.0  満タン → 7.5 HOST が決める被弾(洞窟の落石の経路、全員)→ 9.2 満タン → 9.7 各端末の事故(障害物の経路)→ CJHURT
//   11.5 HP30 の敵を各プレイヤーの前へ → 両方が倒す → CJKILL(各端末の EXP / MILE)
//   13.4 Lv9 の枠だけ: FE を READY にして、候補に出るか(マルチでは出てはいけない)→ CJFE
public partial class NetAutoTest
{
    string cjArg = "", cjLvArg = "1,5,9", cjFrom = ""; int cjCount = 0;
    // 2026-12-04 依頼J 第2弾: 片方だけがカードを持つ(-netAutoCardJSide host|join、既定 both)。世界の値(出現率・敵HP など)は誰の値で決まるかを見る
    string cjSide = "both";
    bool cjOn => cjArg != "";
    const float CjT0 = 10f, CjSlot = 15f;
    List<(string id, int lv)> cjSlots;
    int cjCur = -1;
    readonly HashSet<string> cjDone = new HashSet<string>();
    Dictionary<string, float> cjBaseSnap, cjSnap0;
    Dictionary<string, double> cjCnt0;
    readonly long[] cjDealt = new long[9]; readonly int[] cjHits = new int[9];
    readonly long[] cjBossDealt = new long[9];
    bool cjCounting, cjHurtCounting; int cjHurtPhase;
    readonly int[,] cjHurt = new int[3, 9]; // [段, 人]
    readonly List<(EnemyController en, int pn, float ahead)> cjDummies = new List<(EnemyController, int, float)>();
    float cjExp0, cjMileX0, cjMileB0; int cjMile0, cjMileAll0; float cjLastFlick; float cjExpPerMeter = 1f; int cjKills0; bool cjSkipHurt;
    bool cjHooked;

    bool ParseCardJArg(string a, string next)
    {
        if (a == "-netAutoCardJ") { cjArg = next ?? ""; return true; }
        if (a == "-netAutoCardJLvs") { cjLvArg = next ?? "1,5,9"; return true; }
        if (a == "-netAutoCardJFrom") { cjFrom = next ?? ""; return true; }
        if (a == "-netAutoCardJCount") { int.TryParse(next, out cjCount); return true; }
        if (a == "-netAutoCardJSide") { cjSide = next ?? "both"; return true; }
        return false;
    }

    void CardJInit(GameManager gm)
    {
        var ids = cjArg == "all" ? CardDatabase.AllCards.Select(c => c.cardId).ToList() : cjArg.Split(',').Where(x => CardDatabase.FindBaseById(x) != null).ToList();
        if (cjFrom != "" && ids.Contains(cjFrom)) ids = ids.Skip(ids.IndexOf(cjFrom)).ToList();
        if (cjCount > 0) ids = ids.Take(cjCount).ToList();
        var lvs = cjLvArg.Split(',').Select(int.Parse).ToArray();
        cjSlots = new List<(string, int)>();
        foreach (var id in ids) foreach (int lv in lvs) cjSlots.Add((id, lv));
        GameManager.BlockExpGain = true;
        var tm = TerrainManager.Instance;
        if (tm != null) { tm.enemySpawnChance = 0f; tm.pitChanceBase = 0f; tm.pitChanceMax = 0f; tm.pitChanceRampPer1000m = 0f; }
        var os = FindFirstObjectByType<ObstacleSpawner>(); if (os != null) os.enabled = false;
        if (EncounterDirector.Instance != null) EncounterDirector.Instance.enabled = false;
        BossManager.SuppressGates = true;
        if (!cjHooked)
        {
            cjHooked = true;
            NetCombat.QaDamageBy += (who, dmg, boss) =>
            {
                if (!cjCounting || who < 1 || who > 8) return;
                if (boss) cjBossDealt[who] += dmg; else { cjDealt[who] += dmg; cjHits[who]++; }
            };
            GameManager.QaDamageEvent += (reason, dmg, before, after) => { if (cjHurtCounting && cjHurtPhase > 0) cjHurt[cjHurtPhase, NetCombat.LocalPlayerNumber] += before - after; };
            if (NetCombat.Authority)
                NetMatch.QaHostDamageEvent += (pn, source, amount, before, after) => { if (cjHurtCounting && cjHurtPhase > 0 && pn >= 1 && pn <= 8) cjHurt[cjHurtPhase, pn] += before - after; };
        }
        CjFlat();
        L($"CJ init role={role} slots={cjSlots.Count} cards={ids.Count} lvs={cjLvArg} first={(ids.Count > 0 ? ids[0] : "-")} last={(ids.Count > 0 ? ids[ids.Count - 1] : "-")}");
    }

    // 2026-12-05: 区切りは共通時計(NetNow − GO の時刻)で決める。runTime(各端末が Running に入ってからの積算)は
    //  JOIN が約 2.7 秒遅れ、JOIN の事故の被弾・撃破が HOST の数える区間から外れていた(mp_b1)
    float CjNow => NetRunLauncher.ClockReady && NetRunLauncher.RunStartNetworkTime > 0.0 ? (float)(NetRunLauncher.NetNow - NetRunLauncher.RunStartNetworkTime) : runTime;
    bool Cj(float rel, int slot, string key) { if (CjNow < CjT0 + slot * CjSlot + rel) return false; return cjDone.Add(slot + ":" + key); }

    void CardJTick(GameManager gm)
    {
        if (!cjOn || gm == null || !gm.HasStarted) return;
        var pc = PlayerController.Instance; if (pc == null) return;
        if (cjSlots == null) { if (CjNow < CjT0 - 2f) return; CardJInit(gm); cjBaseSnap = null; }
        PlayerController.DebugRunOnlyScale = 0.0001f; // その場に立つ
        int k = Mathf.FloorToInt((CjNow - CjT0) / CjSlot);
        if (k < 0) return;
        if (k >= cjSlots.Count) { if (cjDone.Add("finish")) { L($"CJ finished role={role} slots={cjSlots.Count}"); Finish("cardj done"); } return; }
        var (id, lv) = cjSlots[k];
        float rel = CjNow - (CjT0 + k * CjSlot);
        bool host = NetCombat.Authority;
        const int H = CombatScale.HpPerHeart;
        SetPrivateProperty(gm, "InvincibleMode", !cjHurtCounting);
        // JOIN: 試験が HP を書き換えた下がり(HOST の表から届く)は被弾ではない(依頼I と同じ)
        if (!host && ((rel > 6.8f && rel < 7.6f) || (rel > 9.0f && rel < 9.8f) || (rel > 11.2f && rel < 11.8f) || rel < 0.9f)) SetPrivateField(gm, "netLastAuthHp", -1);

        if (Cj(0f, k, "apply"))
        {
            cjCur = k;
            CjFlat();
            QaCardProbe.Reset(gm);
            if (cjBaseSnap == null) cjBaseSnap = QaCardProbe.Snap(gm, pc);
            var c = CardDatabase.FindBaseById(id);
            bool mine = cjSide == "both" || (cjSide == "host") == host;
            if (c != null && mine) gm.ApplyCardEffectsStacked(c, lv);
            QaCardProbe.SetLives(gm, gm.maxLives);
            if (host) NetMatch.HostLocalHpChanged("qa-cardj"); else NetMatch.RequestSetMax(gm.maxLives, true);
            cjSnap0 = cjBaseSnap;
        }
        // 2026-12-04 依頼J 第2弾: 世界の値(出現の頻度・敵HP・ボスHP・敵の動き・精鋭)と報酬の倍率を各端末で。出現と敵の HP を決めるのは HOST だけ
        if (Cj(0.45f, k, "world"))
        {
            var dtm = DistanceTierManager.Instance; var dir = EncounterDirector.Instance;
            bool mine = cjSide == "both" || (cjSide == "host") == host;
            L($"CJWORLD {id} {lv} role={role} side={cjSide} hasCard={mine} spawnMul={gm.EnemySpawnRateMultiplier:0.###} spawnFreq={(dir != null ? dir.SpawnFrequency : -1f):0.###} enemyHpMul={gm.EnemyHpMultiplier:0.###} " +
              $"goblinHp={(dtm != null ? dtm.EnemyHpFor(1f) : -1)} bossHpMul={gm.BossHpMultiplier:0.###} action={ChallengeSystem.EnemyActionScale:0.###} elite={ChallengeSystem.EliteChance:0.###} " +
              $"mileMul={gm.MileGainMultiplier:0.###} bossMileMul={gm.BossMileGainMultiplier:0.###} expGain={gm.Card.Get(EffectType.ExpGain):0.###} killExp={gm.Card.Get(EffectType.KillExpPct):0.###}");
        }
        if (Cj(0.4f, k, "state"))
            L($"CJSTATE {id} {lv} role={role} maxHp={gm.maxLives} shield={pc.ShieldCharges} phoenix={gm.PhoenixCharges} diff=[{QaCardProbe.Diff(cjSnap0, QaCardProbe.Snap(gm, pc))}]");
        if (host && Cj(1.0f, k, "dummies"))
        {
            CjClear();
            CjSpawnFor(pc.transform.position, NetCombat.LocalPlayerNumber, 1.6f, 10000000);
            foreach (var p in NetPlayer.All) if (p != null && !p.IsOwner && p.Avatar != null) CjSpawnFor(p.Avatar.transform.position, p.PlayerNumber, 1.6f, 10000000);
        }
        if (Cj(1.5f, k, "atkStart"))
        {
            System.Array.Clear(cjDealt, 0, 9); System.Array.Clear(cjHits, 0, 9); System.Array.Clear(cjBossDealt, 0, 9);
            cjCounting = host; cjCnt0 = QaCardProbe.Counters();
        }
        // 撃破: HOST が先に自分の敵を倒し、その後 JOIN の敵を出して JOIN が倒す(同時だと前の人が両方倒し、もう一人の撃破の EXP が測れなかった)
        bool attacking = (rel >= 1.5f && rel < 6.5f) || (host ? (rel >= 11.6f && rel < 12.2f) : (rel >= 12.4f && rel < 13.0f));
        if (attacking && Time.unscaledTime - cjLastFlick > 0.12f) { cjLastFlick = Time.unscaledTime; pc.debugInjectFlick = PlayerController.FlickDirection.Forward; }
        else if (pc.debugInjectFlick != null && Time.unscaledTime - cjLastFlick > 0.03f) pc.debugInjectFlick = null;
        if (host) CjHoldDummies();
        if (Cj(6.5f, k, "atkEndLocal"))
            L($"CJCNT {id} {lv} role={role} counters=[{QaCardProbe.CounterDiff(cjCnt0, QaCardProbe.Counters())}]");
        if (host && Cj(6.8f, k, "atkEnd"))
        {
            cjCounting = false;
            CjClear();
            var parts = new List<string>();
            for (int p = 1; p <= 8; p++) if (cjHits[p] > 0 || p <= 2) parts.Add($"P{p}={cjDealt[p]}/{cjHits[p]}");
            L($"CJDMG {id} {lv} {string.Join(" ", parts)} same={(cjDealt[1] == cjDealt[2])} ratio={(cjDealt[1] > 0 ? cjDealt[2] / (double)cjDealt[1] : 0):0.000}");
        }
        // ---- 被弾(HOST が決める / 各端末の事故)
        if (Cj(7.0f, k, "full1")) CjFull(gm, host);
        // 2026-12-05: 最大 HP が 1 ハート以下(GLASS CANNON Lv9)は、被弾が最低 1 ハートなので試験の 1 発で倒れてランが終わる → 被弾の試験は飛ばして記録だけ
        if (Cj(7.4f, k, "hurtSkip")) cjSkipHurt = gm.MaxLives <= CombatScale.HpPerHeart;
        if (!cjSkipHurt && Cj(7.5f, k, "hurt1"))
        {
            System.Array.Clear(cjHurt, 0, cjHurt.Length);
            cjHurtCounting = true; cjHurtPhase = 1;
            SetPrivateProperty(gm, "InvincibleMode", false); SetPrivateField(pc, "hitInvincibleTimer", 0f);
            if (host)
            {
                int amt = CjHurtAmt(gm);
                pc.TakeDamage(false, "CaveBossFallRock", amt);
                NetMatch.HostDamageRemoteInRange(-1e9f, 1e9f, -1e9f, 1e9f, "CaveBossFallRock", NetMatch.NewHostAttackKey(), amt);
            }
        }
        if (Cj(9.0f, k, "hurt1End")) { cjHurtPhase = 0; cjHurtCounting = false; }
        if (Cj(9.2f, k, "full2")) CjFull(gm, host);
        // 2026-12-05: JOIN の申告が HOST の数え始めより先に届くと数え漏れる(b1 で 4/150、ゲームは 50->40 と正しく処理)→ HOST は先に数え始める
        if (!cjSkipHurt && Cj(9.45f, k, "hurt2arm")) { cjHurtCounting = true; cjHurtPhase = 2; }
        if (!cjSkipHurt && Cj(9.7f, k, "hurt2"))
        {
            cjHurtCounting = true; cjHurtPhase = 2;
            SetPrivateProperty(gm, "InvincibleMode", false); SetPrivateField(pc, "hitInvincibleTimer", 0f);
            pc.TakeDamage(false, "Obstacle:QaAcc", CjHurtAmt(gm));
        }
        if (Cj(11.2f, k, "hurt2End"))
        {
            cjHurtPhase = 0; cjHurtCounting = false;
            var me = NetMatch.Get(NetCombat.LocalPlayerNumber);
            if (host) L($"CJHURT {id} {lv} hostJudged P1={cjHurt[1, 1]} P2={cjHurt[1, 2]} accident P1={cjHurt[2, 1]} P2={cjHurt[2, 2]} same={(cjHurt[1, 1] == cjHurt[1, 2] && cjHurt[2, 1] == cjHurt[2, 2])} amt={CjHurtAmt(gm)}{(cjSkipHurt ? " skipped=maxHpOneHeart" : "")}");
            else L($"CJHURTJ {id} {lv} role={role} ownSeen hostJudged={cjHurt[1, NetCombat.LocalPlayerNumber]} accident={cjHurt[2, NetCombat.LocalPlayerNumber]} shield={pc.ShieldCharges} tableHp={(me != null ? me.Hp : gm.Lives)}");
            CjFull(gm, host);
        }
        // ---- 撃破の EXP / MILE
        if (Cj(11.5f, k, "kill"))
        {
            GameManager.BlockExpGain = false;
            typeof(GameManager).GetProperty("Exp").GetSetMethod(true).Invoke(gm, new object[] { 0f });
            cjExp0 = gm.TotalExpEarned; cjMile0 = gm.RunEnemyMile; cjMileAll0 = gm.RunMile; cjMileX0 = gm.MileExactDbg[1]; cjMileB0 = gm.MileBaseDbg[1];
            // 2026-12-05: 撃破の EXP だけを見る(走った距離の EXP が混ざって HOST/JOIN の差になっていた)。撃破数も数える
            cjExpPerMeter = gm.expPerMeter; gm.expPerMeter = 0f; cjKills0 = gm.EnemyKillCount;
            if (host)
            {
                CjClear();
                CjSpawnFor(pc.transform.position, NetCombat.LocalPlayerNumber, 1.6f, 30);
            }
        }
        if (host && Cj(12.25f, k, "killJ"))
            foreach (var p in NetPlayer.All) if (p != null && !p.IsOwner && p.Avatar != null) CjSpawnFor(p.Avatar.transform.position, p.PlayerNumber, 1.6f, 30);
        if (Cj(13.3f, k, "killEnd"))
        {
            int kn = gm.EnemyKillCount - cjKills0; float ke = gm.TotalExpEarned - cjExp0;
            gm.expPerMeter = cjExpPerMeter;
            L($"CJKILL {id} {lv} role={role} exp={ke:0.###} mile={gm.RunEnemyMile - cjMile0} mileAll={gm.RunMile - cjMileAll0} kills={kn} expPerKill={(kn > 0 ? ke / kn : 0f):0.###} mileExact={gm.MileExactDbg[1] - cjMileX0:0.###} mileBase={gm.MileBaseDbg[1] - cjMileB0:0.###}");
            GameManager.BlockExpGain = true;
            if (host) CjClear();
        }
        if (lv >= 9 && Cj(13.4f, k, "fe"))
        {
            FinalEvolution.DebugMakeReady(id);
            var stage = FinalEvolution.StageOf(id);
            int cand = FinalEvolution.CandidateCount;
            int picked = FinalEvolution.PickCandidates(3).Count;
            L($"CJFE {id} {lv} role={role} offersAllowed={FinalEvolution.OffersAllowed} stage={stage} candidates={cand} picked={picked} active={FinalEvolution.IsActive(id)}");
        }
    }

    // 2026-12-05: 最大 HP が下がるカード(GLASS CANNON Lv9 = 10)で試験の 1 発が致命傷になり 2 人とも倒れてランが終わった →
    //  試験の被弾は 最大 HP の 1/3 まで(被ダメージの倍率 ×3 でも倒れない)。通常(最大 50)は従来どおり 1 ハート
    static int CjHurtAmt(GameManager gm) => Mathf.Min(CombatScale.HpPerHeart, Mathf.Max(1, (gm.MaxLives - 1) / 3));

    // 2026-12-05: 試験の間に攻撃の踏み込みで前へ進み、最初から作られていた先の穴に 2 人とも落ちた(mp_smoke3 DeathY)→ 先の穴も平らに(依頼L の RplFlat と同じ)
    void CjFlat()
    {
        var tm = TerrainManager.Instance; var pcf = PlayerController.Instance;
        if (tm != null) { tm.enemySpawnChance = 0f; tm.pitChanceBase = 0f; tm.pitChanceMax = 0f; tm.pitChanceRampPer1000m = 0f; }
        if (tm != null && pcf != null) { float lx0 = FloatingOrigin.ToLogical(pcf.transform.position.x); tm.SetResumeFlatZone(lx0 - 50f, lx0 + 300000f); }
        foreach (var ob in FindObjectsByType<ObstacleController>(FindObjectsSortMode.None)) Destroy(ob.gameObject);
    }

    void CjFull(GameManager gm, bool host)
    {
        if (!host) return;
        SetPrivateProperty(gm, "Lives", gm.MaxLives);
        NetMatch.HostLocalHpChanged("qa-cardj-full");
        NetMatch.QaSetRemoteHp(0);
    }

    // 2026-12-05: 地面の高さ(GetHeightAt)ではなく、その人の高さに置く。上下のルートで HOST が上の道・JOIN が下の地面にいた時、
    //  JOIN のダミーが上の道に出て JOIN の攻撃が一度も当たらなかった(mp_smoke2 の exp_up 9 など P2=0/0)
    void CjSpawnFor(Vector3 who, int pn, float ahead, int hp)
    {
        var tm = TerrainManager.Instance; var def = EnemyDatabase.FindById("goblin");
        if (tm == null || def == null) return;
        float x = who.x + ahead;
        var go = tm.SpawnEncounterEnemy(def, new Vector2(x, who.y + 0.6f), EnemyAiTier.T0, EnemyBehaviorKind.None);
        var en = go != null ? go.GetComponent<EnemyController>() : null;
        if (en == null) return;
        en.ArenaDummy = true;
        en.maxHp = hp; en.ResetHpToMax();
        var sb = go.GetComponent<EnemySpecialBehavior>(); if (sb != null) sb.enabled = false;
        cjDummies.Add((en, pn, ahead));
    }

    // ダミーを各プレイヤーの前の同じ間合いへ戻す(押されて届かなくならないように)
    void CjHoldDummies()
    {
        for (int i = 0; i < cjDummies.Count; i++)
        {
            var (en, pn, ahead) = cjDummies[i];
            if (en == null || en.IsDying) continue;
            float px;
            if (pn == NetCombat.LocalPlayerNumber) px = PlayerController.Instance.transform.position.x;
            else { var np = NetPlayer.All.FirstOrDefault(p => p != null && p.PlayerNumber == pn); if (np == null || np.Avatar == null) continue; px = np.Avatar.transform.position.x; }
            float want = px + ahead;
            var tm = TerrainManager.Instance;
            if (Mathf.Abs(en.transform.position.x - want) > 0.5f && tm != null && tm.GetHeightAt(want).HasValue)
                en.transform.position = new Vector3(want, en.transform.position.y, en.transform.position.z);
        }
    }

    void CjClear()
    {
        foreach (var d in cjDummies) if (d.en != null) Destroy(d.en.gameObject);
        cjDummies.Clear();
    }
}
#endif
