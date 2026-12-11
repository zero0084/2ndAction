#if (UNITY_ANDROID && OMM_ADMOB) || UNITY_IOS
using System;
using GoogleMobileAds.Api;
using GoogleMobileAds.Ump.Api;
using UnityEngine;

// 本物の広告(Google Mobile Ads Unity plugin = AdMob、2026-10-10、依頼I)。
// パッケージ(com.google.ads.mobile)を入れて、Android の Scripting Define Symbols に OMM_ADMOB を足した時だけ入る(Steam/PC には入らない)。
// 2026-11-22: iOS も同じ物を使う(定義は不要 = UNITY_IOS。ProjectSettings をコミットしない決まりのため、Unity Cloud でも確実に入る)。
//  iOS のアプリ ID は GoogleMobileAdsSettings の iOS 欄 → Info.plist の GADApplicationIdentifier(プラグインが書く)。
//  2026-12-05 夜: iOS は ATT あり。ATT のダイアログは UMP(LoadAndShowConsentFormIfRequired)が AdMob の IDFA の説明メッセージの後に出す。文言とフレームワークは Editor/IosTracking
// ・起動ごとに同意(UMP)を確認 → 広告を要求してよい時だけ MobileAds を初期化
// ・報酬は Show の報酬コールバックだけで渡す(閉じた/失敗では渡さない)。通知は主スレッド以外から来るので AdManager.Post で戻す
// ・ユニット ID は MonetizationConfig(開発版/未設定はテスト用 ID)
public class AdMobAdService : IAdService
{
    public string Name => "admob";
    InterstitialAd interstitial;
    RewardedAd rewarded;
    bool initialized, loadingI, loadingR;

    public void Initialize()
    {
        var req = new ConsentRequestParameters();
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        // 開発版だけ(2026-10-26): 欧州(EEA)扱いの同意画面を試す。qa_args.txt / 起動引数で
        //   -umpGeo eea|other   … 地域を EEA / EEA 以外として扱う(テスト端末だけに効く。エミュレーターは自動でテスト端末)
        //   -umpTestDevice <ハッシュ ID> … 実機を試す時の端末(ログの「Use new ConsentDebugSettings.Builder().addTestDeviceHashedId(...)」の値)
        //   -umpReset 1 … 前回の同意を消して最初から(端末の同意の記録だけ。ゲームの保存には触れない)
        // 製品版(クローズドテストの版を含む)ではこの設定は入らない
        {
            string[] qa = QaArgs.All; string geo = null, dev = null; bool reset = false;
            for (int i = 0; i < qa.Length - 1; i++)
            {
                if (qa[i] == "-umpGeo") geo = qa[i + 1];
                else if (qa[i] == "-umpTestDevice") dev = qa[i + 1];
                else if (qa[i] == "-umpReset") reset = qa[i + 1] == "1";
            }
            if (reset) { ConsentInformation.Reset(); Debug.Log("[AdMob] consent reset (dev)"); }
            if (geo != null || dev != null)
            {
                var dbg = new ConsentDebugSettings { DebugGeography = geo == "eea" ? DebugGeography.EEA : geo == "other" ? DebugGeography.Other : DebugGeography.Disabled };
                if (dev != null) dbg.TestDeviceHashedIds = new System.Collections.Generic.List<string> { dev };
                req.ConsentDebugSettings = dbg;
                Debug.Log($"[AdMob] consent debug geography={dbg.DebugGeography} testDevice={(dev != null ? "set" : "emulator")}");
            }
        }
#endif
        // UMP の通知は Java のスレッドから来る(RaiseAdEventsOnUnityMainThread=false の時)→ 必ず主スレッドへ戻してから次へ
        ConsentInformation.Update(req, err => AdManager.Post(() =>
        {
            if (err != null) { Debug.LogWarning($"[AdMob] consent update failed: {err.Message}"); AdTrace.Note($"consent update failed code={err.ErrorCode} {Short(err.Message)}"); }
            ConsentForm.LoadAndShowConsentFormIfRequired(formErr => AdManager.Post(() =>
            {
                if (formErr != null) { Debug.LogWarning($"[AdMob] consent form: {formErr.Message}"); AdTrace.Note($"consent form error code={formErr.ErrorCode} {Short(formErr.Message)}"); }
                Debug.Log($"[AdMob] consent: canRequestAds={ConsentInformation.CanRequestAds()} privacyOptions={ConsentInformation.PrivacyOptionsRequirementStatus}");
                // 2026-12-11 初回アップデート: 広告が出ない時の切り分け用に、同意の結果を控え(AdTrace、お問い合わせのメールの末尾に入る)
                AdTrace.Note($"consent status={ConsentInformation.ConsentStatus} canRequestAds={ConsentInformation.CanRequestAds()} privacyOptions={ConsentInformation.PrivacyOptionsRequirementStatus}");
                if (ConsentInformation.CanRequestAds()) InitAds();
                else Debug.Log("[AdMob] consent does not allow ads yet");
            }));
        }));
#if !UNITY_IOS
        if (ConsentInformation.CanRequestAds()) InitAds(); // 前回の同意で要求できる時は先に始める
#endif
        // 2026-12-05 夜(iOS の ATT): iOS は先に始めない。UMP の手順(IDFA の説明メッセージ → ATT のダイアログ)が終わってから、上の完了の通知で始める
        //  = ATT がまだ決まっていない間に広告 SDK を始めない(前回アプリを閉じた時に ATT のダイアログが出たままだった場合など)。Android は今までどおり
    }

    void InitAds()
    {
        if (initialized) return;
        initialized = true;
        MobileAds.RaiseAdEventsOnUnityMainThread = false; // 通知は AdManager.Post で主スレッドへ(収益の計測のずれを避ける)
        AdTrace.Note("init start");
        MobileAds.Initialize(status => AdManager.Post(() => { Debug.Log("[AdMob] initialized"); AdTrace.Note("init done " + AdapterSummary(status)); Load(AdKind.Interstitial); Load(AdKind.Rewarded); }));
    }

    // 2026-12-11 初回アップデート: 診断用の短い文(ログの1行を長くしない)
    static string Short(string s) { if (string.IsNullOrEmpty(s)) return ""; s = s.Replace('\n', ' ').Replace('\r', ' '); return s.Length > 120 ? s.Substring(0, 120) + "…" : s; }
    static string AdapterSummary(InitializationStatus st)
    {
        try
        {
            if (st == null) return "status=null";
            int ok = 0, ng = 0; string first = "";
            var m = st.getAdapterStatusMap();
            if (m == null) return "adapters=?";
            foreach (var kv in m)
            {
                if (kv.Value != null && kv.Value.InitializationState == AdapterState.Ready) ok++;
                else { ng++; if (first.Length == 0) first = $" first-not-ready={kv.Key}: {Short(kv.Value != null ? kv.Value.Description : "")}"; }
            }
            return $"adapters ready={ok} notReady={ng}{first}";
        }
        catch (Exception e) { return "adapters=" + e.GetType().Name; }
    }
    static string LoadErr(LoadAdError err)
    {
        if (err == null) return "err=null";
        string resp = "";
        try { var ri = err.GetResponseInfo(); if (ri != null) resp = $" response={ri.GetResponseId()} adapter={ri.GetMediationAdapterClassName()}"; } catch (Exception) { }
        return $"code={err.GetCode()} domain={err.GetDomain()} {Short(err.GetMessage())}{resp}";
    }
    // 同じ失敗が続く時に控えを埋めないよう、種類ごとに「前と同じ code」は数えるだけ(次に違う結果の時にまとめて書く)
    int lastFailCodeI = int.MinValue, lastFailCodeR = int.MinValue, repeatI, repeatR;
    void NoteLoad(AdKind k, LoadAdError err, bool ok)
    {
        bool inter = k == AdKind.Interstitial;
        string kind = inter ? "interstitial" : "rewarded";
        int code = ok ? int.MinValue : (err != null ? err.GetCode() : -1);
        int last = inter ? lastFailCodeI : lastFailCodeR;
        int rep = inter ? repeatI : repeatR;
        if (!ok && code == last) { if (inter) repeatI++; else repeatR++; return; }
        string again = rep > 0 ? $" (previous failure x{rep + 1})" : "";
        if (ok) { if (last != int.MinValue) AdTrace.Note($"load {kind} ok{again}"); }
        else AdTrace.Note($"load {kind} failed {LoadErr(err)}{again}");
        if (inter) { lastFailCodeI = code; repeatI = 0; } else { lastFailCodeR = code; repeatR = 0; }
    }

    public bool IsReady(AdKind k) => k == AdKind.Interstitial ? interstitial != null && interstitial.CanShowAd() : rewarded != null && rewarded.CanShowAd();

    public void Load(AdKind k)
    {
        if (!initialized) return;
        if (!ConsentInformation.CanRequestAds()) return; // 2026-10-26: 同意で要求できない間(同意を取り消した後など)は要求しない
        if (k == AdKind.Interstitial)
        {
            if (loadingI || IsReady(k)) return;
            loadingI = true;
            InterstitialAd.Load(MonetizationConfig.InterstitialUnit, new AdRequest(), (ad, err) => AdManager.Post(() =>
            {
                loadingI = false;
                if (err != null || ad == null) { Debug.Log($"[AdMob] interstitial load failed: {err?.GetMessage()}"); NoteLoad(AdKind.Interstitial, err, false); return; }
                NoteLoad(AdKind.Interstitial, null, true);
                interstitial?.Destroy(); interstitial = ad;
            }));
        }
        else
        {
            if (loadingR || IsReady(k)) return;
            loadingR = true;
            RewardedAd.Load(MonetizationConfig.RewardedUnit, new AdRequest(), (ad, err) => AdManager.Post(() =>
            {
                loadingR = false;
                if (err != null || ad == null) { Debug.Log($"[AdMob] rewarded load failed: {err?.GetMessage()}"); NoteLoad(AdKind.Rewarded, err, false); return; }
                NoteLoad(AdKind.Rewarded, null, true);
                rewarded?.Destroy(); rewarded = ad;
            }));
        }
    }

    public void Show(AdKind k, Action onReward, Action<AdOutcome, string> onFinished)
    {
        if (!IsReady(k)) { onFinished(AdOutcome.NotReady, "not loaded"); return; }
        if (k == AdKind.Interstitial)
        {
            var ad = interstitial; interstitial = null;
            ad.OnAdFullScreenContentClosed += () => AdManager.Post(() => { onFinished(AdOutcome.Shown, ""); ad.Destroy(); });
            ad.OnAdFullScreenContentFailed += e => { string m = e?.GetMessage(); string c = e != null ? $"code={e.GetCode()} domain={e.GetDomain()}" : ""; AdManager.Post(() => { AdTrace.Note($"show interstitial failed {c} {Short(m)}"); onFinished(AdOutcome.Failed, m); ad.Destroy(); }); };
            ad.Show();
        }
        else
        {
            var ad = rewarded; rewarded = null;
            ad.OnAdFullScreenContentClosed += () => AdManager.Post(() => { onFinished(AdOutcome.Shown, ""); ad.Destroy(); });
            ad.OnAdFullScreenContentFailed += e => { string m = e?.GetMessage(); string c = e != null ? $"code={e.GetCode()} domain={e.GetDomain()}" : ""; AdManager.Post(() => { AdTrace.Note($"show rewarded failed {c} {Short(m)}"); onFinished(AdOutcome.Failed, m); ad.Destroy(); }); };
            ad.Show(reward => onReward()); // 正規の報酬通知(AdManager 側で主スレッドへ)
        }
    }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    // 開発版の確認用: 用意できている広告を捨てる(通信なしの時の読み込みの試験)
    public void DevDropLoaded() { interstitial?.Destroy(); interstitial = null; rewarded?.Destroy(); rewarded = null; Debug.Log("[AdMob] dev: dropped loaded ads"); }
#endif
    public bool PrivacyOptionsRequired => ConsentInformation.PrivacyOptionsRequirementStatus == PrivacyOptionsRequirementStatus.Required;
    public void ShowPrivacyOptions(Action<string> done) => ConsentForm.ShowPrivacyOptionsForm(err => { string m = err?.Message; AdManager.Post(() => { if (m != null) Debug.LogWarning($"[AdMob] privacy options: {m}"); done?.Invoke(m); }); });
}
#endif
