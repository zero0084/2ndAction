#if UNITY_EDITOR || DEVELOPMENT_BUILD
// 開発版(Editor / Development Build)だけ(NetAutoTest 本体と同じ)
using UnityEngine;

// 2026-12-04 依頼H: 今回直した「JOIN のカード」が本当に効いたかを、数えで確かめる筋書き(-netAutoHFix heavy|phoenix|shield)。
//  以前の試験は「表と HP が一致した」だけで合格になり、カードが発動していなくても PASS になった。ここでは減った HP の量と発動の数を直接見る。
//  -qaLegacyH を付けると直す前の動き(比較用)。合否は HFIX ... pass= の行。
//   heavy  : JOIN が HEAVY ARMOR を持ち、2 ハートの被弾 → 減るのは 1 ハート(以前は 2)。HOST の JoinHeartCardsApplied
//   phoenix: JOIN が PHOENIX を持ち、1 ハート → 残り全部の被弾 → 倒れずに戻る(以前は DOWN)。HOST の JoinPhoenixRevives・JOIN の NetPhoenixByHost
//   shield : JOIN が Shield を持ち、HOST が判定する被弾(落石と同じ経路)→ HP は減らない(以前は 1 ハート)。
//            続けて JOIN のカードの無敵の間に同じ被弾 → 当たらない。HOST の HostJudgedShieldBlocks / HostJudgedInvincibleSkips
public partial class NetAutoTest
{
    string hfix = ""; int hfixStep; int hfixL0, hfixHost0;

    bool ParseHFixArg(string a, string next)
    {
        if (a == "-netAutoHFix") { hfix = next ?? ""; return true; }
        if (a == "-netAutoBreakBonus") { float.TryParse(next, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out PlayerController.QaBreakBonus); return true; } // BREAK の倍率 1+値 をずっと(SONIC EDGE 等はボス戦中に条件が揃わないため)
        return false;
    }

    // JOIN の申告は量を持たない → 出どころの名前 QaHFixN<ハート> で HOST に量を決めさせる(開発版だけの決まり。NetMatch.ApplyHostDamage)
    void HFixHit(GameManager gm, PlayerController pc, int hearts)
    {
        hearts = Mathf.Clamp(hearts, 1, 9);
        SetPrivateProperty(gm, "InvincibleMode", false);
        pc.TakeDamage(source: "QaHFixN" + hearts, amount: hearts * CombatScale.HpPerHeart);
        SetPrivateProperty(gm, "InvincibleMode", true);
    }

    void HFixTick(GameManager gm)
    {
        if (hfix == "" || gm == null || (!cardsDone && !string.IsNullOrEmpty(cardsArg)) || !gm.HasStarted) return; // カードを持たない側(shield の HOST)も動く
        var pc = PlayerController.Instance;
        if (pc == null) return;
        bool join = role == "JOIN";
        const int H = CombatScale.HpPerHeart;
        if (hfix == "heavy" && join)
        {
            if (hfixStep == 0 && runTime >= 8f) { hfixStep = 1; hfixL0 = TableHp(gm); HFixHit(gm, pc, 2); L($"HFIX heavy hit role={role} lives0={hfixL0} heavyLv={gm.Card.Get(EffectType.HeavyArmorLevel)} legacy={GameManager.QaLegacyH}"); }
            else if (hfixStep == 1 && runTime >= 10.5f)
            {
                hfixStep = 2; int lost = hfixL0 - TableHp(gm);
                L($"HFIX heavy role={role} lost={lost} expect={H} (2 hearts claimed) pass={lost == H} tableHp={TableHp(gm)} lives={gm.Lives}/{gm.MaxLives}");
            }
        }
        else if (hfix == "phoenix" && join)
        {
            if (hfixStep == 0 && runTime >= 8f) { hfixStep = 1; HFixHit(gm, pc, 1); L($"HFIX phoenix first hit role={role} charges={gm.PhoenixCharges} state={gm.NetCardStateByte()} legacy={GameManager.QaLegacyH}"); }
            else if (hfixStep == 1 && runTime >= 11.5f) { hfixStep = 2; hfixL0 = TableHp(gm); HFixHit(gm, pc, Mathf.CeilToInt(hfixL0 / (float)H)); L($"HFIX phoenix fatal hit role={role} tableHp0={hfixL0}"); }
            else if (hfixStep == 2 && runTime >= 14.5f)
            {
                hfixStep = 3; bool alive = !pc.NetIsDowned && TableHp(gm) > 0;
                L($"HFIX phoenix role={role} alive={alive} tableHp={TableHp(gm)} lives={gm.Lives}/{gm.MaxLives} netPhoenix={GameManager.NetPhoenixByHost} charges={gm.PhoenixCharges} pass={alive && GameManager.NetPhoenixByHost == 1 && gm.PhoenixCharges == 0}");
            }
        }
        else if (hfix == "shield")
        {
            if (join)
            {
                if (hfixStep == 0 && runTime >= 6f) { hfixStep = 1; L($"HFIX shield join role={role} shield={pc.ShieldCharges} state={gm.NetCardStateByte()} legacy={GameManager.QaLegacyH}"); }
                else if (hfixStep == 1 && runTime >= 14f)
                {
                    hfixStep = 2;
                    typeof(GameManager).GetMethod("GrantCardInvincible", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(gm, new object[] { 5f });
                    L($"HFIX shield join invincible role={role} state={gm.NetCardStateByte()}");
                }
                else if (hfixStep == 2 && runTime >= 20f) { hfixStep = 3; L($"HFIX shield join end role={role} netShield={GameManager.NetShieldByHost} lives={gm.Lives}/{gm.MaxLives}"); }
            }
            else
            {
                var rec = NetMatch.Get(2);
                if (rec == null) return;
                if ((hfixStep == 0 && runTime >= 8f) || (hfixStep == 2 && runTime >= 15.5f))
                {
                    hfixHost0 = rec.Hp; int b0 = NetMatch.HostJudgedShieldBlocks, s0 = NetMatch.HostJudgedInvincibleSkips;
                    NetMatch.HostDamageRemoteInRange(-1e9f, 1e9f, -1e9f, 1e9f, "QaHFixRock", NetMatch.NewHostAttackKey());
                    L($"HFIX shield host hit#{hfixStep / 2 + 1} hp0={hfixHost0} hpNow={rec.Hp} blocks {b0}->{NetMatch.HostJudgedShieldBlocks} invSkips {s0}->{NetMatch.HostJudgedInvincibleSkips}");
                    hfixStep++;
                }
                else if ((hfixStep == 1 && runTime >= 9.5f) || (hfixStep == 3 && runTime >= 17f))
                {
                    int lost = hfixHost0 - rec.Hp;
                    bool second = hfixStep == 3;
                    bool pass = lost == 0 && (second ? NetMatch.HostJudgedInvincibleSkips >= 1 : NetMatch.HostJudgedShieldBlocks >= 1);
                    L($"HFIX shield{(second ? "_invincible" : "")} role={role} lost={lost} blocks={NetMatch.HostJudgedShieldBlocks} invSkips={NetMatch.HostJudgedInvincibleSkips} pass={pass}");
                    hfixStep++;
                }
            }
        }
    }

    static int TableHp(GameManager gm) { var me = NetMatch.Get(NetCombat.LocalPlayerNumber); return me != null ? me.Hp : gm.Lives; }

    void HFixSummary()
    {
        if (hfix == "") return;
        L($"HFIX_SUMMARY role={role} scenario={hfix} legacy={GameManager.QaLegacyH} joinPhoenix={NetMatch.JoinPhoenixRevives} joinHeart={NetMatch.JoinHeartCardsApplied} shieldBlocks={NetMatch.HostJudgedShieldBlocks} " +
          $"invSkips={NetMatch.HostJudgedInvincibleSkips} netPhoenix={GameManager.NetPhoenixByHost} netShield={GameManager.NetShieldByHost} heavySaves={GameManager.HeavyArmorSaves} phoenixRevives={GameManager.PhoenixRevives} " +
          $"remoteBreakMul={NetCombat.StatRemoteBreakMul} remoteKbFlags={NetCombat.StatRemoteKbFlags} cardStaggerSent={NetCardProxy.StaggerSent} hostCardStagger={NetCardProxy.HostStagger} breakBonus={PlayerController.QaBreakBonus}");
    }
}
#endif
