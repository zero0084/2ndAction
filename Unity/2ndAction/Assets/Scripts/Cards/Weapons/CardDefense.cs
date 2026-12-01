using UnityEngine;

// 2026-12-01 カード200枚化: 新しいカードの被ダメージの軽減(GameManager.TryDamagePlayer、Shield/血の盾の後・ラスダンの倍率の前)。
//  ・「Shield で防いだ」「HP が減った(軽くなった)」「弾が消えた(WARD ORBIT)」は別の出来事。ここは HP が減る時だけ。
//  ・出どころ(reason)で分ける: 飛び道具(Fireball/BossProjectile/ReaperBullet)/ 体当たり(Enemy/WildBoss)/ 敵の攻撃(LastDungeonDamage.IsEnemyAttack)/
//    壁・障害物(Obstacle/TerrainWall/CeilingSpike)/ 落下(軽くしない)
//  ・新しいカードの軽減は足してから1回だけ掛け、合計は 60% まで(NewCards.ReduceCap)。1点は必ず通る(丸めで 0 にならない・無敵にならない)。
//  ・DEFLECT PACT の体当たり +20% は軽減とは別に掛ける(代償)。
//  ・軽くした時だけ小さな演出(実際に軽くならなかった被弾では出さない)。
//  マルチ: ソロ/HOST 自身の被弾だけ(JOIN の被弾は HOST が決めるので、JOIN のこのカードは効かない。既知の制限)
public static class CardDefense
{
    public static int Reduced, PenaltyApplied; public static long PointsSaved; public static string Last = ""; // 確認用

    public static bool IsProjectile(string r) => r != null && (Has(r, "Fireball:") || Has(r, "BossProjectile:") || Has(r, "ReaperBullet:"));
    public static bool IsContact(string r) => r != null && (Has(r, "Enemy:") || Has(r, "WildBoss:")) && !Has(r, "Enemy:LaneSweep");
    public static bool IsWall(string r) => r != null && (Has(r, "Obstacle:") || Has(r, "TerrainWall:") || Has(r, "CeilingSpike"));
    static bool IsFall(string r) => r != null && (r.StartsWith("DeathY") || r.Contains("Fall"));
    static bool Has(string r, string p) { if (r.StartsWith("HPZero:")) r = r.Substring(7); return r.StartsWith(p); }
    static bool IsEnemy(string r) => LastDungeonDamage.IsEnemyAttack(r) || (r != null && r.Contains("ReaperBite"));

    static int Lv(EffectType t) => NewCards.Lv(t);
    static bool Fe(string id) => NewCards.Fe(id);

    public static int Reduce(int dmg, string reason)
    {
        if (dmg <= 0 || string.IsNullOrEmpty(reason) || IsFall(reason)) return dmg;
        var pc = PlayerController.Instance;
        float red = 0f; int lv;
        bool proj = IsProjectile(reason), contact = IsContact(reason), wall = IsWall(reason), enemy = IsEnemy(reason) || proj || contact;
        if (proj && (lv = Lv(EffectType.ArrowWardLevel)) > 0) red += NewCards.ShotWard(lv) + (Fe("shot_ward") ? 0.1f : 0f);
        if (proj && (lv = Lv(EffectType.DeflectPactLevel)) > 0) red += NewCards.DeflectReduce(lv) + (Fe("deflect_pact") ? 0.1f : 0f);
        if (wall && (lv = Lv(EffectType.ImpactCharmLevel)) > 0) red += NewCards.ImpactCharm(lv) + (Fe("impact_charm") ? 0.1f : 0f);
        if ((lv = Lv(EffectType.SealedArmorPactLevel)) > 0) red += NewCards.SealedReduce(lv);
        if (enemy && pc != null)
        {
            if ((lv = Lv(EffectType.DiveGuardLevel)) > 0 && (pc.IsDiveAttacking || (Fe("dive_ward") && Time.time - lastDiveAt < 0.5f))) red += NewCards.DiveWard(lv);
            if ((contact || Has(reason, "EnemyMelee:") || Has(reason, "BossCombatPart:")) && (lv = Lv(EffectType.VanguardCharmLevel)) > 0 && CardWeapons.VanguardNear(pc)) red += NewCards.VanguardReduce(lv);
            if ((lv = Lv(EffectType.WardingWingsLevel)) > 0 && CardWeapons.ConsumeAegis(pc)) red += NewCards.AegisWings(lv);
            if (CardWeapons.ConsumeArmor(out float ar)) red += ar;
        }
        red = Mathf.Clamp(red, 0f, NewCards.ReduceCap);
        float mul = 1f - red;
        if (contact && Lv(EffectType.DeflectPactLevel) > 0) { mul *= NewCards.DeflectContactMul; PenaltyApplied++; }
        if (Mathf.Approximately(mul, 1f)) return dmg;
        int r = Mathf.Max(1, Mathf.RoundToInt(dmg * mul));
        if (r < dmg)
        {
            Reduced++; PointsSaved += dmg - r;
            if (pc != null && CardWeapons.TakeFx()) OneShotSpriteEffect.CreateTweened(KitProjectile.Ring != null ? KitProjectile.Ring : KitArt.WhiteSprite(), pc.transform.position + Vector3.up * 0.9f, new Color(0.7f, 0.9f, 1f, 0.8f), 0.18f, 0.6f, 1.3f, -1f, 0f);
        }
        Last = $"{reason} {dmg}->{r} (-{red:0.00} x{mul:0.00})";
        return r;
    }

    // DIVE WARD の FE(着地の直後 0.5 秒まで)
    static float lastDiveAt = -99f;
    public static void Tick(PlayerController pc) { if (pc != null && pc.IsDiveAttacking) lastDiveAt = Time.time; }

    // SEALED ARMOR: 受ける回復 -30%(端数は持ち越し)
    static float healCarry;
    public static void ResetRun() { healCarry = 0f; lastDiveAt = -99f; }
    public static int ScaleHeal(int amount)
    {
        if (amount <= 0 || Lv(EffectType.SealedArmorPactLevel) <= 0) return amount;
        healCarry += amount * NewCards.SealedHealMul;
        int n = Mathf.FloorToInt(healCarry);
        healCarry -= n;
        return n;
    }

    // DEFLECT PACT: 飛び道具でのけぞる距離
    public static float KnockMul(string reason)
    {
        int lv = Lv(EffectType.DeflectPactLevel);
        return lv > 0 && IsProjectile(reason) ? 1f - Mathf.Min(0.6f, 0.3f + NewCards.DeflectReduce(lv)) : 1f;
    }
}
