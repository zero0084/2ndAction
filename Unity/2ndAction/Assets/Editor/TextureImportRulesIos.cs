using System.Collections.Generic;
using UnityEditor;

// 2026-12-15 iOS の容量の最適化(Build 11、Docs/SizeOpt_2026-12-14/README.md「iOS」)。iPhone の取り込みの設定だけを決める。
// 調べて分かったこと: iOS は個別の設定が無く、自動の形式で ASTC 6x6(既定の圧縮)/ 4x4(高画質の指定)になっていて、Android(4x4 / 5x5)より軽い。
//   ・BossAnim を Android と同じ最大 1024 に縮める案 / ASTC 8x8 にする案は、iPhone の画面(ボス戦の拡大)での画質の基準を満たさず不採用。
//   ・画面での大きさがはっきり小さい絵だけ、最大の大きさを下げる(元の絵・Default・Android・Windows の設定には触らない)。
// 形式は今の iOS の自動の形式と同じ ASTC 6x6 のまま(最大の大きさだけ変える)。Unity Cloud の新しい取り込みでも、置けば自動で掛かる。
// 戻す時: 下の表から消して、その絵を Reimport(iPhone の個別設定を外す)。
public class TextureImportRulesIos : AssetPostprocessor
{
    const string Platform = "iPhone";

    // フォルダ → iPhone の最大の大きさ
    static readonly Dictionary<string, int> IosMax = new Dictionary<string, int>
    {
        // 1256px の分類アイコン 7 枚。表示はカードの幅の 13.5%(詳細の拡大でも約 50 単位 = iPhone で 60〜100px)、
        // デッキの欄 38 / 合成 34 単位。256px で表示の 2.5 倍以上。Android も 2026-10 から 256(TextureImportRules.AndroidMax)
        { "Assets/Resources/CardCategoryIcons/", 256 },
    };

    static bool Target(string path, out int max)
    {
        foreach (var kv in IosMax)
            if (path.StartsWith(kv.Key)) { max = kv.Value; return true; }
        max = 0; return false;
    }

    static bool Apply(TextureImporter ti, int max)
    {
        var p = ti.GetPlatformTextureSettings(Platform);
        if (p.overridden && p.format == TextureImporterFormat.ASTC_6x6 && p.maxTextureSize == max) return false;
        p.overridden = true;
        p.format = TextureImporterFormat.ASTC_6x6;
        p.maxTextureSize = max;
        ti.SetPlatformTextureSettings(p);
        return true;
    }

    void OnPreprocessTexture()
    {
        if (!Target(assetPath, out int max)) return;
        Apply((TextureImporter)assetImporter, max);
    }

    // すでに取り込み済みの手元のプロジェクトで、表の絵を掛け直す(変わる物だけ)
    [MenuItem("Tools/2ndAction/Apply iOS Texture Rules")]
    public static void ApplyAll()
    {
        int n = 0, all = 0;
        foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/Resources", "Assets/Art" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (!Target(path, out int max)) continue;
            all++;
            if (!(AssetImporter.GetAtPath(path) is TextureImporter ti)) continue;
            if (Apply(ti, max)) { ti.SaveAndReimport(); n++; }
        }
        UnityEngine.Debug.Log($"[TextureImportRulesIos] {n} of {all} textures re-imported");
    }
}
