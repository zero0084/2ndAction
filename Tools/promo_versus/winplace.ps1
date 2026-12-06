# 2026-12-06: コマンドラインに $match を含む OneMoreMile.exe の窓を待って、物理の画素の (X,Y) に描画の範囲 W x H で置き、最前面にする。
#  bash の「"$EXE" ... &」の直後の /proc/<pid>/winpid は exec 前の仮の PID のことがある(本番の 1 回目で P2〜P4 の配置が失敗)
#  → 起動したゲームを本物の PID(コマンドラインの -logFile のファイル名)で探す。混在 DPI のため Per-Monitor V2 で扱う
#  出力: "<pid> left top width height"(描画の範囲、物理の画素)。見つからない時は "nowindow"
param([string]$match, [int]$x = 0, [int]$y = 0, [int]$w = 960, [int]$h = 540, [int]$timeoutSec = 60)
Add-Type @"
using System;
using System.Runtime.InteropServices;
public static class WinPlace {
  [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; }
  [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }
  [DllImport("user32.dll")] public static extern bool SetProcessDpiAwarenessContext(IntPtr v);
  [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint f);
  [DllImport("user32.dll")] public static extern bool GetClientRect(IntPtr h, out RECT r);
  [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
  [DllImport("user32.dll")] public static extern bool ClientToScreen(IntPtr h, ref POINT p);
}
"@
[void][WinPlace]::SetProcessDpiAwarenessContext([IntPtr](-4))
$deadline = (Get-Date).AddSeconds($timeoutSec)
$hw = [IntPtr]::Zero; $procId = 0
while ((Get-Date) -lt $deadline) {
  $c = Get-CimInstance Win32_Process -Filter "Name='OneMoreMile.exe'" | Where-Object { $_.CommandLine -and $_.CommandLine.Contains($match) } | Select-Object -First 1
  if ($c) {
    $p = Get-Process -Id $c.ProcessId -ErrorAction SilentlyContinue
    if ($p -and $p.MainWindowHandle -ne [IntPtr]::Zero) { $hw = $p.MainWindowHandle; $procId = $p.Id; break }
  }
  Start-Sleep -Milliseconds 300
}
if ($hw -eq [IntPtr]::Zero) { Write-Output "nowindow"; exit 1 }
for ($i = 0; $i -lt 5; $i++) {
  $wr = New-Object WinPlace+RECT; [void][WinPlace]::GetWindowRect($hw, [ref]$wr)
  $cr = New-Object WinPlace+RECT; [void][WinPlace]::GetClientRect($hw, [ref]$cr)
  $pt = New-Object WinPlace+POINT; [void][WinPlace]::ClientToScreen($hw, [ref]$pt)
  $bx = ($wr.R - $wr.L) - ($cr.R - $cr.L); $by = ($wr.B - $wr.T) - ($cr.B - $cr.T)
  $ox = $pt.X - $wr.L; $oy = $pt.Y - $wr.T
  [void][WinPlace]::SetWindowPos($hw, [IntPtr](-1), $x - $ox, $y - $oy, $w + $bx, $h + $by, 0x0040)  # HWND_TOPMOST, SWP_SHOWWINDOW
  Start-Sleep -Milliseconds 400
  $cr = New-Object WinPlace+RECT; [void][WinPlace]::GetClientRect($hw, [ref]$cr)
  $pt = New-Object WinPlace+POINT; [void][WinPlace]::ClientToScreen($hw, [ref]$pt)
  if ($pt.X -eq $x -and $pt.Y -eq $y -and ($cr.R - $cr.L) -eq $w -and ($cr.B - $cr.T) -eq $h) { break }
}
Write-Output "$procId $($pt.X) $($pt.Y) $($cr.R - $cr.L) $($cr.B - $cr.T)"
