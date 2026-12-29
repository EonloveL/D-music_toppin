$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$cacheRoot = Join-Path $root '.cache\nuget'

# 首次构建自动拉取工具链（Roslyn 编译器 + .NET Framework 引用程序集 + WinRT 元数据）
if (-not (Test-Path (Join-Path $cacheRoot 'roslyn\tasks\net472\csc.exe')))
{
    Write-Host "== [0/5] 下载构建工具链（约 45 MB，仅首次）" -ForegroundColor Cyan
    $packages = @(
        @{ Name = 'sdk-contracts'; Id = 'microsoft.windows.sdk.contracts'; Version = '10.0.19041.1' },
        @{ Name = 'fwref';         Id = 'microsoft.netframework.referenceassemblies.net48'; Version = '1.0.3' },
        @{ Name = 'roslyn';        Id = 'microsoft.net.compilers.toolset'; Version = '4.11.0' },
        @{ Name = 'webview2';      Id = 'microsoft.web.webview2'; Version = '1.0.4370.26' }
    )

    New-Item -ItemType Directory -Force -Path $cacheRoot | Out-Null
    Add-Type -AssemblyName System.IO.Compression.FileSystem

    foreach ($package in $packages)
    {
        $nupkg = Join-Path $cacheRoot ($package.Name + '.nupkg')
        $target = Join-Path $cacheRoot $package.Name
        if (-not (Test-Path $nupkg))
        {
            $url = 'https://api.nuget.org/v3-flatcontainer/' + $package.Id + '/' + $package.Version + '/' + $package.Id + '.' + $package.Version + '.nupkg'
            Write-Host "   下载 $($package.Id) $($package.Version)"
            Invoke-WebRequest -Uri $url -OutFile $nupkg -UseBasicParsing
        }
        if (-not (Test-Path $target))
        {
            [System.IO.Compression.ZipFile]::ExtractToDirectory($nupkg, $target)
        }
    }
}

. "$PSScriptRoot\toolchain.ps1"

$appOut = Join-Path $root 'build\app'
$setup = Join-Path $root 'build\MusicToppin-Setup.exe'
$payload = Join-Path $root 'build\payload.zip'
$icon = Join-Path $root 'src\MusicToppin\Assets\app.ico'
$manifest = Join-Path $root 'src\MusicToppin\app.manifest'
$appExe = Join-Path $appOut 'MusicToppin.exe'

# 版本一致性检查：避免 tag/安装器/主程序不一致导致更新器反复提示
$versionSource = Get-Content (Join-Path $root 'src\MusicToppin\VersionInfo.cs') -Raw
$versionMatch = [regex]::Match($versionSource, 'AssemblyInformationalVersion\("([0-9.]+)"\)')
$assemblyMatch = [regex]::Match($versionSource, 'AssemblyVersion\("([0-9.]+)"\)')
$fileMatch = [regex]::Match($versionSource, 'AssemblyFileVersion\("([0-9.]+)"\)')
$installerSource = Get-Content (Join-Path $root 'installer\Installer.cs') -Raw
$installerMatch = [regex]::Match($installerSource, 'const string Version = "([0-9.]+)"')
if (-not $versionMatch.Success -or -not $assemblyMatch.Success -or -not $fileMatch.Success -or -not $installerMatch.Success)
{
    throw '无法读取版本号（VersionInfo.cs / Installer.cs）'
}
$infoVersion = [Version]$versionMatch.Groups[1].Value
foreach ($pair in @(
    @{ Name = 'AssemblyVersion'; Value = [Version]$assemblyMatch.Groups[1].Value },
    @{ Name = 'AssemblyFileVersion'; Value = [Version]$fileMatch.Groups[1].Value },
    @{ Name = 'Installer.Version'; Value = [Version]$installerMatch.Groups[1].Value }))
{
    if ($pair.Value.Major -ne $infoVersion.Major -or
        $pair.Value.Minor -ne $infoVersion.Minor -or
        $pair.Value.Build -ne $infoVersion.Build)
    {
        throw ("版本号不一致：" + $pair.Name + "=" + $pair.Value + "，InformationalVersion=" + $infoVersion)
    }
}
Write-Host ("== 版本 " + $versionMatch.Groups[1].Value) -ForegroundColor Cyan

# 先清空输出目录，避免上一次的残留被打进 payload
if (Test-Path $appOut) { Remove-Item $appOut -Recurse -Force -ErrorAction SilentlyContinue }
New-Item -ItemType Directory -Force -Path $appOut | Out-Null

Write-Host "== [1/5] 图标" -ForegroundColor Cyan
if (-not (Test-Path $icon)) {
    & powershell.exe -NoProfile -ExecutionPolicy Bypass -File (Join-Path $root 'src\MusicToppin\Assets\gen-icon.ps1')
}

Write-Host "== [2/5] 编译主程序（.NET Framework 4.8，产物约 480 KB）" -ForegroundColor Cyan
$refs = @(Get-FrameworkRefArgs) + @(Get-WinmdRefArgs)

$brotli = Join-Path $root 'src\MusicToppin\lib\BrotliSharpLib.dll'
$unsafe = Join-Path $root 'src\MusicToppin\lib\System.Runtime.CompilerServices.Unsafe.dll'
$refs += '/r:"' + $brotli + '"'
$refs += '/r:"' + $unsafe + '"'

# NuGet 包解压后布局随版本变化：老缓存是 pkg\lib\net462，新版直接是 lib\net462
$webView2 = Join-Path $cacheRoot 'webview2\pkg\lib\net462'
if (-not (Test-Path (Join-Path $webView2 'Microsoft.Web.WebView2.Core.dll')))
{
    $webView2 = Join-Path $cacheRoot 'webview2\lib\net462'
}
if (Test-Path (Join-Path $webView2 'Microsoft.Web.WebView2.Core.dll'))
{
    $refs += '/r:"' + (Join-Path $webView2 'Microsoft.Web.WebView2.Core.dll') + '"'
    $refs += '/r:"' + (Join-Path $webView2 'Microsoft.Web.WebView2.WinForms.dll') + '"'
}
$sources = Get-ChildItem (Join-Path $root 'src\MusicToppin') -Filter *.cs -File | ForEach-Object { '"' + $_.FullName + '"' }
$appArgs = @(
    '/target:winexe',
    "/out:`"$appExe`"",
    "/win32icon:`"$icon`"",
    "/win32manifest:`"$manifest`"",
    '/optimize+',
    '/debug-',
    '/platform:anycpu'
) + $refs + $sources
$code = Invoke-Csc -Arguments $appArgs
if ($code -ne 0) { throw "主程序编译失败 ($code)" }
if (Test-Path (Join-Path $webView2 'Microsoft.Web.WebView2.Core.dll'))
{
    Copy-Item (Join-Path $webView2 'Microsoft.Web.WebView2.Core.dll') $appOut -Force
    Copy-Item (Join-Path $webView2 'Microsoft.Web.WebView2.WinForms.dll') $appOut -Force
    $webView2Loader = Join-Path $cacheRoot 'webview2\pkg\runtimes\win-x64\native\WebView2Loader.dll'
    if (-not (Test-Path $webView2Loader))
    {
        $webView2Loader = Join-Path $cacheRoot 'webview2\runtimes\win-x64\native\WebView2Loader.dll'
    }
    Copy-Item $webView2Loader $appOut -Force
}
Copy-Item $brotli $appOut -Force
Copy-Item $unsafe $appOut -Force

# 主题图放安装目录 assets/themes，不塞进 exe，避免主程序变大
$themeOut = Join-Path $appOut 'assets\themes'
New-Item -ItemType Directory -Force -Path $themeOut | Out-Null
Copy-Item (Join-Path $root 'src\MusicToppin\Assets\themes\*.png') $themeOut -Force

# 下播感谢模式写实美术资源放安装目录 assets/outro（精确 25 项白名单复制与魔数校验，杜绝混入杂项文件）
$requiredOutro = @(
    'assets/outro/theater-bg.jpg', 'assets/outro/theater-curtain.jpg',
    'assets/outro/hearth-cabin-bg.jpg', 'assets/outro/hearth-fireplace.png',
    'assets/outro/hearth-parchment.png', 'assets/outro/hearth-musicbox.jpg',
    'assets/outro/marble-gold-bg.jpg', 'assets/outro/marble-relief-disc.jpg',
    'assets/outro/cyber-rain-bg.jpg', 'assets/outro/cyber-deck-stage.jpg',
    'assets/outro/summer-engawa-bg.jpg', 'assets/outro/summer-mint-radio.jpg',
    'assets/outro/catcafe-bg.jpg', 'assets/outro/cat-orange.png',
    'assets/outro/cat-ragdoll.png', 'assets/outro/cat-calico.png',
    'assets/outro/cat-siamese.png', 'assets/outro/cat-british.png',
    'assets/outro/cat-tuxedo.png',
    'assets/outro/cat-orange-anim.png', 'assets/outro/cat-ragdoll-anim.png',
    'assets/outro/cat-calico-anim.png', 'assets/outro/cat-siamese-anim.png',
    'assets/outro/cat-british-anim.png', 'assets/outro/cat-tuxedo-anim.png'
)
$outroSrcDir = Join-Path $root 'src\MusicToppin\Assets\outro'
$expectedBaseNames = @($requiredOutro | ForEach-Object { [System.IO.Path]::GetFileName($_) })
$actualSrcFiles = @(Get-ChildItem $outroSrcDir -File)
$actualBaseNames = @($actualSrcFiles | ForEach-Object { $_.Name })
if ($actualSrcFiles.Count -ne 25 -or @(Compare-Object $expectedBaseNames $actualBaseNames -CaseSensitive).Count -ne 0) {
    throw ("src Assets/outro 文件集合必须与预期 25 项完全一致，实际发现 " + ($actualBaseNames -join ', '))
}
$outroAssetOut = Join-Path $appOut 'assets\outro'
New-Item -ItemType Directory -Force -Path $outroAssetOut | Out-Null
foreach ($rel in $requiredOutro) {
    $leaf = [System.IO.Path]::GetFileName($rel)
    $srcFile = Join-Path $outroSrcDir $leaf
    if (-not (Test-Path $srcFile) -or (Get-Item $srcFile).Length -le 8) { throw "缺少有效下播美术文件 $srcFile" }
    $bytes = [System.IO.File]::ReadAllBytes($srcFile)
    $isJpg = ($leaf.ToLowerInvariant().EndsWith('.jpg')) -and ($bytes[0] -eq 0xFF) -and ($bytes[1] -eq 0xD8)
    $isPng = ($leaf.ToLowerInvariant().EndsWith('.png')) -and ($bytes[0] -eq 0x89) -and ($bytes[1] -eq 0x50) -and ($bytes[2] -eq 0x4E) -and ($bytes[3] -eq 0x47)
    if (-not ($isJpg -or $isPng)) { throw "下播美术文件魔数与扩展名不符: $leaf" }
    Copy-Item $srcFile (Join-Path $outroAssetOut $leaf) -Force
}

# 许可证随安装包一起分发
Copy-Item (Join-Path $root 'LICENSE') $appOut -Force

Write-Host ("   MusicToppin.exe = " + [math]::Round((Get-Item $appExe).Length / 1KB, 1) + " KB")

Write-Host "== [3/5] 编译卸载器" -ForegroundColor Cyan
$uninstall = Join-Path $appOut 'Uninstall.exe'
$unArgs = @(
    '/target:winexe',
    "/out:`"$uninstall`"",
    "/win32icon:`"$icon`"",
    "/win32manifest:`"$manifest`"",
    '/optimize+',
    '/debug-'
) + $refs + @('"' + (Join-Path $root 'installer\Uninstall.cs') + '"')
$code = Invoke-Csc -Arguments $unArgs
if ($code -ne 0) { throw "卸载器编译失败 ($code)" }

Write-Host "== [4/5] 打包 payload" -ForegroundColor Cyan
if (Test-Path $payload) { Remove-Item $payload -Force }
Add-Type -AssemblyName System.IO.Compression.FileSystem
[System.IO.Compression.ZipFile]::CreateFromDirectory($appOut, $payload, [System.IO.Compression.CompressionLevel]::Optimal, $false)
Write-Host ("   payload.zip = " + [math]::Round((Get-Item $payload).Length / 1KB, 1) + " KB")

# 防止偶发的“只打进 Uninstall.exe”产出坏安装包
$zip = [System.IO.Compression.ZipFile]::OpenRead($payload)
try
{
    $names = @($zip.Entries | ForEach-Object { $_.FullName.Replace('\', '/') })
    $outroZipFiles = @($names | Where-Object { $_ -like 'assets/outro/*' -and -not $_.EndsWith('/') })
    if ($outroZipFiles.Count -ne 25 -or @(Compare-Object ($requiredOutro | Sort-Object) ($outroZipFiles | Sort-Object) -CaseSensitive).Count -ne 0) {
        throw ("payload.zip 的 assets/outro 文件集合必须精确等于 25 项白名单，实际为: " + ($outroZipFiles -join ', '))
    }
    foreach ($required in @('MusicToppin.exe', 'Uninstall.exe', 'BrotliSharpLib.dll',
                            'LICENSE', 'Microsoft.Web.WebView2.Core.dll',
                            'Microsoft.Web.WebView2.WinForms.dll', 'WebView2Loader.dll'))
    {
        if ($names -notcontains $required)
        {
            throw "payload.zip 缺少 $required，构建产物不完整"
        }
    }
}
finally
{
    $zip.Dispose()
}

Write-Host "== [5/5] 编译安装器" -ForegroundColor Cyan
if (Test-Path $setup) { Remove-Item $setup -Force -ErrorAction SilentlyContinue }
$setupArgs = @(
    '/target:winexe',
    "/out:`"$setup`"",
    "/win32icon:`"$icon`"",
    "/win32manifest:`"$manifest`"",
    "/resource:`"$payload`",payload.zip",
    '/optimize+',
    '/debug-'
) + $refs + @('"' + (Join-Path $root 'installer\Installer.cs') + '"')
$code = Invoke-Csc -Arguments $setupArgs
if ($code -ne 0) { throw "安装器编译失败 ($code)" }

Write-Host ""
$setupKb = [math]::Round((Get-Item $setup).Length / 1KB, 1)
Write-Host "完成：$setup  ($setupKb KB)" -ForegroundColor Green
