using UnityEditor;
using UnityEditor.Build.Player;
using UnityEngine;

// リリース版(DEVELOPMENT_BUILD なし)のスクリプトだけをコンパイルして、通るか / 開発用の機能が入っていないかを確かめる(2026-10-02)。
// "Unity.exe -batchmode -projectPath ... -executeMethod ReleaseCompileCheck.Run -quit"
// 出力: Builds/ReleaseCompileCheck/ (Assembly-CSharp.dll)。開発用の型(DebugPanel/EndgameDebug等)が含まれていないことは呼び出し側で調べる。
// 2026-12-11 初回アップデート: Windows だけでは AdMob/課金のコード(UNITY_ANDROID && OMM_ADMOB / UNITY_IOS の中)がコンパイルされない
//  → RunAll で Windows・Android(本番 AAB と同じ追加の定義)・iOS の3つを確かめる。出力 Builds/ReleaseCompileCheck{,Android,Ios}/
public static class ReleaseCompileCheck
{
    public static void Run() => EditorApplication.Exit(Compile("Windows", BuildTarget.StandaloneWindows64, BuildTargetGroup.Standalone, null, "Builds/ReleaseCompileCheck") ? 0 : 1);

    public static void RunAll()
    {
        bool w = Compile("Windows", BuildTarget.StandaloneWindows64, BuildTargetGroup.Standalone, null, "Builds/ReleaseCompileCheck");
        // 本番 AAB(BuildAndroid.BuildProduction)と同じ追加の定義(OneMoreMile_v468_build.txt の defines)
        bool a = Compile("Android", BuildTarget.Android, BuildTargetGroup.Android, new[] { "OMM_ADMOB", "OMM_UNITY_IAP", "OMM_IAP_TANGLE", "OMM_ADS_PROD" }, "Builds/ReleaseCompileCheckAndroid");
        // iOS(Unity Cloud のビルドと同じく追加の定義なし。AdMob は UNITY_IOS で入る)
        bool i = Compile("iOS", BuildTarget.iOS, BuildTargetGroup.iOS, new[] { "OMM_ADS_PROD" }, "Builds/ReleaseCompileCheckIos");
        Debug.Log($"[ReleaseCompileCheck] ALL windows={(w ? "OK" : "FAILED")} android={(a ? "OK" : "FAILED")} ios={(i ? "OK" : "FAILED")}");
        EditorApplication.Exit(w && a && i ? 0 : 1);
    }

    static bool Compile(string label, BuildTarget target, BuildTargetGroup group, string[] extraDefines, string outDir)
    {
        var settings = new ScriptCompilationSettings
        {
            target = target,
            group = group,
            options = ScriptCompilationOptions.None, // DEVELOPMENT_BUILD を定義しない
        };
        if (extraDefines != null) settings.extraScriptingDefines = extraDefines;
        var result = PlayerBuildInterface.CompilePlayerScripts(settings, outDir);
        int n = result.assemblies != null ? result.assemblies.Count : 0;
        Debug.Log($"[ReleaseCompileCheck] {label}: compiled assemblies={n}: {(n > 0 ? string.Join(", ", result.assemblies) : "(none - compile failed)")}");
        return n > 0;
    }
}
