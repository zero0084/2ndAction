using UnityEngine;

// Shared raw touch/mouse tap-down detector that bypasses the
// EventSystem/Button pipeline entirely. Extracted from RewardCardSequence
// (which needed this as a "belt-and-suspenders" backup because taps
// weren't always reliably delivered through Button.onClick on this
// project's target devices) so DeckEditUI can use the same trick as its
// only path, not just a backup - see DeckEditUI.Update for why it can't
// safely run both at once.
public static class TouchInputUtil
{
#if UNITY_EDITOR || DEVELOPMENT_BUILD
    // 自動テスト(2026-12-11 -qaGuide): DebugTapFrame のフレームだけ、DebugTapPos(画面の画素・左下が原点)をタップしたことにする
    public static Vector2 DebugTapPos; public static int DebugTapFrame = -1;
#endif
    public static bool TryGetTapPosition(out Vector2 position)
    {
        if (LoadingScreen.BlocksInput) { position = Vector2.zero; return false; } // 読み込み中/直後のタップは次の画面へ通さない(2026-10-11)
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        if (DebugTapFrame == Time.frameCount) { position = DebugTapPos; return true; }
#endif
        if (Input.GetMouseButtonDown(0))
        {
            position = Input.mousePosition;
            return true;
        }
        if (Input.touchCount > 0 && Input.GetTouch(0).phase == TouchPhase.Began)
        {
            position = Input.GetTouch(0).position;
            return true;
        }
        // ゲームパッド/キーボードの決定: フォーカスの中心を叩いたことにする(2026-10-06)
        if (PadNav.TakeVirtualTap(out position)) return true;
        position = Vector2.zero;
        return false;
    }
}
