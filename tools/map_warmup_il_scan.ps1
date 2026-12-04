#Requires -Version 7
<#
.SYNOPSIS
    The IL filter of tools/map_warmup_list.py: which methods of a candidate list read a static field of a type
    with an initialiser, and which are generic or missing. Reads assembly files; runs no game code.
.EXAMPLE
    pwsh -NoProfile -File tools/map_warmup_il_scan.ps1 -List cand.tsv -Out scan.tsv -GameDir 'E:\Steam\...\Mount & Blade II Bannerlord' -TaomDir TAOM.Tests\bin\Debug\net472
.NOTES
    Input and output formats: tools/map_warmup_il_scan.cs. Runs at below-normal priority on two cores.
#>
param(
    [Parameter(Mandatory = $true)][string]$List,
    [Parameter(Mandatory = $true)][string]$Out,
    [Parameter(Mandatory = $true)][string]$GameDir,
    [Parameter(Mandatory = $true)][string]$TaomDir
)
$ErrorActionPreference = 'Stop'
(Get-Process -Id $PID).PriorityClass = 'BelowNormal'
(Get-Process -Id $PID).ProcessorAffinity = 3

$refs = 'System.Reflection.Metadata', 'System.Collections', 'System.Collections.Immutable', 'System.Linq', 'System.Runtime',
    'System.Reflection.Primitives', 'System.Reflection.Emit.ILGeneration', 'System.Reflection.Emit.Lightweight',
    'System.Console', 'System.Memory', 'System.Reflection', 'System.Runtime.Extensions', 'netstandard', 'System.Private.CoreLib'
Add-Type -Path (Join-Path $PSScriptRoot 'map_warmup_il_scan.cs') -ReferencedAssemblies $refs

# The engine's own assemblies, the vanilla modules and TAOM's libraries, then the TAOM build (its names win nothing:
# the first assembly that defines a type name is the one the scan reads, so a stale installed TAOM.dll comes last).
$dlls = @(Get-ChildItem (Join-Path $GameDir 'bin\Win64_Shipping_Client') -Filter 'TaleWorlds*.dll')
foreach ($m in 'Native', 'SandBox', 'SandBoxCore', 'StoryMode', 'CustomBattle', 'BirthAndDeath', 'TAOM.Dependencies') {
    $p = Join-Path $GameDir "Modules\$m\bin\Win64_Shipping_Client"
    if (Test-Path $p) { $dlls += @(Get-ChildItem $p -Filter '*.dll') }
}
$taom = @('TAOM.dll', 'TAOM.Client.dll') | ForEach-Object { Join-Path $TaomDir $_ } | Where-Object { Test-Path $_ }
if ($taom.Count -ne 2) { throw "TAOM.dll and TAOM.Client.dll are not both in $TaomDir" }
$dlls = @($taom | ForEach-Object { Get-Item $_ }) + $dlls

[MapWarmupIlScan]::Run((Resolve-Path $List).Path, [IO.Path]::GetFullPath($Out), [string[]]($dlls | ForEach-Object { $_.FullName }))
