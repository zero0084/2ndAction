# 2026-12-06: 指定の PID のゲームの窓を、物理の画素の (X,Y) に、描画の範囲が W x H になるように置いて最前面にする。
#  Tools/net/winrect.ps1 は「システムの DPI」基準(SetProcessDPIAware)なので、画面の拡大が違うモニター(主 125% / 外部 100%)では座標がずれる
#  → ここでは Per-Monitor V2 で物理の画素のまま扱う。出力: "left top width height"(描画の範囲、物理の画素)
param([int]$procId, [int]$x = 0, [int]$y = 0, [int]$w = 960, [int]$h = 540)
Add-Type @"
using System;
using System.Runtime.InteropServices;
public static class WinRect2 {
  [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; }
  [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }
  [DllImport("user32.dll")] public static extern bool SetProcessDpiAwarenessContext(IntPtr v);
  [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint f);
  [DllImport("user32.dll")] public static extern bool GetClientRect(IntPtr h, out RECT r);
  [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
  [DllImport("user32.dll")] public static extern bool ClientToScreen(IntPtr h, ref POINT p);
}
"@
[void][WinRect2]::SetProcessDpiAwarenessContext([IntPtr](-4))
$p = Get-Process -Id $procId -ErrorAction Stop
$hw = $p.MainWindowHandle
if ($hw -eq [IntPtr]::Zero) { Write-Output "nowindow"; exit 1 }
for ($i = 0; $i -lt 3; $i++) {
  # 枠の分を足して、描画の範囲が w x h になるように(枠なしの窓なら同じ)
  $wr = New-Object WinRect2+RECT; [void][WinRect2]::GetWindowRect($hw, [ref]$wr)
  $cr = New-Object WinRect2+RECT; [void][WinRect2]::GetClientRect($hw, [ref]$cr)
  $pt = New-Object WinRect2+POINT; [void][WinRect2]::ClientToScreen($hw, [ref]$pt)
  $bx = ($wr.R - $wr.L) - ($cr.R - $cr.L); $by = ($wr.B - $wr.T) - ($cr.B - $cr.T)
  $ox = $pt.X - $wr.L; $oy = $pt.Y - $wr.T
  [void][WinRect2]::SetWindowPos($hw, [IntPtr](-1), $x - $ox, $y - $oy, $w + $bx, $h + $by, 0x0040)  # HWND_TOPMOST, SWP_SHOWWINDOW
  Start-Sleep -Milliseconds 400
  $cr = New-Object WinRect2+RECT; [void][WinRect2]::GetClientRect($hw, [ref]$cr)
  $pt = New-Object WinRect2+POINT; [void][WinRect2]::ClientToScreen($hw, [ref]$pt)
  if ($pt.X -eq $x -and $pt.Y -eq $y -and ($cr.R - $cr.L) -eq $w -and ($cr.B - $cr.T) -eq $h) { break }
}
Write-Output "$($pt.X) $($pt.Y) $($cr.R - $cr.L) $($cr.B - $cr.T)"
