# Makes a separate copy of your own Hollow Knight (about 5 GB) with BepInEx, whose saves stay in its own folder.
# Example: .\new-test-copy.ps1 -Steam 'D:\SteamLibrary\steamapps\common\Hollow Knight' -Game 'D:\HollowKnight-DS-Test'
param([Parameter(Mandatory)][string]$Steam, [Parameter(Mandatory)][string]$Game,
      [string]$Saves = "$env:USERPROFILE\AppData\LocalLow\Team Cherry\Hollow Knight")
$ErrorActionPreference = 'Stop'
if ($Game -match 'steamapps') { throw 'Keep the test copy out of the Steam library.' }
if (Test-Path $Game) { throw "$Game already exists." }
if (-not (Test-Path "$Steam\hollow_knight.exe")) { throw "No hollow_knight.exe in $Steam" }
$bep = (Get-Content "$PSScriptRoot\..\package\companion.json" -Raw | ConvertFrom-Json).install.downloads[0]
$zip = Join-Path ([IO.Path]::GetTempPath()) 'hkds-bepinex.zip'
[Net.ServicePointManager]::SecurityProtocol = 'Tls12'
Invoke-WebRequest $bep.url -OutFile $zip -UseBasicParsing
if ((Get-FileHash $zip).Hash -ne $bep.sha256) { throw 'The BepInEx download does not match its pinned hash.' }
Copy-Item $Steam $Game -Recurse
Expand-Archive $zip $Game -Force
Remove-Item $zip
& "$PSScriptRoot\isolate-test-copy.ps1" -Game $Game -SaveBackup $Saves
"Now set HKDS_TEST_COPY to $Game"
