using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// 2026-11-29 依頼⑦の続き(マスター): マルチの三姉妹戦で、後ろに並んだ近接キャラも戦闘に参加できるようにする。
//  以前: 姉妹の狙いは「いちばん近い人」(ほぼ先頭の HOST)のまま替わらず、姉妹は狙った人の前 10〜14m に立つ。
//        止まって戦う形では、各自が並んで止まった所から攻撃の踏み込みで前へ出るので、先頭の人が 30m 前まで出ると
//        後ろの人(止まったまま)から姉妹まで 40m 以上離れ、近接は一度も届かなかった(4人の試験で双剣士/忍者の命中が 0)。
//  今: 狙いを参加者で順番に回す(HOST だけが決め、参加者の端末へは今までどおり狙い/位置が届く)。
//   ・替えるのは技と技の間だけ(予兆/溜め/攻撃/戻りの途中では替えない)。同じ相手を最低 HoldSeconds は狙う
//   ・次の相手 = 「狙われた秒 + 近くで戦えた秒」がいちばん少ない人。同じなら後ろの人。三人同時は、他の姉妹が狙っていない人を先に。
//     今の相手との差が SwitchMargin 秒より小さければ替えない。各姉妹の最初の技の前にも選ぶ
//   ・戦闘範囲に着いていない人(後ろから追いついている途中)/カード選択中/ダウンの人は選ばない(NetTargets の候補の条件)
//   ・相手を替えたら、新しい相手の前(ArriveFront m 以内)まで決まった速さ(TravelSpeed)で移動する(瞬間移動しない。後ろから来たら前側へ回る)。
//     2回目以降の替えでは、そこで「近くへ来て隙を見せる」(停止戦の CloseIn)をしてから次の技に入る
//  ソロ/参加者の端末(人形)では何もしない。開発版は -sisShare 0 で前の作り(近い人を狙う)
public partial class ReaperSisterBoss
{
    public static bool ShareTargets = true;
    public const float HoldSeconds = 4f, SwitchMargin = 1.5f, TravelSpeed = 13f, ArriveTimeout = 4f, ArriveFront = 4f;
    // 狙われた秒数(人ごと。三姉妹戦ごとに数え直す)
    static readonly Dictionary<int, float> targetedSeconds = new Dictionary<int, float>();
    static readonly Dictionary<int, float> reachSeconds = new Dictionary<int, float>(); // 2026-11-29(試験 F2_B): 近接が届く所に姉妹がいた秒
    static ReaperFinaleBattle shareOwner;
    public static int ShareSwitches { get; private set; } // 確認用
    public static int ShareCloseIns; // 確認用
    public static int TotalMoves; public static float StatAliveSeconds, StatBrokenSeconds; // 確認用(HOST/ソロ): 出した技の数・生きていた秒・BREAK/立ち直りの秒(三姉妹の合計)
    float sharePickedAt = -100f;
    bool shareFirstMoveDone; // 出てから最初の技を出したか(最初の技の前は、狙いは回すが近くへ来て隙を見せる所は省く。割り込みで AI がやり直しても数え直さない)

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void ReadShareArgs()
    {
        var a = System.Environment.GetCommandLineArgs();
        for (int i = 0; i < a.Length - 1; i++) if (a[i] == "-sisShare" && a[i + 1] == "0") ShareTargets = false;
    }
#endif

    bool ShareActive => ShareTargets && HaltFight && NetCombat.Authority && NetMatch.Active && !NetPuppet && NetTargetSelector != null;
    protected override bool OwnTargeting => ShareActive;
    protected override float GapTravelSpeed => ShareActive ? TravelSpeed : 0f;

    public static float TargetedSeconds(int player) => targetedSeconds.TryGetValue(player, out float s) ? s : 0f;
    public int CurrentTargetPlayer => NetTargetSelector != null ? NetTargetSelector.TargetPlayer : 0;

    static void ShareResetIfNew()
    {
        var fin = ReaperFinaleBattle.Instance;
        if (fin == shareOwner) return;
        shareOwner = fin; targetedSeconds.Clear(); reachSeconds.Clear(); ShareSwitches = 0;
    }

    // 狙われた時間と、近接が届く所に姉妹がいた時間を数える(HOST のマルチだけ。退いている/倒れた姉妹は数えない)。MotionLoop から毎フレーム
    void ShareTick()
    {
        if (!ShareActive || Retreating || IsEntering) return;
        ShareResetIfNew();
        int p = CurrentTargetPlayer;
        if (p > 0) targetedSeconds[p] = TargetedSeconds(p) + Time.deltaTime;
        foreach (var c in NetTargets.Candidates())
            if (c.T != null && MeleeReachableFor(c.T.position)) reachSeconds[c.Player] = (reachSeconds.TryGetValue(c.Player, out float r) ? r : 0f) + Time.deltaTime;
    }
    // 次に狙う順番の基準: 狙われた秒 + 近くで戦えた秒(少ない人ほど先)。三姉妹戦ごとに数え直す
    public static float ServedSeconds(int player) => TargetedSeconds(player) + (reachSeconds.TryGetValue(player, out float r) ? r : 0f);

    // 戦闘範囲に着いた人か(止まって並ぶ所 = HOST が決めた共通の位置から、後ろ ArenaBehind + 6m より前)
    static bool InArena(NetTargets.Candidate c)
    {
        if (c.T == null) return false;
        double anchor = NetCombat.HoldAnchorLX;
        if (anchor == 0.0) return true;
        float a = (float)(anchor - FloatingOrigin.Offset);
        return c.T.position.x >= a - BossHalt.ArenaBehind - 6f;
    }

    // 技と技の間に呼ぶ: 狙いを回す。替えたら新しい相手の間合いへ移動し終えるまで待つ
    IEnumerator ShareTurn(bool firstMove)
    {
        if (!ShareActive) yield break;
        ShareResetIfNew();
        var sel = NetTargetSelector;
        int cur = sel.TargetPlayer;
        var list = NetTargets.Candidates();
        var pool = new List<NetTargets.Candidate>(4);
        foreach (var c in list) if (InArena(c)) pool.Add(c);
        if (pool.Count < 2) yield break; // 選ぶ相手が1人以下: 今までどおり
        bool curOk = false;
        foreach (var c in pool) if (c.Player == cur) curOk = true;
        if (curOk && Time.time - sharePickedAt < HoldSeconds) yield break;
        // 他の姉妹が狙っている人(三人同時)。狙われていない人がいれば、その中から選ぶ
        var taken = new HashSet<int>();
        foreach (var s in All) if (s != null && s != this && !s.IsDead && !s.Retreating && s.isActiveAndEnabled) taken.Add(s.CurrentTargetPlayer);
        bool anyFree = false;
        foreach (var c in pool) if (!taken.Contains(c.Player)) anyFree = true;
        NetTargets.Candidate pick = default; float best = float.MaxValue; bool found = false;
        foreach (var c in pool)
        {
            if (anyFree && taken.Contains(c.Player)) continue;
            // 2026-11-29(試験 F2_B): 4人では姉妹1人が約9秒(半分は BREAK)で倒れ、1人の姉妹は1人しか狙えない。同じ秒数なら「近い人」だと
            //  後ろの人がいつも最後になっていた → 狙われた秒 + 近くで戦えた秒 が少ない人、同じなら後ろの人(X が小さい)を先に
            float score = ServedSeconds(c.Player) + c.T.position.x * 0.001f;
            if (!found || score < best) { best = score; pick = c; found = true; }
        }
        if (!found) yield break;
        if (curOk && pick.Player != cur && !(anyFree && taken.Contains(cur)) && ServedSeconds(cur) - ServedSeconds(pick.Player) < SwitchMargin)
        {
            sharePickedAt = Time.time; // 差が小さい: 替えずにもう一巡
            yield break;
        }
        sharePickedAt = Time.time;
        if (pick.Player == cur) yield break;
        sel.strategy = NetTargets.Strategy.Fixed;
        sel.fixedTarget = pick.Player;
        sel.Evaluate(true);
        ShareSwitches++;
        ResetMeleeClock();
        // 新しい相手の間合いへ移動(WildBossBase の GapTravelSpeed)。着いたら次の技へ
        SetPose(Pose.Move);
        float t = 0f;
        while (t < ArriveTimeout && !IsDead && !Retreating && (Gap > maxGap + 0.5f || Gap < minGap - 0.5f)) { t += Time.deltaTime; yield return null; }
        // 2026-11-29(試験 M_C): 後ろから来た時は相手の後ろ(前向きの攻撃が届かない側)で止まっていた → 相手の前側へ回る(体の当たりは無いので通り抜けてよい)
        // 2026-11-29(試験 F_B): 普段の間合いの内側(〜15.5m)で遠い時は移動せず、近くへ来る動き(CloseIn、1.6秒まで)が届かずに終わっていた
        //  → 相手の前 ArriveFront m 以内まで決まった速さで寄る(間合いの外の分は WildBossBase の GapTravelSpeed が動かす)
        t = 0f;
        while (t < ArriveTimeout && !IsDead && !Retreating)
        {
            float g = Gap;
            bool tooFar = g > HalfWidth + ArriveFront, behind = g < HalfWidth + 2f;
            if (!tooFar && !behind) break;
            relVelocity = g > maxGap + 0.5f ? 0f : (tooFar ? -TravelSpeed : TravelSpeed) / Mathf.Max(0.1f, MoveScale);
            t += Time.deltaTime; yield return null;
        }
        relVelocity = 0f;
        SetPose(Pose.Idle);
        // 新しい相手の近くへ来て隙を見せる(停止戦の CloseIn と同じ。替えるたびに、狙われた人に近接の機会を作る)
        if (!firstMove && !IsDead && !Retreating && !Broken) { ShareCloseIns++; yield return CloseInNow(CloseInHold); }
    }
}
