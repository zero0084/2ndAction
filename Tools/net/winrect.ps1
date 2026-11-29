# 2026-11-29: 指定の PID のゲームの窓を左上 (X,Y) へ動かして最前面にし、描画の領域(クライアント)の画面上の位置と大きさを出す(録画の範囲)
#  使い方: powershell -File winrect.ps1 <pid> [x] [y]   出力: "left top width height"
param([int]$procId, [int]$x = 0, [int]$y = 0)
Add-Type @"
using System;
using System.Runtime.InteropServices;
public static class WinRect {
  [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; }
  [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }
  [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint f);
  [DllImport("user32.dll")] public static extern bool GetClientRect(IntPtr h, out RECT r);
  [DllImport("user32.dll")] public static extern bool ClientToScreen(IntPtr h, ref POINT p);
  [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
}
"@
[void][WinRect]::SetProcessDPIAware()
$p = Get-Process -Id $procId -ErrorAction Stop
$h = $p.MainWindowHandle
if ($h -eq [IntPtr]::Zero) { Write-Output "nowindow"; exit 1 }
[void][WinRect]::SetWindowPos($h, [IntPtr](-1), $x, $y, 0, 0, 0x0001 -bor 0x0040)  # HWND_TOPMOST, SWP_NOSIZE|SWP_SHOWWINDOW
Start-Sleep -Milliseconds 300
$r = New-Object WinRect+RECT; [void][WinRect]::GetClientRect($h, [ref]$r)
$pt = New-Object WinRect+POINT; [void][WinRect]::ClientToScreen($h, [ref]$pt)
Write-Output "$($pt.X) $($pt.Y) $($r.R - $r.L) $($r.B - $r.T)"
