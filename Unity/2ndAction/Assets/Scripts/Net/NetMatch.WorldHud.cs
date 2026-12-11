using System.Collections.Generic;
using UnityEngine;

// 2026-12-05 世界共有カード: WORLD EFFECT の表示(マスター決定 D)。
//  ・ラン中: 参加者の欄の一番下に 1 行(合計 Lv と、実際に効いている倍率。上限に届いた項目は MAX)
//  ・その行をタップ(または一時停止のメニューを開く)と詳細: 項目ごとの合計 Lv(換算)→ 効果、世界の報酬、各プレイヤーの世界カード
//  ・表示の設定: HudPrefs.Item.World(標準=出す / シンプル・非表示=出さない / カスタム=選べる)。縦画面も参加者の欄に付いて動く
//  値は WorldEffects.Current(HOST = 自分の合算 / JOIN = HOST から届いた値)。表示のための独自の計算はしない
public partial class NetMatch
{
    public static Rect LastWorldLineRect { get; private set; }   // 確認用 + タップ攻撃にしない範囲
    public static Rect LastWorldDetailRect { get; private set; }
    public static bool WorldDetailOpen { get; private set; }
    public static int WorldLinesDrawn; // 確認用
    bool worldTapArmed; Vector2 worldTapDownAt;

    static readonly string[] WTag = { "HP", "SPN", "ACT", "ELT", "BOSS" };

    static bool WorldVisible => HudPrefs.Show(HudPrefs.Item.World) && !HudPrefs.HiddenMode;
    static bool AnyWorld
    {
        get { var r = WorldEffects.Current; for (int i = 0; i < WorldCards.CardCount; i++) if (r.CardLv[i] > 0) return true; return false; }
    }
    static int WorldSumLv { get { var r = WorldEffects.Current; int n = 0; for (int i = 0; i < WorldCards.CardCount; i++) n += r.CardLv[i]; return n; } }
    static bool AtCap(int s) => WorldEffects.Current.Eff[s] >= WorldCards.Cap[s] - 1e-4f;

    // 1 行の文(英字の短い印 + 数。言語に関係なく同じ)
    public static string WorldLineText()
    {
        var r = WorldEffects.Current;
        var sb = new System.Text.StringBuilder();
        sb.Append("WORLD Lv").Append(WorldSumLv);
        for (int s = 0; s < 5; s++)
        {
            if (r.Eff[s] <= 0f) continue;
            sb.Append(' ').Append(WTag[s]).Append(s == (int)WStat.Elite ? $"{r.Eff[s] * 100f:0}%" : $"×{1f + r.Eff[s]:0.0}");
            if (AtCap(s)) sb.Append("MAX");
        }
        if (r.ExpGain > 0f) sb.Append(WorldEffects.GateOpen ? $" EXP+{r.ExpGain * 100f:0}%" : " EXP--");
        return sb.ToString();
    }

    float WorldLineHeight(float k) => WorldVisible && AnyWorld ? 18f * k : 0f;

    // 2026-12-11 各画面の初回ガイド: 行が今出ているか / 画面の GUI 座標の行(ScreenGuide の WORLD EFFECT の吹き出し)
    static int worldLineFrame = -100;
    public static Rect GuideWorldLineRect { get; private set; }
    public static bool WorldLineVisible => Time.frameCount - worldLineFrame <= 3 && GuideWorldLineRect.width > 0f;

    void DrawWorldLine(Rect row, float k)
    {
        LastWorldLineRect = row; WorldLinesDrawn++;
        if (Event.current != null && Event.current.type == EventType.Repaint) { worldLineFrame = Time.frameCount; GuideWorldLineRect = ScreenGuide.ToScreen(row); }
        string text = WorldLineText();
        var st = HudStyle.LabelStyle(Mathf.RoundToInt(11f * k));
        st.fontStyle = FontStyle.Bold;
        HudStyle.Fit(st, text, row.width - 4f * k, Mathf.RoundToInt(7f * k));
        GUI.color = new Color(1f, 1f, 1f, 0.14f);
        GUI.DrawTexture(new Rect(row.x, row.y, row.width, 1f), Texture2D.whiteTexture);
        GUI.color = Color.white;
        HudStyle.Text(new Rect(row.x + 2f * k, row.y, row.width - 4f * k, row.height), text, st, WorldDetailOpen ? UiTheme.Mile : new Color(1f, 0.78f, 0.62f));
        // タップで詳細(指が動いたフリックでは切り替えない。タップ攻撃にもしない = GameManager.PointerOnRunHudButton)
        var ev = Event.current;
        Rect hit = new Rect(row.x - 6f, row.y - 6f, row.width + 12f, row.height + 12f);
        if (ev.type == EventType.MouseDown && hit.Contains(ev.mousePosition)) { worldTapArmed = true; worldTapDownAt = ev.mousePosition; }
        else if (ev.type == EventType.MouseUp && worldTapArmed)
        {
            worldTapArmed = false;
            if (hit.Contains(ev.mousePosition) && (ev.mousePosition - worldTapDownAt).magnitude < 24f * GameManager.HudKBase) WorldDetailOpen = !WorldDetailOpen;
        }
    }

    public static void DebugSetWorldDetail(bool on) { WorldDetailOpen = on; }

    static string RightText(string right, bool rtl) => rtl ? right.Replace("→", "←") : right;
    // 幅に入る字の大きさ(共有の GUIStyle をその場で取って測るだけ)
    static int FitSize(bool head, int size, string text, float width, int min, bool bold = false)
    {
        var st = head ? HudStyle.ValueStyle(size, TextAnchor.MiddleLeft) : HudStyle.LabelStyle(size);
        if (bold) st.fontStyle = FontStyle.Bold;
        HudStyle.Fit(st, text, width, min);
        return st.fontSize;
    }

    // 詳細の板。開いている時(タップ)/一時停止のメニューの間(置ける場所がある時)
    void DrawWorldDetail(float k, bool pauseOpen)
    {
        LastWorldDetailRect = Rect.zero;
        if (!WorldVisible || !(WorldDetailOpen || pauseOpen)) return;
        var r = WorldEffects.Current;
        var lines = new List<(string text, Color c, bool head, string right)>();
        lines.Add(("WORLD EFFECT" + (AnyWorld ? $"   Lv{WorldSumLv}" : ""), UiTheme.Mile, true, null));
        lines.Add((LocWorld.W(LocWorld.Explain, "Every player's world-card Lv adds up to power up the enemies."), HudStyle.Label, false, null));
        lines.Add((LocWorld.W(LocWorld.Explain2, "Rewards go to whoever defeats them (shared in CO-OP)."), HudStyle.Label, false, null));
        if (!AnyWorld) lines.Add((LocWorld.W(LocWorld.NoWorld, "No one holds a world card"), HudStyle.Label, false, null));
        else
        {
            string[] names = { LocWorld.W(LocWorld.StatHp, "Enemy HP"), LocWorld.W(LocWorld.StatSpawn, "Spawn rate"), LocWorld.W(LocWorld.StatAction, "Enemy speed"),
                               LocWorld.W(LocWorld.StatElite, "Elite rate"), LocWorld.W(LocWorld.StatBossHp, "Boss HP") };
            string colSum = LocWorld.W(LocWorld.ColSum, "Sum"), colEff = LocWorld.W(LocWorld.ColEff, "Effective");
            for (int s = 0; s < 5; s++)
            {
                if (r.Raw[s] <= 0f) continue;
                // 合算(曲線・上限の前の足しただけの量)→ 効果(実際に効く倍率)。上限に届いたら MAX
                string eff = s == (int)WStat.Elite ? $"{r.Eff[s] * 100f:0}%" : $"×{1f + r.Eff[s]:0.00}";
                lines.Add(($"{Loc.AutoPlain(names[s])}   {Loc.AutoPlain(colSum)} +{r.Raw[s] * 100f:0}%", HudStyle.Label, false, $"→  {Loc.AutoPlain(colEff)} {eff}{(AtCap(s) ? " MAX" : "")}"));
            }
            // 第2段階(BOSS RUSH / DANGER BOUNTY / SKY SIEGE / CROSSROADS): Lv で合算 → 実効 Lv(項目名はカード名。新しい文は無し)
            if (WorldCards.Stage2Enabled)
                for (int s = (int)WStat.BossRush; s <= (int)WStat.Cross; s++)
                {
                    if (r.Raw[s] <= 0f) continue;
                    var d = WorldCards.Def(WorldCards.Stage1Count + s - (int)WStat.BossRush);
                    string nm = d != null ? Loc.AutoPlain(d.cardName) : WorldCards.Ids[WorldCards.Stage1Count + s - (int)WStat.BossRush];
                    lines.Add(($"{nm}   {Loc.AutoPlain(colSum)} Lv{r.Raw[s]:0}", HudStyle.Label, false, $"→  {Loc.AutoPlain(colEff)} Lv{r.Eff[s]:0.#}{(AtCap(s) ? " MAX" : "")}"));
                }
            if (r.KillMile > 0f) lines.Add((LocWorld.WF(LocWorld.RewKillMile, "Enemy kill MILE +{0}%", $"{r.KillMile * 100f:0}"), UiTheme.Mile, false, null));
            if (r.KillExp > 0f) lines.Add((LocWorld.WF(LocWorld.RewKillExp, "Enemy kill EXP +{0}%", $"{r.KillExp * 100f:0}"), UiTheme.Mile, false, null));
            if (r.BossMile > 0f) lines.Add((LocWorld.WF(LocWorld.RewBossMile, "Boss kill MILE +{0}%", $"{r.BossMile * 100f:0}"), UiTheme.Mile, false, null));
            if (r.ExpGain > 0f) lines.Add((LocWorld.WF(LocWorld.RewExpGain, "EXP gain +{0}% (only while spawning)", $"{r.ExpGain * 100f:0}") + (WorldEffects.GateOpen ? "" : "  " + Loc.AutoPlain(LocWorld.W(LocWorld.ExpPaused, "paused"))), WorldEffects.GateOpen ? UiTheme.Mile : HudStyle.Label, false, null));
            lines.Add((LocWorld.W(LocWorld.Players, "Each player's world cards"), HudStyle.Label, true, null));
            for (int pn = 1; pn <= 8; pn++)
            {
                NetPlayer np = null;
                foreach (var p in NetPlayer.All) if (p != null && p.IsSpawned && p.PlayerNumber == pn) { np = p; break; }
                var rec = Get(pn);
                if (np == null && rec == null) continue;
                ulong v = np != null ? np.WorldCardsVar.Value : 0ul;
                var sb = new System.Text.StringBuilder();
                for (int i = 0; i < WorldCards.CardCount; i++)
                {
                    int lv = (int)((v >> (i * 4)) & 0xF);
                    if (lv <= 0) continue;
                    var d = WorldCards.Def(i);
                    if (sb.Length > 0) sb.Append(" · ");
                    sb.Append(d != null ? Loc.AutoPlain(d.cardName) : WorldCards.Ids[i]).Append(' ').Append(lv);
                }
                bool removed = rec != null && (rec.State == PState.Out || rec.State == PState.Eliminated || rec.State == PState.Escaped);
                if (sb.Length == 0 && !removed) continue;
                string tail = removed ? "  (" + Loc.AutoPlain(LocWorld.W(LocWorld.Removed, "excluded")) + ")" : "";
                lines.Add(($"P{pn}  {(sb.Length > 0 ? sb.ToString() : "-")}{tail}", removed ? HudStyle.Label : Color.white, false, null));
            }
        }
        if (WorldDetailOpen && !pauseOpen) lines.Add((LocWorld.W(LocWorld.TapHint, "Tap to close"), HudStyle.Label, false, null));

        // 置き場所: 参加者の欄の下(縦画面も同じ)。一時停止の間は真ん中のメニューと重ならない所だけ
        Rect safe = StableSafeArea.Rect;
        float pad = 6f * k, lineH = 17f * k;
        float h = pad * 2f + lines.Count * lineH;
        Rect party = LastPartyHudRect;
        float x = party.width > 0f ? party.x : safe.x + HudStyle.Margin * k;
        float y = party.height > 0f ? party.yMax + 6f * k : safe.y + 60f * k;
        float w = Mathf.Min(Mathf.Max(party.width * 1.3f, 300f * k), safe.width - 2f * HudStyle.Margin * k);
        if (Screen.height > Screen.width) w = Mathf.Max(w, safe.xMax - HudStyle.Margin * k - x); // 縦画面: 横は空いているので幅いっぱい(長い言語で字が小さくなりすぎない)
        if (pauseOpen)
        {
            float menuHalf = 145f * GameManager.HudKBase + 12f * k; // 一時停止のメニュー(幅 290、真ん中)
            if (Screen.width > Screen.height) { w = Mathf.Min(w, Screen.width * 0.5f - menuHalf - x); if (w < 200f * k) return; }
            else { y = Mathf.Max(y, Screen.height * 0.5f + 190f * GameManager.HudKBase); }
        }
        float bottom = safe.y + safe.height - 8f * k;
        if (y + h > bottom) y = Mathf.Max(safe.y + 4f * k, bottom - h);
        Rect panel = new Rect(x, y, w, h);
        LastWorldDetailRect = panel;
        HudStyle.Panel(panel, 0.82f);
        float ly = panel.y + pad;
        // 字の大きさ: 見出しと本文それぞれ、一番長い行に合わせて全部の行を同じ大きさにする(行ごとに大きさが変わると読みにくい)。折り返さない
        // HudStyle.LabelStyle / ValueStyle は 1 つの GUIStyle を使い回す(呼ぶたびに大きさ・寄せ・太さを設定し直す)→ 大きさは数で持ち、描く直前に取り直す
        bool rtl = Loc.IsRtl;
        float iw = w - pad * 2f, lw = iw * 0.56f, rw = iw - lw;
        int headFs = Mathf.RoundToInt(12f * k), bodyFs = Mathf.RoundToInt(11f * k), minFs = Mathf.RoundToInt(7f * k);
        foreach (var (text, c, head, right) in lines)
        {
            int f = FitSize(head, head ? headFs : bodyFs, text, right == null ? iw : lw, minFs);
            if (right != null) f = Mathf.Min(f, FitSize(false, bodyFs, RightText(right, rtl), rw, minFs, true));
            if (head) headFs = Mathf.Min(headFs, f); else bodyFs = Mathf.Min(bodyFs, f);
        }
        foreach (var (text, c, head, right) in lines)
        {
            if (right == null)
            {
                var st = head ? HudStyle.ValueStyle(headFs, TextAnchor.MiddleLeft) : HudStyle.LabelStyle(bodyFs);
                HudStyle.Text(new Rect(panel.x + pad, ly, iw, lineH), text, st, c);
            }
            else
            {
                // 左 = 項目名と合算(控えめな色、左寄せ)、右 = 実効(明るい色、右寄せ)。同じ大きさの字
                // 右から左の言語(ar/fa)は左右を入れ替え、矢印も ← にする(読む順 = 項目名・合算 → 実効)
                float lx = rtl ? panel.x + pad + rw : panel.x + pad, rx = rtl ? panel.x + pad : panel.x + pad + lw;
                HudStyle.Text(new Rect(lx, ly, lw, lineH), text, HudStyle.LabelStyle(bodyFs, rtl ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft), c);
                var rs = HudStyle.LabelStyle(bodyFs, rtl ? TextAnchor.MiddleLeft : TextAnchor.MiddleRight); rs.fontStyle = FontStyle.Bold;
                HudStyle.Text(new Rect(rx, ly, rw, lineH), RightText(right, rtl), rs, Color.white);
            }
            ly += lineH;
        }
        // 開いた板をタップしても閉じる(一時停止の間は閉じない)
        var ev = Event.current;
        if (WorldDetailOpen && !pauseOpen && ev.type == EventType.MouseUp && panel.Contains(ev.mousePosition) && !LastWorldLineRect.Contains(ev.mousePosition)) WorldDetailOpen = false;
    }
}
