using System.Collections.Generic;
using UnityEngine;

// 2026-12-05 依頼K(エステルと決めた形): シールド系・復活系カードの「今の状態」をカードの欄に小さな印で出す。
//  状態はゲームの本当の状態だけ(SurvivalStatus)。表示のための独自の時間や回数は持たない。
//  ・印はカードの下中央(Lv の数字=右下 / ★=左上 / +N・COMBO の点=左下 / FINAL EVOLUTION=外の右上と上中央、と重ならない場所)
//  ・Ready   明るい印がゆっくり脈打つ(2.4 秒周期・明るさ 75〜100%)
//  ・Waiting 暗い印。回復の進み具合が数で測れる時だけ下に細い棒(条件待ちは棒を出さない)
//  ・Active  明るい印 + 白い光、残りの時間を棒で
//  ・Used    灰色の印(脈打たない)
//  ・Disabled 灰色の印 + 小さな ✕(ONE MORE CHANCE のマルチ)
//  ・PHOENIX の FINAL EVOLUTION の緊急復活は羽の左に小さな ✦(別の状態。マルチでは出さない)
//  シンプル表示(カードの欄が出ない)では HP の下に最大 3 つ(発動中/使える物を先に、残りは +N)。非表示では出さない
//  2026-12-05 エステル確認(第2回)で調整: 印を 1.3 倍・使用済みは灰色+斜線(形でも待ちと区別)・発動中/再充填の棒を太く・
//   シンプル表示は復活/致死回避を優先(Shield と血の盾は HP 欄に数があるので出さない)、使用済み・効かない物は出さない
public partial class RunBuildHud
{
    public static int SurvivalBadgesDrawn, SurvivalStripDrawn; // 確認用(直前の描画の数)
    public static readonly List<string> SurvivalDrawnLog = new List<string>(); // 確認用: "ability:state" を描いた順に

    const float SurvivalPulsePeriod = 2.4f, MarkFlashSeconds = 0.6f;
    public static int SurvivalFlashes; // 確認用(使えるようになった/発動した瞬間の光の回数)
    static readonly Dictionary<string, SurvivalStatus.State> lastMarkState = new Dictionary<string, SurvivalStatus.State>();
    static readonly Dictionary<string, float> markFlashAt = new Dictionary<string, float>();
    public static void ResetSurvivalMarks() { lastMarkState.Clear(); markFlashAt.Clear(); } // ランの始め
    static readonly Dictionary<string, string> survivalAbilityOfCard = new Dictionary<string, string>();
    static readonly Dictionary<SurvivalStatus.Mark, Texture2D> markTex = new Dictionary<SurvivalStatus.Mark, Texture2D>();
    static Texture2D crossTex, slashTex, featherTex; static bool featherTried;

    static readonly HashSet<string> SurvivalIds = new HashSet<string>
    { "shield", "phoenix", "one_more_chance", "last_chance", "second_wind", "second_rise", "last_bastion", "revenge_armor", "blood_armor", "overflow_ward", "arcane_armor" };

    // このカードが持つ生存系の能力(最初の 1 つ)。合成カードは中の能力も見る
    static string SurvivalAbilityOf(string cardId)
    {
        if (string.IsNullOrEmpty(cardId)) return "";
        if (survivalAbilityOfCard.TryGetValue(cardId, out var a)) return a;
        a = "";
        foreach (var ab in GameManager.AbilitiesOf(cardId)) if (SurvivalIds.Contains(ab.id)) { a = ab.id; break; }
        survivalAbilityOfCard[cardId] = a;
        return a;
    }

    static Color AbilityColor(string ab)
    {
        switch (ab)
        {
            case "shield": return new Color(0.6f, 0.85f, 1f);
            case "phoenix": return new Color(1f, 0.62f, 0.3f); // 赤金(羽の絵が白っぽく、カードの炎の絵の上で埋もれた: 依頼K solo3/4)
            case "one_more_chance": return new Color(1f, 0.85f, 0.45f);
            case "last_chance": return new Color(0.9f, 0.93f, 1f);
            case "second_wind": return new Color(0.5f, 1f, 0.9f);
            case "second_rise": return new Color(0.75f, 1f, 0.45f);
            case "last_bastion": return new Color(1f, 0.82f, 0.35f);
            case "revenge_armor": return new Color(1f, 0.5f, 0.3f);
            case "blood_armor": return new Color(1f, 0.3f, 0.35f);
            case "overflow_ward": return new Color(1f, 0.6f, 0.8f);
            case "arcane_armor": return new Color(0.75f, 0.6f, 1f);
        }
        return Color.white;
    }

    // カードの欄の印(同じ能力が複数の欄にある時は最初の 1 枚だけ)
    void DrawSurvivalBadge(Slot slot, Rect body)
    {
        string ab = SurvivalAbilityOf(slot.cardId);
        if (ab == "") return;
        for (int i = 0; i < slots.Count; i++) { if (slots[i] == slot) break; if (SurvivalAbilityOf(slots[i].cardId) == ab) return; }
        if (!SurvivalStatus.Get(ab, out var info) || info.state == SurvivalStatus.State.None) return;
        float s = Mathf.Max(14f, body.width * 0.47f); // 2026-12-05: 0.36 → 0.47(エステル: カードの絵に埋もれる。1.3 倍)
        var r = new Rect(body.center.x - s * 0.5f, body.yMax - s - body.height * 0.04f, s, s);
        DrawMark(ab, info, r, true, body);
        if (Event.current.type == EventType.Repaint) SurvivalBadgesDrawn++;
    }

    // シンプル表示: HP の下に並べる
    bool SurvivalStripAllowed(GameManager gm)
        => gm != null && gm.HasStarted && !gm.IsGameOver && !gm.IsOverlayOpen && slots.Count > 0 && !ChoiceOpen(gm)
           && !HudPrefs.Legacy && !HudPrefs.HiddenMode && gm.HpShownNow && HudPrefs.Show(HudPrefs.Item.Hp);

    readonly List<KeyValuePair<string, SurvivalStatus.Info>> stripItems = new List<KeyValuePair<string, SurvivalStatus.Info>>();
    void DrawSurvivalStrip(GameManager gm)
    {
        stripItems.Clear();
        foreach (var sl in slots)
        {
            string ab = SurvivalAbilityOf(sl.cardId);
            if (ab == "") continue;
            bool dup = false; foreach (var it in stripItems) if (it.Key == ab) { dup = true; break; }
            if (dup) continue;
            if (ab == "shield" || ab == "blood_armor") continue; // HP 欄の「Shield N」としずくに数がある
            if (SurvivalStatus.Get(ab, out var info) && info.state != SurvivalStatus.State.None
                && info.state != SurvivalStatus.State.Used && info.state != SurvivalStatus.State.Disabled) stripItems.Add(new KeyValuePair<string, SurvivalStatus.Info>(ab, info));
        }
        if (stripItems.Count == 0) return;
        // 発動中 → 使える → 待ち → 使用済み/効かない
        stripItems.Sort((a, b) => Rank(a.Value.state).CompareTo(Rank(b.Value.state)));
        float k = GameManager.HudK;
        float s = 30f * k, gap = 6f * k;
        Rect hp = gm.HpRectPx;
        int n = Mathf.Min(3, stripItems.Count);
        float x = hp.xMax - s;
        float y = hp.yMax + 6f * k;
        int extra = stripItems.Count - n;
        if (extra > 0)
        {
            EnsureStyles();
            numStyle.fontSize = Mathf.Max(10, Mathf.RoundToInt(s * 0.45f));
            var c = new GUIContent("+" + extra);
            var sz = numStyle.CalcSize(c);
            var tr = new Rect(x + s - sz.x, y + (s - sz.y) * 0.5f, sz.x, sz.y);
            Round(new Rect(tr.x - 3f, y + s * 0.15f, sz.x + 6f, s * 0.7f), new Color(0f, 0f, 0f, 0.55f));
            numStyle.normal.textColor = Color.white;
            LocGUI.Label(tr, c, numStyle);
            x -= sz.x + 6f + gap;
        }
        for (int i = 0; i < n; i++)
        {
            var r = new Rect(x, y, s, s);
            if (stripItems[i].Value.state == SurvivalStatus.State.Active) Round(Scale(r, 1.24f), new Color(1f, 0.82f, 0.3f, 0.9f)); // 発動中は金の縁
            Round(Scale(r, 1.12f), new Color(0.04f, 0.06f, 0.14f, 0.6f));
            DrawMark(stripItems[i].Key, stripItems[i].Value, r, false, r);
            x -= s + gap;
        }
        if (Event.current.type == EventType.Repaint) SurvivalStripDrawn = n;
    }

    static int Rank(SurvivalStatus.State s) => s == SurvivalStatus.State.Active ? 0 : s == SurvivalStatus.State.Ready ? 1 : s == SurvivalStatus.State.Waiting ? 2 : 3;

    void DrawMark(string ab, SurvivalStatus.Info info, Rect r, bool onCard, Rect body)
    {
        if (Event.current.type != EventType.Repaint) return;
        var tex = MarkTexture(info.mark);
        if (tex == null) return;
        float t = Time.unscaledTime;
        Color baseCol = AbilityColor(ab);
        Color col; float a = 1f;
        switch (info.state)
        {
            case SurvivalStatus.State.Ready:
                col = baseCol * (0.75f + 0.25f * (0.5f + 0.5f * Mathf.Sin(t * Mathf.PI * 2f / SurvivalPulsePeriod))); break;
            case SurvivalStatus.State.Active:
                col = Color.Lerp(baseCol, Color.white, 0.25f); break;
            case SurvivalStatus.State.Waiting:
                col = baseCol * 0.42f; a = 0.85f; break;
            default: // Used / Disabled
                col = new Color(0.5f, 0.5f, 0.52f); a = 0.75f; break;
        }
        // 使えるようになった/発動した瞬間に一度だけ光らせる(状態の変わり目はゲームの状態から。最初に見えた時は光らせない)
        if (!lastMarkState.TryGetValue(ab, out var prev)) lastMarkState[ab] = info.state;
        else if (prev != info.state)
        {
            lastMarkState[ab] = info.state;
            if (info.state == SurvivalStatus.State.Ready || info.state == SurvivalStatus.State.Active) { markFlashAt[ab] = t; SurvivalFlashes++; }
        }
        Color keep = GUI.color;
        if (markFlashAt.TryGetValue(ab, out float fa) && t - fa < MarkFlashSeconds)
        {
            float p = (t - fa) / MarkFlashSeconds;
            GUI.color = new Color(1f, 1f, 1f, 0.8f * (1f - p) * keep.a);
            GUI.DrawTexture(Scale(r, 1.2f + 0.9f * p), OneShotSpriteEffect.SoftDotSprite().texture, ScaleMode.StretchToFill);
            GUI.color = keep;
        }
        // カードの欄そのもの: 待ち = 少し暗く / 使用済み・効かない = 暗く / 発動中 = 金の縁(依頼K: 欄の明るさで状態が分かるように)
        if (onCard)
        {
            float dim = info.state == SurvivalStatus.State.Waiting ? 0.30f : (info.state == SurvivalStatus.State.Used || info.state == SurvivalStatus.State.Disabled) ? 0.55f : 0f;
            if (dim > 0f) { GUI.color = new Color(0f, 0f, 0f, dim * keep.a); GUI.DrawTexture(body, Texture2D.whiteTexture); GUI.color = keep; }
            if (info.state == SurvivalStatus.State.Active)
            {
                float b = Mathf.Max(2f, body.width * 0.05f);
                GUI.color = new Color(1f, 0.85f, 0.35f, 0.9f * keep.a);
                GUI.DrawTexture(new Rect(body.x, body.y, body.width, b), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(body.x, body.yMax - b, body.width, b), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(body.x, body.y, b, body.height), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(body.xMax - b, body.y, b, body.height), Texture2D.whiteTexture);
                GUI.color = keep;
            }
        }
        // 下地(暗い丸)でカードの絵の上でも読めるように
        // (PHOENIX の羽根のように絵と同じ色の印でも埋もれないよう、濃い丸 + 細い明るい縁)
        if (onCard) { Round(Scale(r, 1.24f), new Color(1f, 1f, 1f, 0.38f * keep.a)); Round(Scale(r, 1.12f), new Color(0.02f, 0.02f, 0.05f, 0.82f * keep.a)); }
        if (info.state == SurvivalStatus.State.Active)
        {
            float g = 0.5f + 0.5f * Mathf.Sin(t * 6f);
            GUI.color = new Color(1f, 1f, 1f, (0.25f + 0.2f * g) * keep.a);
            GUI.DrawTexture(Scale(r, 1.35f), OneShotSpriteEffect.SoftDotSprite().texture, ScaleMode.StretchToFill);
        }
        GUI.color = new Color(col.r, col.g, col.b, a * keep.a);
        GUI.DrawTexture(r, tex, ScaleMode.ScaleToFit);
        if (info.state == SurvivalStatus.State.Disabled)
        {
            var xr = new Rect(r.xMax - r.width * 0.45f, r.yMax - r.height * 0.45f, r.width * 0.5f, r.height * 0.5f);
            GUI.color = new Color(1f, 0.45f, 0.4f, 0.95f * keep.a);
            GUI.DrawTexture(xr, CrossTexture(), ScaleMode.ScaleToFit);
        }
        else if (info.state == SurvivalStatus.State.Used)
        {
            // 使用済み: 灰色の印に斜線(待ち=暗いカラーと色だけでなく形でも分かるように)
            GUI.color = new Color(0.92f, 0.92f, 0.95f, 0.9f * keep.a);
            GUI.DrawTexture(Scale(r, 1.08f), SlashTexture(), ScaleMode.ScaleToFit);
        }
        // 進み具合の棒(数で測れる時だけ)。発動中は残り、待ちは溜まり
        if (info.progress >= 0f && (info.state == SurvivalStatus.State.Waiting || info.state == SurvivalStatus.State.Active))
        {
            float fill = info.state == SurvivalStatus.State.Active ? 1f - info.progress : info.progress;
            float th = Mathf.Max(4f, r.height * 0.2f); // 2026-12-05: 0.12 では読めなかった(エステル)
            var bar = new Rect(r.x, r.yMax + th * 0.4f, r.width, th);
            // カードの欄では、発動中の金枠(下辺)と Lv の数字(右下)に重ならないよう、下辺から枠の太さ+少し上・右は 0.66 まで
            if (onCard) { float fb = Mathf.Max(2f, body.width * 0.05f); bar = new Rect(body.x + body.width * 0.1f, body.yMax - fb - th - 2f, body.width * 0.56f, th); }
            // 空でも棒の場所が分かるよう、明るい縁の付いた暗い溝
            GUI.color = new Color(0.85f, 0.92f, 1f, 0.55f * keep.a);
            GUI.DrawTexture(new Rect(bar.x - 1f, bar.y - 1f, bar.width + 2f, bar.height + 2f), Texture2D.whiteTexture);
            GUI.color = new Color(0.05f, 0.07f, 0.12f, 0.95f * keep.a);
            GUI.DrawTexture(bar, Texture2D.whiteTexture);
            GUI.color = new Color(baseCol.r, baseCol.g, baseCol.b, 0.95f * keep.a);
            if (ab == "phoenix") GUI.color = new Color(1f, 0.7f, 0.3f, 0.95f * keep.a);
            if (ab == "shield") GUI.color = new Color(0.72f, 0.92f, 1f, keep.a); // 再充填は青白く明るく
            if (info.state == SurvivalStatus.State.Active) GUI.color = new Color(1f, 0.82f, 0.25f, keep.a); // 発動中の残り時間は金
            GUI.DrawTexture(new Rect(bar.x, bar.y, bar.width * Mathf.Clamp01(fill), bar.height), Texture2D.whiteTexture);
        }
        GUI.color = keep;
        // 残りの数(2 以上の時だけ。1 つは印だけで分かる)
        if (info.count >= 2)
        {
            EnsureStyles();
            numStyle.fontSize = Mathf.Max(9, Mathf.RoundToInt(r.height * 0.42f));
            var c = new GUIContent(info.count > 9 ? "9+" : info.count.ToString());
            var sz = numStyle.CalcSize(c);
            var nr = new Rect(r.xMax - sz.x * 0.55f, r.y - sz.y * 0.3f, sz.x, sz.y);
            numStyle.normal.textColor = new Color(0f, 0f, 0f, 0.9f);
            LocGUI.Label(new Rect(nr.x + 1f, nr.y + 1f, nr.width, nr.height), c, numStyle);
            numStyle.normal.textColor = Color.white;
            LocGUI.Label(nr, c, numStyle);
        }
        if (info.feToken)
        {
            // 2026-12-05: 文字の ✦ はフォントに無く出ていなかった(solo6)→ 絵で描く(4 つの角の星、暗い縁 + 金)
            float fs = r.width * 0.55f;
            var fr = new Rect(r.x - fs * 0.35f, r.y - fs * 0.35f, fs, fs);
            GUI.color = new Color(0f, 0f, 0f, 0.85f * keep.a);
            GUI.DrawTexture(Scale(fr, 1.3f), StarTexture(), ScaleMode.ScaleToFit);
            GUI.color = new Color(1f, 0.85f, 0.3f, keep.a);
            GUI.DrawTexture(fr, StarTexture(), ScaleMode.ScaleToFit);
            GUI.color = keep;
        }
        if (SurvivalDrawnLog.Count < 64) SurvivalDrawnLog.Add(ab + ":" + info.state + (info.progress >= 0f ? $"@{info.progress:0.00}" : "") + (info.count > 0 ? "x" + info.count : "") + (info.feToken ? "+FE" : "") + (onCard ? "" : "(strip)"));
    }

    // ===================== 印の絵(手続き的に 64×64。白で描いて色は GUI.color で付ける) ===================== //
    static Texture2D MarkTexture(SurvivalStatus.Mark m)
    {
        if (m == SurvivalStatus.Mark.Feather)
        {
            if (!featherTried) { featherTried = true; featherTex = Resources.Load<Texture2D>("Effects/flamefeather"); }
            if (featherTex != null) return featherTex;
        }
        if (markTex.TryGetValue(m, out var t) && t != null) return t;
        t = Paint(ShapeOf(m));
        markTex[m] = t;
        return t;
    }

    static Texture2D CrossTexture()
    {
        if (crossTex == null) crossTex = Paint((x, y) => Seg(x, y, 0.2f, 0.2f, 0.8f, 0.8f) < 0.09f || Seg(x, y, 0.8f, 0.2f, 0.2f, 0.8f) < 0.09f ? 1f : 0f);
        return crossTex;
    }

    static Texture2D starTex;
    static Texture2D StarTexture()
    {
        if (starTex == null) starTex = Paint((x, y) => { float u = Mathf.Abs(x - 0.5f), v = Mathf.Abs(y - 0.5f); return Mathf.Sqrt(u) + Mathf.Sqrt(v) <= 0.62f ? 1f : 0f; });
        return starTex;
    }

    static Texture2D SlashTexture()
    {
        if (slashTex == null) slashTex = Paint((x, y) => Seg(x, y, 0.82f, 0.18f, 0.18f, 0.82f) < 0.07f ? 1f : 0f);
        return slashTex;
    }

    // (x, y) は 0..1、y は上から下
    static System.Func<float, float, float> ShapeOf(SurvivalStatus.Mark m)
    {
        switch (m)
        {
            case SurvivalStatus.Mark.Shield: return (x, y) => InShield(x, y) ? (InShield(0.5f + (x - 0.5f) * 1.3f, 0.5f + (y - 0.52f) * 1.3f) ? (Mathf.Abs(x - 0.5f) < 0.045f || Mathf.Abs(y - 0.42f) < 0.045f ? 1f : 0.55f) : 1f) : 0f;
            case SurvivalStatus.Mark.Feather: // 絵が無い時の代わり(葉の形 + 軸)
                return (x, y) => { float u = x - 0.5f, v = y - 0.5f; float ax = (u + v) * 0.707f, ay = (v - u) * 0.707f; return (ax * ax / 0.16f + ay * ay / 0.025f) < 1f ? 1f : 0f; };
            case SurvivalStatus.Mark.Hourglass:
                return (x, y) =>
                {
                    if (y >= 0.08f && y <= 0.16f && x >= 0.2f && x <= 0.8f) return 1f;
                    if (y >= 0.84f && y <= 0.92f && x >= 0.2f && x <= 0.8f) return 1f;
                    if (y < 0.16f || y > 0.84f) return 0f;
                    float hw = 0.04f + 0.25f * Mathf.Abs(y - 0.5f) / 0.34f, d = Mathf.Abs(x - 0.5f);
                    if (d <= hw && d >= hw - 0.07f) return 1f;
                    if (d < hw && y > 0.6f) return 0.8f; // 下に溜まった砂
                    if (d < hw * 0.5f && y < 0.5f && y > 0.36f) return 0.8f; // 上の残りの砂
                    return 0f;
                };
            case SurvivalStatus.Mark.CrackedShield:
                return (x, y) =>
                {
                    if (!InShield(x, y)) return 0f;
                    float d = Mathf.Min(Mathf.Min(Seg(x, y, 0.5f, 0.08f, 0.42f, 0.35f), Seg(x, y, 0.42f, 0.35f, 0.58f, 0.5f)), Mathf.Min(Seg(x, y, 0.58f, 0.5f, 0.45f, 0.7f), Seg(x, y, 0.45f, 0.7f, 0.52f, 0.95f)));
                    return d < 0.04f ? 0f : 1f;
                };
            case SurvivalStatus.Mark.Swirl:
                return (x, y) =>
                {
                    float u = x - 0.5f, v = y - 0.5f, r = Mathf.Sqrt(u * u + v * v);
                    if (r > 0.45f) return 0f;
                    float th = Mathf.Atan2(v, u); if (th < 0f) th += Mathf.PI * 2f;
                    for (int n = 0; n < 4; n++) { float rs = 0.05f + 0.1f * (th / (Mathf.PI * 2f) + n); if (rs > 0.44f) break; if (Mathf.Abs(r - rs) < 0.035f) return 1f; }
                    return 0f;
                };
            case SurvivalStatus.Mark.RiseArrow:
                return (x, y) =>
                {
                    if (x >= 0.41f && x <= 0.59f && y >= 0.45f && y <= 0.92f) return 1f;
                    if (y >= 0.08f && y <= 0.5f && Mathf.Abs(x - 0.5f) <= (y - 0.08f) * 0.85f) return 1f;
                    return 0f;
                };
            case SurvivalStatus.Mark.Bastion:
                return (x, y) =>
                {
                    bool body = x >= 0.22f && x <= 0.78f && y >= 0.3f && y <= 0.92f;
                    bool cren = y >= 0.12f && y < 0.3f && ((x >= 0.22f && x <= 0.35f) || (x >= 0.435f && x <= 0.565f) || (x >= 0.65f && x <= 0.78f));
                    if (!body && !cren) return 0f;
                    float dx = x - 0.5f, dy = y - 0.7f;
                    bool door = Mathf.Abs(dx) <= 0.08f && (y >= 0.7f || dx * dx + dy * dy <= 0.0064f) && y <= 0.92f;
                    return door ? 0f : 1f;
                };
            case SurvivalStatus.Mark.Revenge:
                return (x, y) =>
                {
                    if (InShield(0.5f + (x - 0.5f) * 1.2f, y)) return 1f;
                    float ax = Mathf.Abs(x - 0.5f); // 左右の棘
                    if (ax >= 0.3f && ax <= 0.48f && Mathf.Abs(y - 0.32f) <= (0.48f - ax) * 0.7f) return 1f;
                    return 0f;
                };
            case SurvivalStatus.Mark.Blood:
                return (x, y) =>
                {
                    float u = x - 0.5f, v = y - 0.62f;
                    if (u * u + v * v <= 0.26f * 0.26f) return 1f;
                    if (y >= 0.08f && y <= 0.62f && Mathf.Abs(u) <= 0.26f * (y - 0.08f) / 0.54f) return 1f;
                    return 0f;
                };
            case SurvivalStatus.Mark.Overflow:
                return (x, y) =>
                {
                    float u = (x - 0.5f) / 0.38f, v = -(y - 0.55f) / 0.38f; // ハート
                    float q = u * u + v * v - 1f;
                    return q * q * q - u * u * v * v * v <= 0f ? 1f : 0f;
                };
            case SurvivalStatus.Mark.Arcane:
                return (x, y) =>
                {
                    float u = Mathf.Abs(x - 0.5f), v = Mathf.Abs(y - 0.5f);
                    float hex = Mathf.Max(u * 0.866f + v * 0.5f, v);
                    if (hex <= 0.42f && hex >= 0.34f) return 1f;
                    if (u + v <= 0.15f) return 1f; // 中の菱形
                    return 0f;
                };
        }
        return (x, y) => 0f;
    }

    static bool InShield(float x, float y)
    {
        if (y < 0.08f || y > 0.94f) return false;
        float hw = y < 0.5f ? 0.4f - 0.12f * Mathf.Pow(Mathf.Max(0f, 0.2f - y) / 0.12f, 2f) : 0.4f * (1f - Mathf.Pow((y - 0.5f) / 0.44f, 1.7f)); // 下は膨らんだ曲線で先へ(宝石の五角形に見えないように)
        return Mathf.Abs(x - 0.5f) <= hw;
    }

    static float Seg(float px, float py, float ax, float ay, float bx, float by)
    {
        float vx = bx - ax, vy = by - ay, wx = px - ax, wy = py - ay;
        float t = Mathf.Clamp01((wx * vx + wy * vy) / Mathf.Max(1e-6f, vx * vx + vy * vy));
        float dx = wx - vx * t, dy = wy - vy * t;
        return Mathf.Sqrt(dx * dx + dy * dy);
    }

    // 4×4 の副標本で縁をなめらかに
    static Texture2D Paint(System.Func<float, float, float> f)
    {
        const int n = 64, ss = 4;
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
        var px = new Color32[n * n];
        for (int j = 0; j < n; j++)
            for (int i = 0; i < n; i++)
            {
                float acc = 0f;
                for (int sy = 0; sy < ss; sy++)
                    for (int sx = 0; sx < ss; sx++)
                        acc += f((i + (sx + 0.5f) / ss) / n, (j + (sy + 0.5f) / ss) / n);
                float a = Mathf.Clamp01(acc / (ss * ss));
                px[(n - 1 - j) * n + i] = new Color(1f, 1f, 1f, a); // テクスチャは下から上
            }
        tex.SetPixels32(px);
        tex.Apply();
        return tex;
    }
}
