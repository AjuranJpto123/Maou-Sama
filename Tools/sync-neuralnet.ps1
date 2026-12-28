# =====================================================================
#  Copie le moteur NeuralNet (projet DessinIA) dans le projet Unity.
#
#  Le moteur est écrit et testé UNE seule fois, dans DessinIA/NeuralNet.
#  Ce script en copie les fichiers .cs dans Assets/NeuralNet/ (sans bin/ ni obj/).
#  À relancer après chaque modification du moteur :
#
#     powershell -ExecutionPolicy Bypass -File Tools\sync-neuralnet.ps1
#
#  Option : -Source pour indiquer un autre emplacement de DessinIA/NeuralNet.
# =====================================================================
param(
    [string]$Source = "$env:USERPROFILE\Documents\GitHub\DessinIA\NeuralNet"
)

$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path -Parent $PSScriptRoot
$target = Join-Path $projectRoot 'Assets\NeuralNet'

if (-not (Test-Path $Source)) {
    throw "Moteur introuvable : $Source (utilisez -Source pour indiquer le bon dossier)"
}

New-Item -ItemType Directory -Force $target | Out-Null

# Fichiers .cs du moteur, hors dossiers de compilation.
$files = Get-ChildItem $Source -Filter *.cs -Recurse |
    Where-Object { $_.FullName -notmatch '\\(bin|obj)\\' }

# On supprime d'abord les anciens .cs copiés (et leurs .meta) qui n'existent plus dans le moteur.
$names = $files | ForEach-Object { $_.Name }
Get-ChildItem $target -Filter *.cs | Where-Object { $names -notcontains $_.Name } | ForEach-Object {
    Remove-Item $_.FullName
    if (Test-Path "$($_.FullName).meta") { Remove-Item "$($_.FullName).meta" }
    Write-Host "  supprimé : $($_.Name)"
}

foreach ($file in $files) {
    Copy-Item $file.FullName (Join-Path $target $file.Name) -Force
    Write-Host "  copié    : $($file.Name)"
}

Write-Host ""
Write-Host "$($files.Count) fichier(s) copiés dans Assets\NeuralNet."
Write-Host "Revenez dans Unity : il recompile automatiquement."
