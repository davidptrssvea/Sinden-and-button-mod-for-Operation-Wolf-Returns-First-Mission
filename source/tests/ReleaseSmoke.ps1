param(
    [Parameter(Mandatory=$true)][string]$PackageRoot,
    [Parameter(Mandatory=$true)][string]$Installer,
    [Parameter(Mandatory=$true)][string]$GamePath,
    [Parameter(Mandatory=$true)][string]$SindenExe,
    [Parameter(Mandatory=$true)][string]$TestRoot,
    [switch]$UseConfigCopy
)
$ErrorActionPreference = 'Stop'
if ($PSVersionTable.PSEdition -eq 'Core') { throw 'Run this test with Windows PowerShell (powershell.exe), using .NET Framework.' }
$releaseRoot = [IO.Path]::GetFullPath($PackageRoot)
[Reflection.Assembly]::LoadFile([IO.Path]::GetFullPath($Installer)) | Out-Null
$package = [WolfSetup.Engine]::EmbeddedPackage()
foreach ($entry in $package.GetEnumerator()) {
    $local = Join-Path $releaseRoot $entry.Key
    if (!(Test-Path -LiteralPath $local)) { throw ('Unexpected embedded file: ' + $entry.Key) }
    if ([WolfSetup.Engine]::Hash($entry.Value) -ne [WolfSetup.Engine]::FileHash($local)) { throw ('Embedded hash mismatch: ' + $entry.Key) }
}
[WolfSetup.Engine]::CheckGame([IO.Path]::GetFullPath($GamePath))
$smokeRoot = Join-Path ([IO.Path]::GetFullPath($TestRoot)) ('release-smoke-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Force -Path (Join-Path $smokeRoot 'OperationWolf_Data\Managed'),(Join-Path $smokeRoot 'gun') | Out-Null
Copy-Item -LiteralPath (Join-Path $GamePath 'OperationWolf.exe') -Destination $smokeRoot
Copy-Item -LiteralPath (Join-Path $GamePath 'OperationWolf_Data\Managed\Virtuallyz.VRShooter.dll') -Destination (Join-Path $smokeRoot 'OperationWolf_Data\Managed')
$fixtureGun = Join-Path $smokeRoot 'gun\Lightgun.exe'
Copy-Item -LiteralPath $SindenExe -Destination $fixtureGun
$xml = '<configuration><appSettings>'
foreach ($pair in [WolfSetup.Engine]::SindenMapping().GetEnumerator()) { $xml += '<add key="' + $pair.Key + '" value="99"/>' }
$xml += '<add key="Camera" value="KEEP"/></appSettings></configuration>'
if ($UseConfigCopy) {
    Copy-Item -LiteralPath ($SindenExe + '.config') -Destination ($fixtureGun + '.Config')
} else {
    [IO.File]::WriteAllText(($fixtureGun + '.Config'), $xml)
}
$original = [WolfSetup.Engine]::LoadConfig([IO.File]::ReadAllBytes($fixtureGun + '.Config'))
$before = [WolfSetup.Engine]::FileHash(($fixtureGun + '.Config'))
$engine = New-Object WolfSetup.Engine -ArgumentList (, $package)
$engine.Install($smokeRoot, $false, $null, $true)
if (Test-Path (Join-Path $smokeRoot 'BepInEx\plugins\OperationWolf.SindenButtons.dll')) { throw 'Buttons installed in aim-only mode' }
$engine.Restore($smokeRoot)
$gunHash = [WolfSetup.Engine]::FileHash($fixtureGun)
[IO.File]::AppendAllText($fixtureGun, 'test')
try {
    $engine.Install($smokeRoot, $true, $fixtureGun, $true)
    throw 'Modified executable was accepted'
} catch {
    if ($_.Exception.GetBaseException().Message -notlike 'Unrecognized Lightgun.exe*') { throw }
}
if ([WolfSetup.Engine]::FileHash($fixtureGun + '.Config') -ne $before -or [WolfSetup.Engine]::ReadState($smokeRoot)) { throw 'Rejected install changed files' }
Copy-Item -LiteralPath $SindenExe -Destination $fixtureGun -Force
$engine.Install($smokeRoot, $true, $fixtureGun, $true)
if (!(Test-Path (Join-Path $smokeRoot 'BepInEx\plugins\OperationWolf.SindenButtons.dll'))) { throw 'Optional component missing' }
$expected = [WolfSetup.Engine]::SindenMapping()
if ($expected.Count -ne 40) { throw 'Unexpected binding count' }
$actual = [WolfSetup.Engine]::LoadConfig([IO.File]::ReadAllBytes($fixtureGun + '.Config'))
foreach ($key in $expected.Keys) {
    $entry = $actual.SelectSingleNode("/configuration/appSettings/add[@key='$key']")
    if (!$entry -or $entry.GetAttribute('value') -cne $expected[$key]) { throw "Incorrect binding: $key" }
    $entry.SetAttribute('value', $original.SelectSingleNode("/configuration/appSettings/add[@key='$key']").GetAttribute('value'))
}
if ($actual.DocumentElement.OuterXml -cne $original.DocumentElement.OuterXml) { throw 'Unrelated settings changed' }
$engine.Restore($smokeRoot)
if ([WolfSetup.Engine]::FileHash(($fixtureGun + '.Config')) -ne $before) { throw 'Sinden restore mismatch' }
[pscustomobject]@{
    EmbeddedFiles=$package.Count
    AllEmbeddedHashesMatch=$true
    ProductionVersionChecks=$true
    LightgunSHA256=$gunHash
    CopiedConfig=[bool]$UseConfigCopy
    VerifiedMappings=$expected.Count
    ModifiedExeRejected=$true
    AimOnlyAndOptionalReleaseInstall=$true
    ExactSindenRestore=$true
} | ConvertTo-Json | Tee-Object (Join-Path $TestRoot 'release-smoke-results.txt')
