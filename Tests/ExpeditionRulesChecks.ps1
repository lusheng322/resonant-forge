$ErrorActionPreference = 'Stop'
$framework = Join-Path $env:WINDIR 'Microsoft.NET/Framework64/v4.0.30319'
$sdk = Join-Path (Split-Path (Get-Command dotnet).Source) 'sdk'
$compiler = Get-ChildItem $sdk -Directory | Where-Object { $_.Name -match '^\d+\.\d+\.\d+$' } |
    Sort-Object { [version]$_.Name } -Descending | Select-Object -First 1
$roslyn = Join-Path $compiler.FullName 'Roslyn/bincore/csc.dll'
$game = Join-Path $PSScriptRoot '../Assets/Game'
$exe = Join-Path ([IO.Path]::GetTempPath()) ("ExpeditionChecks-{0}.exe" -f [Guid]::NewGuid())
try {
    & dotnet $roslyn /nologo /target:exe "/out:$exe" "/r:$framework/mscorlib.dll" "/r:$framework/System.dll" "/r:$framework/System.Core.dll" "$game/SkillBuild.cs" "$game/RunData.cs" "$PSScriptRoot/ExpeditionRulesChecks.cs"
    if ($LASTEXITCODE -ne 0) { throw "Compiler exit $LASTEXITCODE" }
    & $exe
    if ($LASTEXITCODE -ne 0) { throw "Checks exit $LASTEXITCODE" }
}
finally {
    if (Test-Path -LiteralPath $exe) { Remove-Item -LiteralPath $exe }
}
