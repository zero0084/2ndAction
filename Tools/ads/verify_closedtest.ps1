# クローズドテスト用の AAB / APK を確かめる(2026-11-01)。パスワードは要らない。
#  ・ファイルがあるか / 大きさ
#  ・署名: AAB は jarsigner、APK は apksigner で検証し、証明書の SHA-256 を鍵のファイルの証明書と比べる
#  ・Target API(targetSdkVersion)/ minSdk / versionCode / versionName / debuggable
# 使い方:
#   powershell -ExecutionPolicy Bypass -File Tools\ads\verify_closedtest.ps1 -VersionCode 417 -Keystore "C:\GameProject\OneMoreMileKeys\onemoremile-upload.jks" -Alias upload
#   (-Keystore を省くと、証明書の比較はせずに指紋だけ表示)
param(
    [Parameter(Mandatory = $true)][string]$VersionCode,
    [string]$Keystore,
    [string]$Alias = 'upload',
    [string]$Dir,
    [string]$Prefix = 'OneMoreMile_ct', # 2026-11-15: Play 配信用は -Dir (Builds の Production) -Prefix OneMoreMile_v
    [int]$TargetApi = 36
)
$ErrorActionPreference = 'Continue'
$root = Resolve-Path (Join-Path $PSScriptRoot '..\..')
if (-not $Dir) { $Dir = Join-Path $root 'Unity\2ndAction\Builds\ClosedTest' }
# 2026-12-05: Unity の版を書かない(以前は 6000.5.6f1 固定)。ProjectVersion.txt の版の Unity に付属のツールを使う。
#  無い・版が違う時は、確かめずに止める(別の版のツールへは切り替えない)
. (Join-Path $PSScriptRoot 'unity_toolchain.ps1')
$tc = Get-OmmToolchain -ProjectDir (Join-Path $root 'Unity\2ndAction')
Write-OmmToolchain $tc
if ($tc.Problems.Count -gt 0) { Write-Host "`n確認に使うツールがそろっていないので、確かめられません(NG $($tc.Problems.Count) 件)" -ForegroundColor Red; exit 1 }
$java = $tc.Java
$keytool = $tc.Keytool
$jarsigner = $tc.Jarsigner
$bt = $tc.BuildTools
$bundletool = $tc.Bundletool
$env:JAVA_HOME = $tc.Jdk

$aab = Join-Path $Dir "$Prefix$VersionCode.aab"
$apk = Join-Path $Dir "$Prefix$VersionCode.apk"
$fail = 0
function Pass([string]$m) { Write-Host "  OK   $m" -ForegroundColor Green }
function Fail([string]$m) { Write-Host "  NG   $m" -ForegroundColor Red; $script:fail++ }
function Sha256Of([string[]]$lines) {
    $l = $lines | Where-Object { $_ -match 'SHA256:\s*([0-9A-F:]{95})' } | Select-Object -First 1
    if ($l -and $l -match 'SHA256:\s*([0-9A-F:]{95})') { return $Matches[1] } else { return $null }
}

$expected = $null
if ($Keystore) {
    # パスワードなしで証明書の指紋だけ読む(unity_toolchain.ps1 の Get-OmmKeystoreCertSha256)
    # 2026-12-05: 鍵を渡したのに読めない時は NG にする(以前は「比較なし」で進み、新しい OpenJDK では比較が黙って抜けていた)
    $expected = Get-OmmKeystoreCertSha256 $keytool $Keystore $Alias
    if ($expected) { Write-Host "鍵の証明書 SHA-256: $expected" } else { Fail "鍵のファイルから証明書の指紋を読めませんでした(比較できません): $Keystore / $Alias" }
}

foreach ($f in @($aab, $apk)) {
    Write-Host "`n== $(Split-Path $f -Leaf)"
    if (-not (Test-Path $f)) { Fail 'ファイルがありません'; continue }
    Pass ('{0:N1} MB' -f ((Get-Item $f).Length / 1MB))
    $isAab = $f.EndsWith('.aab')
    if ($isAab) {
        $v = & $jarsigner '-J-Duser.language=en' -verify -certs -verbose $f 2>&1 | ForEach-Object { "$_" }
        if ($v -match 'jar verified') { Pass '署名の検証(jarsigner): jar verified' } else { Fail '署名の検証(jarsigner)に失敗' }
        $cert = Sha256Of (& $keytool '-J-Duser.language=en' -printcert -jarfile $f 2>&1 | ForEach-Object { "$_" })
        $man = (& $java -jar $bundletool dump manifest --bundle $f 2>&1 | ForEach-Object { "$_" }) -join "`n"
    }
    else {
        $v = & (Join-Path $bt 'apksigner.bat') verify --verbose --print-certs $f 2>&1 | ForEach-Object { "$_" }
        if ($v -match '^Verifies') { Pass ('署名の検証(apksigner): ' + (($v | Where-Object { $_ -match 'Verified using v\d.*true' }) -replace 'Verified using ', '' -join ', ')) } else { Fail '署名の検証(apksigner)に失敗' }
        $c = $v | Where-Object { $_ -match 'certificate SHA-256 digest:\s*([0-9a-f]{64})' } | Select-Object -First 1
        $cert = if ($c -and $c -match 'digest:\s*([0-9a-f]{64})') { (($Matches[1].ToUpper() -split '(..)' | Where-Object { $_ }) -join ':') } else { $null }
        $man = (& (Join-Path $bt 'aapt2.exe') dump badging $f 2>&1 | ForEach-Object { "$_" }) -join "`n"
    }
    if ($cert) {
        if (-not $expected) { Pass "証明書 SHA-256: $cert" }
        elseif ($cert -eq $expected) { Pass '証明書はアップロード鍵と一致' }
        else { Fail "証明書がアップロード鍵と違います: $cert" }
    }
    else { Fail '証明書を読めませんでした' }
    if ($isAab) {
        $vc = [regex]::Match($man, 'versionCode="(\d+)"').Groups[1].Value
        $vn = [regex]::Match($man, 'versionName="([^"]*)"').Groups[1].Value
        $ts = [regex]::Match($man, 'targetSdkVersion="(\d+)"').Groups[1].Value
        $ms = [regex]::Match($man, 'minSdkVersion="(\d+)"').Groups[1].Value
        $dbg = $man -match 'debuggable="true"'
    }
    else {
        $vc = [regex]::Match($man, "versionCode='(\d+)'").Groups[1].Value
        $vn = [regex]::Match($man, "versionName='([^']*)'").Groups[1].Value
        $ts = [regex]::Match($man, "targetSdkVersion:'(\d+)'").Groups[1].Value
        $ms = [regex]::Match($man, "(?m)^(?:min)?[sS]dkVersion:'(\d+)'").Groups[1].Value
        $dbg = $man -match "application-debuggable"
    }
    if ($vc -eq $VersionCode) { Pass "versionCode $vc (versionName $vn)" } else { Fail "versionCode が $vc(期待 $VersionCode)" }
    if ($ts -eq "$TargetApi") { Pass "Target API $ts (minSdk $ms)" } else { Fail "Target API が $ts(期待 $TargetApi)" }
    if (-not $dbg) { Pass 'debuggable なし' } else { Fail 'debuggable が付いています' }
    # AdMob のアプリ ID(本番。テスト広告の版も同じ ID)
    $manAll = if ($isAab) { $man } else { $man + "`n" + ((& (Join-Path $bt 'aapt2.exe') dump xmltree $f --file AndroidManifest.xml 2>&1 | ForEach-Object { "$_" }) -join "`n") } # badging には meta-data が出ない
    if ($manAll -match 'ca-app-pub-2863190967263764~2717237567') { Pass 'AdMob のアプリ ID(本番の ID)が入っている' } else { Fail 'AdMob のアプリ ID(本番の ID)が見つかりません' }
    if ($manAll -match 'ca-app-pub-3940256099942544~') { Fail 'Google のテスト用アプリ ID が入っています' }
    # 2026-11-21: Wi-Fi を必須にしない(LAN の権限から Play が「必須」と推定するのを、AndroidLanPermissions が required="false" で打ち消す)
    if ($isAab) {
        $wifiDecl = [regex]::Match($man, '<uses-feature[^>]*"android\.hardware\.wifi"[^>]*>').Value
        if ($wifiDecl -match 'android:required="false"') { Pass 'Wi-Fi は必須ではない(uses-feature android.hardware.wifi required="false")' }
        elseif ($wifiDecl) { Fail "Wi-Fi が必須として申告されています: $wifiDecl" }
        else { Fail 'Wi-Fi の uses-feature がありません(Wi-Fi の権限から Play が「必須」と推定します)' }
    }
    else {
        if ($man -match "uses-feature-not-required: name='android\.hardware\.wifi'" -and $man -notmatch "uses-implied-feature: name='android\.hardware\.wifi'" -and $man -notmatch "(?m)^\s*uses-feature: name='android\.hardware\.wifi'") { Pass 'Wi-Fi は必須ではない(aapt2: uses-feature-not-required)' }
        else { Fail 'Wi-Fi が必須として扱われています(aapt2 の uses-feature / uses-implied-feature を確認)' }
    }
}
# 2026-11-15: Play 配信用(OneMoreMile_v)は、ビルドの記録で本番広告・パスの欄・署名を確かめる
if ($Prefix -eq 'OneMoreMile_v') {
    $bt2 = Join-Path $Dir "$Prefix${VersionCode}_build.txt"
    Write-Host "`n== $(Split-Path $bt2 -Leaf)"
    if (-not (Test-Path $bt2)) { Fail 'ビルドの記録がありません' }
    else {
        $t = Get-Content $bt2 -Raw
        if ($t -match 'adsProfile=PRODUCTION') { Pass '本番広告の版(OMM_ADS_PROD はこのビルドの間だけ)' } else { Fail '本番広告の版ではありません' }
        if ($t -match 'interstitialUnit=ca-app-pub-2863190967263764/\d+ rewardedUnit=ca-app-pub-2863190967263764/\d+') { Pass '広告ユニットは本番の ID' } else { Fail '広告ユニットが本番の ID ではありません' }
        # 2026-12-05: 11-19 から広告なしパスは Play 決済へ接続済み(レシートの検証 OMM_IAP_TANGLE あり)→ 本番用は購入できる版が正しい
        if ($t -match 'noAdsPass=purchase enabled' -and $t -match 'defines=.*OMM_IAP_TANGLE') { Pass '広告なしパスの購入・復元が有効(レシートの検証 OMM_IAP_TANGLE あり)' } else { Fail '広告なしパスの購入欄の設定が想定と違います(購入できる版・OMM_IAP_TANGLE を期待)' }
        if ($t -match 'signing=upload key') { Pass 'アップロード鍵で署名' } else { Fail 'アップロード鍵の署名ではありません' }
        if ($t -match 'developmentBuild=false debuggable=false') { Pass '開発版ではない' } else { Fail '開発版の設定です' }
        # 2026-12-05: ビルドに使った Unity の版(この行は 468 から記録。それより前の記録には無い)
        $um = [regex]::Match($t, '(?m)^unity=(\S+)')
        if (-not $um.Success) { Write-Host '  --   ビルドに使った Unity の版の記録なし(468 より前の版)' }
        elseif ($um.Groups[1].Value -eq $tc.Version) { Pass "ビルドに使った Unity はプロジェクトの指定と同じ($($tc.Version))" }
        else { Fail "ビルドに使った Unity($($um.Groups[1].Value))がプロジェクトの指定($($tc.Version))と違います" }
    }
}
Write-Host ''
if ($fail -eq 0) { Write-Host 'すべて OK' -ForegroundColor Green; exit 0 } else { Write-Host "NG が $fail 件あります" -ForegroundColor Red; exit 1 }
