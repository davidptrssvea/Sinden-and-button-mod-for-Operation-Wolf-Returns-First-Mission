param(
    [Parameter(Mandatory=$true)][string]$PackageRoot,
    [Parameter(Mandatory=$true)][string]$TestRoot,
    [Parameter(Mandatory=$true, ParameterSetName='Full')][string]$GamePath,
    [Parameter(Mandatory=$true, ParameterSetName='Installer')][switch]$InstallerOnly
)
$ErrorActionPreference = 'Stop'
$PackageRoot = [IO.Path]::GetFullPath($PackageRoot)
$TestRoot = [IO.Path]::GetFullPath($TestRoot)
New-Item -ItemType Directory -Force -Path $TestRoot | Out-Null
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$source = Join-Path $PackageRoot 'source'
$archive = Join-Path $PackageRoot 'package.zip'
if (!(Test-Path -LiteralPath $archive)) { throw 'Build the installer first to create package.zip.' }
$common = @('/noconfig','/nologo','/target:exe','/optimize+','/warn:4',
    '/reference:System.dll','/reference:System.Core.dll','/reference:System.Xml.dll',
    '/reference:System.Web.Extensions.dll','/reference:System.IO.Compression.dll',
    '/reference:System.IO.Compression.FileSystem.dll')
$installerTest = Join-Path $TestRoot 'InstallerTests.exe'
& $compiler @common ('/resource:' + $archive + ',package.zip') ('/out:' + $installerTest) (Join-Path $source 'InstallerCore.cs') (Join-Path $PSScriptRoot 'InstallerTests.cs')
if ($LASTEXITCODE -ne 0) { throw 'Installer tests failed to compile.' }
& $installerTest (Join-Path $TestRoot ('fixtures-' + [guid]::NewGuid().ToString('N'))) | Tee-Object (Join-Path $TestRoot 'results.txt')
if ($LASTEXITCODE -ne 0) { throw 'Installer tests failed.' }

$uiTest = Join-Path $TestRoot 'UITests.exe'
& $compiler @common /reference:System.Drawing.dll /reference:System.Windows.Forms.dll /main:UITests ('/out:' + $uiTest) (Join-Path $source 'InstallerCore.cs') (Join-Path $source 'Setup.cs') (Join-Path $PSScriptRoot 'UITests.cs')
if ($LASTEXITCODE -ne 0) { throw 'UI model tests failed to compile.' }
& $uiTest | Tee-Object (Join-Path $TestRoot 'ui-results.txt')
if ($LASTEXITCODE -ne 0) { throw 'UI model tests failed.' }

if ($InstallerOnly) { return }
$lib = Join-Path $GamePath 'OperationWolf_Data\Managed'
$core = Join-Path $PackageRoot 'payload\BepInEx\core'
$optional = Join-Path $PackageRoot 'optional'
$refs = @('UnityEngine.dll','UnityEngine.CoreModule.dll','Virtuallyz.dll','Virtuallyz.VRShooter.dll') | ForEach-Object { '/reference:' + (Join-Path $lib $_) }
$refs += '/reference:' + (Join-Path $core 'BepInEx.dll')
$refs += '/reference:' + (Join-Path $core '0Harmony.dll')
$refs += '/reference:' + (Join-Path $optional 'OperationWolf.SindenButtons.dll')
$profileTest = Join-Path $TestRoot 'ProfileTests.exe'
& $compiler /noconfig /nologo /target:exe /optimize+ /warn:4 /reference:System.dll /reference:System.Core.dll ('/out:' + $profileTest) @refs (Join-Path $PSScriptRoot 'ProfileTests.cs')
if ($LASTEXITCODE -ne 0) { throw 'Button profile tests failed to compile.' }
& $profileTest $lib $core $optional | Tee-Object (Join-Path $TestRoot 'profile-results.txt')
if ($LASTEXITCODE -ne 0) { throw 'Button profile tests failed.' }
