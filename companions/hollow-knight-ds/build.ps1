# Compiles the mod against a copy of the game that has BepInEx. -Test also installs it there with the test driver.
param([string]$Game = $env:HKDS_TEST_COPY, [switch]$Test)
$ErrorActionPreference = 'Stop'
if (-not $Game) { throw 'Make a test copy with dev\new-test-copy.ps1 and set HKDS_TEST_COPY to its folder.' }
$root = $PSScriptRoot
$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$managed = "$Game\hollow_knight_Data\Managed"
$game_dll = "$managed\Assembly-CSharp.dll"
$refs = @("$Game\BepInEx\core\BepInEx.dll", $game_dll) + (
    'mscorlib', 'netstandard', 'System', 'System.Core', 'PlayMaker', 'Assembly-CSharp-firstpass', 'TeamCherry.Localization', 'TeamCherry.SharedUtils',
    'TeamCherry.TK2D', 'UnityEngine', 'UnityEngine.CoreModule', 'UnityEngine.ImageConversionModule', 'UnityEngine.Physics2DModule', 'UnityEngine.AudioModule',
    'UnityEngine.ScreenCaptureModule' | ForEach-Object { "$managed\$_.dll" })
function Compile($out, $sources) {
    New-Item -ItemType Directory -Force (Split-Path $out) | Out-Null
    & $csc /nologo /noconfig /nostdlib /target:library /optimize+ /warn:3 "/out:$out" ($refs | ForEach-Object { "/r:$_" }) $sources
    if ($LASTEXITCODE) { throw "csc failed for $out" }
}
$mod = "$root\package\game\BepInEx\plugins\HollowKnightDS\HollowKnightDS.dll"
Compile $mod (Get-ChildItem "$root\src\HollowKnightDS\*.cs" | ForEach-Object FullName)
if ($Test) {
    if ($Game -match 'steamapps') { throw 'The test driver only goes in the test copy.' }
    New-Item -ItemType Directory -Force "$Game\BepInEx\plugins\HollowKnightDS" | Out-Null
    Copy-Item $mod "$Game\BepInEx\plugins\HollowKnightDS\"
    Compile "$Game\BepInEx\plugins\TestDriver.dll" "$root\dev\TestDriver.cs"
}
'build ok'
