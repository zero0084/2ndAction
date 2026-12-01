using System.Collections.Generic;
using UnityEngine;

// 2026-12-01 カード200枚化: プレイヤーの周りを回る刃/結晶/剣(GUARD RING / STEEL CAGE / WARD ORBIT / CRYSTAL MOON / SWORD ARRAY)。
//  ・カード1枚につき1つの輪(CardOrbit)。刃は輪の子ではなく世界に置き、毎フレーム プレイヤーの中心から回した位置へ動かす
//    (プレイヤーの向きの反転/のけぞりで判定が飛ばない)。
//  ・同じ敵へ当たる間隔はカードごと・プレイヤーごとに1つ(依頼): 輪のすべての刃が同じ「振りの番号」を持ち、
//    間隔ごとに新しい番号へ変えて判定を入れ直す(重なったままの敵にも次の間隔で1回だけ当たる)。
//  ・ダメージは弾と同じく当たった側が PlayerAttackInfo から読む(のけぞり/ヒットストップ/音は出さない)
public class CardOrbit : MonoBehaviour
{
    public static readonly List<CardOrbit> All = new List<CardOrbit>();
    public static int HitsTotal; // 確認用

    public string cardId;
    public float radius = 1.6f, degPerSec = 220f, hitInterval = 0.5f, want = 10f, phase;
    public Sprite sprite; public Color tint = Color.white; public Vector2 visualScale = new Vector2(0.7f, 0.25f), colliderSize = new Vector2(0.6f, 0.4f);
    public bool spinVisual;
    readonly List<Blade> blades = new List<Blade>();
    float angle, rearmTimer;
    int hidden; // SWORD ARRAY: 撃ち出して戻るまで隠す刃の数

    class Blade { public GameObject go; public Collider2D col; public PlayerAttackInfo info; public SpriteRenderer sr; public Transform vis; public TrailRenderer tr; public SpriteRenderer outline; }
    static Color OutlineColor() => new Color(1f, 1f, 1f, 0.42f * Mathf.Clamp01(GameSettings.GlowIntensity + 0.3f));

    public static CardOrbit Ensure(string cardId)
    {
        foreach (var o in All) if (o != null && o.cardId == cardId) return o;
        var go = new GameObject("CardOrbit_" + cardId);
        var o2 = go.AddComponent<CardOrbit>();
        o2.cardId = cardId;
        o2.phase = Mathf.Abs(cardId.GetHashCode() % 360);
        All.Add(o2);
        return o2;
    }
    public static void Remove(string cardId)
    {
        for (int i = All.Count - 1; i >= 0; i--) if (All[i] == null || All[i].cardId == cardId) { if (All[i] != null) Destroy(All[i].gameObject); All.RemoveAt(i); }
    }
    public static void ClearAll()
    {
        foreach (var o in All) if (o != null) Destroy(o.gameObject);
        All.Clear();
    }
    void OnDestroy()
    {
        foreach (var b in blades) if (b.go != null) Destroy(b.go);
        blades.Clear();
        All.Remove(this);
    }

    public const float VisualMul = 1.56f; // 2026-12-02: 見た目だけ大きく(判定 colliderSize は変えない)。エステルの確認で ×1.2(1.3 → 1.56)
    const float OutlineMul = 1.14f; // 明るい輪郭: 同じ絵を少し大きく白く後ろへ(背景に溶けないように)
    public int Count => blades.Count;
    public void ClearTrails() { foreach (var b in blades) if (b.tr != null) b.tr.Clear(); }
    public void SetHidden(int n) { hidden = Mathf.Clamp(n, 0, blades.Count); }
    public int Hidden => hidden;
    public Vector3 BladePosition(int i) => i >= 0 && i < blades.Count && blades[i].go != null ? blades[i].go.transform.position : transform.position;

    public void SetCount(int n)
    {
        n = Mathf.Clamp(n, 0, 6);
        while (blades.Count > n) { var b = blades[blades.Count - 1]; if (b.go != null) Destroy(b.go); blades.RemoveAt(blades.Count - 1); }
        while (blades.Count < n) blades.Add(MakeBlade());
    }

    Blade MakeBlade()
    {
        var go = new GameObject("CardOrbitBlade_" + cardId);
        PlayerController.TagAttackObject(go, null);
        var vis = new GameObject("Visual");
        vis.transform.SetParent(go.transform, false);
        vis.transform.localScale = new Vector3(visualScale.x, visualScale.y, 1f) * VisualMul;
        var sr = vis.AddComponent<SpriteRenderer>();
        sr.sprite = sprite != null ? sprite : KitArt.WhiteSprite();
        sr.color = tint; sr.sortingOrder = RenderOrder.CombatFx;
        var ol = new GameObject("Outline"); ol.transform.SetParent(vis.transform, false); ol.transform.localScale = Vector3.one * OutlineMul;
        var osr = ol.AddComponent<SpriteRenderer>(); osr.sprite = sr.sprite; osr.color = OutlineColor(); osr.sortingOrder = RenderOrder.CombatFx - 1;
        var col = go.AddComponent<BoxCollider2D>(); col.isTrigger = true; col.size = colliderSize;
        // 2026-12-02(第2段階): 回る軌跡を短く残す(どこを回っているか分かるように。見た目だけ)
        var tr = go.AddComponent<TrailRenderer>();
        tr.time = 0.16f; tr.minVertexDistance = 0.05f; tr.startWidth = 0.16f; tr.endWidth = 0.01f; tr.numCapVertices = 2;
        tr.sharedMaterial = SharedMaterials.SpritesDefault; tr.sortingOrder = RenderOrder.CombatFx - 1;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(tint, 0f), new GradientColorKey(tint, 1f) }, new[] { new GradientAlphaKey(0.55f * Mathf.Clamp01(GameSettings.GlowIntensity + 0.2f), 0f), new GradientAlphaKey(0f, 1f) });
        tr.colorGradient = g;
        var rb = go.AddComponent<Rigidbody2D>(); rb.bodyType = RigidbodyType2D.Kinematic; rb.gravityScale = 0f;
        go.AddComponent<CardWeaponHit>().cardId = cardId;
        var info = go.AddComponent<PlayerAttackInfo>();
        info.kind = PlayerAttackKind.Normal; info.elementProc = true; info.seqTag = AttackSeqTag.None;
        info.knockbackScale = 0f; info.hitStop = 0f; info.suppressHitStop = true; info.suppressKnockback = true; info.fixedReach = true;
        info.cardHit = (v, d) => { HitsTotal++; CardWeapons.OnOrbitHit(this, v, d); };
        info.victimScale = v => CardWeapons.OrbitVictimMul(this, v);
        return new Blade { go = go, col = col, info = info, sr = sr, vis = vis.transform, tr = tr, outline = osr };
    }

    public void Restyle()
    {
        foreach (var b in blades)
        {
            if (b.sr == null) continue;
            b.sr.sprite = sprite != null ? sprite : KitArt.WhiteSprite(); b.sr.color = tint;
            if (b.outline != null) { b.outline.sprite = b.sr.sprite; b.outline.color = OutlineColor(); }
            b.vis.localScale = new Vector3(visualScale.x, visualScale.y, 1f) * VisualMul;
            if (b.col is BoxCollider2D bc) bc.size = colliderSize;
        }
    }

    void LateUpdate()
    {
        var pc = PlayerController.Instance;
        if (pc == null) return;
        float dt = Time.deltaTime;
        Vector3 c = pc.transform.position + Vector3.up * 0.9f;
        transform.position = c;
        angle += degPerSec * dt;
        float eap = Mathf.Max(1f, pc.EffectiveAttackPower);
        int n = blades.Count;
        rearmTimer -= dt;
        bool rearm = rearmTimer <= 0f && dt > 0f;
        if (rearm) rearmTimer = Mathf.Max(0.2f, hitInterval);
        int sharedSwing = 0;
        for (int i = 0; i < n; i++)
        {
            var b = blades[i];
            if (b.go == null) continue;
            bool show = i >= hidden;
            float a = (angle + phase + 360f * i / Mathf.Max(1, n)) * Mathf.Deg2Rad;
            b.go.transform.position = c + new Vector3(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius * 0.8f, 0f);
            b.go.transform.rotation = Quaternion.Euler(0f, 0f, a * Mathf.Rad2Deg + 90f);
            if (spinVisual && b.vis != null) b.vis.Rotate(0f, 0f, 540f * dt);
            if (b.sr != null) b.sr.enabled = show;
            if (b.tr != null && b.tr.emitting != show) { b.tr.emitting = show; if (!show) b.tr.Clear(); }
            b.info.damageScale = Mathf.Max(0.01f, want / eap);
            if (!show) { b.col.enabled = false; continue; }
            if (rearm)
            {
                // 同じカードの刃は同じ振りの番号(同じ敵へは間隔ごとに1回)。判定を入れ直して重なっている敵にも次の1回を出す
                if (sharedSwing == 0) { b.info.NewSwing(); sharedSwing = b.info.SwingId; }
                else b.info.ShareSwing(sharedSwing);
                b.col.enabled = false; b.col.enabled = true;
                b.info.wasEnabled = false;
            }
            else if (!b.col.enabled) b.col.enabled = true;
        }
    }
}
