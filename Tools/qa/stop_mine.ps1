# 2026-11-29: 自分が起動した試験(指定の文字列をコマンドラインに含む bash と、試験版 OneMoreMile.exe)だけを PID で止める
param([string[]]$patterns)
$procs = Get-CimInstance Win32_Process | Where-Object {
  $c = $_.CommandLine
  if (-not $c -or $_.ProcessId -eq $PID) { return $false }  # 自分自身(この PowerShell)は止めない
  if ($_.Name -eq 'OneMoreMile.exe' -and $c -match 'WindowsDevSandbox') { return $true }
  foreach ($p in $patterns) { if ($c -like "*$p*") { return $true } }
  return $false
}
foreach ($p in $procs) { try { Stop-Process -Id $p.ProcessId -Force -ErrorAction Stop; "stopped $($p.ProcessId) $($p.Name)" } catch { "skip $($p.ProcessId)" } }
