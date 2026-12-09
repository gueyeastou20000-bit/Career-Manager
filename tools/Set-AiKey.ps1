<#
.SYNOPSIS
    Installe la clé OpenRouter de Career Manager sur ce PC, chiffrée pour le compte Windows courant.

.DESCRIPTION
    Une seule clé OpenRouter donne accès à Claude, GPT, Gemini, Mistral, DeepSeek...
    La clé est chiffrée avec DPAPI (illisible depuis un autre compte ou un autre PC) et enregistrée dans
    %LOCALAPPDATA%\CareerManager\ai-settings.json. Elle n'est jamais écrite dans le dépôt git.

    Trois façons de l'utiliser :
      .\tools\Set-AiKey.ps1                      # demande la clé (saisie masquée)
      .\tools\Set-AiKey.ps1 -FromFile .ai-key    # lit la clé dans un fichier (fait automatiquement à la compilation)
      .\tools\Set-AiKey.ps1 -Remove              # supprime la clé de ce PC

    Astuce équipe : déposez la clé partagée dans un fichier « .ai-key » à la racine du dépôt (ignoré par git),
    la compilation l'installera toute seule. Partagez ce fichier par un canal privé, jamais via GitHub.

.PARAMETER Model
    Modèle par défaut à enregistrer, par exemple anthropic/claude-sonnet-5.5 (facultatif).
#>
[CmdletBinding()]
param(
    [string]$FromFile,
    [string]$Model,
    [switch]$Remove,
    [switch]$Quiet,
    [string]$SettingsPath = (Join-Path $env:LOCALAPPDATA 'CareerManager\ai-settings.json')
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Security
# Doit rester identique à AiLocalSettingsStore.Entropy.
$entropy = [System.Text.Encoding]::UTF8.GetBytes('CareerManager.AI.v1')

function Read-Settings {
    if (Test-Path -LiteralPath $SettingsPath) {
        try { return Get-Content -LiteralPath $SettingsPath -Raw -Encoding UTF8 | ConvertFrom-Json } catch { }
    }
    return [pscustomobject]@{ EncryptedKey = $null; ModelId = $null }
}

function Get-StoredKey($settings) {
    if ([string]::IsNullOrWhiteSpace($settings.EncryptedKey)) { return $null }
    try {
        $bytes = [System.Security.Cryptography.ProtectedData]::Unprotect(
            [Convert]::FromBase64String($settings.EncryptedKey), $entropy, 'CurrentUser')
        return [System.Text.Encoding]::UTF8.GetString($bytes)
    } catch { return $null }
}

function Save-Settings($encryptedKey, $modelId) {
    $dir = Split-Path -Parent $SettingsPath
    if (-not (Test-Path -LiteralPath $dir)) { New-Item -ItemType Directory -Path $dir -Force | Out-Null }
    $json = [ordered]@{ EncryptedKey = $encryptedKey; ModelId = $modelId } | ConvertTo-Json
    [System.IO.File]::WriteAllText($SettingsPath, $json, (New-Object System.Text.UTF8Encoding($false)))
}

$settings = Read-Settings
$modelId = if ($Model) { $Model.Trim() } else { $settings.ModelId }
if ($modelId -and $modelId -notmatch '^~?[a-z0-9][a-z0-9._-]*/[a-z0-9][a-z0-9._:-]*$') {
    throw "Identifiant de modèle invalide : $modelId (format attendu : fournisseur/modele)."
}

if ($Remove) {
    Save-Settings $null $modelId
    if (-not $Quiet) { Write-Host 'Clé IA supprimée de ce PC.' }
    return
}

if ($FromFile) {
    if (-not (Test-Path -LiteralPath $FromFile)) { throw "Fichier introuvable : $FromFile" }
    $key = (Get-Content -LiteralPath $FromFile -Raw -Encoding UTF8)
} else {
    $secure = Read-Host 'Collez la clé OpenRouter (sk-or-...)' -AsSecureString
    $ptr = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($secure)
    try { $key = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($ptr) }
    finally { [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($ptr) }
}

# Garde la première ligne non vide, sans commentaire (# ...) ni espaces.
$key = ($key -split "`r?`n" | ForEach-Object { $_.Trim() } | Where-Object { $_ -and -not $_.StartsWith('#') } | Select-Object -First 1)
if ([string]::IsNullOrWhiteSpace($key)) {
    if ($Quiet) { Write-Host 'Career Manager : .ai-key ne contient pas encore de clé (IA désactivée).'; return }
    throw 'Clé vide.'
}
if ($key -match '\s' -or $key.Length -gt 512) { throw 'Clé invalide.' }

if ((Get-StoredKey $settings) -eq $key -and $modelId -eq $settings.ModelId) {
    if (-not $Quiet) { Write-Host 'La clé IA est déjà installée sur ce PC.' }
    return
}

$encrypted = [Convert]::ToBase64String([System.Security.Cryptography.ProtectedData]::Protect(
    [System.Text.Encoding]::UTF8.GetBytes($key), $entropy, 'CurrentUser'))
Save-Settings $encrypted $modelId
Write-Host "Career Manager : clé IA installée pour $env:USERNAME ($SettingsPath)."
