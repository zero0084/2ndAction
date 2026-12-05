using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

public static class BuildAndroid
{
    const string OutputPath = "Builds/Android/2ndAction.apk";

    [MenuItem("Tools/2ndAction/Build Android APK")]
    public static void Build()
    {
        string dir = Path.GetDirectoryName(OutputPath);
        if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);

        // Stamp every build with a unique, human-readable version and an
        // ever-increasing version code, so it's always possible to tell
        // exactly which build is installed on a device (via the on-screen
        // build tag in GameManager) instead of guessing from behavior.
        string stamp = System.DateTime.Now.ToString("yyyy-MM-dd HHmm");
        PlayerSettings.bundleVersion = stamp;
        PlayerSettings.Android.bundleVersionCode += 1;
        Debug.Log("BuildAndroid: stamping version " + stamp + " code " + PlayerSettings.Android.bundleVersionCode);

        // マルチプレイ対応Phase 1(2026-09-25) - LAN内のUDP通信(Unity Transport)に必要な
        // INTERNET権限を常に付ける(「Auto」だとWebRequest等を使わない限り付与されない)。
        // インターネット接続そのものは不要 - 同一Wi-Fi/テザリング内の直接通信でも権限は要る。
        PlayerSettings.Android.forceInternetPermission = true;
        NetPrefabBuilder.Build();

        // Distance Level Design Ver.1 - BuildOptions.Development so
        // Debug.isDebugBuild is true on-device, which is what gates the new
        // Distance Warp debug UI (GameManager.DrawDistanceWarpDebugUI) -
        // "Editor / Development Build限定で" from the brief, and this
        // project's own APKs are how the user actually tests on real
        // hardware, so a Release-style build here would ship with no way
        // to reach that UI at all. Switch back to BuildOptions.None for an
        // actual release build later - this is a real behavior change
        // (larger build, profiler/debugger connectable), not just a flag.
        // 2026-11-07: 開発用は必ず APK で出す。クローズドテストの AAB のビルドが途中で止まると EditorUserBuildSettings.buildAppBundle が
        //  true のまま残り、ここで「中身が AAB の 2ndAction.apk」ができていた(端末に入れると AndroidManifest の解析で失敗する)
        //  (開発用の既定は APK・分けない。そのまま戻さない)
        EditorUserBuildSettings.buildAppBundle = false; PlayerSettings.Android.splitApplicationBinary = false;
        BuildReport report;
        using (new BrandSplashSetup.AndroidScope()) // 起動ロゴは BootSplash(Unity の起動画面は背景色だけ、2026-10-26)
            report = BuildPipeline.BuildPlayer(
                EditorBuildSettings.scenes,
                OutputPath,
                BuildTarget.Android,
                BuildOptions.Development);

        Debug.Log("BuildAndroid: result=" + report.summary.result +
                   " size=" + report.summary.totalSize +
                   " path=" + report.summary.outputPath);
    }

    // ストア用の AAB(2026-10-25 v1.0 容量監査、まだ使っていない。公開・署名・番号はマスターが決める)
    //  ・製品版(Development なし)、Split Application Binary = ON(中身を install-time asset pack へ。base を 200MB 未満にする:
    //    分けないと base が約 396MB で Google Play の上限 200MB を超える。分けると base 約 168MB)
    //  ・番号は進めない / 署名の設定は今の PlayerSettings のまま(鍵は触らない)。出力: Builds/Store/OneMoreMile.aab
    [MenuItem("Tools/2ndAction/Build Android AAB (Store, split)")]
    public static void BuildStoreAab()
    {
        const string outPath = "Builds/Store/OneMoreMile.aab";
        Directory.CreateDirectory(Path.GetDirectoryName(outPath));
        bool wasAab = EditorUserBuildSettings.buildAppBundle, wasSplit = PlayerSettings.Android.splitApplicationBinary;
        PlayerSettings.Android.forceInternetPermission = true;
        NetPrefabBuilder.Build();
        try
        {
            EditorUserBuildSettings.buildAppBundle = true;
            PlayerSettings.Android.splitApplicationBinary = true;
            using var splash = new BrandSplashSetup.AndroidScope();
            var report = BuildPipeline.BuildPlayer(EditorBuildSettings.scenes, outPath, BuildTarget.Android, BuildOptions.None);
            Debug.Log("BuildAndroid: store aab result=" + report.summary.result + " path=" + report.summary.outputPath);
        }
        finally { EditorUserBuildSettings.buildAppBundle = wasAab; PlayerSettings.Android.splitApplicationBinary = wasSplit; AssetDatabase.SaveAssets(); }
    }

    // クローズドテスト用の製品版(2026-10-26): Development Build / debuggable なし、広告は「テスト広告」(実際のアプリ ID + Google のテスト用広告ユニット)。
    //  ・本番広告(OMM_ADS_PROD)の定義が付いていたら作らない(切り替えはマスターの指示の後)
    //  ・署名: マスターのアップロード鍵を環境変数で渡した時だけ AAB(Play へ上げる物)と APK を同じ鍵で作る。パスワードはファイル/ログに残さない
    //      OMM_UPLOAD_KEYSTORE(鍵のファイルのパス)/ OMM_UPLOAD_KEYSTORE_PASS / OMM_UPLOAD_KEY_ALIAS / OMM_UPLOAD_KEY_PASS
    //    渡されていない時は、端末で確かめる APK だけをデバッグ鍵で作る(Play には上げられない。ファイル名に debugsigned)
    //  ・署名の設定はビルドの後に必ず元へ戻す(ProjectSettings に鍵の場所・パスワードを残さない)
    //  ・出力: Builds/ClosedTest/OneMoreMile_ct<番号>.aab / .apk と、使った設定の記録 OneMoreMile_ct<番号>_build.txt
    [MenuItem("Tools/2ndAction/Build Android Closed Test (release, test ads)")]
    public static void BuildClosedTest() => BuildRelease(false);

    // 本番用(2026-11-14): 中身はクローズドテストと同じ製品版で、広告だけ本番の広告ユニット(OMM_ADS_PROD)。
    //  ・OMM_ADS_PROD は PlayerSettings に書いたままにしない(このビルドの間だけ足して、終わったら必ず戻す)
    //    → ふだんのビルド(開発版/クローズドテスト)は必ずテスト広告。切り替えはこのメニューを選ぶことだけ
    //  ・アップロード鍵(環境変数)が無ければ作らない(本番の広告をデバッグ鍵の APK で配らない)
    //  ・広告なしパスはレシートの検証(OMM_IAP_TANGLE)が無ければ「出さない」(購入できるように見せない)
    //  ・出力: Builds/Production/OneMoreMile_v<番号>.aab / .apk / _build.txt。ストアへの上げ/公開はマスターが行う
    [MenuItem("Tools/2ndAction/Build Android Production (release, PRODUCTION ads, upload key)")]
    public static void BuildProduction()
    {
        string pks = System.Environment.GetEnvironmentVariable("OMM_UPLOAD_KEYSTORE");
        if (string.IsNullOrEmpty(pks) || !File.Exists(pks)) { Debug.LogError("BuildAndroid: production build refused - upload key not given (OMM_UPLOAD_KEYSTORE etc.)"); return; }
        BuildRelease(true);
    }

    static void BuildRelease(bool prodAds)
    {
        string defines = PlayerSettings.GetScriptingDefineSymbols(UnityEditor.Build.NamedBuildTarget.Android);
        if (defines.Contains("OMM_ADS_PROD")) { Debug.LogError("BuildAndroid: refused - OMM_ADS_PROD is written in PlayerSettings (it must only be added by BuildProduction for that build)"); return; }
        // 2026-11-19: 広告なしパスの検証の鍵(GooglePlayTangle)と定義(OMM_IAP_TANGLE)をそろえる。ProjectSettings はコミットしないので、
        //  鍵のファイルがあるのに定義が無い(ProjectSettings を戻した等)= 購入欄が黙って消える → 定義を足す。定義だけある = コンパイルできない → 止める
        bool hasTangleDefine = defines.Split(';').Contains(IapReceiptSetup.Define);
        if (hasTangleDefine && !IapReceiptSetup.TangleExists) { Debug.LogError($"BuildAndroid: refused - {IapReceiptSetup.Define} is set but {IapReceiptSetup.TanglePath} is missing (import the Google Play license key again)"); return; }
        if (!hasTangleDefine && IapReceiptSetup.TangleExists)
        {
            defines = defines + ";" + IapReceiptSetup.Define;
            PlayerSettings.SetScriptingDefineSymbols(UnityEditor.Build.NamedBuildTarget.Android, defines);
            Debug.Log($"BuildAndroid: {IapReceiptSetup.TanglePath} exists - added {IapReceiptSetup.Define} to the Android defines (no-ads pass purchase enabled)");
        }
        string outDir = prodAds ? "Builds/Production" : "Builds/ClosedTest";
        string prefix = prodAds ? "OneMoreMile_v" : "OneMoreMile_ct";
        // AdMob のアプリ ID を設定へ(テスト広告でも実際のアプリ ID)。2026-10-26: 同じ起動の中で ID を書き換えた直後のビルドには
        // 古い ID が入った(APK の AndroidManifest で確認)→ 書き換えた時はビルドせず、もう一度実行してもらう
        if (MonetizationSetup.ApplyAndReport()) { Debug.LogError("BuildAndroid: the AdMob app id was just updated - run BuildClosedTest again (a fresh editor session picks it up)"); return; }
        // 2026-11-15(マスター): 本番用は、お知らせの一番新しい版(PatchNotesUi.Latest)= 今回の versionCode でなければ作らない
        if (prodAds && PatchNotesUi.Latest != PlayerSettings.Android.bundleVersionCode + 1)
        {
            Debug.LogError($"BuildAndroid: production build refused - the patch notes version ({PatchNotesUi.Latest}) does not match the next versionCode ({PlayerSettings.Android.bundleVersionCode + 1}). Update PatchNotesUi.Notes first.");
            return;
        }
        string oldStamp = PlayerSettings.bundleVersion; int oldCode = PlayerSettings.Android.bundleVersionCode;
        string stamp = System.DateTime.Now.ToString("yyyy-MM-dd HHmm");
        PlayerSettings.bundleVersion = stamp;
        PlayerSettings.Android.bundleVersionCode += 1;
        int code = PlayerSettings.Android.bundleVersionCode;
        PlayerSettings.Android.forceInternetPermission = true;
        NetPrefabBuilder.Build();
        Directory.CreateDirectory(outDir);

        string ks = System.Environment.GetEnvironmentVariable("OMM_UPLOAD_KEYSTORE");
        string ksPass = System.Environment.GetEnvironmentVariable("OMM_UPLOAD_KEYSTORE_PASS");
        string alias = System.Environment.GetEnvironmentVariable("OMM_UPLOAD_KEY_ALIAS");
        string aliasPass = System.Environment.GetEnvironmentVariable("OMM_UPLOAD_KEY_PASS");
        // 2026-11-01: Gradle が失敗すると Unity はログへ子プロセスの環境変数を全部書き出す(パスワードも)。
        // 値は上で読み取ったので、この Unity の環境からは消す(Gradle へは PlayerSettings 経由で渡る)
        System.Environment.SetEnvironmentVariable("OMM_UPLOAD_KEYSTORE_PASS", null);
        System.Environment.SetEnvironmentVariable("OMM_UPLOAD_KEY_PASS", null);
        bool upload = !string.IsNullOrEmpty(ks) && File.Exists(ks) && !string.IsNullOrEmpty(ksPass) && !string.IsNullOrEmpty(alias) && !string.IsNullOrEmpty(aliasPass);
        if (!upload) Debug.LogWarning("BuildAndroid: no upload key given (OMM_UPLOAD_KEYSTORE etc.) - building a debug-signed APK only (cannot be uploaded to Google Play)");

        bool wasCustom = PlayerSettings.Android.useCustomKeystore, wasAab = EditorUserBuildSettings.buildAppBundle, wasSplit = PlayerSettings.Android.splitApplicationBinary;
        string wasKs = PlayerSettings.Android.keystoreName, wasAlias = PlayerSettings.Android.keyaliasName;
        var outputs = new System.Collections.Generic.List<string>();
        if (prodAds) PlayerSettings.SetScriptingDefineSymbols(UnityEditor.Build.NamedBuildTarget.Android, defines + ";OMM_ADS_PROD");
        try
        {
            if (upload)
            {
                PlayerSettings.Android.useCustomKeystore = true;
                PlayerSettings.Android.keystoreName = ks; PlayerSettings.Android.keystorePass = ksPass;
                PlayerSettings.Android.keyaliasName = alias; PlayerSettings.Android.keyaliasPass = aliasPass;
            }
            else PlayerSettings.Android.useCustomKeystore = false;
            using (new BrandSplashSetup.AndroidScope())
            {
                if (upload)
                {
                    EditorUserBuildSettings.buildAppBundle = true; PlayerSettings.Android.splitApplicationBinary = true; // base を 200MB 未満に(Play の上限)
                    string aab = $"{outDir}/{prefix}{code}.aab";
                    var r1 = BuildPipeline.BuildPlayer(EditorBuildSettings.scenes, aab, BuildTarget.Android, BuildOptions.None);
                    Debug.Log("BuildAndroid: " + (prodAds ? "production" : "closed test") + " aab result=" + r1.summary.result + " size=" + r1.summary.totalSize + " path=" + aab);
                    outputs.Add($"aab={aab} result={r1.summary.result}");
                }
                EditorUserBuildSettings.buildAppBundle = false; PlayerSettings.Android.splitApplicationBinary = false;
                string apk = $"{outDir}/{prefix}{code}{(upload ? "" : "_debugsigned")}.apk";
                var r2 = BuildPipeline.BuildPlayer(EditorBuildSettings.scenes, apk, BuildTarget.Android, BuildOptions.None);
                Debug.Log("BuildAndroid: " + (prodAds ? "production" : "closed test") + " apk result=" + r2.summary.result + " size=" + r2.summary.totalSize + " path=" + apk);
                outputs.Add($"apk={apk} result={r2.summary.result}");
            }
        }
        finally
        {
            if (prodAds) PlayerSettings.SetScriptingDefineSymbols(UnityEditor.Build.NamedBuildTarget.Android, defines); // 本番広告の定義は必ず外す
            PlayerSettings.Android.useCustomKeystore = wasCustom;
            if (upload)
            {
                // 鍵を設定した時だけ戻す(触っていない時に空を書き戻すと ProjectSettings に '{inproject}: ' と書かれるため)
                PlayerSettings.Android.keystoreName = wasKs; PlayerSettings.Android.keyaliasName = wasAlias;
                PlayerSettings.Android.keystorePass = ""; PlayerSettings.Android.keyaliasPass = "";
                ScrubGradleSigningPasswords();
            }
            EditorUserBuildSettings.buildAppBundle = wasAab; PlayerSettings.Android.splitApplicationBinary = wasSplit;
            // 2026-11-15: 本番用が失敗した時は番号を使わない(作り直しても、お知らせの版と同じ番号のまま)
            if (prodAds && (outputs.Count == 0 || outputs.Exists(o => !o.EndsWith("result=Succeeded"))))
            {
                PlayerSettings.Android.bundleVersionCode = oldCode; PlayerSettings.bundleVersion = oldStamp;
                Debug.LogError($"BuildAndroid: production build did not succeed - versionCode restored to {oldCode} (the next try uses {oldCode + 1} again)");
            }
            AssetDatabase.SaveAssets();
        }
        // 使った設定の記録(パスワードは書かない)
        var info = new System.Text.StringBuilder();
        info.AppendLine($"versionCode={code} versionName={stamp}");
        info.AppendLine($"developmentBuild=false debuggable=false");
        info.AppendLine($"unity={Application.unityVersion}"); // 2026-12-05: verify_closedtest.ps1 が ProjectVersion.txt の版と比べる
        info.AppendLine(prodAds ? "adsProfile=PRODUCTION (real ad units)" : "adsProfile=test (Google test ad units; production units are NOT used)");
        info.AppendLine($"admobAppId={MonetizationSetup.ProdAndroidAppId}");
        info.AppendLine(prodAds ? $"interstitialUnit={MonetizationConfig.ProdInterstitialUnit} rewardedUnit={MonetizationConfig.ProdRewardedUnit}"
                                : $"interstitialUnit={MonetizationConfig.TestInterstitialUnit} rewardedUnit={MonetizationConfig.TestRewardedUnit}");
        info.AppendLine($"defines={defines}{(prodAds ? ";OMM_ADS_PROD (this build only)" : "")}");
        info.AppendLine($"noAdsPass={(defines.Contains("OMM_IAP_TANGLE") ? "purchase enabled" : "hidden in release (no receipt validation yet)")}");
        info.AppendLine($"signing={(upload ? "upload key (" + Path.GetFileName(ks) + ", alias set)" : "debug key - NOT uploadable")}");
        foreach (var o in outputs) info.AppendLine(o);
        File.WriteAllText($"{outDir}/{prefix}{code}_build.txt", info.ToString());
        Debug.Log("BuildAndroid: " + (prodAds ? "production" : "closed test") + " build info: " + info.ToString().Replace(System.Environment.NewLine, " | "));
    }

    // 製品版と同じ中身の確認用 APK(2026-11-03): クローズドテストの製品版と同じ設定(Development なし、テスト広告、同じ定義)に
    // OMM_RELEASE_PROBE だけを足す(ReleaseSpawnProbe / ReleaseRunProbe が動く)。デバッグ鍵、配らない(エミュレーターの試験用)。
    // versionCode / versionName は変えない。定義は PlayerSettings に書かず、このビルドにだけ渡す(配布用のビルドへ混ざらない)
    [MenuItem("Tools/2ndAction/Build Android Release Probe (emulator only, debug key)")]
    public static void BuildReleaseProbeApk()
    {
        string defines = PlayerSettings.GetScriptingDefineSymbols(UnityEditor.Build.NamedBuildTarget.Android);
        if (defines.Contains("OMM_ADS_PROD")) { Debug.LogError("BuildAndroid: release probe refused - OMM_ADS_PROD (production ads) is defined"); return; }
        const string apk = "Builds/ReleaseProbe/OneMoreMile_releaseprobe_debugsigned.apk";
        Directory.CreateDirectory(Path.GetDirectoryName(apk));
        bool wasCustom = PlayerSettings.Android.useCustomKeystore, wasAab = EditorUserBuildSettings.buildAppBundle, wasSplit = PlayerSettings.Android.splitApplicationBinary;
        try
        {
            PlayerSettings.Android.useCustomKeystore = false;
            EditorUserBuildSettings.buildAppBundle = false; PlayerSettings.Android.splitApplicationBinary = false;
            PlayerSettings.Android.forceInternetPermission = true;
            NetPrefabBuilder.Build();
            using (new BrandSplashSetup.AndroidScope())
            {
                var opts = new BuildPlayerOptions
                {
                    scenes = System.Array.ConvertAll(System.Array.FindAll(EditorBuildSettings.scenes, s => s.enabled), s => s.path),
                    locationPathName = apk,
                    target = BuildTarget.Android,
                    options = BuildOptions.None,
                    extraScriptingDefines = new[] { "OMM_RELEASE_PROBE" },
                };
                var r = BuildPipeline.BuildPlayer(opts);
                Debug.Log($"BuildAndroid: release probe apk result={r.summary.result} size={r.summary.totalSize} path={apk} defines={defines};OMM_RELEASE_PROBE versionCode={PlayerSettings.Android.bundleVersionCode} (unchanged)");
            }
        }
        finally
        {
            PlayerSettings.Android.useCustomKeystore = wasCustom;
            EditorUserBuildSettings.buildAppBundle = wasAab; PlayerSettings.Android.splitApplicationBinary = wasSplit;
            AssetDatabase.SaveAssets();
        }
    }

    // Unity は書き出した Gradle の launcher/build.gradle に storePassword / keyPassword をそのまま書く(Library/Bee の中)。
    // ビルドが終わったら(成功でも失敗でも)空にする。次のビルドでは Unity が毎回書き直す
    // 2026-11-02: 1段ずつたどり、Gradle の出力(build / .gradle / .cxx)には入らない。消えたフォルダ・読めないファイルがあっても残りを続ける
    // (ここで例外を出すと finally の残りの復元が飛ぶ)
    static void ScrubGradleSigningPasswords()
    {
        const string root = "Library/Bee/Android/Prj";
        if (!Directory.Exists(root)) return;
        var rx = new System.Text.RegularExpressions.Regex(@"(?m)^(\s*(?:storePassword|keyPassword)\s+)(['""]).*?\2\s*$");
        int n = 0;
        var dirs = new System.Collections.Generic.Stack<string>();
        dirs.Push(root);
        while (dirs.Count > 0)
        {
            string d = dirs.Pop();
            string[] files, subs;
            try { files = Directory.GetFiles(d, "build.gradle"); subs = Directory.GetDirectories(d); }
            catch (DirectoryNotFoundException) { continue; }
            catch (System.Exception e) { Debug.LogWarning("BuildAndroid: could not read folder " + d + " (" + e.GetType().Name + ")"); continue; }
            foreach (var s in subs)
            {
                string name = Path.GetFileName(s);
                if (name != "build" && name != ".gradle" && name != ".cxx") dirs.Push(s);
            }
            foreach (var f in files)
            {
                try
                {
                    string s = File.ReadAllText(f);
                    string t = rx.Replace(s, "$1''");
                    if (t != s) { File.WriteAllText(f, t); n++; }
                }
                catch (System.Exception e) when (e is FileNotFoundException || e is DirectoryNotFoundException) { }
                catch (System.Exception e) { Debug.LogWarning("BuildAndroid: could not clear signing passwords in " + f + " (" + e.GetType().Name + ")"); }
            }
        }
        Debug.Log("BuildAndroid: cleared signing passwords from " + n + " gradle file(s)");
    }

    // 容量の調査(2026-10-18): 番号を進めずに、指定の場所へ APK / AAB を作る(比較用。配布しない)
    //   -executeMethod BuildAndroid.BuildProbe -probeOut Builds/SizeProbe/x.apk|x.aab
    public static void BuildProbe()
    {
        string outPath = "Builds/SizeProbe/probe.apk";
        var a = System.Environment.GetCommandLineArgs();
        for (int i = 0; i < a.Length - 1; i++) if (a[i] == "-probeOut") outPath = a[i + 1];
        Directory.CreateDirectory(Path.GetDirectoryName(outPath));
        bool aab = outPath.EndsWith(".aab");
        bool was = EditorUserBuildSettings.buildAppBundle;
        // 2026-10-25 v1.0 容量監査: -probeSplit 1 = Split Application Binary(AAB の中身を install-time asset pack へ分ける。
        // Google Play は base モジュールのダウンロードを 200MB までしか受け付けないため、ストアの AAB はこれが要る)
        bool split = false;
        for (int i = 0; i < a.Length - 1; i++) if (a[i] == "-probeSplit") split = a[i + 1] == "1";
        bool wasSplit = PlayerSettings.Android.splitApplicationBinary;
        PlayerSettings.Android.forceInternetPermission = true;
        NetPrefabBuilder.Build();
        try
        {
            EditorUserBuildSettings.buildAppBundle = aab;
            if (split) PlayerSettings.Android.splitApplicationBinary = true;
            using var splash = new BrandSplashSetup.AndroidScope();
            var report = BuildPipeline.BuildPlayer(EditorBuildSettings.scenes, outPath, BuildTarget.Android, BuildOptions.Development);
            Debug.Log("BuildAndroid: probe result=" + report.summary.result + " size=" + report.summary.totalSize + " path=" + report.summary.outputPath + " split=" + split);
        }
        finally { EditorUserBuildSettings.buildAppBundle = was; PlayerSettings.Android.splitApplicationBinary = wasSplit; AssetDatabase.SaveAssets(); }
    }
}
