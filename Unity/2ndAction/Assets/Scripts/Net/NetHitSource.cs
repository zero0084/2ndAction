using UnityEngine;

// 2026-12-05 依頼I(通信の版 24): JOIN の被弾の量と種類を、HOST が本物の攻撃の部品から 1人用と同じに決める。
//  1人用は各攻撃が PlayerController.TakeDamage(source, amount) を呼び、GameManager.TryDamagePlayer が
//  出どころの文字(Boss... / Enemy... / Fireball... 等)と量で「ボスの重い一撃か」「大型の雑魚か」を決める。
//  JOIN の被弾は「Net<種類>#番号」の申告で届き、HOST は量を部品から読んでいたが、
//   ・攻撃の部品が消えた後(弾が当たって消えた / 必殺技の判定が終わって消えた)に申告が届くと、量が分からずハート1つ扱い
//   ・出どころの文字が「Net...」なので、ボス戦中は雑魚の攻撃までボスの攻撃と数えられ、大型の雑魚の重さ・高火力敵の追加が消える
//   ・雑魚の近接は 1人用より重く(再戦の倍率が掛かる)、死神の弾は軽い(倍率なし)
//  直し: 攻撃ごとに 1人用の TakeDamage と同じ量・出どころの文字・大型の倍率・追加のハートを、ここ 1か所で求める。
//  NetAttackSync は生きている間これを覚えておき、消えた後に届いた申告にも同じ値を使う。
public static class NetHitSource
{
    public struct Info
    {
        public bool Known;
        public int Damage;       // 1人用の TakeDamage に渡す量(再戦の倍率込み)
        public string Reason;    // 1人用の出どころ(TakeDamage の source。"HPZero:" は付けない)
        public float HpMul;      // 大型の雑魚(DifficultyTuning.NextAttackerHpMul)。-1 = 無し
        public int ExtraHearts;  // 高火力敵(DifficultyTuning.NextAttackerExtraHearts)
        public bool Reaper;      // 死神の攻撃(HP 0 なら復活できない規則)
    }

    // 攻撃の部品(NetAttackSync に登録された物)。分からない物は Known=false
    public static Info OfAttack(GameObject go)
    {
        var i = new Info { HpMul = -1f };
        if (go == null) return i;
        i.Known = true;
        if (go.TryGetComponent(out BossHitbox hb)) { i.Damage = BossManager.ScaleDamage(hb.damageAmount); i.Reason = "BossCombatPart:" + go.name; i.Reaper = go.GetComponentInParent<ReaperBase>() != null; }
        else if (go.TryGetComponent(out BossProjectile bp)) { i.Damage = BossManager.ScaleDamage(bp.damageAmount); i.Reason = "BossProjectile:" + go.name; }
        else if (go.TryGetComponent(out ReaperBullet rb)) { i.Damage = BossManager.ScaleDamage(ReaperSisterBoss.Dmg(CombatScale.PlayerHit)); i.Reason = "ReaperBullet:" + rb.sister + "/" + rb.kind; }
        else if (go.TryGetComponent(out FireballController fb)) { i.Damage = BossManager.ScaleDamage(fb.damageAmount); i.Reason = "Fireball:" + go.name; }
        else if (go.TryGetComponent(out TrackedHazard th)) { i.Damage = BossManager.ScaleDamage(th.damageAmount); i.Reason = "WildBoss:" + go.name; }
        else if (go.TryGetComponent(out CaveHazard ch)) { i.Damage = BossManager.ScaleDamage(ch.DamageAmount); i.Reason = "CaveBoss:" + ch.Source; }
        else if (go.TryGetComponent(out SkyStrike ss)) { i.Damage = BossManager.ScaleDamage(CombatScale.PlayerHit); i.Reason = "SkyStrike:" + ss.NetLook; }
        else if (go.TryGetComponent(out EnemyMeleeHitbox _))
        {
            i.Damage = CombatScale.PlayerHit; i.Reason = "EnemyMelee:" + go.name;
            var owner = go.GetComponentInParent<EnemyController>();
            i.HpMul = owner != null ? owner.HpClass : -1f;
            var dm = owner != null ? owner.GetComponent<DecisionEnemy>() : null;
            i.ExtraHearts = dm != null ? Mathf.Max(0, dm.ExtraHearts) : 0;
        }
        else { i.Damage = BossManager.ScaleDamage(CombatScale.PlayerHit); i.Known = false; } // 以前と同じ既定(出どころは申告の文字のまま)
        return i;
    }

    // 体当たり(NetCombat の共有エンティティ)。EnemyController.ApplyContactDamage / DragonController の突進と同じ
    public static Info OfContact(GameObject go)
    {
        var i = new Info { HpMul = -1f, Damage = CombatScale.PlayerHit };
        if (go == null) return i;
        if (go.TryGetComponent(out EnemyController ec))
        {
            i.Known = true; i.Reason = "Enemy:" + go.name; i.HpMul = ec.HpClass;
            var dm = go.GetComponent<DecisionEnemy>();
            i.ExtraHearts = dm != null ? Mathf.Max(0, dm.ExtraHearts) : 0;
        }
        else if (go.TryGetComponent(out DragonController _)) { i.Known = true; i.Reason = "Dragon:" + go.name; i.Damage = BossManager.ScaleDamage(CombatScale.PlayerHit); }
        i.Reaper = go.GetComponentInParent<ReaperBase>() != null;
        return i;
    }
}
