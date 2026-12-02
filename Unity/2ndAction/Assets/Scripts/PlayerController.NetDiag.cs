using UnityEngine;

// 2026-12-02 マルチ総合試験: JOIN で敵/ボスの攻撃のミラーに触れたのに HOST へ被弾の申告が出なかった時、
// TakeDamage → NetRouteDamage → NetPrecheckDamage のどこで止まったかを、同じ順に「読むだけ」で調べる(状態は変えない)。
// NetAttackSync の「no claim」の記録にだけ使う。
public partial class PlayerController
{
    public string NetNoClaimReason()
    {
        var gm = GameManager.Instance;
        if (hasDied) return "hasDied";
        if (IsFinishing) return "finishing";
        if (UltimateArt.ProtectsFromHit) return "ultimate-protect";
        if (DebugIgnoreHits) return "DebugIgnoreHits";
        if (hitInvincibleTimer > 0f) return $"hit-invincible {hitInvincibleTimer:F2}s";
        if (IsReacting) return "reacting";
        if (gm == null) return "no gm";
        if (HasKit && !kitHazardDamage && kitIFrameTimer > 0f) return "kit-iframe";
        if (NetMatch.Active && !NetMatch.IsLocalAlive) return "not alive (net)";
        if (NetIsChoosing) return "choosing";
        if (NetChoiceExitGraceActive) return "choice-exit-grace";
        if (gm.IsGameOver) return "game over";
        if (gm.PresentationDamageLock) return "PresentationDamageLock";
        if (gm.InvincibleMode) return "InvincibleMode";
        if (gm.CardInvincibleActive) return "card-invincible";
        if (ShieldCharges > 0) return $"shield ({ShieldCharges})";
        if (Time.realtimeSinceStartup < netClaimPendingUntil) return $"claim pending {netClaimPendingUntil - Time.realtimeSinceStartup:F2}s";
        return "unknown (FE/COMBO/BLOOD ARMOR or passed)";
    }
}
