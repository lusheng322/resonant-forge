$ErrorActionPreference = 'Stop'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET/Framework64/v4.0.30319/csc.exe'
$rules = Join-Path $PSScriptRoot '../Assets/Game/EnemyRules.cs'
$checks = Join-Path $PSScriptRoot 'EnemyRulesChecks.cs'
$exe = Join-Path ([IO.Path]::GetTempPath()) ("ForgeEnemyChecks-{0}.exe" -f [Guid]::NewGuid())
try {
    & $compiler /nologo /target:exe "/out:$exe" $rules $checks
    if ($LASTEXITCODE -ne 0) { throw "Compiler exit $LASTEXITCODE" }
    & $exe
    if ($LASTEXITCODE -ne 0) { throw "Enemy checks exit $LASTEXITCODE" }
}
finally {
    if (Test-Path -LiteralPath $exe) { Remove-Item -LiteralPath $exe }
}
