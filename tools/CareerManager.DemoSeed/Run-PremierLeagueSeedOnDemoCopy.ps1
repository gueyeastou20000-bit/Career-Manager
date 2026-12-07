$ErrorActionPreference = 'Continue'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
Set-Location $root
$database = Join-Path $root 'demo-data\career_manager_demo_20261207.db'
$log = Join-Path $root 'demo-data\premier-league-seed-run.txt'
$output = & dotnet run --no-restore --project 'tools\CareerManager.DemoSeed\CareerManager.DemoSeed.csproj' -- --seed-premier-league --database $database --repository-root $root 2>&1
$exitCode = $LASTEXITCODE
$output | Set-Content -LiteralPath $log -Encoding UTF8
"EXIT_CODE=$exitCode`nTARGET_DATABASE=$database" | Add-Content -LiteralPath $log -Encoding UTF8
exit $exitCode
