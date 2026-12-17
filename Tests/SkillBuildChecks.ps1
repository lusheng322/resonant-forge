$ErrorActionPreference = 'Stop'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET/Framework64/v4.0.30319/csc.exe'
$source = Join-Path $PSScriptRoot '../Assets/Game'
$build = Join-Path $source 'SkillBuild.cs'
$triggers = Join-Path $source 'SkillTriggers.cs'
$checks = Join-Path $PSScriptRoot 'SkillBuildChecks.cs'
$executable = Join-Path ([IO.Path]::GetTempPath()) ("ForgeSkillChecks-{0}.exe" -f [Guid]::NewGuid())
try {
    & $compiler /nologo /target:exe "/out:$executable" $build $triggers $checks
    if ($LASTEXITCODE -ne 0) { throw "Compiler exit $LASTEXITCODE" }
    & $executable
    if ($LASTEXITCODE -ne 0) { throw "Skill checks exit $LASTEXITCODE" }
}
finally {
    if (Test-Path -LiteralPath $executable) { Remove-Item -LiteralPath $executable }
}
