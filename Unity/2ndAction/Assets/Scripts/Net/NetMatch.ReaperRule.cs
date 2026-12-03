using UnityEngine;

// 2026-11-28 マスター依頼③: マルチ(CO-OP / VERSUS)で、死神に倒された場合は復活できない。
//  対象: 荒野街道・自然洞窟・天空回廊(ラスダンの死神三姉妹は対象外 = 今までどおり。ソロは変えない)。
//  ・「死神の攻撃で HP が 0 になった」時だけ。HP が残る被弾は今までどおり。通常の敵・落下で倒れた時も今までどおり。
//  ・死神の攻撃かどうかは、攻撃の持ち主(ReaperBase)で決める(名前の文字や JOIN の申告の文字では決めない)。
//     HOST 自身: BossHitbox が当たった時に LocalHitFromReaper を立てる(GameManager.TryDamagePlayer が読む)。
//     JOIN: HOST が申告の攻撃の番号から本物の攻撃を引き、その持ち主で決める(NetAttackSync.HostIsReaperAttack / 死神の体の接触)。
//  ・CO-OP は DOWN にせず脱落(Eliminated)= 仲間の長押しの救助の対象にならない。VERSUS はもともと脱落(復活なし)。
//  ・HOST の PHOENIX / FINAL EVOLUTION(PHOENIX)の緊急復活も使わない(JOIN の HP は HOST が決めるので、JOIN の端末で復活は起きない)。
//  ・判定は HOST だけ(状態の表で全員へ)。通信の遅れで後から復活の知らせが来ても、HOST が脱落を確定した人は復活しない(CanRevive は DOWN だけ)。
public partial class NetMatch
{
    // HOST: 今の被弾が死神の攻撃から来た(BossHitbox が TakeDamage の間だけ立てる)
    public static bool LocalHitFromReaper;

    public static int ReaperEliminations { get; private set; } // 確認用(CO-OP で死神により脱落した人数。VERSUS は数えない)

    static bool IsReaperNoReviveStage(string stageId) => stageId == "wasteland_road" || stageId == "natural_cave" || stageId == "sky_corridor";

    // 2026-12-02 マルチ総合試験(不具合): 死神(時間制/100,000m)が他の端末の人を捕まえて大鎌を振っても、その人の端末では当たらなかった。
    //  原因: 死神は HOST の画面の分身(通信の遅れの分だけ本人より後ろ)を追って 1.3m まで詰めるが、本人の端末の大鎌のミラーは
    //  その死神の位置に付くので、本当の体(遅れ × 速さ だけ前)に届かない(VERSUS 4回で JOIN への死神の被弾 0、HOST は毎回脱落)。
    //  直し: HOST の死神が他の端末の人を捕まえて振った時は、HOST がその人への被弾を確定する(落石の HostDamageRemoteInRange と同じ経路)。
    //  選択中/無敵中/倒れている人は当てない。死神の攻撃として扱う(HP 0 なら復活不可の規則)。本人の端末のミラーが後から触れても、
    //  HOST の無敵時間で二重にはならない。
    public static int ReaperRemoteStrikes { get; private set; } // 確認用
    public static bool HostReaperStrikeRemote(Transform target, int amount, string source)
    {
        if (Instance == null || !NetCombat.Authority || target == null || TimeUpFrozen) return false;
        foreach (NetPlayer p in NetPlayer.All)
        {
            if (p == null || p.IsOwner || p.Avatar == null || p.Avatar.transform != target) continue;
            Rec rec = Get(p.PlayerNumber);
            if (rec == null || rec.State != PState.Alive || rec.Choosing) return false;
            if (Time.realtimeSinceStartup < rec.InvulnUntil) return false;
            if (HostJudgedProtected(rec, p, source)) return false; // 2026-12-04 依頼H: カードの無敵/Shield(Shield は使う)
            ReaperRemoteStrikes++;
            HostJudgedDefense(p, source, out float dm, out byte hf, out byte st); // 2026-12-05 依頼I: その人の防御のカード
            Instance.ApplyHostDamage(rec, false, 1.5f, source + "(host-judged)", Mathf.Max(1, amount), true, dm, hf, st);
            Instance.SendHitResult(rec, -1, true, false, 1f, 0f, source);
            return true;
        }
        return false;
    }

    // この規則が効くラン(マルチ・通常の3マップ)
    public static bool ReaperNoReviveApplies
    {
        get
        {
            if (!Active || !NetRunLauncher.IsMultiplayerRun) return false;
            var gm = GameManager.Instance;
            return gm != null && IsReaperNoReviveStage(gm.ActiveRunStageId);
        }
    }
}
