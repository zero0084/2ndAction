using System.IO;
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEditor.iOS.Xcode;
using UnityEngine;

// 2026-12-05(マスター依頼: 12/12 の公開は iPhone 専用): 書き出した Xcode プロジェクトを iPhone 専用にそろえる。
//  ・IosVersion がビルドの間だけ PlayerSettings.iOS.targetDevice = iPhoneOnly にしている(ProjectSettings はコミットしないため)。
//    念のため、書き出した後の Xcode プロジェクトでも、すべてのターゲットの TARGETED_DEVICE_FAMILY を "1"(iPhone)にする。
//  ・Info.plist にも UIDeviceFamily = [1] を明示する(Xcode も TARGETED_DEVICE_FAMILY から同じ値を入れる)。
//  ・iPad にも出す時は IosVersion.IPhoneOnly = false にする(ここは何もしなくなる)。
//  ・iOS 以外(Android / Windows)のビルドでは何もしない。
public static class IosDeviceFamily
{
    public const string IPhoneFamily = "1";

    [PostProcessBuild(2)]
    public static void OnPostProcessBuild(BuildTarget target, string pathToBuiltProject)
    {
        if (target != BuildTarget.iOS || !IosVersion.IPhoneOnly) return;

        string projPath = PBXProject.GetPBXProjectPath(pathToBuiltProject);
        var proj = new PBXProject();
        proj.ReadFromFile(projPath);
        string[] targets = { proj.GetUnityMainTargetGuid(), proj.GetUnityFrameworkTargetGuid() };
        foreach (string t in targets)
            if (!string.IsNullOrEmpty(t)) proj.SetBuildProperty(t, "TARGETED_DEVICE_FAMILY", IPhoneFamily);
        proj.WriteToFile(projPath);

        // 上の 2 つ以外(テスト用ターゲットなど)に "1,2" が残っていても、文字列で 1 にそろえる
        string pbx = File.ReadAllText(projPath);
        string fixedPbx = System.Text.RegularExpressions.Regex.Replace(pbx, @"TARGETED_DEVICE_FAMILY = ""?[0-9,]+""?;", "TARGETED_DEVICE_FAMILY = " + IPhoneFamily + ";");
        if (fixedPbx != pbx) File.WriteAllText(projPath, fixedPbx);

        string plistPath = Path.Combine(pathToBuiltProject, "Info.plist");
        var plist = new PlistDocument();
        plist.ReadFromFile(plistPath);
        var arr = plist.root.CreateArray("UIDeviceFamily"); // 既にあれば置き換わる
        arr.AddInteger(1);
        plist.WriteToFile(plistPath);

        Debug.Log("[IosDeviceFamily] iPhone only: TARGETED_DEVICE_FAMILY = 1, Info.plist UIDeviceFamily = [1]");
    }
}
