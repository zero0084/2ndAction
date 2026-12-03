using UnityEngine;

// 2026-12-01 カード200枚化: 新しいカードの被ダメージの軽減(GameManager.TryDamagePlayer、Shield/血の盾の後・ラスダンの倍率の前)。
//  ・「Shield で防いだ」「HP が減った(軽くなった)」「弾が消えた(WARD ORBIT)」は別の出来事。ここは HP が減る時だけ。
//  ・出どころ(reason)で分ける: 飛び道具(Fireball/BossProjectile/ReaperBullet)/ 体当たり(Enemy/WildBoss)/ 敵の攻撃(LastDungeonDamage.IsEnemyAttack)/
//    壁・障害物(Obstacle/TerrainWall/CeilingSpike)/ 落下(軽くしない)
//  ・新しいカードの軽減は足してから1回だけ掛け、合計は 60% まで(NewCards.ReduceCap)。1点は必ず通る(丸めで 0 にならない・無敵にならない)。
//  ・DEFLECT PACT の体当たり +20% は軽減とは別に掛ける(代償)。
//  ・軽くした時だけ小さな演出(実際に軽くならなかった被弾では出さない)。
//  マルチ: ソロ/HOST 自身の被弾はここ。JOIN は自分のカードの倍率を被弾の申告に付けて送り(ClaimMul)、HOST が範囲を抑えて掛ける(ApplyHostClaim。2026-12-02 通信の版 19)
public static class CardDefense
{
    public static int Reduced, PenaltyApplied; public static long PointsSaved; public static string Last = ""; // 確認用

    // 2026-12-03: JOIN の被弾は HOST の攻撃の写し(NetAttackSync)から「Net<種類>#番号」で来る。写しの弾も弾として扱う(以前は JOIN で ARROW WARD/DEFLECT PACT/MIRROR SHIELD が弾に効かなかった)
    public static bool IsProjectile(string r) => r != null && (Has(r, "Fireball:") || Has(r, "BossProjectile:") || Has(r, "ReaperBullet:") || Has(r, "NetFireball#") || Has(r, "NetBossProjectile#"));
    static bool IsMelee(string r) => r != null && (Has(r, "EnemyMelee:") || Has(r, "BossCombatPart:") || Has(r, "NetEnemyMelee#") || Has(r, "NetBossHitbox#"));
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
        float mul = MulFor(reason, out float red);
        if (Mathf.Approximately(mul, 1f)) return dmg;
        return ApplyMul(dmg, mul, reason, red);
    }

    // 2026-12-02 マルチ(JOIN): 自分のカードの倍率を被弾の申告に付けて HOST へ送る(HOST は ClampClaimMul で正しい範囲に抑えてから掛ける)
    public static float ClaimMul(string reason)
    {
        if (string.IsNullOrEmpty(reason) || IsFall(reason)) return 1f;
        if (NetAttackSync.TouchSoloReason != null) reason = "HPZero:" + NetAttackSync.TouchSoloReason; // 2026-12-05 依頼I: HOST の攻撃は 1人用と同じ出どころで種類を決める
        return MulFor(reason, out _);
    }
    public static float ClampClaimMul(float m) => float.IsNaN(m) ? 1f : Mathf.Clamp(m, 1f - NewCards.ReduceCap, NewCards.DeflectContactMul);
    public static int JoinClaimsReduced; // 確認用(HOST で数える)
    public static int ApplyHostClaim(int dmg, float claimMul, string reason)
    {
        float m = ClampClaimMul(claimMul);
        if (Mathf.Approximately(m, 1f) || dmg <= 0) return dmg;
        int r = Mathf.Max(1, Mathf.RoundToInt(dmg * m));
        if (r != dmg) JoinClaimsReduced++;
        return r;
    }

    static int ApplyMul(int dmg, float mul, string reason, float red)
    {
        var pc = PlayerController.Instance;
        int r = Mathf.Max(1, Mathf.RoundToInt(dmg * mul));
        if (r < dmg)
        {
            Reduced++; PointsSaved += dmg - r;
            if (pc != null && CardWeapons.TakeFx()) OneShotSpriteEffect.CreateTweened(KitProjectile.Ring != null ? KitProjectile.Ring : KitArt.WhiteSprite(), pc.transform.position + Vector3.up * 0.9f, new Color(0.7f, 0.9f, 1f, 0.8f), 0.18f, 0.6f, 1.3f, -1f, 0f);
        }
        Last = $"{reason} {dmg}->{r} (-{red:0.00} x{mul:0.00})";
        return r;
    }

    // 新しいカードの倍率(軽減を足して上限 60% → 1 - 軽減。DEFLECT PACT の体当たりの代償を掛ける)。1回きりの物(AEGIS / 装甲)はここで使う
    // 2026-12-05 依頼I: マルチの JOIN。HOST が直接決める被弾(落石/死神の大鎌)の軽減を前もって知らせる(使い切りの物は見るだけ)。
    //  HOST の確定(seq -1 の被弾の結果)が届いたら ConsumeForHostJudged で使い切りの物を使う(1人用と同じく 1回で消える)
    public static float PeekMul(string reason) => string.IsNullOrEmpty(reason) || IsFall(reason) ? 1f : MulFor(reason, out _, false);
    public static int HostJudgedConsumed; // 確認用
    public static void ConsumeForHostJudged(string reason) { if (!string.IsNullOrEmpty(reason) && !IsFall(reason)) { MulFor(reason, out _, true); HostJudgedConsumed++; } }

    static float MulFor(string reason, out float red) => MulFor(reason, out red, true);
    static float MulFor(string reason, out float red, bool consume)
    {
        var pc = PlayerController.Instance;
        red = 0f; int lv;
        bool proj = IsProjectile(reason), contact = IsContact(reason), wall = IsWall(reason), enemy = IsEnemy(reason) || proj || contact;
        if (proj && (lv = Lv(EffectType.ArrowWardLevel)) > 0) red += NewCards.ShotWard(lv) + (Fe("shot_ward") ? 0.1f : 0f);
        if (proj && (lv = Lv(EffectType.DeflectPactLevel)) > 0) red += NewCards.DeflectReduce(lv) + (Fe("deflect_pact") ? 0.1f : 0f);
        if (wall && (lv = Lv(EffectType.ImpactCharmLevel)) > 0) red += NewCards.ImpactCharm(lv) + (Fe("impact_charm") ? 0.1f : 0f);
        if ((lv = Lv(EffectType.SealedArmorPactLevel)) > 0) red += NewCards.SealedReduce(lv);
        if (enemy && pc != null)
        {
            if ((lv = Lv(EffectType.DiveGuardLevel)) > 0 && (pc.IsDiveAttacking || (Fe("dive_ward") && Time.time - lastDiveAt < 0.5f))) red += NewCards.DiveWard(lv);
            if ((contact || IsMelee(reason)) && (lv = Lv(EffectType.VanguardCharmLevel)) > 0 && CardWeapons.VanguardNear(pc)) red += NewCards.VanguardReduce(lv);
            if ((lv = Lv(EffectType.WardingWingsLevel)) > 0 && (consume ? CardWeapons.ConsumeAegis(pc) : CardWeapons.AegisReady(pc))) red += NewCards.AegisWings(lv);
            if (consume ? CardWeapons.ConsumeArmor(out float ar) : CardWeapons.ArmorReady(out ar)) red += ar;
        }
        red = Mathf.Clamp(red, 0f, NewCards.ReduceCap);
        float mul = 1f - red;
        if (contact && Lv(EffectType.DeflectPactLevel) > 0) { mul *= NewCards.DeflectContactMul; PenaltyApplied++; }
        return mul;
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
