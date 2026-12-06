param(
    [string]$OutputDirectory = (Join-Path $PSScriptRoot 'dist'),
    [string]$RuntimeBundleRoot,
    [string]$CoreOverrideRoot,
    [string]$MenyooArchivePath,
    [string]$MenyooChineseOverlay,
    [string]$CoverPath = (Join-Path $PSScriptRoot 'cover.png'),
    [string]$IconPath = (Join-Path $PSScriptRoot 'launcher.ico')
)

$ErrorActionPreference = 'Stop'
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path -LiteralPath $csc -PathType Leaf)) {
    throw 'The 64-bit .NET Framework C# compiler is required.'
}
$output = [IO.Path]::GetFullPath($OutputDirectory)
$cover = (Resolve-Path -LiteralPath $CoverPath).Path
$icon = (Resolve-Path -LiteralPath $IconPath).Path
$bundle = if ($RuntimeBundleRoot) { (Resolve-Path -LiteralPath $RuntimeBundleRoot).Path }
$core = if ($CoreOverrideRoot) { (Resolve-Path -LiteralPath $CoreOverrideRoot).Path }
$trainer = if ($MenyooArchivePath) { (Resolve-Path -LiteralPath $MenyooArchivePath).Path }
$trainerZh = if ($MenyooChineseOverlay) { (Resolve-Path -LiteralPath $MenyooChineseOverlay).Path }
if ($bundle -and $core) { throw 'Choose an offline runtime bundle or a core override.' }
[IO.Directory]::CreateDirectory($output) | Out-Null

Push-Location -LiteralPath $PSScriptRoot
try {
    foreach ($gpu in @('NVIDIA', 'AMD')) {
        foreach ($language in @('EN', 'ZH-CN')) {
            $binary = Join-Path $output ("Mousse-LARP-$gpu-$language.exe")
            $options = @('/nologo', '/target:winexe', '/platform:x64', '/optimize+', '/warnaserror', '/codepage:65001',
                "/out:$binary", '/win32manifest:Launcher.manifest', "/win32icon:$icon", "/resource:$cover,Mousse.Cover.png",
                '/reference:System.Core.dll', '/reference:System.IO.Compression.dll',
                '/reference:System.Drawing.dll', '/reference:System.Windows.Forms.dll',
                'Launcher.cs', 'LauncherDesign.cs', 'LauncherText.cs', 'GraphicsMemory.cs', 'RuntimeInstallation.cs', 'PipelineWaitSettings.cs')
            if ($gpu -eq 'AMD') { $options += '/define:AMD_RADEON' }
            if ($language -eq 'ZH-CN') { $options += '/define:CHINESE' }
            if ($trainer) { $options += "/resource:$trainer,Mousse.MenyooOriginal.zip" }
            if ($language -eq 'ZH-CN' -and $trainerZh) { $options += "/resource:$trainerZh,Mousse.MenyooChinese.zip" }
            if ($bundle) {
                $runtime = (Resolve-Path -LiteralPath (Join-Path $bundle "$gpu\runtime.zip")).Path
                $runtimeHash = (Resolve-Path -LiteralPath (Join-Path $bundle "$gpu\runtime.version")).Path
                $options += "/resource:$runtime,Mousse.LarpRuntime.zip"
                $options += "/resource:$runtimeHash,Mousse.LarpRuntime.sha256"
            } elseif ($core) {
                $coreFile = (Resolve-Path -LiteralPath (Join-Path $core "$gpu\larp.exe")).Path
                $options += "/resource:$coreFile,Mousse.LarpCore.exe"
            }
            & $csc @options
            if ($LASTEXITCODE -ne 0) { throw "$gpu $language build failed with exit code $LASTEXITCODE." }
            Get-FileHash -LiteralPath $binary -Algorithm SHA256
        }
    }
} finally {
    Pop-Location
}
