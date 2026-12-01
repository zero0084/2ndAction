using UnityEngine;

// エリアルコンボ改修(2026-09-11) - マスターの「攻撃 → 敵がリアクション →
// 浮かせる → 空中追撃 → 下攻撃で叩き落とす」という一連のコンボ対応。
// 全ての攻撃Hitboxは共通のタグ"PlayerAttack"を共有している(FireballController
// の反射判定など、タグだけで十分な既存処理を壊さないため)が、
// EnemyController側で「どの攻撃に当たったか」に応じて反応(小さなノック
// バック/打ち上げ/空中追撃時の滞空補助/叩き落とし)を変えるには、タグだけ
// では情報が足りない。この小さなコンポーネントを各Hitbox GameObjectへ
// 追加し(SceneBuilder.CreatePlayer参照)、EnemyController.OnTriggerEnter2D
// が`other.GetComponent<PlayerAttackInfo>()`で読み取る - 見つからない場合
// はNormal扱い(将来誰かが新しいPlayerAttackタグの何かを追加しても、既存の
// 「小さなノックバック」挙動にフォールバックするだけで安全)。
public enum PlayerAttackKind
{
    Normal,      // 通常攻撃(Forward/Backwardの3段コンボ、地上・空中どちらでも使用可)
    Up,          // 上方向攻撃(ジャンプ/二段ジャンプに連動) - 敵を打ち上げる
    Down,        // 下方向攻撃(空中ダイブ本体) - 浮いている敵を叩き落とす
    DownImpact   // 下方向攻撃の着地衝撃(範囲判定) - 周囲へのおまけヒット
}

public class PlayerAttackInfo : MonoBehaviour
{
    public PlayerAttackKind kind;

    // 新4人(2026-09-27) - 攻撃(判定/弾)ごとの倍率。弓のチャージ矢や格闘家の4段目のように
    // 「その判定だけ強い」攻撃のため、命中した瞬間のプレイヤーの状態ではなく判定自身に持たせる
    // (飛んでいる矢は、撃った後にプレイヤーが別の技を出しても撃った時の威力のまま)。
    // 既定値(1/1/0)のままなら従来と完全に同じ(既存5人の判定はすべて既定値)。
    public float damageScale = 1f;
    public float knockbackScale = 1f;
    public float hitStop;

    // 10〜12人目(2026-09-28) - 結界/燃える地面のような「細かく何度も当たる」判定用。trueなら命中しても
    // 全体のHitStop(一瞬の停止)や敵の地上ノックバックを起こさない。既定false=従来どおり。
    public bool suppressHitStop;
    public bool suppressKnockback;
    // 敵/ボスに命中した瞬間に呼ばれる(吸血鬼のBlood Gauge等)。障害物では呼ばない。既定null=何もしない。
    public System.Action onHit;
    // 2026-09-30: trueなら MeleeReach(キャラ別の判定調整/高速補正)を掛けない(吸血鬼の血のSlashのように「今の間合いのまま」にしたい技)。
    // 技の判定を出すたびに ArmKitBox が false へ戻す。
    [System.NonSerialized] public bool fixedReach;
    // 属性(2026-10-03): 属性の効果が出した攻撃(風刃)。これ自身からは風刃を出さない(連鎖で増え続けない)
    [System.NonSerialized] public bool elementProc;
    // カードバランス v3: 風刃(TORNADO の起点)
    [System.NonSerialized] public bool windBlade;
    [System.NonSerialized] public float bossScale = 1f; // 2026-10-31: ボス(雑魚以外)への倍率(TEMPEST の続けて飛ぶ風刃 = 0.5)
    // First / Combo / Finisher (2026-10-03, PlayerController.AttackSeq.cs): tag and press id given when the attack was made
    [System.NonSerialized] public AttackSeqTag seqTag;
    [System.NonSerialized] public int seqMoveId;

    // 障害物の耐久力/高速時のすり抜け対策(2026-09-29)。
    // SwingId: この判定の「1回の振り(発射)」の番号。同じ振りでは敵/障害物へ1回しか当たらない(判定の重複で二重に減らない)。
    // 判定が有効になるたび(PlayerAttackSweeperが有効化の瞬間を検出)、または技の開始時(ArmKitBox等)に新しい番号になる。
    // 飛び道具は1発ごとに別のGameObjectなので、生成時の番号のまま。
    static int swingCounter;
    public static int SwingCount => swingCounter; // 検証用: これまでの攻撃判定の発生回数(振り/発射/出し直し)
    public static int LastHitSwingId; // 検証用(2026-10-21): 直前に敵/ボスへ当たった振りの番号
    public int SwingId { get; private set; }
    public void NewSwing() { SwingId = ++swingCounter; }
    // 2026-12-01 カード200枚化: 回る刃は同じカードの刃どうしで同じ振りの番号を持つ(同じ敵へは間隔ごとに1回。CardOrbit)
    public void ShareSwing(int id) { SwingId = id; wasEnabled = false; }
    // 2026-12-01 カード200枚化(CardShot / CardOrbit): 相手ごとの倍率(貫いた後の減り/印/遠撃)と、当たった後の知らせ(ダメージが決まった後)
    [System.NonSerialized] public System.Func<Component, float> victimScale;
    [System.NonSerialized] public System.Action<Component, int> cardHit;
    // 判定を別の位置/大きさで出し直した(前の位置からの掃引はしない)
    public void Rearm() { NewSwing(); wasEnabled = false; }
    public static void RearmOf(Component c) { if (c == null) return; var i = c.GetComponent<PlayerAttackInfo>(); if (i != null) i.Rearm(); }
    // 2026-11-28 依頼⑦(死神三姉妹の命中): 近接の振りを出す。前の振りの判定がまだ有効なまま次の振りになると(空中で上攻撃を続けた時など)、
    //  物理は「重なったまま」とみなして新しい知らせを出さず、重なり始めの知らせでだけ当たるボスには2振り目以降が入らなかった
    //  (雑魚はすり抜け対策の掃引で当たっていた)。有効ならいったん無効 → 有効にして、新しい重なりとして知らせ直させる。
    //  近接の振りだけに使う(結界/燃える地面などの場の攻撃は今まで通り RearmOf)。開発版は -swingCycle 0 で前の作り
    public static bool SwingCycle = true;
    public static int SwingCycled; // 確認用
    public static void EnableSwing(Collider2D c)
    {
        if (c == null) return;
        if (c.enabled && SwingCycle) { c.enabled = false; SwingCycled++; }
        c.enabled = true;
        RearmOf(c);
    }
#if UNITY_EDITOR || DEVELOPMENT_BUILD
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void ReadSwingArgs()
    {
        var a = System.Environment.GetCommandLineArgs();
        for (int i = 0; i < a.Length - 1; i++) if (a[i] == "-swingCycle" && a[i + 1] == "0") SwingCycle = false;
    }
#endif
#if UNITY_EDITOR || DEVELOPMENT_BUILD
    // 2026-11-29 依頼⑦続き③(確認用): 1回の入力(押し = seqMoveId、無い時は振り)が同じボスへ何回当たったか。
    //  技の種類ごとに「1回の押しで同じ相手へ当たった回数」の分布を数える(元から多段の技はその回数、1回の技は 1 のまま か)
    static readonly System.Collections.Generic.Dictionary<(int, Component), (PlayerAttackKind kind, int n, int swings)> pressHits = new System.Collections.Generic.Dictionary<(int, Component), (PlayerAttackKind, int, int)>();
    static readonly System.Collections.Generic.Dictionary<(int, Component), int> pressLastSwing = new System.Collections.Generic.Dictionary<(int, Component), int>();
    static readonly System.Collections.Generic.Dictionary<(int, Component), string> pressType = new System.Collections.Generic.Dictionary<(int, Component), string>();
    public static int PressAuditSameSwing; // 同じ振りの番号で同じ相手へ2回目が入った数(AlreadyHit を抜けた二重。0 のはず)
    static void PressAudit(PlayerAttackInfo li, Component victim)
    {
        if (li == null || victim == null) return;
        Component vb = victim.GetComponentInParent<WildBossBase>();
        if (vb == null) vb = victim.GetComponentInParent<DragonController>();
        if (vb == null) vb = victim.GetComponentInParent<MajinController>();
        if (vb == null) return;
        var key = (li.seqMoveId > 0 ? li.seqMoveId : -li.SwingId, victim);
        pressHits.TryGetValue(key, out var v);
        bool newSwing = !pressLastSwing.TryGetValue(key, out int ls) || ls != li.SwingId;
        if (!newSwing) PressAuditSameSwing++;
        pressLastSwing[key] = li.SwingId;
        if (!pressType.ContainsKey(key)) pressType[key] = vb.GetType().Name.Replace("Controller", "").Replace("Boss", "");
        pressHits[key] = (li.kind, v.n + 1, v.swings + (newSwing ? 1 : 0));
        if (pressHits.Count > 4000) { pressHits.Clear(); pressLastSwing.Clear(); pressType.Clear(); }
    }
    // 技の種類ごとに: 押しの数 / 1回の押しで同じ相手へ当たった回数の分布(1/2/3/4+)/最大
    public static string PressAuditSummary()
    {
        var by = new System.Collections.Generic.SortedDictionary<string, int[]>();
        foreach (var kv in pressHits)
        {
            string k = kv.Value.kind + "@" + (pressType.TryGetValue(kv.Key, out string tn) ? tn : "?");
            if (!by.TryGetValue(k, out var a)) by[k] = a = new int[6];
            int n = kv.Value.n;
            a[0]++; a[Mathf.Clamp(n, 1, 4)]++; a[5] = Mathf.Max(a[5], n);
        }
        var sb = new System.Text.StringBuilder();
        foreach (var kv in by) sb.Append($" {kv.Key}[presses={kv.Value[0]} x1={kv.Value[1]} x2={kv.Value[2]} x3={kv.Value[3]} x4+={kv.Value[4]} max={kv.Value[5]}]");
        return $"sameSwingDup={PressAuditSameSwing}{sb}";
    }
    public static void PressAuditReset() { pressHits.Clear(); pressLastSwing.Clear(); pressType.Clear(); PressAuditSameSwing = 0; }
#endif
    public static readonly System.Collections.Generic.List<PlayerAttackInfo> Active = new System.Collections.Generic.List<PlayerAttackInfo>();
    [System.NonSerialized] public Collider2D col;
    [System.NonSerialized] public bool wasEnabled;
    [System.NonSerialized] public Bounds prevBounds;

    void Awake() { col = GetComponent<Collider2D>(); NewSwing(); }
    void OnEnable() { if (!Active.Contains(this)) Active.Add(this); wasEnabled = false; }
    void OnDisable() { Active.Remove(this); wasEnabled = false; }

    // Hit target history (2026-10-03): the same attack instance (SwingId: one swing / one projectile / one blast / one zone tick)
    // damages the same boss only once. Normal enemies already had this (EnemyController.AlreadyHitBySwing); bosses / the dragon /
    // the Majin did not, so a projectile that re-entered (or was also reported by the high speed sweep) could hit twice.
    // A blast is a separate attack instance, so "projectile + explosion" two-stage moves still hit twice on purpose.
    static readonly System.Collections.Generic.Dictionary<(Component, int), float> recentHits = new System.Collections.Generic.Dictionary<(Component, int), float>();
    public static int DuplicateHitsBlocked;
    // 確認用(部分試験): この振りがこの相手に当たった記録があるか(記録を書き換えない)
    public static bool WasHit(int swingId, Component victim) => victim != null && recentHits.TryGetValue((victim, swingId), out float t) && Time.time - t < 2f;
    public static bool AlreadyHit(Collider2D attack, Component victim)
    {
        if (attack == null || victim == null) return false;
        var info = attack.GetComponent<PlayerAttackInfo>();
        if (info == null) return false;
        var key = (victim, info.SwingId);
        float now = Time.time;
        if (recentHits.TryGetValue(key, out float t) && now - t < 2f) { DuplicateHitsBlocked++; return true; }
        if (recentHits.Count > 256)
        {
            var old = new System.Collections.Generic.List<(Component, int)>();
            foreach (var kv in recentHits) if (now - kv.Value > 2f || kv.Key.Item1 == null) old.Add(kv.Key);
            foreach (var k in old) recentHits.Remove(k);
        }
        recentHits[key] = now;
        return false;
    }

    // 敵/ボス/障害物がダメージを読む箇所から呼ぶ。倍率1なら値をそのまま返す。
    public static int ScaleDamage(Collider2D attack, int damage) => ScaleDamage(attack, damage, true);

    // 敵/ボスが命中を受け付けた時(victim=受けた側)。命中の演出(AttackFlair)を出してからダメージを返す。
    public static int ScaleDamage(Collider2D attack, Component victim, int damage)
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        { var li = attack != null ? attack.GetComponent<PlayerAttackInfo>() : null; LastHitSwingId = li != null ? li.SwingId : 0; PressAudit(li, victim); } // 確認用: 直前に当たった振りの番号(どの入力の技が当たったか)
#endif
        if (attack != null && victim != null) NotifyFlair(attack, victim);
        // 高速時の相打ち対策(2026-09-30): 命中した相手との体の接触ダメージだけを短時間受けない(PlayerController.ContactGrace.cs)。
        // この端末のPlayerAttack判定はすべてこの端末のプレイヤーのもの(他のプレイヤーの攻撃は判定を持たない見た目だけ)。
        if (attack != null && victim != null && PlayerController.Instance != null)
            PlayerController.Instance.NotifyAttackLanded(victim, attack.GetComponent<PlayerAttackInfo>());
        // カードバランス v3(2026-10-03): 相手/技による条件(初撃/連撃中/締め・ボス・空中の敵・下攻撃)を、今の状態の条件と
        // 同じ枠へ足してから一度だけ曲線を通す(damage は今の状態の条件まで入った EffectiveAttackPower)。技の倍率の前。
        // 初撃/締めは作った時の印で決め、1押し・1体につき1回だけ。カードの効果で出た攻撃(elementProc)には付けない。
        var info = attack != null ? attack.GetComponent<PlayerAttackInfo>() : null;
        var pc = PlayerController.Instance;
        if (info != null && victim != null && pc != null && !info.elementProc)
        {
            pc.SeqBonusFlatPending = 0;
            float seq = info.seqTag != AttackSeqTag.None ? pc.ConsumeSeqPct(info.seqTag, info.seqMoveId, victim) : 0f;
            int flat = pc.SeqBonusFlatPending; // 旧形式の固定値(v3 のカードでは0)
            pc.SeqBonusFlatPending = 0;
            float cs = pc.CardStateCondition();
            float ct = seq + pc.CardTargetCondition(info, victim);
            if (ct != 0f) damage = Mathf.Max(1, Mathf.RoundToInt(damage * CardRules.CondMultiplier(cs + ct) / CardRules.CondMultiplier(cs)));
            damage += flat;
            damage = CardWeapons.MainHitDamage(info, victim, damage); // 2026-12-01: 主攻撃だけの代償(SPLIT PACT)/ 貯めた一撃(CRYSTAL MOON / SYNERGY BLADE)
        }
        if (info != null && info.victimScale != null && victim != null) damage = Mathf.Max(1, Mathf.RoundToInt(damage * info.victimScale(victim))); // 2026-12-01 カードの弾/回る刃
        int result = ScaleDamage(attack, damage, true);
        // 2026-10-31 カード拡張: TEMPEST の続けて飛ぶ風刃はボスへ半分(竜巻と同じ。ボス1体へ集中しないように)
        if (info != null && info.bossScale < 0.999f && victim != null && !(victim is EnemyController)) result = Mathf.Max(1, Mathf.RoundToInt(result * info.bossScale));
        // 属性(2026-10-03): 敵/ボスへの命中はすべてここを通る。カードで得た属性の効果(炎上/冷気/落雷/風刃/出血)を判定する
        if (victim != null)
        {
            ElementSystem.OnPlayerHit(victim, info, result);
            CardProcs.OnPlayerHit(victim, info, attack, result); // v3: DOUBLE ATTACK / 衝撃波 / 貫通 など
            FinalEvolution.OnPlayerHit(victim, info); // FINAL EVOLUTION(ATTACK RANGE UP): 斬撃波
            if (info != null && info.cardHit != null) { info.cardHit(victim, result); ComboCounterUI.SkipNextFromCard(); } // 2026-12-01 カードの弾/回る刃(連続ヒットに数えない)
            else if (info != null && !info.elementProc) CardWeapons.OnMainHitLanded(victim, info, result); // 2026-12-01 主攻撃の命中(印/連携)
        }
        return result;
    }

    static void NotifyFlair(Collider2D attack, Component victim)
    {
        var info = attack.GetComponent<PlayerAttackInfo>();
        if (info != null && info.suppressHitStop) return; // 結界/燃える地面のような細かい多段は派手にしない
        Vector3 ac = attack.bounds.center;
        var vc = victim.GetComponentInChildren<Collider2D>();
        Vector3 pos = vc != null ? (Vector3)vc.bounds.ClosestPoint(ac) : victim.transform.position + Vector3.up * 0.8f;
        pos = Vector3.Lerp(pos, vc != null ? vc.bounds.center : pos, 0.25f);
        var pc = PlayerController.Instance;
        float dirX = pc != null ? Mathf.Sign(pos.x - pc.transform.position.x + 0.001f) : 1f;
        bool boss = victim is WildBossBase || victim is DragonController || victim is MajinController;
        bool strong = boss || (info != null && (info.damageScale >= 1.4f || info.hitStop >= 0.06f || info.kind == PlayerAttackKind.Down || info.kind == PlayerAttackKind.DownImpact));
        AttackFlair.Hit(pos, dirX, strong);
    }

    public static int ScaleDamage(Collider2D attack, int damage, bool notifyHit)
    {
        if (attack == null) return damage;
        var info = attack.GetComponent<PlayerAttackInfo>();
        if (info == null) return damage;
        if (notifyHit) info.onHit?.Invoke();
        if (Mathf.Approximately(info.damageScale, 1f)) return damage;
        return Mathf.Max(1, Mathf.RoundToInt(damage * info.damageScale));
    }
}
