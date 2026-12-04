#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// 依頼K(2026-12-05): シールド系・復活系の状態表示の確認(ソロ)。開発版だけ。
//  -qaSurvHud <dir> [-shSizes 1920x1080,608x1080] [-shKmh 100,500]
//  画面の大きさごとに 1〜7 の状態を作って撮影し、表示(ShieldFx の膜/点・RunBuildHud の印)と実際の状態が一致するかを確かめる。
//  最後に CONTINUE(中断 → 続きから)で、使用済みと Shield の数が表示に戻るかを確かめる
//  → shots(png)/ survhud.tsv(1 行 = 1 場面: 実際の状態と描いた物)
public partial class QaSweep
{
    int shPass, shFail;
    readonly System.Text.StringBuilder shTsv = new System.Text.StringBuilder("scene\tsize\tshield\tcap\ttemp\tblood\tphoenix\tomcUsed\tomcActive\tfilm\tdots\tplus\tbadges\tstrip\tflashes\tdrawn\n");
    void SH(bool ok, string what) { if (ok) { shPass++; L("[ok] " + what); } else shFail++; Check(ok, what); }

    string ShDrawn() => string.Join(" ", RunBuildHud.SurvivalDrawnLog);
    bool ShHas(string token) => RunBuildHud.SurvivalDrawnLog.Any(s => s.StartsWith(token));

    // 場面を撮って、実際の状態と描いた物を 1 行に
    IEnumerator ShScene(string scene, string size)
    {
        yield return null; yield return new WaitForEndOfFrame(); yield return null; // OnGUI(Repaint)と LateUpdate を 1 回以上通す
        var pc = PlayerController.Instance;
        shTsv.AppendLine($"{scene}\t{size}\t{pc.ShieldCharges}\t{pc.ShieldCapacity}\t{pc.TempShieldCount}\t{gm.BloodShieldHearts}\t{gm.PhoenixCharges}\t{gm.OneMoreChanceUsed}\t{pc.OneMoreActive}\t{ShieldFx.ShownFilm}\t{ShieldFx.ShownDots}\t{ShieldFx.ShownPlus}\t{RunBuildHud.SurvivalBadgesDrawn}\t{RunBuildHud.SurvivalStripDrawn}\t{RunBuildHud.SurvivalFlashes}\t{ShDrawn()}");
        L($"[survhud] {scene} {size} shield={pc.ShieldCharges}/{pc.ShieldCapacity} temp={pc.TempShieldCount} blood={gm.BloodShieldHearts} film={ShieldFx.ShownFilm} dots={ShieldFx.ShownDots}{(ShieldFx.ShownPlus ? "+" : "")} drawn=[{ShDrawn()}]");
        yield return ShotW($"{size}_{scene}");
        System.IO.File.WriteAllText(System.IO.Path.Combine(outDir, "survhud.tsv"), shTsv.ToString());
    }

    void ShSetShield(int n) { var pc = PlayerController.Instance; pc.AddShieldCharges(n - pc.ShieldCharges); }
    void ShFresh(params (string id, int lv)[] cards) { McFresh(cards); gm.QaSetRunCardList(cards); } // HUD の欄にも並べる(効果は McFresh)
    void ShClearTemp() { (typeof(PlayerController).GetField("tempShields", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.GetValue(PlayerController.Instance) as System.Collections.IList)?.Clear(); } // LAST BASTION の一時シールドを外す
    void ShNoInv() { SetPrivate(PlayerController.Instance, "hitInvincibleTimer", 0f); }

    IEnumerator SurvHudMode()
    {
        autoPickHold = true;
        int per = CombatScale.HpPerHeart;
        var modeKeep = HudPrefs.CurrentMode;
        var snap = SaveSystem.Capture();
        yield return V3Begin("swordsman");
        V3FlatStretch();
        stopKeepAlive = true; SetGod(false);
        var kmhs = Arg("-shKmh", "100,500,900").Split(',').Select(s => float.Parse(s, IC)).ToArray();
        foreach (var sizeArg in Arg("-shSizes", "1920x1080,608x1080").Split(','))
        {
            var wh = sizeArg.Split('x'); int w = int.Parse(wh[0]), h = int.Parse(wh[1]);
            Screen.SetResolution(w, h, FullScreenMode.Windowed);
            float tw = 0f; while ((Screen.width > Screen.height) != (w > h) && tw < 3f) { yield return null; tw += Time.unscaledDeltaTime; }
            yield return new WaitForSecondsRealtime(1f);
            string size = (w > h ? "land" : "port");
            HudPrefs.SetMode(HudPrefs.Mode.Standard);
            SetKmh(kmhs[0]);
            var pc = PlayerController.Instance;

            // ---- 1. Shield 残り 0・1・2・3
            ShFresh(("shield", 9), ("heart_up", 5));
            for (int n = 3; n >= 0; n--)
            {
                ShSetShield(n);
                yield return ShScene($"1_shield{n}", size);
                SH(ShieldFx.ShownDots == Mathf.Min(3, n) && (n > 0 ? ShieldFx.ShownFilm == SurvivalStatus.Film.Normal : ShieldFx.ShownFilm == SurvivalStatus.Film.None),
                    $"{size} 1 shield {n}: film {ShieldFx.ShownFilm} dots {ShieldFx.ShownDots}");
                SH(n > 0 ? ShHas("shield:Ready") : ShHas("shield:Waiting@"), $"{size} 1 shield {n}: badge [{ShDrawn()}]");
            }
            // ---- 2. 防御成功と再充填
            ShSetShield(2);
            yield return null;
            int blocks0 = ShieldFx.Blocks, rech0 = ShieldFx.Recharges, lives0 = gm.Lives;
            ShNoInv(); var r = McHit(1);
            yield return ShScene("2_block", size);
            SH(gm.Lives == lives0 && pc.ShieldCharges == 1 && ShieldFx.Blocks == blocks0 + 1 && ShieldFx.ShownDots == 1, $"{size} 2 block: HP {lives0}->{gm.Lives} shield 2->{pc.ShieldCharges} blocks +{ShieldFx.Blocks - blocks0} dots {ShieldFx.ShownDots} ({r})");
            float t0 = Time.time;
            while (pc.ShieldCharges < 2 && Time.time - t0 < 40f) yield return null;
            yield return ShScene("2_recharged", size);
            SH(pc.ShieldCharges == 2 && ShieldFx.Recharges == rech0 + 1 && ShieldFx.ShownDots == 2, $"{size} 2 recharge after {Time.time - t0:0.0}s: shield {pc.ShieldCharges} recharges +{ShieldFx.Recharges - rech0} dots {ShieldFx.ShownDots}");

            // ---- 3. 一時シールドと血の盾(膜は 1 枚。色は次に消える物)
            ShFresh(("shield", 3), ("last_bastion", 9), ("blood_armor", 9), ("heart_up", 5));
            ShSetShield(1);
            pc.AddTempShields(1, 20f, PlayerController.TempShieldSource.LastBastion, 3);
            gm.QaSetBloodShield(2);
            yield return ShScene("3_blood_temp_normal", size);
            // 消える順 = 一時シールド → Shield → 血の盾(PlayerController.TryConsumeShield / MapCards)。膜の色は次に消える物
            SH(ShieldFx.ShownFilm == SurvivalStatus.Film.Temp && ShieldFx.ShownDots == 3 && ShieldFx.ShownPlus, $"{size} 3 temp+normal+blood: film {ShieldFx.ShownFilm} dots {ShieldFx.ShownDots} plus {ShieldFx.ShownPlus}");
            ShNoInv(); McHit(1);
            yield return new WaitForSecondsRealtime(0.35f); // 防いだ瞬間の白い光(0.15 秒)が消えてから撮る(膜の色を見せる場面)
            yield return ShScene("3_normal_blood", size);
            SH(pc.TempShieldCount == 0 && pc.ShieldCharges == 1 && ShieldFx.ShownFilm == SurvivalStatus.Film.Normal && ShieldFx.ShownDots == 3 && !ShieldFx.ShownPlus, $"{size} 3 temp used: film {ShieldFx.ShownFilm} dots {ShieldFx.ShownDots} (temp {pc.TempShieldCount}, shield {pc.ShieldCharges}, blood {gm.BloodShieldHearts})");
            ShNoInv(); McHit(1);
            yield return new WaitForSecondsRealtime(0.35f); // 防いだ瞬間の白い光(0.15 秒)が消えてから撮る(膜の色を見せる場面)
            yield return ShScene("3_blood", size);
            SH(pc.ShieldCharges == 0 && gm.BloodShieldHearts == 2 && ShieldFx.ShownFilm == SurvivalStatus.Film.Blood && ShieldFx.ShownDots == 2, $"{size} 3 shield used: film {ShieldFx.ShownFilm} dots {ShieldFx.ShownDots} (blood {gm.BloodShieldHearts})");
            ShNoInv(); McHit(1);
            yield return new WaitForSecondsRealtime(0.35f); // 防いだ瞬間の白い光(0.15 秒)が消えてから撮る(膜の色を見せる場面)
            yield return ShScene("3_blood_used", size);
            SH(gm.BloodShieldHearts == 1 && ShieldFx.ShownFilm == SurvivalStatus.Film.Blood && ShieldFx.ShownDots == 1, $"{size} 3 blood used: film {ShieldFx.ShownFilm} dots {ShieldFx.ShownDots} (blood {gm.BloodShieldHearts})");
            // 軽減だけ(ARCANE ARMOR)は膜を出さない
            ShFresh(("arcane_armor", 9), ("heart_up", 5));
            yield return ShScene("3_arcane_only", size);
            SH(ShieldFx.ShownFilm == SurvivalStatus.Film.None && ShHas("arcane_armor:"), $"{size} 3 arcane armor: no film ({ShieldFx.ShownFilm}), badge [{ShDrawn()}]");

            // ---- 4. PHOENIX 使用前・発動時・使用後
            ShFresh(("phoenix", 5), ("heart_up", 5));
            yield return ShScene("4_phoenix_before", size);
            SH(ShHas("phoenix:Ready"), $"{size} 4 PHOENIX before: [{ShDrawn()}]");
            int rev0 = GameManager.PhoenixRevives;
            McLives(per); ShNoInv(); r = McHit(3);
            yield return ShScene("4_phoenix_fired", size);
            SH(!gm.IsGameOver && GameManager.PhoenixRevives == rev0 + 1, $"{size} 4 PHOENIX fired ({r}), revives +{GameManager.PhoenixRevives - rev0}");
            yield return new WaitForSecondsRealtime(1.0f);
            yield return ShScene("4_phoenix_after", size);
            SH(!ShHas("phoenix:Ready") && gm.PhoenixCharges == 0, $"{size} 4 PHOENIX after: card {(gm.CardLevel("phoenix") > 0 ? "kept" : "removed")}, [{ShDrawn()}]");

            // ---- 4b. PHOENIX + FINAL EVOLUTION の緊急復活(✦。エステル確認第2回で撮影の依頼)
            ShFresh(("phoenix", 9), ("heart_up", 5));
            FinalEvolution.DebugMakeReady("phoenix");
            bool feOk = FinalEvolution.Activate("phoenix");
            if (feOk) FinalEvolution.DebugSetRemaining("phoenix", 9999f);
            yield return ShScene("4_phoenix_fe", size);
            SH(feOk && FinalEvolution.PhoenixTokenReady && RunBuildHud.SurvivalDrawnLog.Any(s => s.StartsWith("phoenix:Ready") && s.Contains("+FE")), $"{size} 4b PHOENIX FE token (activated={feOk}): [{ShDrawn()}]");
            if (feOk) FinalEvolution.DebugSetRemaining("phoenix", 0.01f);
            yield return new WaitForSecondsRealtime(0.3f);

            // ---- 5. ONE MORE CHANCE 使用前・発動時・使用後
            ShFresh(("one_more_chance", 9), ("heart_up", 5));
            yield return ShScene("5_omc_before", size);
            SH(ShHas("one_more_chance:Ready"), $"{size} 5 OMC before: [{ShDrawn()}]");
            McLives(per); ShNoInv(); r = McHit(3);
            yield return ShScene("5_omc_active", size);
            SH(pc.OneMoreActive && ShHas("one_more_chance:Active@"), $"{size} 5 OMC active ({r}): [{ShDrawn()}]");
            t0 = Time.time; while (pc.OneMoreActive && Time.time - t0 < MapCardRules.OneMoreSeconds + 3f) yield return null; // 発動中は 10 秒
            yield return ShScene("5_omc_used", size);
            SH(gm.OneMoreChanceUsed && ShHas("one_more_chance:Used"), $"{size} 5 OMC used: [{ShDrawn()}]");

            // ---- 6. 複数の防御・復活カード(+ FINAL EVOLUTION の枠と重ならないか)+ HUD の各設定
            ShFresh(("shield", 9), ("phoenix", 5), ("one_more_chance", 9), ("second_wind", 5), ("second_rise", 5), ("last_chance", 5), ("last_bastion", 9), ("blood_armor", 9), ("heart_up", 5));
            gm.QaSetBloodShield(1);
            FinalEvolution.DebugMakeReady("shield");
            foreach (var m in new[] { HudPrefs.Mode.Standard, HudPrefs.Mode.Simple, HudPrefs.Mode.Hidden, HudPrefs.Mode.Custom })
            {
                HudPrefs.SetMode(m);
                if (m == HudPrefs.Mode.Custom) { HudPrefs.SetCustom(HudPrefs.Item.Deck, false); HudPrefs.SetCustom(HudPrefs.Item.CharCards, false); }
                yield return ShScene($"6_multi_{m}", size);
                if (m == HudPrefs.Mode.Standard) SH(RunBuildHud.SurvivalBadgesDrawn >= 6 && RunBuildHud.SurvivalStripDrawn == 0, $"{size} 6 standard: badges {RunBuildHud.SurvivalBadgesDrawn}");
                if (m == HudPrefs.Mode.Simple || m == HudPrefs.Mode.Custom) SH(RunBuildHud.SurvivalStripDrawn == 3 && RunBuildHud.SurvivalBadgesDrawn == 0, $"{size} 6 {m}: strip {RunBuildHud.SurvivalStripDrawn} badges {RunBuildHud.SurvivalBadgesDrawn}");
                if (m == HudPrefs.Mode.Hidden) SH(RunBuildHud.SurvivalStripDrawn == 0 && RunBuildHud.SurvivalBadgesDrawn == 0, $"{size} 6 hidden: nothing drawn");
                if (m == HudPrefs.Mode.Custom) { HudPrefs.SetCustom(HudPrefs.Item.Deck, true); HudPrefs.SetCustom(HudPrefs.Item.CharCards, true); }
            }
            HudPrefs.SetMode(HudPrefs.Mode.Standard);
            // SECOND RISE / LAST CHANCE の発動と待ち
            ShSetShield(0); gm.QaSetBloodShield(0); ShNoInv(); // 守りで止まらないように(HP を 25% 以下へ下げる被弾そのものを確かめる)
            // 同じ被弾では SECOND WIND が先に回復して 25% を上回る(ゲームの順番どおり)→ SECOND WIND の待ちを確かめてから、もう一度下げる
            RoLow();
            yield return ShScene("6_second_wind_fired", size);
            SH(ShHas("second_wind:Waiting") && !ShHas("second_rise:Used"), $"{size} 6 SECOND WIND first (heals above 25%): [{ShDrawn()}]");
            ShSetShield(0); gm.QaSetBloodShield(0); ShClearTemp(); ShNoInv();
            RoLow();
            yield return ShScene("6_second_rise_fired", size);
            SH(ShHas("second_rise:Active@") || ShHas("second_rise:Used"), $"{size} 6 SECOND RISE: [{ShDrawn()}]");

            // ---- 7. 通常速度・高速走行(Shield 2 + PHOENIX)
            ShFresh(("shield", 9), ("phoenix", 5), ("heart_up", 5));
            ShSetShield(2);
            foreach (float kmh in kmhs)
            {
                SetKmh(kmh);
                yield return new WaitForSecondsRealtime(1.5f);
                yield return ShScene($"7_speed{kmh:0}", size);
                SH(ShieldFx.ShownDots == 2 && ShHas("shield:Ready") && ShHas("phoenix:Ready"), $"{size} 7 {kmh:0}km/h: dots {ShieldFx.ShownDots} [{ShDrawn()}]");
            }
            SetKmh(kmhs[0]);
        }

        // ---- 8(ソロ側). CONTINUE: 使用済みと Shield の数が戻るか
        Screen.SetResolution(1920, 1080, FullScreenMode.Windowed);
        yield return new WaitForSecondsRealtime(1f);
        yield return EndRun();
        yield return BeginRun("swordsman", "wasteland_road");
        stopKeepAlive = true; SetGod(false);
        RoPick("shield", "shield", "one_more_chance", "phoenix", "heart_up");
        ShSetShield(0); RoLethal(); yield return new WaitForSecondsRealtime(1.7f); // Shield で止まると ONE MORE CHANCE が出ないので外してから
        var pcc = PlayerController.Instance;
        RoCheckpoint();
        yield return ShScene("8_before_suspend", "land");
        string before = ShDrawn(); int shieldBefore = pcc.ShieldCharges;
        yield return ResumeGoHome(); yield return ResumeContinue("K");
        yield return new WaitForSecondsRealtime(1f);
        yield return ShScene("8_after_continue", "land");
        pcc = PlayerController.Instance;
        SH(gm.OneMoreChanceUsed && ShHas("one_more_chance:Used") && ShHas("phoenix:Ready") && (pcc.ShieldCharges > 0 ? ShHas($"shield:Readyx{Mathf.Min(3, pcc.ShieldCharges)}") : ShHas("shield:Waiting")), $"CONTINUE: before [{before}] shield {shieldBefore} → after [{ShDrawn()}] shield {pcc.ShieldCharges}");
        yield return EndRun();

        HudPrefs.SetMode(modeKeep);
        autoPickHold = false;
        SaveSystem.Restore(snap);
        CardInventory.ReloadFromPrefs(); RunCheckpoint.Reload();
        L($"[survhud] checks passed {shPass} / failed {shFail}");
    }
}
#endif
