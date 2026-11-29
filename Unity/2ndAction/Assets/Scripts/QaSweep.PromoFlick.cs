#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

// 2026-11-28 宣伝動画「スマホでの遊び方」(縦 9:16、マスター依頼)の撮影。 -storeCapture <dir> -scShots pf_launch,pf_combo,pf_land,pf_boss
//  指の操作は本物のタッチと同じ入口(PlayerController.DebugPointer: 置く → 動かす → 離す)で入れる(技を直接呼ばない・自動攻撃/自動回避は切る)。
//  毎フレームの指の位置と押しているか(画面に対する割合、左下が 0,0)を raw/<shot>_touch.tsv に、フリックの結果(出た技)を raw/<shot>_flicks.tsv に残し、
//  編集(Tools/promo_flick/edit.py)はこの記録どおりに白い丸と矢印を重ねる(推測で足さない)。
//  縦の3つの見え方は -pview side|fold|oblique で窓ごとに決め、pf_launch を同じ場所・同じ手順で撮る(見え方だけが違う)
//  2026-11-29(マスター: より自然に): 敵は通常のマップのように画面の右端の外から出し、走って近づいて前に来る形にした(以前は画面の中に急に出していた)。
//   後ろフリックの相手は、打ち上げの間に追い越した敵。ボスも一体(2km の関門のボスを普通に走って迎える: pf_boss)
public partial class QaSweep
{
    readonly StringBuilder pfTouch = new StringBuilder();
    readonly StringBuilder pfFlicks = new StringBuilder();
    string PfCharacter => Arg("-pfChar", "dual_blade");

    void PfBeginLog() { pfTouch.Clear(); pfTouch.Append("frame\tdown\tx\ty\n"); pfFlicks.Clear(); pfFlicks.Append("frame\tdir\tresult\tgrounded\n"); }
    void PfSaveLog(string name)
    {
        string raw = System.IO.Path.Combine(outDir, "raw");
        System.IO.File.WriteAllText(System.IO.Path.Combine(raw, name + "_touch.tsv"), pfTouch.ToString());
        System.IO.File.WriteAllText(System.IO.Path.Combine(raw, name + "_flicks.tsv"), pfFlicks.ToString());
        PlayerController.DebugPointer.active = false; PlayerController.DebugPointer.down = false;
    }

    // 指の置き場所: キャラ/敵/HP と重ならない画面の空いた所(縦 = 道の上の空、横 = 右寄りの空)
    Vector2 PfStart(PlayerController.FlickDirection f)
    {
        bool portrait = Screen.height > Screen.width;
        float x = portrait ? 0.56f : 0.66f, y = portrait ? 0.50f : 0.72f; // 横: 道より上の空(0.56 では斬撃/敵に重なった)
        if (f == PlayerController.FlickDirection.Up) y -= 0.05f;
        if (f == PlayerController.FlickDirection.Down) y += 0.05f;
        if (f == PlayerController.FlickDirection.Backward) x += 0.06f;
        return new Vector2(Screen.width * x, Screen.height * y);
    }

    // 1回のフリック: 置く(1コマ)→ 4コマで画面の高さの 11% 動かす → 離す。各コマの指を記録
    IEnumerator PfFlick(PlayerController.FlickDirection f)
    {
        Vector2 dir = f == PlayerController.FlickDirection.Up ? Vector2.up : f == PlayerController.FlickDirection.Down ? Vector2.down : f == PlayerController.FlickDirection.Forward ? Vector2.right : Vector2.left;
        float len = Screen.height * 0.11f;
        Vector2 s = PfStart(f);
        int frame0 = scFrameNow;
        bool g0 = pc.IsGrounded;
        PlayerController.DebugPointer.active = true; PlayerController.DebugPointer.mouse = false;
        for (int i = 0; i <= 5; i++)
        {
            bool down = i <= 4;
            Vector2 p = s + dir * len * Mathf.Clamp01(i / 4f);
            PlayerController.DebugPointer.down = down;
            PlayerController.DebugPointer.pos = p;
            pfTouch.Append($"{scFrameNow}\t{(down ? 1 : 0)}\t{p.x / Screen.width:F4}\t{p.y / Screen.height:F4}\n");
            yield return null;
        }
        StartCoroutine(PfCheck(f, frame0, g0)); // 出た技の確認は並行で(操作の間隔を延ばさない)
    }

    // 出た技(このフリックの後 0.2 秒の間に攻撃が始まったか/跳んだか)。記録だけ(操作には関わらない)
    IEnumerator PfCheck(PlayerController.FlickDirection f, int frame0, bool g0)
    {
        bool attacked = false, jumped = false; float t = 0f;
        while (t < 0.2f) { attacked |= pc.IsAttacking; jumped |= !pc.IsGrounded && g0; t += Time.deltaTime; yield return null; }
        string res = attacked ? "attack" : jumped ? "jump" : "none";
        pfFlicks.Append($"{frame0}\t{f}\t{res}\t{g0}\n");
        L($"[pf] flick {f} frame {frame0} -> {res} (grounded before {g0}, airborne now {!pc.IsGrounded})");
    }

    IEnumerator PfSetup(float distance, bool assistJumps)
    {
        yield return ScBegin(PfCharacter, "wasteland_road", distance, 5, true);
        GameManager.BlockExpGain = true; // 撮影の途中でレベルアップの3択が出ないように
        var hsa = HighSpeedAssist.Instance;
        if (hsa != null) { hsa.SetEnabled(assistJumps); hsa.SetAutoAttack(false); } // 自動攻撃は切る(攻撃は全部手のフリック)
    }

    // ---- 敵の出し方(2026-11-29): どのカメラにも映らない所(画面の右端の地面より先 + 余白)に出す ----
    //  縦の上下2段(上の段 = その先)・斜め上(遠近)も含め、映っている全部のカメラの右端より先。次の敵は前の操作の間に出しておく(間が空かないように)
    float PfOffscreenAhead(float margin = 3f)
    {
        float px = pc.transform.position.x;
        float best = 12f;
        int layer = 1 << pc.gameObject.layer;
        foreach (var cam in Camera.allCameras)
        {
            if (cam == null || !cam.isActiveAndEnabled || (cam.cullingMask & layer) == 0) continue;
            // 上下2段の上の段(FoldUpperCamera)は左右反転の投影なので、画面の左端が先の方。左右の両端を調べる
            for (int i = 0; i <= 9; i++)
            {
                Ray r = cam.ViewportPointToRay(new Vector3(i < 5 ? 1f : 0f, (i % 5) / 4f, 0f));
                float x;
                if (cam.orthographic) x = r.origin.x;
                else { if (Mathf.Abs(r.direction.z) < 1e-4f) continue; float t = -r.origin.z / r.direction.z; if (t < 0f) continue; x = r.origin.x + r.direction.x * t; }
                if (x - px < 80f) best = Mathf.Max(best, x - px);
            }
        }
        return best + margin;
    }

    EnemyController PfSpawnOff(string kind, float extra = 0f, int hp = 1)
    {
        float d = PfOffscreenAhead() + extra;
        var e = HaSpawn(d, kind);
        if (e != null) AeHp.SetValue(e, hp);
        L($"[pf] spawn {kind} offscreen at +{d:F1}m (hp {hp})");
        return e;
    }

    // 打ち上げに使う2体を画面の外に出しておく(前の操作の間に走って近づく)。keepSecond = 2体目は倒れない(後ろフリックの相手)
    (EnemyController en, EnemyController en2) PfLaunchPair(bool keepSecond)
    {
        var en = PfSpawnOff("goblin_elite");
        var en2 = PfSpawnOff("goblin", 3.2f, keepSecond ? 100000 : 1);
        if (en != null) { AeHp.SetValue(en, -1); HaEnsureHp.Invoke(en, null); }
        if (en2 != null && !keepSecond) { AeHp.SetValue(en2, -1); HaEnsureHp.Invoke(en2, null); }
        return (en, en2);
    }

    // 打ち上げ → 空中で前フリック → 下フリックで急降下(縦の冒頭/縦の3つの見え方で同じ手順)
    IEnumerator PfLaunchRoutine(int airHits, EnemyController en)
    {
        yield return TutWaitAhead(en, AeUpReach() + 1.2f, 7f);
        // 間隔は操作説明ショート(gp_tutorial)と同じ: 上 → 0.32秒 → 前 0.27秒ごと → 0.3秒 → 下(指の動き 6コマ = 0.1秒を含む)
        yield return PfFlick(PlayerController.FlickDirection.Up);
        yield return ScWait(0.22f);
        for (int i = 0; i < airHits; i++) { yield return PfFlick(PlayerController.FlickDirection.Forward); yield return ScWait(0.17f); }
        yield return ScWait(0.2f);
        yield return PfFlick(PlayerController.FlickDirection.Down);
    }

    IEnumerator PfLaunchShot(string name)
    {
        yield return PfSetup(1150f, true);
        var tm = TerrainManager.Instance;
        if (tm != null) tm.enemySpawnChance = 0f;
        float zone = ScFlatStage(150f, 500f); // 2km の関門(ボス)の手前で撮る
        yield return ScWaitReach(zone + 10f);
        if (HighSpeedAssist.Instance != null) HighSpeedAssist.Instance.SetEnabled(false);
        yield return HaWaitIdle();
        PfBeginLog();
        ScRecStart(name);
        var pair = PfLaunchPair(false); // 画面の外から走ってくる
        yield return ScWait(0.5f);
        yield return PfLaunchRoutine(4, pair.en);
        var e1 = PfSpawnOff("goblin"); // 地上の敵へ前フリック(1発で倒れる)。急降下の間に画面の外へ出しておく
        yield return ScWait(0.6f);
        yield return TutWaitAhead(e1, 2.2f, 7f);
        yield return PfFlick(PlayerController.FlickDirection.Forward);
        yield return ScWait(1.4f);
        ScStill("launch_end");
        yield return ScRecStop();
        PfSaveLog(name);
        GameManager.BlockExpGain = false;
        if (tm != null) tm.enemySpawnChance = 1f;
        yield return ScEnd();
    }

    // 長いコンボ: 前の敵 → 打ち上げ → 空中で前フリックを続ける → 急降下 → 追い越した敵へ後ろフリック → 打ち上げ → 地上の敵を前フリック
    IEnumerator PfComboShot(string name)
    {
        yield return PfSetup(1150f, true);
        var tm = TerrainManager.Instance;
        if (tm != null) tm.enemySpawnChance = 0f;
        float zone = ScFlatStage(150f, 600f);
        yield return ScWaitReach(zone + 10f);
        if (HighSpeedAssist.Instance != null) HighSpeedAssist.Instance.SetEnabled(false);
        yield return HaWaitIdle();
        PfBeginLog();
        ScRecStart(name);
        var e0 = PfSpawnOff("goblin");
        yield return ScWait(0.3f);
        yield return TutWaitAhead(e0, 2.2f, 7f);
        var en = PfSpawnOff("goblin_elite"); // 次の打ち上げの相手を画面の外に
        if (en != null) { AeHp.SetValue(en, -1); HaEnsureHp.Invoke(en, null); }
        yield return PfFlick(PlayerController.FlickDirection.Forward);
        yield return ScWait(0.5f);
        // 後ろフリックの相手: 打ち上げの空中コンボの間もプレイヤーは走り続ける(試し撮り: 約 1.6 秒で 21m 進んだ)。
        //  上フリックの直前に、空中で追い越して着地の少し後ろになる所(画面の外)へ出しておく(空中で頭の上を越える)
        yield return TutWaitAhead(en, AeUpReach() + 1.2f, 7f);
        float travel = pc.CurrentAutoRunSpeed * 1.62f;
        var e2 = HaSpawn(Mathf.Max(PfOffscreenAhead(0.5f), travel - 2.0f), "goblin");
        L($"[pf] back target spawned at +{(e2 != null ? e2.transform.position.x - pc.transform.position.x : -1f):F1}m (travel estimate {travel:F1}m, offscreen {PfOffscreenAhead(0.5f):F1}m)");
        yield return PfLaunchRoutine(4, en); // 空中の前フリックは 4回(5回目からは着地していた)
        // 後ろフリック: 打ち上げの間に追い越した敵。着地して後ろにいるのを待つ
        float w = 0f;
        while (e2 != null && e2.isActiveAndEnabled && (!pc.IsGrounded || e2.transform.position.x > pc.transform.position.x - 0.4f) && w < 1.6f) { yield return null; w += Time.deltaTime; }
        float back = e2 != null && e2.isActiveAndEnabled ? pc.transform.position.x - e2.transform.position.x : -99f;
        L($"[pf] back target: behind {back:F1}m after {w:F2}s grounded={pc.IsGrounded}");
        if (e2 == null || !e2.isActiveAndEnabled || back < 0.3f || back > 5.5f)
        {
            L("[pf] FALLBACK: the overtaken enemy is not behind; spawning one behind (not natural)");
            e2 = HaSpawn(-1.6f, "goblin");
        }
        if (e2 != null) AeHp.SetValue(e2, 1);
        yield return ScWait(0.08f);
        var pair2 = PfLaunchPair(false);
        yield return PfFlick(PlayerController.FlickDirection.Backward);
        yield return ScWait(0.5f);
        yield return PfLaunchRoutine(4, pair2.en);
        var g1 = PfSpawnOff("goblin");
        var g2 = PfSpawnOff("goblin", 6.5f);
        yield return ScWait(0.4f);
        foreach (var g in new[] { g1, g2 }) // 地上の敵を前フリックで続けて
        {
            yield return TutWaitAhead(g, 2.2f, 7f);
            yield return PfFlick(PlayerController.FlickDirection.Forward);
            yield return ScWait(0.3f);
        }
        yield return ScWait(1.5f);
        ScStill("combo_end");
        yield return ScRecStop();
        PfSaveLog(name);
        GameManager.BlockExpGain = false;
        if (tm != null) tm.enemySpawnChance = 1f;
        yield return ScEnd();
    }

    // 横画面: 速い区間を走りながら、画面の外から近づく敵へフリック(穴を越える補助のジャンプだけ使う。攻撃は全部手のフリック)
    IEnumerator PfLandShot(string name)
    {
        yield return PfSetup(6150f, true);
        var tm = TerrainManager.Instance;
        if (tm != null) tm.enemySpawnChance = 0f;
        float zone = ScFlatStage(300f, 900f);
        yield return ScWaitReach(zone + 10f);
        yield return HaWaitIdle();
        PfBeginLog();
        ScRecStart(name);
        var next = PfSpawnOff("goblin");
        yield return ScWait(0.3f);
        for (int k = 0; k < 3; k++)
        {
            var e = next;
            yield return TutWaitAhead(e, 2.4f, 7f);
            if (k < 2) next = PfSpawnOff(k == 0 ? "goblin_elite" : "goblin");
            yield return PfFlick(PlayerController.FlickDirection.Forward);
            yield return ScWait(0.5f);
        }
        var pair = PfLaunchPair(false);
        yield return PfLaunchRoutine(4, pair.en);
        yield return ScWait(1.2f);
        ScStill("land_end");
        yield return ScRecStop();
        PfSaveLog(name);
        GameManager.BlockExpGain = false;
        if (tm != null) tm.enemySpawnChance = 1f;
        yield return ScEnd();
    }

    // 2026-11-29(マスター: ボスも一体): 2km の関門のボスを、普通に走って迎える(ボスは画面の外から入ってくる。止まって戦う形)。
    //  前フリックで崩し(BREAK)→ 上フリックで打ち上げ → 空中で前 → 急降下 → 倒れるまで前フリック。撃破の演出まで撮る。
    //  ボスの HP/崩しは本物のまま(撮影用の倍率なし。プレイヤーは撮影中だけ倒れない = 他の場面と同じ)
    IEnumerator PfBossShot(string name)
    {
        yield return PfSetup(1830f, true); // 穴は補助のジャンプで越える(攻撃は自動にしない)
        var tm = TerrainManager.Instance;
        if (tm != null) tm.enemySpawnChance = 0f;
        WildBossBase boss = null;
        float w = 0f;
        while (w < 40f)
        {
            boss = Object.FindObjectOfType<WildBossBase>();
            if (boss != null && !boss.IsDead) break;
            yield return null; w += Time.deltaTime;
        }
        if (boss == null) { L("[pf] boss: not found"); yield return ScEnd(); yield break; }
        if (HighSpeedAssist.Instance != null) HighSpeedAssist.Instance.SetEnabled(false);
        PfBeginLog();
        ScRecStart(name);
        L($"[pf] boss {boss.GetType().Name} hp {boss.Hp} entering={boss.IsEntering} gap {boss.transform.position.x - pc.transform.position.x:F1}m");
        w = 0f; while (boss.IsEntering && w < 8f) { yield return null; w += Time.deltaTime; }
        yield return ScWait(0.3f);
        // 試し撮り(2026-11-29): 2km のオオカミは前フリック 40回でも崩れなかった(崩しを待つと長い)。
        //  → 地上の前 ×3 → 上(打ち上げの技)→ 空中で前 ×2 → 下(急降下)をくり返して倒す(ボスは打ち上がらないが、空中から当てる)。崩れたらそのまま続ける
        int n = 0; w = 0f;
        while (!boss.IsDead && w < 30f)
        {
            float edge = boss.LiveHurtBounds.min.x - pc.transform.position.x;
            if (!pc.IsGrounded || edge > 2.6f) { yield return null; w += Time.deltaTime; continue; }
            for (int i = 0; i < 3 && !boss.IsDead; i++) { yield return PfFlick(PlayerController.FlickDirection.Forward); yield return ScWait(0.17f); w += 0.27f; }
            if (boss.IsDead) break;
            yield return PfFlick(PlayerController.FlickDirection.Up); yield return ScWait(0.22f);
            for (int i = 0; i < 2 && !boss.IsDead; i++) { yield return PfFlick(PlayerController.FlickDirection.Forward); yield return ScWait(0.17f); }
            yield return ScWait(0.2f);
            if (!boss.IsDead) yield return PfFlick(PlayerController.FlickDirection.Down);
            yield return ScWait(0.35f); w += 2.2f; n++;
        }
        L($"[pf] boss cycles {n} broken={boss.Broken} hp {boss.Hp}");
        L($"[pf] boss dead={boss.IsDead}");
        yield return ScWait(4.0f); // 撃破の演出
        ScStill("boss_end");
        yield return ScRecStop();
        PfSaveLog(name);
        GameManager.BlockExpGain = false;
        if (tm != null) tm.enemySpawnChance = 1f;
        yield return ScEnd();
    }
}
#endif
