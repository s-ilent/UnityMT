# Headless Unity validation run.
#
# Uses an isolated project (Validation~/Project) that references the UnityMT
# package by path, so the user's VRChat project is never opened and its scenes and
# materials cannot be touched. UnityMT.ValidationBatch drives the same import path
# as the Scene Browser and inspects the resulting prefabs.
#
#   pwsh -File run-unity-validation.ps1 -Stages st0322,st0330
param(
  [string]$Unity = '',
  [string]$Install = '',
  [string]$Stages = 'st0322',
  [int]$Region = 5,
  [int]$Collision = 1,
  [string]$RemapTest = 'auto',
  [switch]$Grass,
  [switch]$OutdoorProps,
  [switch]$LinkedRegions,
  [switch]$Render,
  [switch]$DoubleSided,
  [switch]$Flat,
  [switch]$IncludeSpecial,
  [string]$RigidAsset = '',
  [switch]$ProjectionAudit,
  [string]$Isolate = '',
  [switch]$AnimatedProps,
  [string]$MotionTest = '',
  [switch]$ResetRigid,
  [string]$ParticleAssets = '',
  [int]$TimeoutMinutes = 60
)

$ErrorActionPreference = 'Stop'
if (-not $Unity) { throw '-Unity <path to Unity.exe> is required' }
if (-not $Install) { throw '-Install <Dragon''s Dogma Online install directory> is required' }
$here = Split-Path -Parent $PSScriptRoot           # Validation~
$project = Join-Path $here 'Project'
$results = Join-Path $here 'Results'
New-Item -ItemType Directory -Force $results | Out-Null
New-Item -ItemType Directory -Force (Join-Path $project 'Assets') | Out-Null
$log = Join-Path $results 'unity-batch.log'

# ProjectSettings/ProjectVersion.txt and Packages/manifest.json are checked in;
# Unity generates the remainder of the project on first open.
#
# A config file avoids command-line quoting entirely: the install path contains
# both spaces and an apostrophe.
$config = [ordered]@{
  install   = (Resolve-Path $Install).Path
  output    = (Resolve-Path $results).Path
  stages    = @($Stages.Split(',') | Where-Object { $_ })
  region    = $Region
  collision = $Collision
  props     = $true
  trees     = $true
  lights    = $true
  grass     = [bool]$Grass
  outdoorProps = [bool]$OutdoorProps
  includeLinkedRegions = [bool]$LinkedRegions
  render    = [bool]$Render
  doubleSided = [bool]$DoubleSided
  flat      = [bool]$Flat
  includeSpecial = [bool]$IncludeSpecial
  rigidAsset = $RigidAsset
  projectionAudit = [bool]$ProjectionAudit
  isolate   = $Isolate
  animatedProps = [bool]$AnimatedProps
  motionTest = $MotionTest
  resetRigid = [bool]$ResetRigid
  particleAssets = $ParticleAssets
  reimport  = $true
  remapTest = $RemapTest
}
$configPath = Join-Path $results 'validation-config.json'
$config | ConvertTo-Json -Depth 4 | Set-Content -Encoding utf8 $configPath

$graphics = if ($Render) { @() } else { @('-nographics') }
$arguments = @(
  '-batchmode', '-quit',
  $graphics
  '-projectPath', $project,
  '-executeMethod', 'UnityMT.ValidationBatch.Run',
  '-logFile', $log,
  '--', '--config', $configPath
)

$sw = [Diagnostics.Stopwatch]::StartNew()
# Unity.exe re-execs itself, so the launched process is not the one doing the work.
Start-Process -FilePath $Unity -ArgumentList $arguments | Out-Null
Start-Sleep -Seconds 8

$escaped = [regex]::Escape($project)
while ($sw.Elapsed.TotalMinutes -lt $TimeoutMinutes) {
  $running = Get-CimInstance Win32_Process -Filter "Name = 'Unity.exe'" |
    Where-Object { $_.CommandLine -match $escaped }
  if (-not $running) { break }
  Start-Sleep -Seconds 5
}
$code = 0
if ($sw.Elapsed.TotalMinutes -ge $TimeoutMinutes) { Write-Warning "timed out after $TimeoutMinutes minutes"; $code = 124 }
Write-Host "unity batch finished in $([math]::Round($sw.Elapsed.TotalSeconds,1))s (log: $log)"
if (-not (Test-Path (Join-Path $results 'stage-unity.json'))) { Write-Warning 'stage-unity.json was not produced'; if ($code -eq 0) { $code = 1 } }
exit $code
