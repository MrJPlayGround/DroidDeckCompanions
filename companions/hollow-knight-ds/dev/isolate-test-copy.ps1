# Makes the TEST COPY of the game keep its saves in its own folder. Never run this on the Steam install.
param([Parameter(Mandatory)][string]$Game, [Parameter(Mandatory)][string]$SaveBackup)
$ErrorActionPreference = 'Stop'
if ($Game -match 'steamapps') { throw 'Refusing to touch a Steam library.' }
$managed = "$Game\hollow_knight_Data\Managed"
$dll = "$managed\Assembly-CSharp.dll"; $orig = "$dll.orig"
if (-not (Test-Path $orig)) { Copy-Item $dll $orig }
$saves = "$Game\TestSaves"
New-Item -ItemType Directory -Force $saves | Out-Null
Copy-Item "$SaveBackup\*.dat" $saves -Force

[void][Reflection.Assembly]::LoadFrom("$Game\BepInEx\core\Mono.Cecil.dll")
$res = New-Object Mono.Cecil.DefaultAssemblyResolver; $res.AddSearchDirectory($managed)
$rp = New-Object Mono.Cecil.ReaderParameters; $rp.AssemblyResolver = $res; $rp.InMemory = $true
$m = [Mono.Cecil.ModuleDefinition]::ReadModule($orig, $rp)
$n = 0
foreach ($t in $m.GetTypes()) { foreach ($me in $t.Methods) { if ($me.HasBody) { foreach ($i in $me.Body.Instructions) {
    if ($i.Operand -is [Mono.Cecil.MethodReference] -and $i.Operand.Name -eq 'get_persistentDataPath') {
        $i.OpCode = [Mono.Cecil.Cil.OpCodes]::Ldstr; $i.Operand = $saves; $n++
    } } } } }
if ($n -lt 5) { throw "Only $n save path calls found" }
$m.Write($dll)
$left = 0
$chk = [Mono.Cecil.ModuleDefinition]::ReadModule($dll, $rp)
foreach ($t in $chk.GetTypes()) { foreach ($me in $t.Methods) { if ($me.HasBody) { foreach ($i in $me.Body.Instructions) { if ("$($i.Operand)" -match '::get_persistentDataPath') { $left++ } } } } }
# Without this file the game runs without Steam, so Steam Cloud never sees the copy.
Get-ChildItem "$Game\hollow_knight_Data\Plugins" -Recurse -Filter steam_api64.dll | Remove-Item
if (Test-Path "$Game\steam_appid.txt") { Remove-Item "$Game\steam_appid.txt" }
"redirected $n save path calls, $left left; saves in $saves"
