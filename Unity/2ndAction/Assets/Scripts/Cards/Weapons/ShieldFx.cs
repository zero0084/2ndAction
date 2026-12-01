using UnityEngine;

// 2026-12-01 カード200枚化(第2段階): Shield の見え方。これまでは HUD の数だけだった → プレイヤーの周りで状態を見分けられるように。
//  ・展開(0 → 1 以上になった): 外から内へ縮む輪 + 淡い光
//  ・張っている間: 薄い泡(数が多いほど濃い・ゆっくり脈打つ)。一時シールド(LAST BASTION 等)は金色で別に数える
//  ・防いだ(減ったがまだ残る): 白い輪が弾ける
//  ・割れた(最後の1枚が無くなった): 破片が散る + 赤みの輪
//  ・回復した(1 以上のまま増えた): 小さな青い輪
//  見た目だけ(数・判定・時間は変えない)。設定の「オーラの強さ」(AuraIntensity)で泡の濃さ、「光の強さ」(GlowIntensity)で弾ける光を弱められる(0 で泡は出ない)。
//  1人用/HOST/JOIN それぞれ自分のプレイヤー(Shield の数はその端末の物)
public class ShieldFx : MonoBehaviour
{
    public static int Deploys, Blocks, Breaks, Recharges; // 確認用
    static ShieldFx instance;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (instance != null) return;
        var go = new GameObject("[ShieldFx]");
        DontDestroyOnLoad(go);
        go.hideFlags = HideFlags.HideInHierarchy;
        instance = go.AddComponent<ShieldFx>();
    }

    int lastCount = -1, lastTemp = -1;
    PlayerController lastPc;
    SpriteRenderer bubble, tempBubble;
    float pulse;

    static Sprite RingArt => KitProjectile.Ring != null ? KitProjectile.Ring : KitArt.WhiteSprite();
    static Sprite OrbArt => KitProjectile.Orb != null ? KitProjectile.Orb : KitArt.WhiteSprite();

    SpriteRenderer MakeBubble(string name, int order)
    {
        var go = new GameObject(name);
        DontDestroyOnLoad(go);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = OrbArt; sr.sortingOrder = order; sr.enabled = false;
        return sr;
    }

    void LateUpdate()
    {
        var pc = PlayerController.Instance;
        var gm = GameManager.Instance;
        bool live = pc != null && gm != null && gm.HasStarted && !gm.IsGameOver;
        if (bubble == null) bubble = MakeBubble("ShieldBubble", RenderOrder.CombatFx - 2);
        if (tempBubble == null) tempBubble = MakeBubble("TempShieldBubble", RenderOrder.CombatFx - 3);
        if (!live) { bubble.enabled = false; tempBubble.enabled = false; lastCount = -1; lastTemp = -1; return; }
        if (pc != lastPc) { lastPc = pc; lastCount = -1; lastTemp = -1; }
        int n = pc.ShieldCharges, t = pc.TempShieldCount;
        Vector3 c = pc.transform.position + Vector3.up * 0.9f;
        float glow = Mathf.Clamp01(GameSettings.GlowIntensity);
        if (lastCount >= 0 && n != lastCount)
        {
            if (lastCount == 0 && n > 0) { Deploys++; Burst(c, new Color(0.55f, 0.8f, 1f, 0.9f * glow), 2.2f, 1.1f, 0.35f); }
            else if (n > lastCount) { Recharges++; Burst(c, new Color(0.5f, 0.75f, 1f, 0.7f * glow), 0.8f, 1.5f, 0.25f); }
            else if (n > 0) { Blocks++; Burst(c, new Color(1f, 1f, 1f, 0.95f * glow), 0.9f, 2.0f, 0.22f); }
            else { Breaks++; Shatter(c, glow); }
        }
        if (lastTemp >= 0 && t != lastTemp)
        {
            if (t > lastTemp) Burst(c, new Color(1f, 0.85f, 0.4f, 0.85f * glow), 2.0f, 1.1f, 0.3f);
            else if (t > 0) Burst(c, new Color(1f, 0.95f, 0.7f, 0.9f * glow), 0.9f, 1.9f, 0.2f);
            else Shatter(c, glow, new Color(1f, 0.8f, 0.35f));
        }
        lastCount = n; lastTemp = t;
        // 張っている間の泡
        float aura = Mathf.Clamp01(GameSettings.AuraIntensity);
        pulse += Time.unscaledDeltaTime * 2.2f;
        float k = 1f + 0.04f * Mathf.Sin(pulse);
        bubble.enabled = n > 0 && aura > 0.01f;
        if (bubble.enabled)
        {
            bubble.transform.position = c;
            bubble.transform.localScale = Vector3.one * 2.0f * k;
            bubble.color = new Color(0.55f, 0.8f, 1f, (0.10f + 0.05f * Mathf.Min(3, n)) * aura);
        }
        tempBubble.enabled = t > 0 && aura > 0.01f;
        if (tempBubble.enabled)
        {
            tempBubble.transform.position = c;
            tempBubble.transform.localScale = Vector3.one * 2.25f * (2f - k);
            tempBubble.color = new Color(1f, 0.82f, 0.35f, (0.08f + 0.04f * Mathf.Min(3, t)) * aura);
        }
    }

    static void Burst(Vector3 at, Color col, float from, float to, float time)
    {
        if (col.a <= 0.01f) return;
        OneShotSpriteEffect.CreateTweened(RingArt, at, col, time, from, to, -1f, 0f);
    }

    static void Shatter(Vector3 at, float glow, Color? tint = null)
    {
        Color col = tint ?? new Color(0.65f, 0.85f, 1f);
        if (glow > 0.01f) OneShotSpriteEffect.CreateTweened(RingArt, at, new Color(1f, 0.45f, 0.4f, 0.8f * glow), 0.3f, 1.0f, 2.6f, -1f, 0f);
        OneShotSpriteEffect.CreateScatterBurst(OneShotSpriteEffect.SoftDotSprite(), at, new Color(col.r, col.g, col.b, 0.9f), 10, 0.35f, 0.12f, 0.3f, 4f, 1f, RenderOrder.CombatFx);
    }
}
