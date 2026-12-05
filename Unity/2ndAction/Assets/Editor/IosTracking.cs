using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Callbacks;
using UnityEditor.iOS.Xcode;
using UnityEngine;

// 2026-12-05(マスター決定: IPA 監査の A案): iOS に App Tracking Transparency(ATT)を足す。iOS のビルド後処理だけ = Android / Windows には何もしない。
//  背景: Google Mobile Ads 13.13.0 のプライバシーマニフェストがデバイス ID を Tracking = true と申告している(Docs/Release_2026-12-05/iOS_IPA_Audit.md)
//  ・Info.plist に NSUserTrackingUsageDescription(英語 = 既定)。日本語は ja.lproj/InfoPlist.strings、英語も en.lproj に置く
//    (ProjectSettings をコミットしない決まりのため PlayerSettings.iOS.userTrackingUsageDescription / GoogleMobileAdsSettings の欄は使わず、ここで書く)
//  ・AppTrackingTransparency.framework を UnityFramework に弱リンク(UMP / GMA は UnityFramework の中)
//  ・ATT の確認は UMP が出す: AdMob の「プライバシーとメッセージ」で公開した IDFA の説明メッセージ → ATT のダイアログ(AdMobAdService.Initialize の
//    LoadAndShowConsentFormIfRequired。ゲームのコードから requestTrackingAuthorization は呼ばない)。IDFA の説明メッセージを外せば ATT は出ない
//  ・ついでに、Unity Leaderboards 2.3.4 のプライバシーマニフェストの誤った種類名 "Gameplay content" を Apple の正式な識別子に直す
//    (宣言そのものは消さない。Unity がまとめた UnityFramework/PrivacyInfo.xcprivacy を、署名の前 = Xcode プロジェクトの段階で書き換える)
public static class IosTracking
{
    public const string UsageKey = "NSUserTrackingUsageDescription";
    // 許可と報酬を結び付けない(Apple 5.1.2(i))。許可しなくても広告は出て、ゲームと報酬は同じ
    public const string DescEn = "Your data will be used to show you more relevant ads. If you don't allow this, you'll still see ads, and the game and its rewards stay the same.";
    public const string DescJa = "より関連性の高い広告を表示するために使用します。許可しなくても広告は表示され、ゲームの内容や報酬は変わりません。";
    public const string Framework = "AppTrackingTransparency.framework";
    public static readonly Dictionary<string, string> Localized = new Dictionary<string, string> { { "en", DescEn }, { "ja", DescJa } };
    // Unity のパッケージの誤り → Apple の正式な識別子
    public static readonly Dictionary<string, string> DataTypeFixes = new Dictionary<string, string> { { "Gameplay content", "NSPrivacyCollectedDataTypeGameplayContent" } };

    [PostProcessBuild(3)]
    public static void OnPostProcessBuild(BuildTarget target, string path)
    {
        if (target != BuildTarget.iOS) return;

        // ① Info.plist(既定 = 英語)
        string plistPath = Path.Combine(path, "Info.plist");
        var plist = new PlistDocument();
        plist.ReadFromFile(plistPath);
        plist.root.SetString(UsageKey, DescEn);
        plist.WriteToFile(plistPath);

        // ② 言語ごとの文言(<lang>.lproj/InfoPlist.strings)。フォルダーの参照としてアプリ本体の Resources へ → アプリの中に <lang>.lproj のまま入る
        string projPath = PBXProject.GetPBXProjectPath(path);
        var proj = new PBXProject();
        proj.ReadFromFile(projPath);
        string main = proj.GetUnityMainTargetGuid(), fw = proj.GetUnityFrameworkTargetGuid();
        foreach (var kv in Localized)
        {
            string dir = kv.Key + ".lproj";
            Directory.CreateDirectory(Path.Combine(path, dir));
            File.WriteAllText(Path.Combine(path, dir, "InfoPlist.strings"), StringsLine(UsageKey, kv.Value), new UnicodeEncoding(false, true)); // UTF-16(BOM 付き)= iOS がそのまま読める形
            if (string.IsNullOrEmpty(proj.FindFileGuidByProjectPath(dir)))
            {
                string guid = proj.AddFolderReference(dir, dir, PBXSourceTree.Source);
                proj.AddFileToBuild(main, guid);
            }
        }
        // ③ ATT のフレームワーク(弱リンク。最低 iOS 15 なので常にあるが、念のため)
        proj.AddFrameworkToProject(fw, Framework, true);
        proj.WriteToFile(projPath);

        // ④ プライバシーマニフェストの種類名の誤り(Pods は Unity Cloud の pod install で後から入るので対象外)
        int fixedCount = 0;
        foreach (string f in Directory.GetFiles(path, "PrivacyInfo.xcprivacy", SearchOption.AllDirectories))
        {
            if (f.Replace('\\', '/').Contains("/Pods/")) continue;
            string t = File.ReadAllText(f), t2 = t;
            foreach (var kv in DataTypeFixes) t2 = t2.Replace("<string>" + kv.Key + "</string>", "<string>" + kv.Value + "</string>");
            if (t2 != t) { File.WriteAllText(f, t2, new UTF8Encoding(false)); fixedCount++; Debug.Log($"[IosTracking] privacy manifest fixed: {f.Substring(path.Length).TrimStart('/', '\\')}"); }
        }
        var bad = Inspect(path).UnknownDataTypes;
        if (bad.Count > 0) throw new BuildFailedException("[IosTracking] privacy manifest still has data types that are not Apple identifiers: " + string.Join(", ", bad));

        Debug.Log($"[IosTracking] ATT: {UsageKey} set (en default + {string.Join("/", Localized.Keys)}.lproj), {Framework} weak-linked to UnityFramework, privacy manifests fixed={fixedCount}. The ATT alert is presented by UMP after the IDFA explainer message published in AdMob");
    }

    static string Esc(string s) => s.Replace("\\", "\\\\").Replace("\"", "\\\"");
    static string StringsLine(string k, string v) => $"\"{Esc(k)}\" = \"{Esc(v)}\";\n";

    // 書き出した Xcode プロジェクトの点検(IosVersionCheck / 手元の確認用。読むだけ)
    public class Result
    {
        public bool PlistOk, StringsOk, ProjectOk, FrameworkOk, ManifestOk;
        public string PlistValue = "";
        public List<string> Notes = new List<string>(), UnknownDataTypes = new List<string>();
        public int GameplayContentDecls;
        public bool AllOk => PlistOk && StringsOk && ProjectOk && FrameworkOk && ManifestOk;
    }

    public static Result Inspect(string path)
    {
        var r = new Result();
        string plistPath = Path.Combine(path, "Info.plist");
        if (File.Exists(plistPath))
        {
            var plist = new PlistDocument(); plist.ReadFromFile(plistPath);
            r.PlistValue = plist.root.values.TryGetValue(UsageKey, out var v) ? v.AsString() : "";
            r.PlistOk = r.PlistValue == DescEn;
        }
        r.StringsOk = true;
        foreach (var kv in Localized)
        {
            string f = Path.Combine(path, kv.Key + ".lproj", "InfoPlist.strings");
            string t = File.Exists(f) ? File.ReadAllText(f, Encoding.Unicode) : "";
            bool ok = t == StringsLine(UsageKey, kv.Value);
            if (!ok) r.Notes.Add(kv.Key + ".lproj/InfoPlist.strings " + (File.Exists(f) ? "differs" : "missing"));
            r.StringsOk &= ok;
        }
        string pbx = Path.Combine(path, "Unity-iPhone.xcodeproj/project.pbxproj");
        if (File.Exists(pbx))
        {
            var proj = new PBXProject(); proj.ReadFromFile(pbx);
            string main = proj.GetUnityMainTargetGuid(), fw = proj.GetUnityFrameworkTargetGuid();
            r.ProjectOk = true;
            string text = File.ReadAllText(pbx);
            // アプリ本体の Resources の段の files の一覧(PBXProject に「どの段に入っているか」を返す公開の関数が無いので、本文から読む)
            string phase = proj.GetResourcesBuildPhaseByTarget(main);
            var pm = Regex.Match(text, Regex.Escape(phase) + @"[^=]*= \{\s*isa = PBXResourcesBuildPhase;.*?files = \((.*?)\);", RegexOptions.Singleline);
            string phaseFiles = pm.Success ? pm.Groups[1].Value : "";
            foreach (var kv in Localized)
            {
                string g = proj.FindFileGuidByProjectPath(kv.Key + ".lproj");
                bool inMain = false;
                if (!string.IsNullOrEmpty(g))
                    foreach (Match bm in Regex.Matches(text, @"([0-9A-F]{24}) /\* [^*]* \*/ = \{isa = PBXBuildFile; fileRef = " + g))
                        if (phaseFiles.Contains(bm.Groups[1].Value)) inMain = true;
                if (!inMain) r.Notes.Add(kv.Key + ".lproj not in the app target resources");
                r.ProjectOk &= inMain;
            }
            r.FrameworkOk = proj.ContainsFramework(fw, Framework);
            if (r.FrameworkOk && !Regex.IsMatch(text, Regex.Escape(Framework) + @" in Frameworks \*/ = \{[^}]*ATTRIBUTES = \(\s*Weak")) r.Notes.Add(Framework + " is linked but not weak");
        }
        r.ManifestOk = true;
        foreach (string f in Directory.Exists(path) ? Directory.GetFiles(path, "PrivacyInfo.xcprivacy", SearchOption.AllDirectories) : new string[0])
        {
            if (f.Replace('\\', '/').Contains("/Pods/")) continue;
            var doc = new PlistDocument();
            try { doc.ReadFromString(File.ReadAllText(f)); }
            catch (System.Exception e) { r.ManifestOk = false; r.Notes.Add("cannot parse " + f + ": " + e.Message); continue; }
            if (!doc.root.values.TryGetValue("NSPrivacyCollectedDataTypes", out var arr) || arr.AsArray() == null) continue;
            foreach (var el in arr.AsArray().values)
            {
                var d = el.AsDict(); if (d == null || !d.values.TryGetValue("NSPrivacyCollectedDataType", out var tv)) continue;
                string ty = tv.AsString();
                if (ty == "NSPrivacyCollectedDataTypeGameplayContent") r.GameplayContentDecls++;
                if (!Regex.IsMatch(ty ?? "", "^NSPrivacyCollectedDataType[A-Z][A-Za-z]+$")) r.UnknownDataTypes.Add(ty);
            }
        }
        if (r.UnknownDataTypes.Count > 0) r.ManifestOk = false;
        return r;
    }
}
