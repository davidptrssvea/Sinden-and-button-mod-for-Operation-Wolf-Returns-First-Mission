param([Parameter(Mandatory=$true)][string]$GamePath, [Parameter(Mandatory=$true)][string]$PackageRoot, [Parameter(Mandatory=$true)][string]$Output)
$ErrorActionPreference = 'Stop'
$lib = Join-Path $GamePath 'OperationWolf_Data\Managed'
$core = Join-Path $PackageRoot 'payload\BepInEx\core'
$refs = @('mscorlib.dll','System.dll','System.Core.dll','UnityEngine.dll','UnityEngine.CoreModule.dll','UnityEngine.InputLegacyModule.dll','UnityEngine.AnimationModule.dll','Virtuallyz.dll','Virtuallyz.VRShooter.dll') | ForEach-Object { '/reference:' + (Join-Path $lib $_) }
$refs += '/reference:' + (Join-Path $core 'BepInEx.dll')
$refs += '/reference:' + (Join-Path $core '0Harmony.dll')
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
& $compiler /noconfig /nologo /target:library /optimize+ /nostdlib+ /warn:4 ('/out:' + $Output) @refs (Join-Path $PSScriptRoot 'AbsoluteAim.cs') (Join-Path $PSScriptRoot 'RawMouseReader.cs')
if ($LASTEXITCODE -ne 0) { throw 'Aim compilation failed.' }
