#if UNITY_EDITOR || DEVELOPMENT_BUILD
using UnityEngine;

// 2026-11-29 依頼⑦の続き②(確認用・開発版だけ): 三姉妹戦の「被ダメージがほぼ 0」の理由を分ける(この端末のプレイヤー)。
//  姉妹がいる間(ReaperSisterBoss.All が空でない)に、ボスの攻撃がこのプレイヤーに触れた回数(PlayerController.TakeDamage の入口)を、
//   iframes  = 被弾直後の無敵/のけぞり中で受けなかった
//   shield   = SHIELD で防いだ(GameManager.QaShieldEvent)
//   hit      = HP が減った(GameManager.QaDamageEvent)
//   other    = その他で消えた(カードの無敵・血の盾・キャラの技で受け止め・最終進化 など)
//  に分ける。触れなかった攻撃(避けた/届かなかった)は、姉妹が出した技の数(ReaperSisterBoss.TotalMoves、HOST)と比べる
public static class SisterDamageAudit
{
    public static int Touches, IFrames, Shields, Hits, DmgSum;
    static bool hooked;
    static bool Active => ReaperSisterBoss.All.Count > 0;
    // 三姉妹の攻撃: 近接の判定/飛び道具(BossCombatPart:/BossProjectile:)・魂の弾(ReaperBullet:)・噛みつき(ReaperBite)
    //  被弾の理由(reason)は "HPZero:" + 攻撃の名前 なので、前置きを外して見る
    static bool IsSister(string s)
    {
        if (string.IsNullOrEmpty(s)) return false;
        int i = s.IndexOf(':'); string t = s.StartsWith("HPZero:") && i >= 0 ? s.Substring(i + 1) : s;
        return t.StartsWith("Boss") || t.StartsWith("Reaper");
    }

    public static void Enter(string source, bool iframes)
    {
        if (!Active || !IsSister(source)) return;
        Hook();
        Touches++;
        if (iframes) IFrames++;
    }

    static void Hook()
    {
        if (hooked) return;
        hooked = true;
        GameManager.QaShieldEvent += r => { if (Active && IsSister(r)) Shields++; };
        GameManager.QaDamageEvent += (r, d, a, b) => { if (Active && IsSister(r)) { Hits++; DmgSum += d; } };
    }

    public static string Summary() => $"touches={Touches} iframes={IFrames} shield={Shields} hit={Hits} dmg={DmgSum} other={Mathf.Max(0, Touches - IFrames - Shields - Hits)} flinches={WildBossBase.FlinchesTotal} armored={WildBossBase.FlinchArmoredTotal}";
}
#endif
