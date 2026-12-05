using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

// iOS の広告ユニット ID の確認(2026-12-05、マスター依頼: App Store 公開用の本番広告の版で Google のテスト用ユニットが使われないこと)。
//  ・広告の版(テスト/本番)は MonetizationConfig.UseProductionAds(定義 OMM_ADS_PROD があり、かつ Development Build でない時だけ本番)。
//    Unity Cloud の Scripting Define Symbols で iOS だけに OMM_ADS_PROD を足す想定。
//  ・ビルドの後に、書き出した Xcode プロジェクトの IL2CPP の出力(Il2CppOutputProject/Source/il2cppOutput/Assembly-CSharp*.cpp)を読み、
//    「実際にビルドへ入った」広告ユニット ID をログに出す。エディターの設定から推測するのではなく、出来上がった物を見る(クラウドの定義の渡し方に依らない)。
//    IL2CPP は文字列を _stringLiteral<SHA1(UTF-16LE)> の名前で出すので、既知の ID のハッシュと照らし合わせる(ID そのものはソースにある公開の値)。
//  ・ビルドを止める(失敗にする)のは、本番広告の版なのに:
//    - MonetizationConfig の 2 つのユニットの片方でもテスト用 / 本番の iOS 用でない、
//    - Google のテスト用ユニット(ca-app-pub-3940256099942544/…)を参照するコードがゲームの中に残っている、
//    - ビルドの前に OMM_ADS_PROD が iOS の定義にあったのに、出来た物がテスト広告(定義が効いていない)。
//  ・テスト広告の版(TestFlight の試験用)は止めない(ログに test と出るだけ)。
//  ・Android / Windows のビルドでは何もしない。
public class IosAdsVerify : IPostprocessBuildWithReport
{
    public int callbackOrder => 900; // ほかのビルド後の処理(Xcode の設定の書き換え)より後

    public const string GoogleTestPublisher = "ca-app-pub-3940256099942544/";
    public const string PlanKey = "IosAdsVerify.PlanProduction"; // IosVersion がビルドの前に書く(この起動の間だけの控え)

    public void OnPostprocessBuild(BuildReport report)
    {
        if (report.summary.platform != BuildTarget.iOS) return;
        bool dev = (report.summary.options & BuildOptions.Development) != 0;
        bool planProd = SessionState.GetBool(PlanKey, false);
        SessionState.EraseBool(PlanKey);
        var r = Inspect(report.summary.outputPath);
        Debug.Log($"[IosAdsVerify] built: profile={r.Profile} rewarded={r.Rewarded} interstitial={r.Interstitial} unitsLabel={r.UnitsLabel} googleTestUnitRefs={r.TestRefs} (development={dev}, OMM_ADS_PROD in iOS defines before the build={planProd}) {(r.Error != null ? "ERROR " + r.Error : "")}");
        var problems = Problems(r, planProd);
        if (r.Error != null && !r.Found)
        {
            Debug.LogWarning("[IosAdsVerify] could not read the IL2CPP output - the ad units of this build were not verified: " + r.Error);
            if (planProd) throw new BuildFailedException("[IosAdsVerify] production ads were requested (OMM_ADS_PROD) but the built ad units could not be verified: " + r.Error);
            return;
        }
        if (problems.Count > 0)
        {
            string msg = "[IosAdsVerify] iOS ad units are not consistent:\n - " + string.Join("\n - ", problems);
            Debug.LogError(msg);
            throw new BuildFailedException(msg);
        }
        Debug.Log($"[IosAdsVerify] OK: {(r.Profile == "production" ? "production ads (no Google test ad unit in the game code)" : "test ads (Google's iOS test ad units)")}");
    }

    public static List<string> Problems(Result r, bool planProd)
    {
        var p = new List<string>();
        if (!r.Found) return p;
        if (r.Profile == "mixed" || r.Profile == "unknown") p.Add($"MonetizationConfig returns rewarded={r.Rewarded} interstitial={r.Interstitial} (not one consistent iOS set)");
        if (r.Profile == "production" && r.TestRefs > 0) p.Add($"production ads, but the game code still references Google's test ad units ({r.TestRefs}: {string.Join(", ", r.TestRefFiles)})");
        if (planProd && r.Profile != "production") p.Add($"OMM_ADS_PROD was in the iOS defines but the built game uses {r.Profile} ads (a Development Build, or the define did not reach the player scripts)");
        return p;
    }

    public class Result
    {
        public bool Found;
        public string Rewarded = "?", Interstitial = "?", UnitsLabel = "?", Profile = "unknown", Error;
        public int TestRefs;
        public List<string> TestRefFiles = new List<string>();
    }

    // IL2CPP の文字列の名前: SHA1(UTF-16LE) の大文字 16 進
    public static string LiteralName(string s)
    {
        using (var sha = SHA1.Create())
            return "_stringLiteral" + string.Concat(sha.ComputeHash(Encoding.Unicode.GetBytes(s)).Select(b => b.ToString("X2")));
    }

    public static Result Inspect(string xcodeDir)
    {
        var r = new Result();
        string dir = Path.Combine(xcodeDir ?? "", "Il2CppOutputProject", "Source", "il2cppOutput");
        if (!Directory.Exists(dir)) { r.Error = "no il2cppOutput folder at " + dir; return r; }
        var files = Directory.GetFiles(dir, "Assembly-CSharp*.cpp");
        if (files.Length == 0) { r.Error = "no Assembly-CSharp*.cpp in " + dir; return r; }
        var known = new Dictionary<string, string>
        {
            { LiteralName(MonetizationConfig.IosProdRewardedUnit), MonetizationConfig.IosProdRewardedUnit },
            { LiteralName(MonetizationConfig.IosProdInterstitialUnit), MonetizationConfig.IosProdInterstitialUnit },
            { LiteralName(MonetizationConfig.IosTestRewardedUnit), MonetizationConfig.IosTestRewardedUnit },
            { LiteralName(MonetizationConfig.IosTestInterstitialUnit), MonetizationConfig.IosTestInterstitialUnit },
            { LiteralName(MonetizationConfig.TestRewardedUnit), MonetizationConfig.TestRewardedUnit },
            { LiteralName(MonetizationConfig.TestInterstitialUnit), MonetizationConfig.TestInterstitialUnit },
            { LiteralName(MonetizationConfig.ProdRewardedUnit), MonetizationConfig.ProdRewardedUnit },
            { LiteralName(MonetizationConfig.ProdInterstitialUnit), MonetizationConfig.ProdInterstitialUnit },
            { LiteralName("ios-production"), "ios-production" }, { LiteralName("ios-test"), "ios-test" },
            { LiteralName("android-production"), "android-production" }, { LiteralName("android-test"), "android-test" },
        };
        var testNames = new HashSet<string>(new[] { MonetizationConfig.IosTestRewardedUnit, MonetizationConfig.IosTestInterstitialUnit, MonetizationConfig.TestRewardedUnit, MonetizationConfig.TestInterstitialUnit }.Select(LiteralName));
        var getter = new Regex(@"String_t\* MonetizationConfig_get_(RewardedUnit|InterstitialUnit|UnitsLabel)_m[0-9A-F]+ \(const RuntimeMethod\* method\) \r?\n\{(.*?)\r?\n\}", RegexOptions.Singleline);
        var lit = new Regex(@"return (_stringLiteral[0-9A-F]{40});");
        foreach (var f in files)
        {
            string t = File.ReadAllText(f);
            foreach (Match m in getter.Matches(t))
            {
                var l = lit.Match(m.Groups[2].Value);
                string v = l.Success ? (known.TryGetValue(l.Groups[1].Value, out var s) ? s : "(other " + l.Groups[1].Value + ")") : "(not a constant)";
                if (m.Groups[1].Value == "RewardedUnit") r.Rewarded = v; else if (m.Groups[1].Value == "InterstitialUnit") r.Interstitial = v; else r.UnitsLabel = v;
                r.Found = true;
            }
            // 文字列の宣言・初期化・使用は、その文字列を使うコードがある時だけ出る(定数の欄の既定値は global-metadata 側で .cpp には出ない)→ 出てくる数を数える
            int n = 0;
            foreach (var tn in testNames) { int i = 0; while ((i = t.IndexOf(tn, i, System.StringComparison.Ordinal)) >= 0) { n++; i += tn.Length; } }
            if (n > 0) { r.TestRefs += n; r.TestRefFiles.Add(Path.GetFileName(f)); }
        }
        if (!r.Found) { r.Error = "MonetizationConfig getters not found in the IL2CPP output"; return r; }
        bool prod = r.Rewarded == MonetizationConfig.IosProdRewardedUnit && r.Interstitial == MonetizationConfig.IosProdInterstitialUnit && r.UnitsLabel == "ios-production";
        bool test = r.Rewarded == MonetizationConfig.IosTestRewardedUnit && r.Interstitial == MonetizationConfig.IosTestInterstitialUnit && r.UnitsLabel == "ios-test";
        r.Profile = prod ? "production" : test ? "test" : (r.Rewarded.StartsWith("(") || r.Interstitial.StartsWith("(") ? "unknown" : "mixed");
        return r;
    }
}
