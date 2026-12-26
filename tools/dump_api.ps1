# Dumps every type, property and method of the game's IL2CPP proxy assembly to a text file,
# one line each, for grepping (the proxies have no method bodies, only signatures).
# Needs MelonLoader to have generated Il2CppAssemblies once (first launch with the loader).
#   powershell -ExecutionPolicy Bypass -File tools\dump_api.ps1 [-Out <file>]
param(
    [string]$Game = $(if ($env:ADVR_GAME_DIR) { $env:ADVR_GAME_DIR } else { "E:\SteamLibrary\steamapps\common\Ancient Dungeon VR" }),
    [string]$Out = "$env:TEMP\advr_api.txt"
)
Add-Type -Path "$Game\MelonLoader\net6\Mono.Cecil.dll"
$m = [Mono.Cecil.ModuleDefinition]::ReadModule("$Game\MelonLoader\Il2CppAssemblies\Il2CppADVR.dll")
$sb = New-Object System.Text.StringBuilder
function Add-Types($types) {
    foreach ($t in $types) {
        $base = if ($t.BaseType) { $t.BaseType.Name } else { "" }
        [void]$sb.AppendLine("T $($t.FullName) : $base")
        if ($t.IsEnum) {
            foreach ($f in $t.Fields) { if ($f.Name -ne "value__") { [void]$sb.AppendLine("E $($t.Name).$($f.Name)") } }
        }
        foreach ($p in $t.Properties) { [void]$sb.AppendLine("P $($t.Name).$($p.Name) : $($p.PropertyType.Name)") }
        foreach ($me in $t.Methods) {
            if ($me.IsGetter -or $me.IsSetter -or $me.Name -like "*NativeMethodInfoPtr*" -or $me.Name -like "Method_*" -or $me.Name -like ".c*") { continue }
            $ps = ($me.Parameters | ForEach-Object { "$($_.ParameterType.Name) $($_.Name)" }) -join ", "
            $st = if ($me.IsStatic) { "static " } else { "" }
            [void]$sb.AppendLine("M $($t.Name).$($me.Name)($ps) : $st$($me.ReturnType.Name)")
        }
        if ($t.HasNestedTypes) { Add-Types $t.NestedTypes }
    }
}
Add-Types $m.Types
[System.IO.File]::WriteAllText($Out, $sb.ToString())
Write-Output "wrote $Out"
