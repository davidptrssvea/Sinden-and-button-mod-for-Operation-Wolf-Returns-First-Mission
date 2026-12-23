param([string]$GamePath, [string]$Stage, [string]$Output, [switch]$InstallerOnly)
$ErrorActionPreference = 'Stop'
if ((!$GamePath -and !$InstallerOnly) -or !$Stage -or !$Output) { throw 'Specify GamePath or InstallerOnly, Stage and Output.' }
$core = Join-Path $Stage 'payload\BepInEx\core'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if ($InstallerOnly) {
    if (!(Test-Path -LiteralPath (Join-Path $Stage 'optional\OperationWolf.SindenButtons.dll') -PathType Leaf)) { throw 'Missing button plugin.' }
} else {
    $lib = Join-Path $GamePath 'OperationWolf_Data\Managed'
    $refs = @('mscorlib.dll','System.dll','System.Core.dll','UnityEngine.dll','UnityEngine.CoreModule.dll','Virtuallyz.dll','Virtuallyz.VRShooter.dll') | ForEach-Object { '/reference:' + (Join-Path $lib $_) }
    $refs += '/reference:' + (Join-Path $core 'BepInEx.dll')
    $refs += '/reference:' + (Join-Path $core '0Harmony.dll')
    & $compiler /noconfig /nologo /target:library /optimize+ /nostdlib+ /warn:4 ('/out:' + (Join-Path $Stage 'optional\OperationWolf.SindenButtons.dll')) @refs (Join-Path $PSScriptRoot 'ButtonProfile.cs')
    if ($LASTEXITCODE -ne 0) { throw 'Button profile build failed.' }
}
Add-Type -AssemblyName System.IO.Compression,System.IO.Compression.FileSystem
$archive = Join-Path $PSScriptRoot '..\package.zip'
if (Test-Path -LiteralPath $archive) { Remove-Item -LiteralPath $archive }
$stageRoot = [IO.Path]::GetFullPath($Stage).TrimEnd('\')
$packageFiles = @()
foreach ($dir in @('payload','optional','licenses')) { $packageFiles += @(Get-ChildItem -LiteralPath (Join-Path $stageRoot $dir) -Recurse -File -Force) }
foreach ($name in @('README.txt','BUTTON-GUIDE.txt','LICENSE.txt','VERIFICATION.txt')) { $packageFiles += Get-Item -LiteralPath (Join-Path $stageRoot $name) }
$zipStream = [IO.File]::Open([IO.Path]::GetFullPath($archive), [IO.FileMode]::CreateNew)
$zip = [IO.Compression.ZipArchive]::new($zipStream, [IO.Compression.ZipArchiveMode]::Create)
try {
    foreach ($file in $packageFiles | Sort-Object FullName) {
        $relative = $file.FullName.Substring($stageRoot.Length + 1).Replace('\','/')
        [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, $file.FullName, $relative, [IO.Compression.CompressionLevel]::Optimal) | Out-Null
    }
} finally { $zip.Dispose(); $zipStream.Dispose() }
& $compiler /noconfig /nologo /target:winexe /platform:anycpu /optimize+ /warn:4 /reference:System.dll /reference:System.Core.dll /reference:System.Drawing.dll /reference:System.Windows.Forms.dll /reference:System.Xml.dll /reference:System.Web.Extensions.dll /reference:System.IO.Compression.dll /reference:System.IO.Compression.FileSystem.dll ('/resource:' + $archive + ',package.zip') ('/out:' + $Output) (Join-Path $PSScriptRoot 'Setup.cs') (Join-Path $PSScriptRoot 'InstallerCore.cs')
if ($LASTEXITCODE -ne 0) { throw 'Installer build failed.' }
