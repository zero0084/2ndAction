#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using UnityEngine;

// 2026-12-06 宣伝動画の撮影用(開発版 / 撮影用ビルドだけ。製品版には入らない)。
// マスターの希望「宣伝動画では死神は㊙(遊ぶ人へのサプライズ)」→ 編集で死神の絵に「㊙」の判子を重ねるため、
// -capReaperPos を付けて起動した時だけ、画面に映っている死神(ReaperBase)の絵の範囲を 1 秒に 15 回ログへ出す。
//   [NETTEST] utc=HH:mm:ss.fff REAPERPOS sw=<画面の幅> sh=<高さ> n=<数> r=<x0>,<y0>,<x1>,<y1>;...(左上が原点の画素。映っていない時は n=0)
// ゲームの動きは何も変えない(読むだけ)。
public class CaptureReaperTracker : MonoBehaviour
{
    const float Interval = 1f / 15f;
    float next;
    bool wasVisible;
    readonly System.Text.StringBuilder sb = new System.Text.StringBuilder(256);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (Array.IndexOf(Environment.GetCommandLineArgs(), "-capReaperPos") < 0) return;
        var go = new GameObject("CaptureReaperTracker");
        DontDestroyOnLoad(go);
        go.AddComponent<CaptureReaperTracker>();
        Debug.Log("[NETTEST] REAPERPOS tracker on");
    }

    void LateUpdate()
    {
        float now = Time.unscaledTime;
        if (now < next) return;
        next = now + Interval;
        Camera cam = Camera.main;
        if (cam == null) return;
        var reapers = FindObjectsByType<ReaperBase>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        sb.Clear();
        int n = 0;
        foreach (var rp in reapers)
        {
            if (rp == null || !rp.gameObject.activeInHierarchy) continue; // JOIN の死神は分身(NetCombat が ReaperBase を止める = enabled false)なので、物が出ているかで見る
            bool any = false; Bounds b = default;
            foreach (var sr in rp.GetComponentsInChildren<SpriteRenderer>(false))
            {
                if (!sr.enabled || sr.sprite == null || sr.color.a < 0.05f) continue;
                if (!any) { b = sr.bounds; any = true; } else b.Encapsulate(sr.bounds);
            }
            if (!any) continue;
            Vector3 a = cam.WorldToScreenPoint(b.min), c = cam.WorldToScreenPoint(b.max);
            float x0 = Mathf.Min(a.x, c.x), x1 = Mathf.Max(a.x, c.x);
            float y0 = Screen.height - Mathf.Max(a.y, c.y), y1 = Screen.height - Mathf.Min(a.y, c.y);
            if (x1 < 0 || y1 < 0 || x0 > Screen.width || y0 > Screen.height) continue; // 画面の外
            if (n > 0) sb.Append(';');
            sb.Append(Mathf.RoundToInt(x0)).Append(',').Append(Mathf.RoundToInt(y0)).Append(',')
              .Append(Mathf.RoundToInt(x1)).Append(',').Append(Mathf.RoundToInt(y1));
            n++;
        }
        if (n == 0 && !wasVisible) return; // 映っていない間は、消えた最初の 1 回だけ出す
        wasVisible = n > 0;
        Debug.Log($"[NETTEST] utc={DateTime.UtcNow:HH:mm:ss.fff} REAPERPOS sw={Screen.width} sh={Screen.height} n={n} r={sb}");
    }
}
#endif
