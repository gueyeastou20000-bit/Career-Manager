<#
.SYNOPSIS
    Installe la base de démonstration Career Manager si elle n'existe pas encore.

.DESCRIPTION
    Appelé automatiquement à la première compilation Debug de Carreer_manager
    (cible MSBuild InstallDemoDatabaseOnFirstBuild), ou à la main :

        powershell -ExecutionPolicy Bypass -File tools\CareerManager.DemoSeed\Install-DemoDatabase.ps1

    - Si la base existe déjà, le script ne fait rien (sauf avec -Force, qui relance
      l'installation : l'installateur sauvegarde la base avant de la mettre à jour).
    - Mot de passe des comptes de démo : CAREER_MANAGER_DEMO_PASSWORD s'il est défini ;
      sinon un mot de passe aléatoire est généré une fois et rangé dans
      %LOCALAPPDATA%\CareerManagerDemo\demo-password.txt (lisible par ton seul compte
      Windows, jamais dans le dépôt). Le mot de passe n'est jamais affiché.
    - Aucune commande git n'est exécutée.
#>
[CmdletBinding()]
param(
    [string]$DatabasePath = (Join-Path $env:LOCALAPPDATA 'CareerManagerDemo\career_manager_demo.db'),
    [switch]$Force
)

$ErrorActionPreference = 'Stop'
$repositoryRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$toolProject = Join-Path $PSScriptRoot 'CareerManager.DemoSeed.csproj'
$DatabasePath = [Environment]::ExpandEnvironmentVariables($DatabasePath)
$demoFolder = Split-Path -Parent $DatabasePath

if ((Test-Path -LiteralPath $DatabasePath) -and -not $Force) {
    Write-Host "Career Manager : base de démonstration déjà installée ($DatabasePath)."
    exit 0
}

function New-DemoPassword {
    # 20 caractères, avec au moins une majuscule, une minuscule et un chiffre (règle de l'installateur).
    $upper = 'ABCDEFGHJKLMNPQRSTUVWXYZ'
    $lower = 'abcdefghijkmnopqrstuvwxyz'
    $digits = '23456789'
    $all = $upper + $lower + $digits
    $rng = [System.Security.Cryptography.RandomNumberGenerator]::Create()
    $bytes = New-Object byte[] 20
    $rng.GetBytes($bytes)
    $chars = for ($i = 0; $i -lt 20; $i++) { $all[$bytes[$i] % $all.Length] }
    $chars[0] = $upper[$bytes[0] % $upper.Length]
    $chars[1] = $lower[$bytes[1] % $lower.Length]
    $chars[2] = $digits[$bytes[2] % $digits.Length]
    return -join $chars
}

$password = $env:CAREER_MANAGER_DEMO_PASSWORD
$passwordFile = Join-Path $demoFolder 'demo-password.txt'
if ([string]::IsNullOrEmpty($password)) {
    New-Item -ItemType Directory -Force -Path $demoFolder | Out-Null
    if (Test-Path -LiteralPath $passwordFile) {
        $password = (Get-Content -LiteralPath $passwordFile -Raw).Trim()
    }
    else {
        $password = New-DemoPassword
        Set-Content -LiteralPath $passwordFile -Value $password -Encoding UTF8 -NoNewline
        # Fichier réservé au compte Windows courant.
        & icacls $passwordFile /inheritance:r /grant:r "$($env:USERNAME):(R,W)" | Out-Null
        Write-Host "Career Manager : mot de passe des comptes de démo généré dans $passwordFile"
    }
}

Write-Host "Career Manager : installation de la base de démonstration dans $DatabasePath ..."
$env:CAREER_MANAGER_DEMO_PASSWORD = $password
try {
    # L'outil écrit en UTF-8 : on décode sa sortie en UTF-8 puis on la réaffiche
    # avec l'encodage de la console (accents lisibles dans Visual Studio et le terminal).
    $consoleEncoding = [Console]::OutputEncoding
    [Console]::OutputEncoding = [System.Text.Encoding]::UTF8
    try {
        $output = & dotnet run --project $toolProject -- --init-demo --database $DatabasePath --repository-root $repositoryRoot 2>&1
        $exitCode = $LASTEXITCODE
    }
    finally {
        [Console]::OutputEncoding = $consoleEncoding
    }
    $output | ForEach-Object { Write-Host $_ }
}
finally {
    Remove-Item Env:\CAREER_MANAGER_DEMO_PASSWORD -ErrorAction SilentlyContinue
}

if ($exitCode -ne 0) {
    Write-Warning "Career Manager : l'installation de la base de démonstration a échoué (code $exitCode). Relance ce script à la main pour voir le détail."
    exit $exitCode
}
Write-Host "Career Manager : base de démonstration prête. Comptes : voir tools\CareerManager.DemoSeed\README.md"
exit 0
