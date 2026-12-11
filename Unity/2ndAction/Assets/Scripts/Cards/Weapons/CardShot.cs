using System.Collections.Generic;
using UnityEngine;

// 2026-12-01 カード200枚化: 新しいカードの弾(直進/追尾/山なり/往復/落下)。NewCards の表・CardWeapons が作る。
//  ・ダメージは既存の飛び道具と同じく「当たった側」が PlayerAttackInfo から読む(タグ PlayerAttack。雑魚/ボス/JOIN のパペット)。
//    damageScale = 欲しいダメージ / 今の攻撃力 を毎フレーム合わせる(主攻撃だけの代償は攻撃力の外なので、弾には掛からない)。
//  ・相手ごとの倍率(貫通後の減り/印/遠撃/属性)は PlayerAttackInfo.victimScale、当たった後の処理は cardHit(CardWeapons)。
//  ・CardWeaponHit の印: 障害物を壊さない(止まるだけ)・敵の火球を跳ね返さない・連続ヒットに数えない・選択肢やクレジットの文字を叩かない。
//  ・高速の走行: 直進/山なり/落下は走行の速さを引き継ぐ(置いていかれない)。往復の刃の帰りはプレイヤーの今の位置へ向かう(必ず追いつく)。
public enum ShotMotion { Straight, Homing, Arc, Return, Fall }

// カードの武器(弾/回る刃)の印。既存の「PlayerAttack に触れたら反応する物」(火球の反射/障害物/選択肢 など)はこれを見て素通りする
public class CardWeaponHit : MonoBehaviour
{
    public string cardId;
    public static bool Is(Component c) => c != null && c.GetComponent<CardWeaponHit>() != null;
}

public class CardShot : MonoBehaviour
{
    public static readonly List<CardShot> Live = new List<CardShot>();
    public static int Spawned, Expired, Missed, Retargeted, PierceHits; // 確認用

    public string cardId;
    public ShotMotion motion;
    public bool autoFire;      // 自動で撃つカードの弾(CASTING PACT / CRUISE CAST / RECAST の対象)
    public bool isCopy;        // SPLIT PACT の分身(分身からは出ない・RECAST に数えない)
    public bool isFollowUp;    // CONVERGENCE / 反射 / 影 などの追撃(SPLIT PACT・CONVERGENCE に数えない)
    public float want;         // 1発目の欲しいダメージ(攻撃力の強化を含む、追加攻撃の基準 × 係数 × 補助)
    public float pierceFalloff = 0.25f; // 貫くたびの減り
    public int pierce;         // 残りの貫通
    public int retargets;      // 追尾の探し直しの残り
    public float speed = 18f;
    public float turnDegPerSec = 360f;
    public float life = 1f;
    public Vector2 dir = Vector2.right;
    public Component target;
    public Vector3 arcTo;      // 山なり/落下の着地点
    public float arcHeight = 2.5f;
    public System.Action<CardShot, Vector3> onLand; // 山なり/落下の着地
    public System.Action<CardShot, Component> onHitVictim;
    public int Hits { get; private set; }
    int legHits; // 2026-12-11 初回アップデート: 貫通の減りを数える命中(RETURN BLADE は帰りで 0 に戻す = 行き/帰りの最初の命中は同じ威力。カードの説明「行きと帰りで 9/13/17」どおり)
    public bool Returning => returning;
    public PlayerAttackInfo Info { get; private set; }

    Transform visual;
    float age;
    bool done, returning;
    Vector3 arcFrom; float arcDur;
    readonly HashSet<Component> hitSet = new HashSet<Component>();
    readonly HashSet<Component> touched = new HashSet<Component>();

    public static CardShot Create(string cardId, ShotMotion motion, Sprite sprite, Vector3 pos, Vector2 dir, float speed, float life, Vector2 visualScale, Vector2 colliderSize, Color tint, float want, Color? trail = null, float trailTime = 0.12f, float trailWidth = -1f, Sprite core = null)
    {
        var go = new GameObject("CardShot_" + cardId);
        PlayerController.TagAttackObject(go, null);
        go.layer = PlayerController.Instance != null ? PlayerController.Instance.gameObject.layer : 0;
        go.transform.position = pos;
        var vis = new GameObject("Visual");
        vis.transform.SetParent(go.transform, false);
        vis.transform.localScale = new Vector3(visualScale.x, visualScale.y, 1f);
        var sr = vis.AddComponent<SpriteRenderer>();
        sr.sprite = sprite != null ? sprite : KitArt.WhiteSprite();
        sr.color = tint;
        sr.sortingOrder = RenderOrder.CombatFx;
        if (core != null) // 2026-12-02(エステルの確認): 追尾魔法の中心に小さな光球を残す(見た目だけ)
        {
            var cg = new GameObject("Core"); cg.transform.SetParent(vis.transform, false); cg.transform.localScale = Vector3.one * 0.5f;
            var csr = cg.AddComponent<SpriteRenderer>(); csr.sprite = core; csr.color = new Color(1f, 1f, 1f, 0.9f); csr.sortingOrder = RenderOrder.CombatFx + 1;
        }
        var col = go.AddComponent<BoxCollider2D>();
        col.isTrigger = true; col.size = colliderSize;
        if (trail.HasValue && CardWeapons.AllowTrail())
        {
            var tr = go.AddComponent<TrailRenderer>();
            tr.time = trailTime; tr.minVertexDistance = 0.04f;
            tr.startWidth = trailWidth > 0f ? trailWidth : Mathf.Min(0.2f, colliderSize.y * 0.8f); tr.endWidth = 0.01f;
            tr.sharedMaterial = SharedMaterials.SpritesDefault; tr.sortingOrder = RenderOrder.CombatFx - 1; tr.numCapVertices = 2;
            Color c = trail.Value; var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(c, 0f), new GradientColorKey(c, 1f) }, new[] { new GradientAlphaKey(c.a, 0f), new GradientAlphaKey(0f, 1f) });
            tr.colorGradient = g;
        }
        var rb = go.AddComponent<Rigidbody2D>(); rb.bodyType = RigidbodyType2D.Kinematic; rb.gravityScale = 0f;
        go.AddComponent<CardWeaponHit>().cardId = cardId;
        var info = go.AddComponent<PlayerAttackInfo>();
        info.kind = PlayerAttackKind.Normal;
        info.elementProc = true;          // カードの追加攻撃: ここから他の追加攻撃は出ない
        info.seqTag = AttackSeqTag.None; info.seqMoveId = 0;
        info.knockbackScale = 0.2f; info.hitStop = 0f; info.suppressHitStop = true;
        info.fixedReach = true;
        var s = go.AddComponent<CardShot>();
        s.cardId = cardId; s.motion = motion; s.visual = vis.transform; s.Info = info;
        s.dir = dir.sqrMagnitude > 1e-4f ? dir.normalized : Vector2.right; s.speed = speed; s.life = life; s.want = want;
        info.victimScale = s.VictimScale;
        info.cardHit = s.OnCardHit;
        s.SyncScale();
        Live.Add(s); Spawned++;
        return s;
    }

    void OnDestroy() { Live.Remove(this); }

    // 当たる直前(相手の側の ScaleDamage): 貫いた後の減り・印・遠撃(CardWeapons)
    float VictimScale(Component victim)
    {
        float k = Mathf.Pow(1f - Mathf.Clamp01(pierceFalloff), legHits);
        return k * CardWeapons.ShotVictimMul(this, victim);
    }

    // 当たった後(ダメージが決まった後)
    void OnCardHit(Component victim, int dmg)
    {
        if (victim == null) return;
        if (!hitSet.Add(victim)) return;
        Hits++; legHits++;
        if (Hits > 1) PierceHits++;
        CardWeapons.OnShotHit(this, victim, dmg);
        onHitVictim?.Invoke(this, victim);
    }

    // 2026-12-11 初回アップデート: want を作った後で書き換えた時に、すぐ当たっても新しい値になるよう合わせ直す(SPLIT PACT の分身)
    public void ResyncDamage() => SyncScale();

    void SyncScale()
    {
        var pc = PlayerController.Instance;
        float eap = pc != null ? Mathf.Max(1f, pc.EffectiveAttackPower) : 1f;
        if (Info != null) Info.damageScale = Mathf.Max(0.01f, want / eap);
    }

    void Update()
    {
        if (done) return;
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        age += dt;
        SyncScale();
        float run = PlayerController.RunFrameSpeed;
        switch (motion)
        {
            case ShotMotion.Straight:
                transform.position += (Vector3)(dir * speed + new Vector2(run, 0f)) * dt;
                break;
            case ShotMotion.Homing:
                if (target == null || !CardWeapons.Targetable(target))
                {
                    if (target != null && retargets > 0) { target = CardWeapons.FindTarget(transform.position, NewCards.HomingRange * 0.6f, dir.x >= 0f ? 1f : -1f, target, true); retargets--; if (target != null) Retargeted++; }
                    else target = null;
                }
                if (target != null)
                {
                    Vector2 to = (Vector2)(CardProcs.CenterOf(target) - transform.position);
                    if (to.sqrMagnitude > 1e-4f)
                    {
                        float a0 = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg, a1 = Mathf.Atan2(to.y, to.x) * Mathf.Rad2Deg;
                        float a = Mathf.MoveTowardsAngle(a0, a1, turnDegPerSec * dt);
                        dir = new Vector2(Mathf.Cos(a * Mathf.Deg2Rad), Mathf.Sin(a * Mathf.Deg2Rad));
                    }
                }
                // 追尾は走行の速さを足す(走る速さで追い越されて画面の後ろに残らない)
                transform.position += (Vector3)(dir * speed + new Vector2(run, 0f)) * dt;
                break;
            case ShotMotion.Arc:
            case ShotMotion.Fall:
                {
                    if (arcDur <= 0f) { arcFrom = transform.position; arcDur = Mathf.Max(0.2f, life); }
                    float t = Mathf.Clamp01(age / arcDur);
                    // 2026-12-01: 狙った敵が動いても着地点を追う(撃った時の位置へ落ちて外れない)。降る矢は決めた位置のまま
                    if (motion == ShotMotion.Arc && target != null && CardWeapons.Targetable(target)) { Vector3 tc = CardProcs.CenterOf(target); arcTo = Vector3.Lerp(arcTo, tc, Mathf.Clamp01(dt * 8f)); }
                    // 着地点も走行の分だけ前へ流す(敵と同じ座標系。高速でも後ろへ落ちない)
                    arcTo.x += run * dt; arcFrom.x += run * dt;
                    Vector3 p = Vector3.Lerp(arcFrom, arcTo, t);
                    if (motion == ShotMotion.Arc) p.y += arcHeight * 4f * t * (1f - t);
                    Vector3 prev = transform.position;
                    transform.position = p;
                    Vector2 v = p - prev; if (v.sqrMagnitude > 1e-6f) dir = v.normalized;
                    if (t >= 1f) { onLand?.Invoke(this, transform.position); Finish(false); return; }
                    break;
                }
            case ShotMotion.Return:
                {
                    var pc = PlayerController.Instance;
                    if (!returning && age >= life * 0.5f) { returning = true; hitSet.Clear(); touched.Clear(); legHits = 0; if (Info != null) Info.Rearm(); } // 帰りは別の命中(行き/帰りで1回ずつ。貫通の減りも帰りは数え直す)
                    if (!returning) transform.position += (Vector3)(dir * speed * Mathf.Lerp(1f, 0.35f, age / (life * 0.5f)) + new Vector2(run, 0f)) * dt;
                    else if (pc != null)
                    {
                        Vector3 home = pc.transform.position + Vector3.up * 0.9f;
                        Vector2 to = home - transform.position;
                        float back = speed * 1.2f + Mathf.Abs(run); // プレイヤーの走る速さより必ず速く戻る
                        if (to.magnitude <= back * dt + 0.35f) { Finish(true); return; }
                        dir = to.normalized;
                        transform.position += (Vector3)(dir * back) * dt;
                    }
                    if (age > life * 2.5f) { Finish(true); return; }
                    if (visual != null) visual.Rotate(0f, 0f, -900f * dt);
                    break;
                }
        }
        if (motion != ShotMotion.Return && visual != null)
            transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg);
        if (motion != ShotMotion.Return && motion != ShotMotion.Arc && motion != ShotMotion.Fall && age > life) Finish(false);
        // 画面のずっと外(高速の浮動原点のずれを含む)は片付ける
        var cam = Camera.main;
        if (cam != null && Mathf.Abs(transform.position.x - cam.transform.position.x) > 40f) Finish(false);
    }

    public void OnOriginShift(float s) { arcTo.x -= s; arcFrom.x -= s; }
    public bool SweptHit(Collider2D other) { if (!done) OnTriggerEnter2D(other); return done; }

    void OnTriggerEnter2D(Collider2D other)
    {
        if (done || other == null) return;
        var obs = other.GetComponentInParent<ObstacleController>();
        if (obs != null)
        {
            if (motion == ShotMotion.Return || motion == ShotMotion.Fall) return; // 往復/降る矢は障害物を素通り(壊さない)
            if (!obs.Broken) { Finish(false); return; } // 壊さずに止まる(壁の向こうへ抜けない)
            return;
        }
        if (other.GetComponent<BossHitbox>() != null || other.GetComponent<EnemyMeleeHitbox>() != null) return;
        Component who = other.GetComponentInParent<EnemyController>();
        if (who == null) who = other.GetComponentInParent<WildBossBase>();
        if (who == null) who = other.GetComponentInParent<DragonController>();
        if (who == null) who = other.GetComponentInParent<MajinController>();
        if (who == null) return;
        if (!touched.Add(who)) return; // 2026-12-01: 1体の複数の判定(体/部位)で貫通を2回使わない
        if (motion == ShotMotion.Arc) { onLand?.Invoke(this, transform.position); Finish(false); return; } // 砲弾は当たった所で爆発
        if (motion == ShotMotion.Return) return; // 往復の刃は貫き続ける(行き/帰りで1回ずつ)
        if (pierce > 0) { pierce--; return; }
        // 当たった相手の処理(ダメージ)は相手側の OnTriggerEnter2D。同じフレームで先に消すと相手が読めないので次のフレームで消す
        Finish(false, true);
    }

    void Finish(bool returned, bool afterHit = false)
    {
        if (done) return;
        done = true;
        Expired++;
        if (Hits == 0 && !afterHit && !returned && motion != ShotMotion.Arc && motion != ShotMotion.Fall) { Missed++; CardWeapons.OnShotMissed(this); } // 砲弾/降る矢は着弾の側で数える
        var col = GetComponent<Collider2D>();
        if (afterHit) { Destroy(gameObject, 0f); if (visual != null) visual.gameObject.SetActive(false); return; }
        if (col != null) col.enabled = false;
        Destroy(gameObject);
    }
}
