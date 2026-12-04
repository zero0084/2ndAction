using System.Collections.Generic;
using UnityEngine;

// 2026-12-01 カード200枚化(第2段階): Shield の見え方。これまでは HUD の数だけだった → プレイヤーの周りで状態を見分けられるように。
// 2026-12-05 依頼K(エステルと決めた形): 膜は 1 枚だけ。色は「次に消費される物」(SurvivalStatus.CurrentFilm)
//   実際に消える順(PlayerController.TakeDamage): 一時シールド(金)→ 通常の Shield(青白)→ 血の盾(赤い縁)。軽減だけのカード(ARCANE ARMOR 等)は膜を出さない
//  ・膜の上に残りの数の点(最大 3 つ。4 つ以上は 3 つ + 小さな「+」)
//  ・防いだ: 膜が 0.15 秒白く光る + 消えた点が 0.25 秒で広がって消える
//  ・展開(0 → 1 以上): 外から内へ縮む輪 / 回復(増えた): 小さな輪 / 割れた(最後の 1 枚): 破片 + 赤みの輪
//  ・ほかの人(マルチ): 届いているのは「Shield がある」「カードの短い無敵」だけ → 数・種類は推測しない。
//    Shield があれば無色の薄い膜(点なし)、無敵の間は膜とは別の白い光
//  見た目だけ(数・判定・時間は変えない)。設定の「オーラの強さ」(AuraIntensity)で膜の濃さ、「光の強さ」(GlowIntensity)で弾ける光を弱められる(0 で膜は出ない)。
public class ShieldFx : MonoBehaviour
{
    public static int Deploys, Blocks, Breaks, Recharges; // 確認用
    public static SurvivalStatus.Film ShownFilm; public static int ShownDots; public static bool ShownPlus; public static int RemoteFilms, RemoteGlows; // 確認用(今のフレームの表示)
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

    const int MaxDots = 3;
    const float FlashSeconds = 0.15f, DotVanishSeconds = 0.25f;
    static readonly Color BloodFill = new Color(0.85f, 0.25f, 0.3f), BloodRim = new Color(1f, 0.2f, 0.25f);
    // 2026-12-05 エステル確認: 外周の彩度を上げる(通常が白っぽく、血の盾/一時との差が小さかった)。膜の内側(Fill)の濃さはそのまま
    static readonly Color TempFill = new Color(1f, 0.82f, 0.35f), TempRim = new Color(1f, 0.72f, 0.12f);
    static readonly Color NormalFill = new Color(0.55f, 0.8f, 1f), NormalRim = new Color(0.4f, 0.72f, 1f);

    int lastTotal = -1, lastNormal = -1, lastTemp = -1, lastBlood = -1;
    PlayerController lastPc;
    SpriteRenderer film, rim;
    readonly SpriteRenderer[] dots = new SpriteRenderer[MaxDots];
    SpriteRenderer plusH, plusV;
    float pulse, flashUntil = -1f;

    class RemoteView { public SpriteRenderer film, rim, glow; }
    readonly Dictionary<NetPlayer, RemoteView> remotes = new Dictionary<NetPlayer, RemoteView>();
    readonly List<NetPlayer> drop = new List<NetPlayer>();
    // 2026-12-05 エステル確認: 防いだ/展開/割れた時の輪がその場に残り、走るキャラの後ろに「膜の残り」が見えた → 膜の中心からのずれを保ってキャラに付いていかせる
    static readonly List<(Transform t, Vector3 off)> follow = new List<(Transform, Vector3)>();
    static void Follow(OneShotSpriteEffect fx, Vector3 center) { if (fx != null) follow.Add((fx.transform, fx.transform.position - center)); }

    static Sprite RingArt => KitProjectile.Ring != null ? KitProjectile.Ring : KitArt.WhiteSprite();
    static Sprite OrbArt => KitProjectile.Orb != null ? KitProjectile.Orb : KitArt.WhiteSprite();

    static SpriteRenderer Make(string name, Sprite sprite, int order)
    {
        var go = new GameObject(name);
        DontDestroyOnLoad(go);
        go.hideFlags = HideFlags.HideInHierarchy;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite; sr.sortingOrder = order; sr.enabled = false;
        return sr;
    }

    void EnsureLocal()
    {
        if (film == null) film = Make("ShieldFilm", OrbArt, RenderOrder.CombatFx - 3);
        if (rim == null) rim = Make("ShieldFilmRim", RingArt, RenderOrder.CombatFx - 2);
        for (int i = 0; i < MaxDots; i++) if (dots[i] == null) dots[i] = Make("ShieldDot" + i, OneShotSpriteEffect.SoftDotSprite(), RenderOrder.CombatFx - 1);
        if (plusH == null) plusH = Make("ShieldPlusH", KitArt.WhiteSprite(), RenderOrder.CombatFx - 1);
        if (plusV == null) plusV = Make("ShieldPlusV", KitArt.WhiteSprite(), RenderOrder.CombatFx - 1);
    }

    void HideLocal()
    {
        film.enabled = rim.enabled = plusH.enabled = plusV.enabled = false;
        for (int i = 0; i < MaxDots; i++) dots[i].enabled = false;
        ShownFilm = SurvivalStatus.Film.None; ShownDots = 0; ShownPlus = false;
    }

    void LateUpdate()
    {
        EnsureLocal();
        var pc = PlayerController.Instance;
        var gm = GameManager.Instance;
        bool live = pc != null && gm != null && gm.HasStarted && !gm.IsGameOver;
        UpdateRemotes(live);
        if (!live) { HideLocal(); lastTotal = lastNormal = lastTemp = lastBlood = -1; return; }
        if (pc != lastPc) { lastPc = pc; lastTotal = lastNormal = lastTemp = lastBlood = -1; }

        var kind = SurvivalStatus.CurrentFilm(pc, out int total);
        int normal = pc.ShieldCharges, temp = pc.TempShieldCount, blood = total - normal - temp;
        Vector3 c = pc.transform.position + Vector3.up * 0.9f;
        for (int i = follow.Count - 1; i >= 0; i--) { var f = follow[i]; if (f.t == null) follow.RemoveAt(i); else f.t.position = c + f.off; }
        float glow = Mathf.Clamp01(GameSettings.GlowIntensity);
        float aura = Mathf.Clamp01(GameSettings.AuraIntensity);

        // 変化の演出(数の増減はゲームの本当の数から)
        if (lastTotal >= 0 && total != lastTotal)
        {
            if (lastTotal == 0 && total > 0) { Deploys++; Burst(c, WithA(RimOf(kind), 0.9f * glow), 2.2f, 1.1f, 0.35f); }
            else if (total > lastTotal) { Recharges++; Burst(c, WithA(RimOf(kind), 0.7f * glow), 0.8f, 1.5f, 0.25f); }
            else
            {
                // 減った: 消えた種類の色で点が広がって消える
                Color gone = lastBlood > blood ? BloodRim : lastTemp > temp ? TempRim : NormalRim;
                int idx = Mathf.Clamp(Mathf.Min(MaxDots, total + 1) - 1, 0, MaxDots - 1);
                VanishDot(DotPos(c, idx, Mathf.Min(MaxDots, total + 1)), gone, aura);
                if (total > 0) { Blocks++; flashUntil = Time.unscaledTime + FlashSeconds; Burst(c, new Color(1f, 1f, 1f, 0.95f * glow), 0.9f, 2.0f, 0.22f); }
                else { Breaks++; Shatter(c, glow, gone); }
            }
        }
        lastTotal = total; lastNormal = normal; lastTemp = temp; lastBlood = blood;

        if (kind == SurvivalStatus.Film.None || aura <= 0.01f) { HideLocal(); return; }
        pulse += Time.unscaledDeltaTime * 2.2f;
        float k = 1f + 0.04f * Mathf.Sin(pulse);
        bool flash = Time.unscaledTime < flashUntil;
        Color fill = flash ? Color.white : FillOf(kind);
        film.enabled = true;
        film.transform.position = c;
        film.transform.localScale = Vector3.one * 2.0f * k;
        film.color = WithA(fill, (flash ? 0.45f : 0.12f + 0.04f * Mathf.Min(MaxDots, total)) * aura);
        rim.enabled = true;
        rim.transform.position = c;
        rim.transform.localScale = Vector3.one * 1.85f * k; // ring.png の輪は半径 0.47(1 倍)→ 膜(orb 2 倍の見える半径 約 0.85)の縁に合わせる
        rim.color = WithA(flash ? Color.white : RimOf(kind), (kind == SurvivalStatus.Film.Blood ? 0.75f : 0.62f) * aura);

        int shown = Mathf.Min(MaxDots, total);
        for (int i = 0; i < MaxDots; i++)
        {
            var d = dots[i];
            d.enabled = i < shown;
            if (!d.enabled) continue;
            // 点の色は「その点が何か」: 先に消費される順(一時 → 通常 → 血)に左から
            Color dc = i < temp ? TempRim : i < temp + normal ? NormalRim : BloodRim;
            d.transform.position = DotPos(c, i, shown);
            d.transform.localScale = Vector3.one * 0.3f;
            d.color = WithA(Color.Lerp(dc, Color.white, 0.35f), 0.95f * Mathf.Max(0.5f, aura));
        }
        bool plus = total > MaxDots;
        plusH.enabled = plusV.enabled = plus;
        if (plus)
        {
            Vector3 p = DotPos(c, MaxDots - 1, MaxDots) + new Vector3(0.28f, 0f, 0f);
            Color pcCol = WithA(Color.white, 0.95f * Mathf.Max(0.5f, aura));
            plusH.transform.position = p; plusH.transform.localScale = new Vector3(0.16f, 0.045f, 1f); plusH.color = pcCol;
            plusV.transform.position = p; plusV.transform.localScale = new Vector3(0.045f, 0.16f, 1f); plusV.color = pcCol;
        }
        ShownFilm = kind; ShownDots = shown; ShownPlus = plus;
    }

    // 膜の上の弧に並べる(1 つなら真上、3 つなら左右に開く)
    static Vector3 DotPos(Vector3 center, int i, int n)
    {
        float span = n <= 1 ? 0f : 0.32f;
        float x = n <= 1 ? 0f : Mathf.Lerp(-span, span, i / (float)(n - 1));
        return center + new Vector3(x, 1.12f - Mathf.Abs(x) * 0.25f, 0f);
    }

    static Color FillOf(SurvivalStatus.Film f) => f == SurvivalStatus.Film.Blood ? BloodFill : f == SurvivalStatus.Film.Temp ? TempFill : NormalFill;
    static Color RimOf(SurvivalStatus.Film f) => f == SurvivalStatus.Film.Blood ? BloodRim : f == SurvivalStatus.Film.Temp ? TempRim : NormalRim;
    static Color WithA(Color c, float a) { c.a = a; return c; }

    // ほかの人の膜/無敵の光(届いている CardStateVar の bit だけ)
    void UpdateRemotes(bool live)
    {
        RemoteFilms = RemoteGlows = 0;
        drop.Clear();
        foreach (var kv in remotes) if (kv.Key == null || !live) drop.Add(kv.Key);
        foreach (var p in drop) { if (remotes.TryGetValue(p, out var v)) { if (v.film != null) Destroy(v.film.gameObject); if (v.rim != null) Destroy(v.rim.gameObject); if (v.glow != null) Destroy(v.glow.gameObject); } remotes.Remove(p); }
        if (!live || !NetRunLauncher.IsMultiplayerRun) return;
        float aura = Mathf.Clamp01(GameSettings.AuraIntensity);
        foreach (var p in NetPlayer.All)
        {
            if (p == null || !p.IsSpawned || p.IsOwner) continue;
            if (!remotes.TryGetValue(p, out var v))
            {
                v = new RemoteView { film = Make("RemoteShieldFilm", OrbArt, RenderOrder.CombatFx - 4), rim = Make("RemoteShieldRim", RingArt, RenderOrder.CombatFx - 3), glow = Make("RemoteInvincibleGlow", OneShotSpriteEffect.SoftDotSprite(), RenderOrder.CombatFx - 5) };
                remotes[p] = v;
            }
            var av = p.Avatar;
            bool shown = av != null && av.IsShown && aura > 0.01f;
            byte s = p.CardStateVar.Value;
            Vector3 c = shown ? av.transform.position + Vector3.up * 0.9f : Vector3.zero;
            v.film.enabled = v.rim.enabled = shown && (s & 2) != 0;
            if (v.film.enabled)
            {
                RemoteFilms++;
                float k = 1f + 0.04f * Mathf.Sin(pulse);
                v.film.transform.position = c;
                v.film.transform.localScale = Vector3.one * 2.0f * k;
                v.film.color = new Color(0.85f, 0.92f, 1f, 0.12f * aura); // 種類は届いていない → 無色に近い膜
                // 2026-12-05: 膜だけ(0.12)では撮影で見えなかった → 本人と同じ縁を無色で(点・色は出さない)
                v.rim.transform.position = c;
                v.rim.transform.localScale = Vector3.one * 1.85f * k;
                v.rim.color = new Color(0.92f, 0.95f, 1f, 0.38f * aura);
            }
            v.glow.enabled = shown && (s & 1) != 0;
            if (v.glow.enabled)
            {
                RemoteGlows++;
                v.glow.transform.position = c;
                v.glow.transform.localScale = Vector3.one * 2.6f;
                v.glow.color = new Color(1f, 1f, 1f, (0.45f + 0.1f * Mathf.Sin(pulse * 3f)) * aura); // 2026-12-05: 0.25 では見えなかった
            }
        }
    }

    static void VanishDot(Vector3 at, Color col, float aura)
    {
        if (aura <= 0.01f) return;
        Follow(OneShotSpriteEffect.CreateTweened(OneShotSpriteEffect.SoftDotSprite(), at, WithA(Color.Lerp(col, Color.white, 0.35f), 0.95f), DotVanishSeconds, 0.3f, 0.8f, -1f, 0f), LocalCenter());
    }

    static Vector3 LocalCenter() { var pc = PlayerController.Instance; return pc != null ? pc.transform.position + Vector3.up * 0.9f : Vector3.zero; }

    static void Burst(Vector3 at, Color col, float from, float to, float time)
    {
        if (col.a <= 0.01f) return;
        Follow(OneShotSpriteEffect.CreateTweened(RingArt, at, col, time, from, to, -1f, 0f), LocalCenter());
    }

    static void Shatter(Vector3 at, float glow, Color tint)
    {
        if (glow > 0.01f) Follow(OneShotSpriteEffect.CreateTweened(RingArt, at, new Color(1f, 0.45f, 0.4f, 0.8f * glow), 0.3f, 1.0f, 2.6f, -1f, 0f), LocalCenter());
        OneShotSpriteEffect.CreateScatterBurst(OneShotSpriteEffect.SoftDotSprite(), at, new Color(tint.r, tint.g, tint.b, 0.9f), 10, 0.35f, 0.12f, 0.3f, 4f, 1f, RenderOrder.CombatFx);
    }
}
