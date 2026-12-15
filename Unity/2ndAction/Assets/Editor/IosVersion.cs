using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

// iOS の版(CFBundleShortVersionString)の決め方(2026-11-15、マスター依頼: Unity Build Automation の初回 iOS ビルドが
//  「iOS Version has not been set up correctly ... '2026-11-06 2229' contains invalid characters」で止まった)。
//  ・PlayerSettings.bundleVersion は Android の versionName / Windows の版と共通の1つの値。Android は日付の版(BuildAndroid が毎回書く)を使う。
//  ・iOS は App Store の形(数字と点だけ、3つまで)が要る → iOS をビルドする時だけ、ビルドの直前に MarketingVersion へ差し替える。
//    ProjectSettings に保存された値(Android/Windows が使う)は書き換えない: ビルドの後に元へ戻す(クラウドビルドでも手元でも同じ)。
//  ・証明書・Bundle ID・署名には触れない。
//  ・App Store に出す版を上げる時は MarketingVersion をここで変える(例 1.0.0 → 1.0.1)。
// 2026-11-15 夜(マスター依頼: TestFlight 用の再ビルドは Build 5): iOS のビルド番号(CFBundleVersion)もここで決める。
//  ・ProjectSettings.asset はリポジトリへ入れない決まり(Android の versionCode 等の作業中の値が入るため)なので、
//    Unity Cloud がリポジトリから取った時に確実にこの番号になるよう、Version と同じくビルドの直前に BuildNumber へ差し替えて、後で戻す。
//  ・TestFlight / App Store Connect へ次に上げる時は、BuildNumber を 1 つ上げてコミットする(同じ Version で同じ番号は上げられない)
// 2026-12-05(マスター依頼: 12/12 の公開は iPhone 専用で出す): iOS の対象機種(Target Device)も、ビルドの間だけ iPhone Only へ差し替えて後で戻す。
//  ・ProjectSettings の値(今は iPhone+iPad)はコミットしない決まりなので、Unity Cloud でも確実に iPhone 専用になるよう、ここで差し替える。
//  ・さらに書き出した Xcode プロジェクトでも IosDeviceFamily(下)が TARGETED_DEVICE_FAMILY = 1・Info.plist の UIDeviceFamily = [1] にそろえる。
//  ・iPad にも出す時は IPhoneOnly を false にする(その時は 13 インチ iPad のスクリーンショットが必須)。
public class IosVersion : IPreprocessBuildWithReport, IPostprocessBuildWithReport
{
    // 2026-12-11(マスター依頼): 初回アップデートは Version 1.0.1 / Build 10。初回公開の 1.0.0 / Build 9 はタグ release/ios-build9(44497cdd)とブランチ release/ios-1.0.0 から作る
    public const string MarketingVersion = "1.0.2";
    public const string BuildNumber = "12"; // 1.0.2 Build 12 (LZ4HC)。旧 Build 11: 2026-12-15 マスター承認: 1.0.1 の 2 回目の提出(iOS の取り込みの決まり TextureImportRulesIos。Build 10 = 1.0.1 の最初)。旧: "10"、その前 "9" 2026-12-05 夜 マスター依頼: ATT を足した公開用の版は Build 9(8 = iPhone 専用・本番広告の Cloud #6、ATT 無しのため提出しない。7 は 11-22 の広告入りの版)
    public const bool IPhoneOnly = true;   // 2026-12-05: 公開は iPhone 専用
    // Apple の決まり: 1〜3 個の 0 以上の整数を点でつないだ物
    static readonly Regex Valid = new Regex(@"^\d+(\.\d+){0,2}$");
    public static bool IsValid(string v) => !string.IsNullOrEmpty(v) && Valid.IsMatch(v);

    public int callbackOrder => -1000; // ほかのビルド前の処理より先に

    static bool HasDefine(string defines, string d) => System.Array.IndexOf((defines ?? "").Split(';', ',', ' '), d) >= 0;

    const string SavedKey = "IosVersion.SavedBundleVersion"; // 戻す値(エディターの一時的な控え。プロジェクトには残らない)
    const string SavedBuildKey = "IosVersion.SavedBuildNumber";
    const string SavedDeviceKey = "IosVersion.SavedTargetDevice";

    public void OnPreprocessBuild(BuildReport report)
    {
        if (report.summary.platform != BuildTarget.iOS) return;
        // 2026-12-05 公開前の確認(設定を書き換える前に行う。止める時に何も変えていない状態にするため)
        string iosDefines = PlayerSettings.GetScriptingDefineSymbols(NamedBuildTarget.iOS);
        bool dev = (report.summary.options & BuildOptions.Development) != 0;
        bool prodDefine = HasDefine(iosDefines, "OMM_ADS_PROD");
        if (prodDefine && dev) throw new BuildFailedException("[IosRelease] OMM_ADS_PROD is set but this is a Development Build - a development build always uses Google's test ads and the development UGS environment. Turn off Development Build for the App Store build.");
        if (!dev)
            foreach (var d in new[] { "OMM_CAPTURE", "OMM_RELEASE_PROBE", "OMM_PROD_VERIFY" })
                if (HasDefine(iosDefines, d)) throw new BuildFailedException($"[IosRelease] remove the test-only define {d} from the iOS Scripting Define Symbols (it enables debug features in a release build)");
        bool planProd = prodDefine && !dev;
        SessionState.SetBool(IosAdsVerify.PlanKey, planProd);
        if (!IsValid(MarketingVersion)) throw new BuildFailedException($"IosVersion.MarketingVersion '{MarketingVersion}' is not a valid iOS version (digits and up to 2 dots)");
        if (!IsValid(BuildNumber)) throw new BuildFailedException($"IosVersion.BuildNumber '{BuildNumber}' is not a valid iOS build number (digits and up to 2 dots)");
        string was = PlayerSettings.bundleVersion;
        if (was == MarketingVersion) SessionState.EraseString(SavedKey);
        else { SessionState.SetString(SavedKey, was ?? ""); PlayerSettings.bundleVersion = MarketingVersion; }
        string wasBuild = PlayerSettings.iOS.buildNumber;
        if (wasBuild == BuildNumber) SessionState.EraseString(SavedBuildKey);
        else { SessionState.SetString(SavedBuildKey, wasBuild ?? ""); PlayerSettings.iOS.buildNumber = BuildNumber; }
        var wasDevice = PlayerSettings.iOS.targetDevice;
        var device = IPhoneOnly ? iOSTargetDevice.iPhoneOnly : iOSTargetDevice.iPhoneAndiPad;
        if (wasDevice == device) SessionState.EraseInt(SavedDeviceKey);
        else { SessionState.SetInt(SavedDeviceKey, (int)wasDevice); PlayerSettings.iOS.targetDevice = device; }
        Debug.Log($"[IosVersion] iOS version '{was}' -> '{MarketingVersion}', build '{wasBuild}' -> '{BuildNumber}', targetDevice {wasDevice} -> {device} for this build (restored after the build)");
        // 2026-11-22: この iOS ビルドの広告(テスト/本番)を記録に残す(Unity Cloud のログでも分かるように)。本番は OMM_ADS_PROD を iOS の定義に足した時だけ
        // 2026-12-05: エディター側の定数ではなく、このビルドの定義と Development Build から決める(実際に入った ID はビルドの後に IosAdsVerify が確かめる)
        Debug.Log($"[IosAds] plan: adsProfile={(planProd ? "production" : "test")} units={(planProd ? "ios-production" : "ios-test")} rewarded={(planProd ? MonetizationConfig.IosProdRewardedUnit : MonetizationConfig.IosTestRewardedUnit)} interstitial={(planProd ? MonetizationConfig.IosProdInterstitialUnit : MonetizationConfig.IosTestInterstitialUnit)} (from the iOS Scripting Define Symbols '{iosDefines}', development={dev}. The ad units actually built are checked after the build: [IosAdsVerify])");
        Debug.Log($"[IosRelease] {(dev ? "DEVELOPMENT build: UGS environment development, debug tools included - not for the App Store" : "release build: UGS environment production (fixed), debug tools excluded")} | Version {MarketingVersion} Build {BuildNumber} iPhoneOnly={IPhoneOnly}");
    }

    public void OnPostprocessBuild(BuildReport report)
    {
        if (report.summary.platform != BuildTarget.iOS) return;
        Restore("postprocess");
    }

    // ビルドが途中で失敗して OnPostprocessBuild が呼ばれなかった時も、次にエディターが落ち着いた時に戻す
    [InitializeOnLoadMethod]
    static void RestoreAfterReload() => EditorApplication.delayCall += () => Restore("editor reload");

    static void Restore(string why)
    {
        string saved = SessionState.GetString(SavedKey, null);
        if (saved != null)
        {
            SessionState.EraseString(SavedKey);
            if (PlayerSettings.bundleVersion == MarketingVersion) PlayerSettings.bundleVersion = saved;
            Debug.Log($"[IosVersion] restored bundleVersion '{saved}' ({why})");
        }
        string savedBuild = SessionState.GetString(SavedBuildKey, null);
        if (savedBuild != null)
        {
            SessionState.EraseString(SavedBuildKey);
            if (PlayerSettings.iOS.buildNumber == BuildNumber) PlayerSettings.iOS.buildNumber = savedBuild;
            Debug.Log($"[IosVersion] restored iOS buildNumber '{savedBuild}' ({why})");
        }
        int savedDevice = SessionState.GetInt(SavedDeviceKey, -1);
        if (savedDevice >= 0)
        {
            SessionState.EraseInt(SavedDeviceKey);
            var device = IPhoneOnly ? iOSTargetDevice.iPhoneOnly : iOSTargetDevice.iPhoneAndiPad;
            if (PlayerSettings.iOS.targetDevice == device) PlayerSettings.iOS.targetDevice = (iOSTargetDevice)savedDevice;
            Debug.Log($"[IosVersion] restored iOS targetDevice '{(iOSTargetDevice)savedDevice}' ({why})");
        }
    }
}
