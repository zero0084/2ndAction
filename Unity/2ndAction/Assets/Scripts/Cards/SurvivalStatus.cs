using UnityEngine;

// 2026-12-05 依頼K: シールド系・復活系カードの「今の状態」(表示用)。
// ゲームの本当の状態(Shield の数・再充填・復活の回数・待ちの距離/時間・使用済み)を読むだけ。表示のための独自の時間や回数は持たない。
//  Ready    使える(明るい印)
//  Waiting  回復・再発動待ち(暗い印。progress >= 0 の時だけ進み具合の棒。条件待ちは -1 = 棒を出さない)
//  Active   発動中(印を強調)
//  Used     使用済み(灰色)
//  Disabled このモードでは効かない(ONE MORE CHANCE のマルチ: 灰色 + ✕)
public static class SurvivalStatus
{
    public enum State { None, Ready, Waiting, Active, Used, Disabled }
    public enum Mark { None, Shield, Feather, Hourglass, CrackedShield, Swirl, RiseArrow, Bastion, Revenge, Blood, Overflow, Arcane }
    public struct Info
    {
        public State state; public Mark mark;
        public float progress; // 0..1(待ちの進み具合)。-1 = 数で測れない待ち(棒を出さない)
        public int count;      // 残り(Shield の枚数・血の盾のハート等)。0 = 出さない
        public bool feToken;   // PHOENIX: FINAL EVOLUTION の緊急復活が使える(別の状態として小さな ✦)
    }

    static int Lv(GameManager gm, EffectType t) => Mathf.RoundToInt(gm.Card.Get(t));

    // 対象の能力(GameManager.MainAbilityOf の id)なら true
    public static bool Get(string ability, out Info info)
    {
        info = new Info { progress = -1f };
        var gm = GameManager.Instance; var pc = PlayerController.Instance;
        if (gm == null || pc == null || string.IsNullOrEmpty(ability)) return false;
        bool multi = MapCardRules.Multiplayer;
        switch (ability)
        {
            case "shield":
            {
                info.mark = Mark.Shield; info.count = pc.ShieldCharges;
                if (pc.ShieldCharges > 0) info.state = State.Ready;
                else if (pc.ShieldCapacity > 0) { info.state = State.Waiting; info.progress = Mathf.Clamp01(pc.ShieldRechargeProgress); }
                else return false;
                return true;
            }
            case "phoenix":
            {
                info.mark = Mark.Feather; info.count = gm.PhoenixCharges;
                info.feToken = !multi && FinalEvolution.PhoenixTokenReady;
                if (gm.PhoenixCharges > 0) info.state = State.Ready;
                else if (gm.PhoenixConsumedCount > 0) info.state = State.Used;
                else return false;
                return true;
            }
            case "one_more_chance":
            {
                info.mark = Mark.Hourglass;
                // マルチでは効かない(SoloOnly)。マルチでは能力の Lv 自体が 0 に数えられる(GameManager.CardStats の SoloOnly 除外)ので、
                //  Lv を見る前に判定する(呼ばれるのは欄にこのカードがある時だけ = 持っている)
                if (multi) { info.state = State.Disabled; return true; }
                if (Lv(gm, EffectType.OneMoreChanceLevel) <= 0 && !gm.OneMoreChanceUsed) return false;
                if (pc.OneMoreActive) { info.state = State.Active; info.progress = 1f - pc.OneMoreLeft / MapCardRules.OneMoreSeconds; }
                else if (gm.OneMoreChanceUsed) info.state = State.Used;
                else info.state = State.Ready;
                return true;
            }
            case "last_chance":
            {
                info.mark = Mark.CrackedShield;
                if (Lv(gm, EffectType.LastChanceLevel) <= 0) return false;
                info.state = gm.LastChanceArmed ? State.Ready : State.Waiting; // 再び使えるのは HP と時間の条件 → 進み具合は出さない
                return true;
            }
            case "second_wind":
            {
                info.mark = Mark.Swirl;
                int sw = Lv(gm, EffectType.SecondWindLevel);
                if (sw <= 0) return false;
                float left = gm.SecondWindReadyDistance - gm.MaxDistance;
                if (left <= 0f) info.state = State.Ready;
                else { info.state = State.Waiting; info.progress = Mathf.Clamp01(1f - left / GameManager.SecondWindCooldownFor(sw)); }
                return true;
            }
            case "second_rise":
            {
                info.mark = Mark.RiseArrow;
                if (Lv(gm, EffectType.SecondRiseLevel) <= 0 && !gm.SecondRiseUsed) return false;
                if (pc.SecondRiseActive) { info.state = State.Active; info.progress = 1f - pc.SecondRiseLeft / MapCardRules.SecondRiseSeconds; }
                else info.state = gm.SecondRiseUsed ? State.Used : State.Ready;
                return true;
            }
            case "last_bastion":
            {
                info.mark = Mark.Bastion;
                int lb = Lv(gm, EffectType.LastBastionLevel);
                if (lb <= 0) return false;
                int n = pc.TempShieldCountOf(PlayerController.TempShieldSource.LastBastion);
                if (n > 0) { info.state = State.Active; info.count = n; }
                else if (gm.LastBastionWaitLeft > 0f) { info.state = State.Waiting; info.progress = Mathf.Clamp01(1f - gm.LastBastionWaitLeft / MapCardRules.LastBastionCooldown(lb)); }
                else info.state = State.Ready;
                return true;
            }
            case "revenge_armor":
            {
                info.mark = Mark.Revenge;
                if (Lv(gm, EffectType.RevengeArmorLevel) <= 0) return false;
                if (pc.RevengeActive) info.state = State.Active;
                else if (gm.RevengeWaitLeft > 0f) { info.state = State.Waiting; info.progress = Mathf.Clamp01(1f - gm.RevengeWaitLeft / MapCardRules.RevengeCooldown); }
                else info.state = State.Ready;
                return true;
            }
            case "blood_armor":
            {
                info.mark = Mark.Blood;
                if (Lv(gm, EffectType.BloodArmorLevel) <= 0) return false;
                info.count = gm.BloodShieldHearts;
                info.state = gm.BloodShieldHearts > 0 ? State.Active : State.Waiting; // 溜まるのは回復の超過分 → 進み具合は出さない
                return true;
            }
            case "overflow_ward":
            {
                info.mark = Mark.Overflow;
                if (Lv(gm, EffectType.OverflowWardLevel) <= 0) return false;
                int n = pc.TempShieldCountOf(PlayerController.TempShieldSource.Overflow);
                info.count = n;
                info.state = n > 0 ? State.Active : State.Waiting;
                return true;
            }
            case "arcane_armor":
            {
                info.mark = Mark.Arcane; // 軽減だけ(完全に防ぐ Shield とは別の印。膜は出さない)
                if (Lv(gm, EffectType.ArcaneArmorLevel) <= 0) return false;
                if (CardWeapons.ArmorCharged) info.state = State.Ready;
                else if (CardWeapons.ArmorWaitLeft > 0f) { info.state = State.Waiting; info.progress = Mathf.Clamp01(1f - CardWeapons.ArmorWaitLeft / NewCards.ArmorCooldown); }
                else { info.state = State.Waiting; info.progress = CardWeapons.ArmorHitProgress; } // カードの攻撃の命中で溜まる
                return true;
            }
        }
        return false;
    }

    // 完全に防ぐものの「次に消費される」種類(膜の色): 血の盾 → 一時 → 通常。無ければ None
    public enum Film { None, Blood, Temp, Normal }
    public static Film CurrentFilm(PlayerController pc, out int count)
    {
        count = 0;
        var gm = GameManager.Instance;
        if (pc == null || gm == null) return Film.None;
        int blood = gm.BloodShieldHearts + CardProcs.BloodAegisCharges + FinalEvolution.BloodShield;
        int temp = pc.TempShieldCount, normal = pc.ShieldCharges;
        count = blood + temp + normal;
        // 色は「次の被弾で消える物」= 消える順(一時シールド → Shield → 血の盾)
        if (temp > 0) return Film.Temp;
        if (normal > 0) return Film.Normal;
        if (blood > 0) return Film.Blood;
        return Film.None;
    }
}
