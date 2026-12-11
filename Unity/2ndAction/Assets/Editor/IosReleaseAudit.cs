using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Player;
using UnityEngine;

// iOS の App Store 公開用の点検(2026-12-05、マスター依頼)。読むだけ: Xcode の書き出し・設定の書き換え・本番広告の表示はしない。
//  "Unity.exe -batchmode -buildTarget iOS -projectPath ... -executeMethod IosReleaseAudit.Run -auditOut <file> -quit"
//  iOS のプレイヤーのスクリプトを 3 通りコンパイルし(製品版・本番広告 = OMM_ADS_PROD / 製品版・テスト広告 / 開発版 + OMM_ADS_PROD)、
//  出来た Assembly-CSharp.dll を読む: 選ばれる広告ユニット ID・Google のテスト用ユニットを参照するコードの有無・UGS の環境・
//  広告なしパスの購入の仕組み(iOS には入らない)・開発用の型が製品版に入っていないこと。
//  設定の値(版・ビルド番号・iPhone 専用・AdMob の iOS アプリ ID・ATT の文言)も一覧にする。
public static class IosReleaseAudit
{
    static readonly StringBuilder sb = new StringBuilder();
    static int ng, warn;
    static void Row(string area, string item, string status, string detail)
    {
        if (status == "NG") ng++; else if (status == "WARN") warn++;
        sb.AppendLine($"| {area} | {item} | {status} | {detail.Replace("|", "/")} |");
    }

    public static void Run()
    {
        sb.Clear(); ng = 0; warn = 0;
        string outPath = Arg("-auditOut") ?? "Builds/IosReleaseAudit/audit.md";
        sb.AppendLine($"# iOS 公開用の点検(自動: IosReleaseAudit、{DateTime.Now:yyyy-MM-dd HH:mm})");
        sb.AppendLine();
        sb.AppendLine("| 区分 | 項目 | 結果 | 内容 |");
        sb.AppendLine("|---|---|---|---|");
        var nt = NamedBuildTarget.iOS;

        // ---- 設定
        Row("設定", "Bundle ID", PlayerSettings.GetApplicationIdentifier(nt) == IosVersionCheck.ExpectedBundleId ? "OK" : "NG", PlayerSettings.GetApplicationIdentifier(nt));
        Row("設定", "Version / Build(IosVersion。ビルドの間だけ差し替え)", IosVersion.IsValid(IosVersion.MarketingVersion) && IosVersion.IsValid(IosVersion.BuildNumber) ? "OK" : "NG", $"{IosVersion.MarketingVersion} / {IosVersion.BuildNumber}");
        Row("設定", "iPhone 専用(IosVersion.IPhoneOnly + IosDeviceFamily)", IosVersion.IPhoneOnly ? "OK" : "NG", $"IPhoneOnly={IosVersion.IPhoneOnly}(ProjectSettings の値 {PlayerSettings.iOS.targetDevice} はビルドの間だけ iPhoneOnly に差し替え)");
        string defines = PlayerSettings.GetScriptingDefineSymbols(nt);
        var bad = new[] { "OMM_CAPTURE", "OMM_RELEASE_PROBE", "OMM_PROD_VERIFY" }.Where(d => defines.Split(';').Contains(d)).ToList();
        Row("設定", "この PC の iOS の定義", bad.Count == 0 ? "OK" : "NG", $"'{defines}'{(bad.Count > 0 ? " 試験用の定義: " + string.Join(",", bad) : "")}(本番広告 OMM_ADS_PROD は Unity Cloud の App Store 用の設定だけで足す)");
        string gmaIos = ReadGmaSetting("adMobIOSAppId:");
        Row("広告", "AdMob の iOS アプリ ID(Info.plist の GADApplicationIdentifier)", gmaIos == MonetizationSetup.ProdIosAppId ? "OK" : "NG", gmaIos ?? "(読めない)");
        // 2026-12-05 夜(A案): ATT の文言はビルド後処理 IosTracking が書く。GoogleMobileAdsSettings の欄は空のまま(二重に書かない)
        string att = ReadGmaSetting("userTrackingUsageDescription:");
        Row("広告", "ATT の文言(NSUserTrackingUsageDescription、IosTracking)", string.IsNullOrEmpty(att) && !string.IsNullOrEmpty(IosTracking.DescEn) && !string.IsNullOrEmpty(IosTracking.DescJa) ? "OK" : "WARN",
            string.IsNullOrEmpty(att) ? $"en(既定): {IosTracking.DescEn} / ja: {IosTracking.DescJa}。ATT のダイアログは UMP が IDFA の説明メッセージの後に出す" : "GoogleMobileAdsSettings にも文言がある(IosTracking と二重): " + att);
        Row("広告", "iOS の本番ユニット(マスター指定の値)", MonetizationConfig.IosProdRewardedUnit == "ca-app-pub-2863190967263764/2045829270" && MonetizationConfig.IosProdInterstitialUnit == "ca-app-pub-2863190967263764/6532915373" ? "OK" : "NG",
            $"リワード {MonetizationConfig.IosProdRewardedUnit} / インタースティシャル {MonetizationConfig.IosProdInterstitialUnit}");

        // ---- コンパイル
        string baseDir = "Builds/IosReleaseAudit";
        var relProd = Compile(Path.Combine(baseDir, "release_prodads"), ScriptCompilationOptions.None, new[] { "OMM_ADS_PROD" });
        var relTest = Compile(Path.Combine(baseDir, "release_testads"), ScriptCompilationOptions.None, null);
        var devProd = Compile(Path.Combine(baseDir, "dev_prodads"), ScriptCompilationOptions.DevelopmentBuild, new[] { "OMM_ADS_PROD" });
        Row("コンパイル", "iOS 製品版(本番広告)/ 製品版(テスト広告)/ 開発版", relProd != null && relTest != null && devProd != null ? "OK" : "NG",
            $"release_prodads={(relProd != null ? "ok" : "失敗")} release_testads={(relTest != null ? "ok" : "失敗")} dev_prodads={(devProd != null ? "ok" : "失敗")}");
        if (relProd != null && relTest != null && devProd != null)
        {
            string pr = Get(relProd, "MonetizationConfig", "RewardedUnit"), pi = Get(relProd, "MonetizationConfig", "InterstitialUnit"), pl = Get(relProd, "MonetizationConfig", "UnitsLabel");
            Row("広告", "本番広告の版(OMM_ADS_PROD)で選ばれるユニット",
                pr == MonetizationConfig.IosProdRewardedUnit && pi == MonetizationConfig.IosProdInterstitialUnit && pl == "ios-production" && Equals(ConstOf(relProd, "MonetizationConfig", "UseProductionAds"), true) ? "OK" : "NG",
                $"リワード {pr} / インタースティシャル {pi} / {pl}");
            var refs = TestUnitStrings(relProd);
            Row("広告", "本番広告の版: Google のテスト用ユニットを参照するコード", refs.Count == 0 ? "OK" : "NG", refs.Count == 0 ? "なし(定数の欄の値は残るが、どのコードからも使われない)" : string.Join(", ", refs));
            var testRefs = TestUnitStrings(relTest);
            Row("広告", "上の検査が働くことの確認(テスト広告の版では見つかる)", testRefs.Count > 0 ? "OK" : "NG", $"テスト広告の版で {testRefs.Count} か所: {string.Join(", ", testRefs.Take(3))}");
            string tr = Get(relTest, "MonetizationConfig", "RewardedUnit"), ti = Get(relTest, "MonetizationConfig", "InterstitialUnit");
            Row("広告", "テスト広告の版(定義なし = TestFlight の試験用)", tr == MonetizationConfig.IosTestRewardedUnit && ti == MonetizationConfig.IosTestInterstitialUnit ? "OK" : "NG", $"リワード {tr} / インタースティシャル {ti}");
            string dr = Get(devProd, "MonetizationConfig", "RewardedUnit");
            Row("広告", "開発版は OMM_ADS_PROD を足してもテスト広告", dr == MonetizationConfig.IosTestRewardedUnit && Equals(ConstOf(devProd, "MonetizationConfig", "UseProductionAds"), false) ? "OK" : "NG", $"リワード {dr}(#if OMM_ADS_PROD && !DEVELOPMENT_BUILD)");
            Row("オンライン", "UGS の環境(製品版)", Equals(ConstOf(relProd, "UgsEnvironment", "IsReleaseBuild"), true) ? "OK" : "NG", "IsReleaseBuild=true → 必ず production(起動引数で変えられない)。開発版 = development");
            Row("オンライン", "UGS の環境(開発版)", Equals(ConstOf(devProd, "UgsEnvironment", "IsReleaseBuild"), false) ? "OK" : "NG", "IsReleaseBuild=false → development(production は選べない)");
            Row("オンライン", "データ削除のアプリ内の入口(production)", Equals(ConstOf(relProd, "AccountDeletion", "ProductionReady"), true) ? "OK" : "WARN", $"ProductionReady={ConstOf(relProd, "AccountDeletion", "ProductionReady")}");
            var relTypes = TypeNames(relProd); var devTypes = TypeNames(devProd);
            Row("課金", "広告なしパスの購入の仕組み(UnityIapStoreService)", !relTypes.Contains("UnityIapStoreService") ? "OK" : "NG", "iOS の製品版に入っていない → Monetization.Store = null → PurchaseSetupComplete=false で購入欄を出さない");
            Row("課金", "模擬の広告・購入", !relTypes.Contains("MockAdService") && !relTypes.Contains("MockStoreService") ? "OK" : "NG", "製品版に無い(開発版だけ)");
            Row("開発用", "撮影用/確認用の版の印", Equals(ConstOf(relProd, "DevGate", "CaptureBuild"), false) && Equals(ConstOf(relProd, "DevGate", "ReleaseProbeBuild"), false) ? "OK" : "NG", "CaptureBuild=false ReleaseProbeBuild=false");
            string[] mustBeGone = { "QaSweep", "DebugPanel", "MockAdService", "MockStoreService", "MemorySaveStore", "FileSaveStore", "QaArgs", "EndgameDebug" };
            var leaked = mustBeGone.Where(n => relTypes.Contains(n)).ToList();
            var only = devTypes.Except(relTypes).OrderBy(x => x).ToList();
            Row("開発用", "開発用の型が製品版に入っていない", leaked.Count == 0 ? "OK" : "NG", leaked.Count == 0 ? $"開発版だけの型 {only.Count} 個(QaSweep/DebugPanel/模擬/試験用の保存 等)は製品版に無い" : "製品版に残っている: " + string.Join(", ", leaked));
            File.WriteAllLines(Path.Combine(baseDir, "dev_only_types.txt"), only);
        }

        sb.AppendLine();
        sb.AppendLine($"NG {ng} 件 / WARN {warn} 件。読むだけの点検(Xcode の書き出し・設定の書き換え・本番広告の表示はしていない)。");
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outPath)));
        File.WriteAllText(outPath, sb.ToString());
        Debug.Log($"[IosReleaseAudit] NG={ng} WARN={warn} -> {outPath}");
        if (Application.isBatchMode) EditorApplication.Exit(ng == 0 ? 0 : 2);
    }

    static string Compile(string dir, ScriptCompilationOptions opt, string[] extra)
    {
        var s = new ScriptCompilationSettings { target = BuildTarget.iOS, group = BuildTargetGroup.iOS, options = opt };
        if (extra != null) s.extraScriptingDefines = extra;
        var r = PlayerBuildInterface.CompilePlayerScripts(s, dir);
        string dll = Path.Combine(dir, "Assembly-CSharp.dll");
        bool ok = r.assemblies != null && r.assemblies.Contains("Assembly-CSharp.dll") && File.Exists(dll);
        Debug.Log($"[IosReleaseAudit] compile {dir} options={opt} extra={(extra != null ? string.Join(";", extra) : "-")} -> {(ok ? "ok" : "FAILED")}");
        if (!ok) return null;
        string keep = Path.Combine(Path.GetDirectoryName(dir), "dll", Path.GetFileName(dir) + ".dll"); // 次のコンパイルが前の出力を消すことがある
        Directory.CreateDirectory(Path.GetDirectoryName(keep));
        File.Copy(dll, keep, true);
        return keep;
    }

    static readonly Dictionary<string, Assembly> loaded = new Dictionary<string, Assembly>();
    static Assembly Load(string dll)
    {
        if (!loaded.TryGetValue(dll, out var a)) loaded[dll] = a = Assembly.Load(File.ReadAllBytes(dll));
        return a;
    }
    static object ConstOf(string dll, string type, string field)
    {
        try
        {
            var f = Load(dll).GetType(type)?.GetField(field, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
            return f != null && f.IsLiteral ? f.GetRawConstantValue() : null;
        }
        catch (Exception e) { return "error " + e.GetType().Name; }
    }
    // 静的なプロパティの値(定数を返すだけの getter。Unity の API は呼ばない)
    static string Get(string dll, string type, string prop)
    {
        try { return Load(dll).GetType(type)?.GetProperty(prop, BindingFlags.Public | BindingFlags.Static)?.GetValue(null) as string ?? "(none)"; }
        catch (Exception e) { return "error " + e.GetType().Name; }
    }
    static HashSet<string> TypeNames(string dll)
    {
        Type[] ts;
        try { ts = Load(dll).GetTypes(); } catch (ReflectionTypeLoadException e) { ts = e.Types.Where(t => t != null).ToArray(); }
        return new HashSet<string>(ts.Where(t => !t.IsNested && !t.Name.StartsWith("<")).Select(t => t.Name));
    }
    // すべてのメソッドの IL から ldstr(0x72 + 文字列のトークン 0x70xxxxxx)を拾い、Google のテスト用ユニットを使う所を探す
    static List<string> TestUnitStrings(string dll)
    {
        var hits = new List<string>();
        var asm = Load(dll);
        Type[] ts;
        try { ts = asm.GetTypes(); } catch (ReflectionTypeLoadException e) { ts = e.Types.Where(t => t != null).ToArray(); }
        const BindingFlags all = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance | BindingFlags.DeclaredOnly;
        foreach (var t in ts)
        {
            IEnumerable<MethodBase> ms;
            try { ms = t.GetMethods(all).Cast<MethodBase>().Concat(t.GetConstructors(all)); } catch { continue; }
            foreach (var m in ms)
            {
                byte[] il;
                try { il = m.GetMethodBody()?.GetILAsByteArray(); } catch { continue; }
                if (il == null) continue;
                for (int i = 0; i + 4 < il.Length; i++)
                {
                    if (il[i] != 0x72 || il[i + 4] != 0x70) continue;
                    int token = BitConverter.ToInt32(il, i + 1);
                    string s;
                    try { s = m.Module.ResolveString(token); } catch { continue; }
                    if (s != null && s.StartsWith(IosAdsVerify.GoogleTestPublisher)) hits.Add($"{t.Name}.{m.Name}: {s}");
                }
            }
        }
        return hits.Distinct().ToList();
    }
    static string ReadGmaSetting(string key)
    {
        const string p = "Assets/GoogleMobileAds/Resources/GoogleMobileAdsSettings.asset";
        if (!File.Exists(p)) return null;
        foreach (var l in File.ReadAllLines(p)) { var t = l.Trim(); if (t.StartsWith(key)) return t.Substring(key.Length).Trim(); }
        return null;
    }
    static string Arg(string name)
    {
        var a = Environment.GetCommandLineArgs();
        for (int i = 0; i < a.Length - 1; i++) if (a[i] == name) return a[i + 1];
        return null;
    }
}
