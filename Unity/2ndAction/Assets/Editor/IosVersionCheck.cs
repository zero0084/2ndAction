using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

// IosVersion の手元の確認(2026-11-15)。iOS の Xcode プロジェクトを書き出すだけ(Mac での compile/署名はしない)。
//  "Unity.exe -batchmode -buildTarget iOS -projectPath ... -executeMethod IosVersionCheck.Run -quit"
//  ・出力: Builds/iOSVersionCheck(試験用。配らない)
//  ・見ること: ビルドが成功する(以前は Postprocess built player で版の形の例外)/ Info.plist の CFBundleShortVersionString = IosVersion.MarketingVersion /
//    CFBundleVersion = IosVersion.BuildNumber(2026-11-15 夜)/ Bundle ID(Xcode の PRODUCT_BUNDLE_IDENTIFIER)/ GADApplicationIdentifier = 設定の iOS 欄 /
//    ビルドの後に PlayerSettings.bundleVersion・iOS のビルド番号が元の値へ戻っている / Android の versionCode・Bundle ID が変わっていない
public static class IosVersionCheck
{
    public const string ExpectedBundleId = "com.zero0084.action2nd";

    public static void Run()
    {
        // 2026-12-05: -iosProdAds で「App Store 用の本番広告の版」(iOS の定義に OMM_ADS_PROD)を書き出して確かめる。
        //  定義はこの書き出しにだけ渡す(下の extraScriptingDefines。ProjectSettings.asset は変えない)。出力は別のフォルダ。
        bool prodAds = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-iosProdAds") >= 0;
        string outPath = prodAds ? "Builds/iOSVersionCheckProdAds" : "Builds/iOSVersionCheck";
        string definesBefore = PlayerSettings.GetScriptingDefineSymbols(UnityEditor.Build.NamedBuildTarget.iOS);
        string before = PlayerSettings.bundleVersion, buildNo = PlayerSettings.iOS.buildNumber;
        int androidCode = PlayerSettings.Android.bundleVersionCode;
        var deviceBefore = PlayerSettings.iOS.targetDevice; // 2026-12-05: ビルドの間だけ iPhoneOnly にして戻す(IosVersion)
        string iosId = PlayerSettings.GetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.iOS), androidId = PlayerSettings.GetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Android);
        Debug.Log($"[IosVersionCheck] before: bundleVersion='{before}' (valid for iOS: {IosVersion.IsValid(before)}) iOS buildNumber={buildNo} iOS id={iosId} Android versionCode={androidCode}");
        // 定義は PlayerSettings を書き換えず、このビルドだけに渡す(extraScriptingDefines)。ProjectSettings.asset は 1 バイトも変えない
        //  (PlayerSettings に足して空へ戻すと「iPhone:」の空の欄が残った)。Unity Cloud の定義がどちらの形で渡っても、出来た物は IosAdsVerify が確かめる
        var bpo = new BuildPlayerOptions { scenes = System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Select(System.Linq.Enumerable.Where(EditorBuildSettings.scenes, s => s.enabled), s => s.path)), locationPathName = outPath, target = BuildTarget.iOS, options = BuildOptions.None };
        if (prodAds) bpo.extraScriptingDefines = new[] { "OMM_ADS_PROD" };
        Debug.Log($"[IosVersionCheck] mode={(prodAds ? "production ads (OMM_ADS_PROD passed to this export only)" : "test ads")} iOS defines='{definesBefore}'");
        BuildReport r = BuildPipeline.BuildPlayer(bpo);
        bool definesRestored = PlayerSettings.GetScriptingDefineSymbols(UnityEditor.Build.NamedBuildTarget.iOS) == definesBefore;
        string plist = Path.Combine(outPath, "Info.plist");
        string shortVer = "(none)", bundleVer = "(none)", gadId = "(none)", pbxId = "(none)";
        if (File.Exists(plist))
        {
            string t = File.ReadAllText(plist);
            var m = Regex.Match(t, @"<key>CFBundleShortVersionString</key>\s*<string>([^<]*)</string>"); if (m.Success) shortVer = m.Groups[1].Value;
            var b = Regex.Match(t, @"<key>CFBundleVersion</key>\s*<string>([^<]*)</string>"); if (b.Success) bundleVer = b.Groups[1].Value;
            // 2026-11-15: GoogleMobileAdsSettings の iOS アプリ ID(今は Google 公式のテスト用)が Info.plist へ入ったか
            var g = Regex.Match(t, @"<key>GADApplicationIdentifier</key>\s*<string>([^<]*)</string>"); if (g.Success) gadId = g.Groups[1].Value;
        }
        string pbx = Path.Combine(outPath, "Unity-iPhone.xcodeproj/project.pbxproj");
        if (File.Exists(pbx))
        {
            // アプリ本体の設定の PRODUCT_BUNDLE_IDENTIFIER(Info.plist は $(PRODUCT_BUNDLE_IDENTIFIER) を参照する)
            var ids = new System.Collections.Generic.HashSet<string>();
            foreach (Match x in Regex.Matches(File.ReadAllText(pbx), @"PRODUCT_BUNDLE_IDENTIFIER = ""?([^;""]+)""?;")) ids.Add(x.Groups[1].Value);
            pbxId = string.Join(",", ids);
        }
        // 2026-11-22 iOS の広告: アプリ ID は本番(MonetizationSetup.ProdIosAppId)/ SKAdNetwork の一覧が入る / ATT の文言(NSUserTrackingUsageDescription)は 12-05 夜から入れる(IosTracking)/
        //  Podfile に Google Mobile Ads と UMP / この iOS ビルドの広告ユニットはテスト用(OMM_ADS_PROD を iOS の定義に足していない)
        string pt = File.Exists(plist) ? File.ReadAllText(plist) : "";
        bool skad = pt.Contains("<key>SKAdNetworkItems</key>"), att = pt.Contains("NSUserTrackingUsageDescription");
        // 2026-12-05 夜(A案): ATT の文言(en 既定 + en/ja の lproj)・フレームワーク(弱リンク)・プライバシーマニフェストの種類名(IosTracking)
        var trk = IosTracking.Inspect(outPath);
        Debug.Log($"[IosVersionCheck] ATT: Info.plist={trk.PlistOk} lproj(en,ja)={trk.StringsOk} folderRefs in app target={trk.ProjectOk} {IosTracking.Framework} in UnityFramework={trk.FrameworkOk} privacy manifests={trk.ManifestOk} (GameplayContent decls={trk.GameplayContentDecls}, unknown types=[{string.Join(",", trk.UnknownDataTypes)}]) notes=[{string.Join("; ", trk.Notes)}] -> {(trk.AllOk && trk.Notes.Count == 0 ? "OK" : "NG")}");
        string pod = Path.Combine(outPath, "Podfile");
        string podText = File.Exists(pod) ? File.ReadAllText(pod) : "";
        bool pods = podText.Contains("Google-Mobile-Ads-SDK") && podText.Contains("GoogleUserMessagingPlatform");
        // 2026-12-05: 広告ユニットはエディターの定数ではなく、書き出した物(IL2CPP の出力)から読む(IosAdsVerify)
        var built = IosAdsVerify.Inspect(outPath);
        bool unitsOk = built.Found && built.Profile == (prodAds ? "production" : "test") && (!prodAds || built.TestRefs == 0) && IosAdsVerify.Problems(built, prodAds).Count == 0;
        Debug.Log($"[IosVersionCheck] built ad units: profile={built.Profile} rewarded={built.Rewarded} interstitial={built.Interstitial} unitsLabel={built.UnitsLabel} googleTestUnitRefs={built.TestRefs} [{string.Join(",", built.TestRefFiles)}] expected={(prodAds ? "production, 0 test refs" : "test")} -> {(unitsOk ? "OK" : "NG")} | iOS defines restored={definesRestored} ('{PlayerSettings.GetScriptingDefineSymbols(UnityEditor.Build.NamedBuildTarget.iOS)}')");
        bool adsOk = gadId == MonetizationSetup.ProdIosAppId && skad && att && trk.AllOk && trk.Notes.Count == 0 && pods && unitsOk && definesRestored;
        Debug.Log($"[IosVersionCheck] ads: GADApplicationIdentifier='{gadId}' (prod iOS app id: {gadId == MonetizationSetup.ProdIosAppId}) SKAdNetworkItems={skad} NSUserTrackingUsageDescription={att} Podfile(GMA+UMP)={pods} built units={built.UnitsLabel} iOS defines='{PlayerSettings.GetScriptingDefineSymbols(UnityEditor.Build.NamedBuildTarget.iOS)}' -> {(adsOk ? "OK" : "NG")}");
        // 2026-12-05 iPhone 専用: Info.plist の UIDeviceFamily が 1 だけ / pbxproj の TARGETED_DEVICE_FAMILY がすべて 1(iPad の 2 が無い)/ 設定の targetDevice が元へ戻る
        string family = "(none)";
        var fm = Regex.Match(pt, @"<key>UIDeviceFamily</key>\s*<array>(.*?)</array>", RegexOptions.Singleline);
        if (fm.Success) { var vals = new System.Collections.Generic.List<string>(); foreach (Match x in Regex.Matches(fm.Groups[1].Value, @"<integer>(\d+)</integer>")) vals.Add(x.Groups[1].Value); family = string.Join(",", vals); }
        var tdf = new System.Collections.Generic.HashSet<string>();
        if (File.Exists(pbx)) foreach (Match x in Regex.Matches(File.ReadAllText(pbx), @"TARGETED_DEVICE_FAMILY = ""?([0-9,]+)""?;")) tdf.Add(x.Groups[1].Value);
        string tdfText = string.Join("|", tdf);
        bool familyOk = !IosVersion.IPhoneOnly || (family == "1" && tdf.Count == 1 && tdf.Contains("1"));
        bool deviceRestored = PlayerSettings.iOS.targetDevice == deviceBefore;
        Debug.Log($"[IosVersionCheck] device: IPhoneOnly={IosVersion.IPhoneOnly} Info.plist UIDeviceFamily=[{family}] TARGETED_DEVICE_FAMILY={tdfText} -> {(familyOk ? "OK" : "NG")} | targetDevice before={deviceBefore} after={PlayerSettings.iOS.targetDevice} (restored={deviceRestored})");
        string after = PlayerSettings.bundleVersion;
        bool idOk = pbxId.Split(',').Length >= 1 && System.Array.IndexOf(pbxId.Split(','), ExpectedBundleId) >= 0;
        bool ok = r.summary.result == BuildResult.Succeeded && r.summary.totalErrors == 0
                  && shortVer == IosVersion.MarketingVersion && bundleVer == IosVersion.BuildNumber
                  && after == before && PlayerSettings.iOS.buildNumber == buildNo
                  && iosId == ExpectedBundleId && idOk
                  && PlayerSettings.Android.bundleVersionCode == androidCode && PlayerSettings.GetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Android) == androidId
                  && !string.IsNullOrEmpty(GmaIosAppId()) && gadId == GmaIosAppId() && adsOk
                  && familyOk && deviceRestored;
        Debug.Log($"[IosVersionCheck] result={r.summary.result} errors={r.summary.totalErrors} warnings={r.summary.totalWarnings} Info.plist CFBundleShortVersionString='{shortVer}' CFBundleVersion='{bundleVer}' GADApplicationIdentifier='{gadId}' PRODUCT_BUNDLE_IDENTIFIER='{pbxId}' | after: bundleVersion='{after}' (restored={after == before}) iOS buildNumber={PlayerSettings.iOS.buildNumber} (restored={PlayerSettings.iOS.buildNumber == buildNo}) Android versionCode={PlayerSettings.Android.bundleVersionCode} -> {(ok ? "OK" : "NG")}");
        if (Application.isBatchMode) EditorApplication.Exit(ok ? 0 : 3);
    }

    // GoogleMobileAdsSettings の iOS 欄(Info.plist の GADApplicationIdentifier になる値)
    static string GmaIosAppId()
    {
        const string p = "Assets/GoogleMobileAds/Resources/GoogleMobileAdsSettings.asset";
        if (!File.Exists(p)) return null;
        foreach (var l in File.ReadAllLines(p)) { var t = l.Trim(); if (t.StartsWith("adMobIOSAppId:")) return t.Substring("adMobIOSAppId:".Length).Trim(); }
        return null;
    }
}
