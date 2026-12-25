# 独立播放器 JS 行为测试（依赖本机 Node；主单元测试 run-tests.ps1 为纯 C# 自包含，不依赖 Node）。
# 用法（建议设隔离 TEMP/TMP）：powershell.exe -NoProfile -ExecutionPolicy Bypass -File tests\run-player-js-tests.ps1
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$nodeCmd = Get-Command node.exe -ErrorAction SilentlyContinue
if ($null -eq $nodeCmd) { $nodeCmd = Get-Command node -ErrorAction SilentlyContinue }
if ($null -eq $nodeCmd) { Write-Error '未找到 node（player-js-tests 需要 Node 运行 JS 行为测试；纯 C# 测试请跑 run-tests.ps1）'; exit 2 }
$nodeExe = $nodeCmd.Source

$pageSrc = [System.IO.File]::ReadAllText((Join-Path $root 'src\MusicToppin\PlayerAudioPage.cs'), [System.Text.Encoding]::UTF8).Replace("`r`n", "`n")
$marker = 'public const string Html = @"'
$i0 = $pageSrc.IndexOf($marker, [System.StringComparison]::Ordinal)
if ($i0 -lt 0) { Write-Error 'PlayerAudioPage.Html literal not found'; exit 3 }
$i0 += $marker.Length
$i1 = $pageSrc.IndexOf('";' + "`n", $i0, [System.StringComparison]::Ordinal)
if ($i1 -lt 0) { Write-Error 'PlayerAudioPage.Html end not found'; exit 3 }
$html = $pageSrc.Substring($i0, $i1 - $i0).Replace('""', '"')
$s0 = $html.IndexOf('<script>', [System.StringComparison]::Ordinal)
$s1 = $html.IndexOf('</script>', [System.StringComparison]::Ordinal)
if ($s0 -lt 0 -or $s1 -le $s0) { Write-Error 'script tags not found in PlayerAudioPage.Html'; exit 3 }
$js = $html.Substring($s0 + '<script>'.Length, $s1 - ($s0 + '<script>'.Length))

$tmpDir = Join-Path ([System.IO.Path]::GetTempPath()) ('mt-player-js-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Force -Path $tmpDir | Out-Null
try {
    $jsPath = Join-Path $tmpDir 'player.js'
    $harnessDst = Join-Path $tmpDir 'harness.js'
    [System.IO.File]::WriteAllText($jsPath, $js, (New-Object System.Text.UTF8Encoding($false)))
    Copy-Item (Join-Path $root 'tests\player-js-harness.js') $harnessDst -Force

    $psi = New-Object System.Diagnostics.ProcessStartInfo
    $psi.FileName = $nodeExe
    $psi.Arguments = '"' + $harnessDst + '" "' + $jsPath + '"'
    $psi.WorkingDirectory = $tmpDir
    $psi.UseShellExecute = $false
    $psi.RedirectStandardOutput = $true
    $psi.RedirectStandardError = $true
    $psi.CreateNoWindow = $true
    $psi.StandardOutputEncoding = [System.Text.Encoding]::UTF8
    $psi.StandardErrorEncoding = [System.Text.Encoding]::UTF8

    $p = [System.Diagnostics.Process]::Start($psi)
    $outTask = $p.StandardOutput.ReadToEndAsync()
    $errTask = $p.StandardError.ReadToEndAsync()
    if (-not $p.WaitForExit(30000)) {
        try { $p.Kill() } catch { }
        Write-Error 'player JS harness 超时（30s）'
        exit 4
    }
    $p.WaitForExit()
    $out = $outTask.Result
    $err = $errTask.Result
    Write-Host $out
    if ($err) { Write-Host $err }
    if ($p.ExitCode -ne 0 -or -not $out.Contains('ALL_JS_ASSERTIONS_PASSED')) {
        Write-Host ('player-js-tests FAILED exit=' + $p.ExitCode)
        exit 1
    }
    Write-Host 'player-js-tests PASSED'
    exit 0
}
finally {
    if (Test-Path $tmpDir) { Remove-Item $tmpDir -Recurse -Force -ErrorAction SilentlyContinue }
}
