# Makes the TEST COPY of the game keep its saves in its own folder and never send achievements. Never run this on the Steam install.
param([Parameter(Mandatory)][string]$Game, [Parameter(Mandatory)][string]$SaveBackup)
$ErrorActionPreference = 'Stop'
if ($Game -match 'steamapps') { throw 'Refusing to touch a Steam library.' }
$managed = "$Game\Hollow Knight Silksong_Data\Managed"
$dll = "$managed\Assembly-CSharp.dll"; $orig = "$dll.orig"
if (-not (Test-Path $orig)) { Copy-Item $dll $orig }
$saves = "$Game\TestSaves"
# The game keeps saves in a folder per Steam user, or 'default' when Steam is not running.
$user = Get-ChildItem $SaveBackup -Directory | Where-Object { Test-Path "$($_.FullName)\user1.dat" } | Select-Object -First 1
if (-not $user) { throw "No user1.dat below $SaveBackup" }
foreach ($d in $user.Name, 'default') { New-Item -ItemType Directory -Force "$saves\$d" | Out-Null; Copy-Item "$($user.FullName)\*.dat" "$saves\$d" -Force }

[void][Reflection.Assembly]::LoadFrom("$Game\BepInEx\core\Mono.Cecil.dll")
$res = New-Object Mono.Cecil.DefaultAssemblyResolver; $res.AddSearchDirectory($managed)
$rp = New-Object Mono.Cecil.ReaderParameters; $rp.AssemblyResolver = $res; $rp.InMemory = $true
$m = [Mono.Cecil.ModuleDefinition]::ReadModule($orig, $rp)
$n = 0; $stats = @()
foreach ($t in $m.GetTypes()) { foreach ($me in $t.Methods) { if ($me.HasBody) {
    foreach ($i in $me.Body.Instructions) {
        if ($i.Operand -is [Mono.Cecil.MethodReference] -and $i.Operand.Name -eq 'get_persistentDataPath') {
            $i.OpCode = [Mono.Cecil.Cil.OpCodes]::Ldstr; $i.Operand = $saves; $n++
        }
        if ("$($i.Operand)" -match 'Steamworks\.SteamUserStats::(Set|Store|Reset|Clear|Indicate|Upload)' -and $stats -notcontains $me) { $stats += $me }
    } } } }
if ($n -lt 5) { throw "Only $n save path calls found" }
if (-not $stats) { throw 'No achievement calls found: check how this version reports them.' }
foreach ($me in $stats) {
    if ($me.ReturnType.FullName -ne 'System.Void') { throw "$($me.FullName) returns something" }
    $me.Body.ExceptionHandlers.Clear(); $me.Body.Instructions.Clear(); $me.Body.GetILProcessor().Emit([Mono.Cecil.Cil.OpCodes]::Ret)
}
$m.Write($dll)
$left = 0
$chk = [Mono.Cecil.ModuleDefinition]::ReadModule($dll, $rp)
foreach ($t in $chk.GetTypes()) { foreach ($me in $t.Methods) { if ($me.HasBody) { foreach ($i in $me.Body.Instructions) {
    if ("$($i.Operand)" -match '::get_persistentDataPath|SteamUserStats::(Set|Store|Reset|Clear|Indicate|Upload)') { $left++ } } } } }
if ($left) { throw "$left calls left" }
# Without this file the game runs without Steam, so Steam Cloud never sees the copy.
Get-ChildItem "$Game\Hollow Knight Silksong_Data\Plugins" -Recurse -Filter steam_api64.dll | Remove-Item
if (Test-Path "$Game\steam_appid.txt") { Remove-Item "$Game\steam_appid.txt" }
"redirected $n save path calls, silenced $($stats.Name -join ', '), $left left; saves in $saves"
