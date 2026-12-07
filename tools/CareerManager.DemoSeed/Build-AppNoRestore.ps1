$ErrorActionPreference = 'Continue'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
Set-Location $root
$log = Join-Path $root 'demo-data\app-build-no-restore.txt'
$output = & dotnet build --no-restore 'Carreer_manager\Carreer_manager.csproj' 2>&1
$exitCode = $LASTEXITCODE
$output | Set-Content -LiteralPath $log -Encoding UTF8
"EXIT_CODE=$exitCode" | Add-Content -LiteralPath $log -Encoding UTF8
exit $exitCode
