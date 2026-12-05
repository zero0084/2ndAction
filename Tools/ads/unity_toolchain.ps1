# プロジェクトが指定する Unity と、その Android ビルド用ツールの場所を決める(2026-12-05)。
# build_closedtest.ps1 / verify_closedtest.ps1 が読み込む(. で取り込む)。パスワードは扱わない。
#
#  ・Unity の版は Unity\2ndAction\ProjectSettings\ProjectVersion.txt の m_EditorVersion から読む(スクリプトに版を書かない)
#  ・その版の Unity.exe だけを使う。見つからない・版が違う時は止める(別の版へ切り替えない)
#    Unity.exe の ProductVersion(例 6000.6.10f1_40e81493c67d)を ProjectVersion.txt の版・リビジョンと比べる
#  ・Android のツールは、その Unity に付属の物(SDK / NDK / OpenJDK)を使う。Unity の設定で外部の SDK を指定していない前提
#    (2026-12-05 時点で外部指定なし = レジストリの Unity Editor 5.x に AndroidSdkRoot 等が無い)
#  ・Unity の探し場所: Unity Hub の既定(Program Files\Unity\Hub\Editor\<版>)と、Hub の追加のインストール先
#    (%APPDATA%\UnityHub\secondaryInstallPath.json)。環境変数 OMM_UNITY_EDITORS_DIR を置くと、そこ「だけ」を探す(試験用)
#
# 使い方: . (Join-Path $PSScriptRoot 'unity_toolchain.ps1'); $tc = Get-OmmToolchain -ProjectDir <Unity プロジェクト>
#   $tc.Problems が空なら全部そろっている。空でなければ、その一覧を見せて止める

function Get-OmmProjectUnityVersion([string]$ProjectDir) {
    $pv = Join-Path $ProjectDir 'ProjectSettings\ProjectVersion.txt'
    if (-not (Test-Path -LiteralPath $pv)) { return @{ Error = "ProjectVersion.txt がありません: $pv" } }
    $t = [IO.File]::ReadAllText($pv)
    $v = [regex]::Match($t, '(?m)^m_EditorVersion:\s*(\S+)\s*$').Groups[1].Value
    $r = [regex]::Match($t, '(?m)^m_EditorVersionWithRevision:\s*\S+\s*\(([0-9a-f]+)\)').Groups[1].Value
    if (-not $v) { return @{ Error = "ProjectVersion.txt から m_EditorVersion を読めませんでした: $pv" } }
    return @{ Version = $v; Revision = $r; File = $pv }
}

function Get-OmmUnityEditorRoots {
    if ($env:OMM_UNITY_EDITORS_DIR) { return , @($env:OMM_UNITY_EDITORS_DIR) }
    $roots = New-Object Collections.Generic.List[string]
    foreach ($pf in @($env:ProgramFiles, $env:ProgramW6432) | Where-Object { $_ } | Select-Object -Unique) { $roots.Add((Join-Path $pf 'Unity\Hub\Editor')) }
    $sec = Join-Path $env:APPDATA 'UnityHub\secondaryInstallPath.json'
    if (Test-Path -LiteralPath $sec) {
        try { $p = (Get-Content -LiteralPath $sec -Raw | ConvertFrom-Json); if ($p -is [string] -and $p.Trim()) { $roots.Add($p.Trim()) } } catch { }
    }
    return , ($roots | Select-Object -Unique)
}

# 1つの道具を確かめて、あれば場所を返す(無ければ問題の一覧へ足す)
function Test-OmmTool([Collections.Generic.List[string]]$problems, [string]$label, [string]$path, [switch]$Dir) {
    $ok = if ($Dir) { $path -and (Test-Path -LiteralPath $path -PathType Container) } else { $path -and (Test-Path -LiteralPath $path -PathType Leaf) }
    if (-not $ok) { $problems.Add("$label が見つかりません: $path"); return $null }
    return $path
}

# 版の文字列(36.0.0 など)を比べられる形に
function ConvertTo-OmmVersionKey([string]$s) {
    $parts = [regex]::Matches($s, '\d+') | ForEach-Object { '{0:D6}' -f [int]$_.Value }
    return ($parts -join '.')
}

function Get-OmmToolchain([string]$ProjectDir, [int]$TargetApi = 0) {
    $problems = New-Object Collections.Generic.List[string]
    $tc = [ordered]@{ Version = $null; Revision = $null; EditorDir = $null; Unity = $null; AndroidPlayer = $null; Sdk = $null; Ndk = $null; NdkVersion = $null
        Jdk = $null; JdkVersion = $null; Java = $null; Keytool = $null; Jarsigner = $null; BuildTools = $null; Apksigner = $null; Aapt2 = $null; Bundletool = $null
        SearchedRoots = @(); Problems = $problems }

    $pv = Get-OmmProjectUnityVersion $ProjectDir
    if ($pv.Error) { $problems.Add($pv.Error); return [pscustomobject]$tc }
    $tc.Version = $pv.Version; $tc.Revision = $pv.Revision

    # 指定の版の Unity.exe を探す(版の名前のフォルダだけ。似た版・新しい版へは行かない)
    $roots = Get-OmmUnityEditorRoots
    $tc.SearchedRoots = $roots
    $found = $null
    foreach ($r in $roots) {
        $exe = Join-Path $r "$($pv.Version)\Editor\Unity.exe"
        if (Test-Path -LiteralPath $exe -PathType Leaf) { $found = $exe; break }
    }
    if (-not $found) {
        $installed = @(foreach ($r in $roots) { if (Test-Path -LiteralPath $r) { Get-ChildItem -LiteralPath $r -Directory -ErrorAction SilentlyContinue | ForEach-Object { $_.Name } } }) | Select-Object -Unique
        $problems.Add("プロジェクトが指定する Unity $($pv.Version) がインストールされていません(探した場所: $($roots -join ' / '))。" +
            "入っている版: $(if ($installed) { $installed -join ', ' } else { 'なし' })。Unity Hub で $($pv.Version) と Android Build Support(OpenJDK・Android SDK & NDK Tools を含む)を入れてください。別の版では作りません")
        return [pscustomobject]$tc
    }
    # 中身の版も確かめる(フォルダ名だけ合っていて中身が別の版、を防ぐ)
    $prod = (Get-Item -LiteralPath $found).VersionInfo.ProductVersion
    $want = if ($pv.Revision) { "$($pv.Version)_$($pv.Revision)" } else { $pv.Version }
    if (-not $prod -or -not ($prod -eq $want -or ((-not $pv.Revision) -and $prod.StartsWith($pv.Version + '_')))) {
        $problems.Add("Unity.exe の版が違います: $found は $prod(プロジェクトの指定は $want)")
        return [pscustomobject]$tc
    }
    $tc.Unity = $found
    $tc.EditorDir = Split-Path $found -Parent

    # Android のツール(Unity に付属の物)
    $and = Test-OmmTool $problems 'Android Build Support(AndroidPlayer)' (Join-Path $tc.EditorDir 'Data\PlaybackEngines\AndroidPlayer') -Dir
    $tc.AndroidPlayer = $and
    if ($problems.Count -gt 0) {
        $problems[$problems.Count - 1] += "(Unity Hub で $($pv.Version) に Android Build Support を追加してください)"
        return [pscustomobject]$tc
    }
    $tc.Jdk = Test-OmmTool $problems 'OpenJDK' (Join-Path $and 'OpenJDK') -Dir
    $tc.Java = Test-OmmTool $problems 'java.exe' (Join-Path $and 'OpenJDK\bin\java.exe')
    $tc.Keytool = Test-OmmTool $problems 'keytool.exe' (Join-Path $and 'OpenJDK\bin\keytool.exe')
    $tc.Jarsigner = Test-OmmTool $problems 'jarsigner.exe' (Join-Path $and 'OpenJDK\bin\jarsigner.exe')
    $rel = Join-Path $and 'OpenJDK\release'
    if (Test-Path -LiteralPath $rel) { $tc.JdkVersion = [regex]::Match([IO.File]::ReadAllText($rel), 'JAVA_VERSION="([^"]+)"').Groups[1].Value }

    $tc.Sdk = Test-OmmTool $problems 'Android SDK' (Join-Path $and 'SDK') -Dir
    $tc.Ndk = Test-OmmTool $problems 'Android NDK' (Join-Path $and 'NDK') -Dir
    $ndkProps = Join-Path $and 'NDK\source.properties'
    if (Test-Path -LiteralPath $ndkProps) { $tc.NdkVersion = [regex]::Match([IO.File]::ReadAllText($ndkProps), 'Pkg\.Revision\s*=\s*(\S+)').Groups[1].Value }
    elseif ($tc.Ndk -and (Test-Path -LiteralPath $tc.Ndk)) { $problems.Add("Android NDK の版の情報がありません: $ndkProps") }

    # build-tools: apksigner と aapt2 がそろっている一番新しい版(版の番号は Unity の更新で変わるので固定しない)
    $btRoot = Join-Path $and 'SDK\build-tools'
    $bt = $null
    if (Test-Path -LiteralPath $btRoot) {
        $bt = Get-ChildItem -LiteralPath $btRoot -Directory -ErrorAction SilentlyContinue |
            Where-Object { (Test-Path (Join-Path $_.FullName 'apksigner.bat')) -and (Test-Path (Join-Path $_.FullName 'aapt2.exe')) } |
            Sort-Object { ConvertTo-OmmVersionKey $_.Name } | Select-Object -Last 1
    }
    if ($bt) { $tc.BuildTools = $bt.FullName; $tc.Apksigner = Join-Path $bt.FullName 'apksigner.bat'; $tc.Aapt2 = Join-Path $bt.FullName 'aapt2.exe' }
    else { $problems.Add("Android SDK の build-tools(apksigner.bat と aapt2.exe)が見つかりません: $btRoot") }

    if ($TargetApi -gt 0) { [void](Test-OmmTool $problems "Android SDK の Platform API $TargetApi" (Join-Path $and "SDK\platforms\android-$TargetApi") -Dir) }

    # bundletool: Unity に付属の bundletool-all-<版>.jar(一番新しい物)
    $bk = Get-ChildItem -LiteralPath (Join-Path $and 'Tools') -Filter 'bundletool-all-*.jar' -ErrorAction SilentlyContinue | Sort-Object { ConvertTo-OmmVersionKey $_.Name } | Select-Object -Last 1
    if ($bk) { $tc.Bundletool = $bk.FullName } else { $problems.Add("bundletool(bundletool-all-*.jar)が見つかりません: $(Join-Path $and 'Tools')") }

    return [pscustomobject]$tc
}

# 鍵のファイルから、パスワードなしで証明書の SHA-256 だけ読む(JKS は中身の検証をせずに一覧を出せる。鍵そのものは読めない・何も変わらない)
# 2026-12-05: Unity 6000.6.10f1 の OpenJDK 17.0.21 は、入力を NUL にすると「ハンドルが無効です」で落ちる(17.0.18 では読めた)
#  → cmd の echo. で空の1行を渡す(パイプなら落ちない)。読めなければ $null(呼ぶ側で NG にする)
function Get-OmmKeystoreCertSha256([string]$Keytool, [string]$KeystorePath, [string]$Alias) {
    if (-not $Keytool -or -not (Test-Path -LiteralPath $KeystorePath)) { return $null }
    $ks = (Resolve-Path -LiteralPath $KeystorePath).Path
    $out = cmd /c "echo.| `"$Keytool`" -J-Duser.language=en -list -v -keystore `"$ks`" -alias `"$Alias`" 2>&1"
    $l = $out | Where-Object { $_ -match 'SHA256:\s*([0-9A-F:]{95})' } | Select-Object -First 1
    if ($l -and $l -match 'SHA256:\s*([0-9A-F:]{95})') { return $Matches[1] } else { return $null }
}

function Write-OmmToolchain($tc) {
    Write-Host "Unity        : $($tc.Version)$(if ($tc.Revision) { " ($($tc.Revision))" })  ← ProjectVersion.txt の指定"
    if ($tc.Unity) { Write-Host "Unity.exe    : $($tc.Unity)" }
    if ($tc.Jdk) { Write-Host "OpenJDK      : $($tc.Jdk)$(if ($tc.JdkVersion) { " ($($tc.JdkVersion))" })" }
    if ($tc.Sdk) { Write-Host "Android SDK  : $($tc.Sdk)" }
    if ($tc.Ndk) { Write-Host "Android NDK  : $($tc.Ndk)$(if ($tc.NdkVersion) { " ($($tc.NdkVersion))" })" }
    if ($tc.BuildTools) { Write-Host "build-tools  : $($tc.BuildTools)" }
    if ($tc.Bundletool) { Write-Host "bundletool   : $($tc.Bundletool)" }
    foreach ($p in $tc.Problems) { Write-Host "  NG   $p" -ForegroundColor Red }
}
