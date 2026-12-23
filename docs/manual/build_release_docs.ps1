param([string]$Version = "")

$ErrorActionPreference = "Stop"

$scriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$root = (Resolve-Path (Join-Path $scriptDir "..\..")).Path

if ([string]::IsNullOrWhiteSpace($Version)) {
    $versionSource = Get-Content (Join-Path $root 'src\MusicToppin\VersionInfo.cs') -Raw
    $m = [regex]::Match($versionSource, 'AssemblyInformationalVersion\("([0-9.]+)"\)')
    if (-not $m.Success) { throw '无法从 VersionInfo.cs 读取版本号' }
    $Version = $m.Groups[1].Value
}

$docsDir = Join-Path $root 'docs'
$manualPdfName = "直播点歌机使用说明_v$Version.pdf"
$manualDocxName = "直播点歌机使用说明_v$Version.docx"
$manualPdfSrc = Join-Path $docsDir $manualPdfName
$manualDocxSrc = Join-Path $docsDir $manualDocxName

if (-not (Test-Path $manualPdfSrc)) {
    throw "手册 PDF 不存在，请先运行 docs\manual\build_manual.py 并用 Word 导出 PDF：$manualPdfSrc"
}
if (-not (Test-Path $manualDocxSrc)) {
    throw "手册 DOCX 不存在：$manualDocxSrc"
}

$outDir = Join-Path $root 'build\release-docs'
$stage = Join-Path $outDir 'stage'
if (Test-Path $stage) { Remove-Item -Recurse -Force $stage }
New-Item -ItemType Directory -Force -Path (Join-Path $stage 'docs') | Out-Null
New-Item -ItemType Directory -Force -Path (Join-Path $stage 'docs\manual') | Out-Null

# 保持仓库相对目录结构，让 README 里的 docs/screenshots/... 和手册相对链接在离线包内可用
Copy-Item (Join-Path $root 'README.md') $stage -Force
Copy-Item (Join-Path $root 'CHANGELOG.md') $stage -Force
if (Test-Path (Join-Path $root 'LICENSE')) { Copy-Item (Join-Path $root 'LICENSE') $stage -Force }

# 排除内部协作看板 COLLAB.md（不放进用户离线文档包，也避免看板记录 ZIP 哈希时的循环哈希）
Get-ChildItem (Join-Path $docsDir '*.md') -File | Where-Object { $_.Name -ne 'COLLAB.md' } | ForEach-Object {
    Copy-Item $_.FullName (Join-Path $stage 'docs') -Force
}
Copy-Item $manualPdfSrc (Join-Path $stage 'docs') -Force
Copy-Item $manualDocxSrc (Join-Path $stage 'docs') -Force

if (Test-Path (Join-Path $docsDir 'screenshots')) {
    Copy-Item (Join-Path $docsDir 'screenshots') (Join-Path $stage 'docs\screenshots') -Recurse -Force
}
if (Test-Path (Join-Path $docsDir 'mockups')) {
    Copy-Item (Join-Path $docsDir 'mockups') (Join-Path $stage 'docs\mockups') -Recurse -Force
}
Copy-Item (Join-Path $docsDir 'manual\build_manual.py') (Join-Path $stage 'docs\manual') -Force
Copy-Item (Join-Path $docsDir 'manual\build_release_docs.ps1') (Join-Path $stage 'docs\manual') -Force
if (Test-Path (Join-Path $docsDir 'manual\assets')) {
    Copy-Item (Join-Path $docsDir 'manual\assets') (Join-Path $stage 'docs\manual\assets') -Recurse -Force
}

$startHere = @"
Music Toppin v$Version 离线文档包

1. 图文用户手册（推荐先看）：打开 docs\$manualPdfName
2. 项目说明 / 快速上手 / 安装与直播设置：README.md
3. 版本更新记录：CHANGELOG.md
4. 专题文档与协议/架构笔记：docs\ 目录下的 .md 文件（可用 VS Code、Typora、Markdown 阅读器或文本编辑器打开；图片位于 docs\screenshots\）
5. 可编辑手册：docs\$manualDocxName
"@ -replace "`n", "`r`n"
[System.IO.File]::WriteAllText((Join-Path $stage '开始阅读.txt'), $startHere, (New-Object System.Text.UTF8Encoding($true)))

Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem

$zipPath = Join-Path $outDir "MusicToppin-Docs-v$Version.zip"
if (Test-Path $zipPath) { Remove-Item $zipPath -Force }
[System.IO.Compression.ZipFile]::CreateFromDirectory($stage, $zipPath, [System.IO.Compression.CompressionLevel]::Optimal, $false)

$zip = [System.IO.Compression.ZipFile]::OpenRead($zipPath)
try {
    $names = @($zip.Entries | ForEach-Object { $_.FullName.Replace('\', '/') })
    foreach ($required in @('README.md', 'CHANGELOG.md', "docs/$manualPdfName")) {
        if ($names -notcontains $required) { throw "离线文档包缺少 $required" }
    }
} finally {
    $zip.Dispose()
}
Remove-Item -Recurse -Force $stage

$pdfRelease = Join-Path $outDir "manual-v$Version.pdf"
$docxRelease = Join-Path $outDir "manual-v$Version.docx"
Copy-Item $manualPdfSrc $pdfRelease -Force
Copy-Item $manualDocxSrc $docxRelease -Force

Get-Item $zipPath, $pdfRelease, $docxRelease | ForEach-Object {
    $hash = (Get-FileHash $_.FullName -Algorithm SHA256).Hash.ToUpperInvariant()
    [pscustomobject]@{
        File   = $_.FullName
        Bytes  = $_.Length
        SHA256 = $hash
    }
} | Format-List
