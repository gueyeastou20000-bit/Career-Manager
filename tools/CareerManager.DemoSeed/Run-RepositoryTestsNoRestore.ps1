$ErrorActionPreference = 'Continue'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
Set-Location $root
$log = Join-Path $root 'demo-data\repository-tests-no-restore.txt'
$output = & dotnet run --no-restore --project 'tests\Carreer_manager.RepositoryTests\Carreer_manager.RepositoryTests.csproj' 2>&1
$exitCode = $LASTEXITCODE
$output | Set-Content -LiteralPath $log -Encoding UTF8
"EXIT_CODE=$exitCode" | Add-Content -LiteralPath $log -Encoding UTF8
exit $exitCode
