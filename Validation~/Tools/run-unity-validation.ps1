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
  [switch]$Render,
  [switch]$DoubleSided,
  [switch]$Flat,
  [switch]$IncludeSpecial,
  [string]$RigidAsset = '',
  [switch]$ProjectionAudit,
  [string]$Isolate = '',
  [switch]$AnimatedProps,
  [switch]$GraphlitMaterials,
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
$report = Join-Path $results 'stage-unity.json'

$escaped = [regex]::Escape($project)
function Get-ValidationProcess {
  Get-CimInstance Win32_Process -Filter "Name = 'Unity.exe'" |
    Where-Object { $_.CommandLine -match $escaped }
}
if (Get-ValidationProcess) { throw 'The validation project is already open in Unity' }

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
  render    = [bool]$Render
  doubleSided = [bool]$DoubleSided
  flat      = [bool]$Flat
  includeSpecial = [bool]$IncludeSpecial
  rigidAsset = $RigidAsset
  projectionAudit = [bool]$ProjectionAudit
  isolate   = $Isolate
  animatedProps = [bool]$AnimatedProps
  graphlitMaterials = [bool]$GraphlitMaterials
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
  '-projectPath', ('"{0}"' -f $project),
  '-executeMethod', 'UnityMT.ValidationBatch.Run',
  '-logFile', ('"{0}"' -f $log),
  '--', '--config', ('"{0}"' -f $configPath)
)

$sw = [Diagnostics.Stopwatch]::StartNew()
# Unity.exe re-execs itself, so the launched process is not the one doing the work.
# A report from an earlier run must never satisfy this run's completion check.
if (Test-Path -LiteralPath $report) { Remove-Item -LiteralPath $report }
$process = Start-Process -FilePath $Unity -ArgumentList $arguments -PassThru
Start-Sleep -Seconds 8

while ($sw.Elapsed.TotalMinutes -lt $TimeoutMinutes) {
  $process.Refresh()
  if ($process.HasExited -and -not (Get-ValidationProcess)) { break }
  Start-Sleep -Seconds 5
}
$code = 0
if ($sw.Elapsed.TotalMinutes -ge $TimeoutMinutes) { Write-Warning "timed out after $TimeoutMinutes minutes"; $code = 124 }
Write-Host "unity batch finished in $([math]::Round($sw.Elapsed.TotalSeconds,1))s (log: $log)"
if ($code -ne 0) { exit $code }
$process.Refresh()
$launcherExit = if ($process.HasExited) { $process.ExitCode } else { 0 }
# A report written by this run is the authority: it carries the batch's own exit code and
# the per-stage failure. The launcher exit code is a fallback only, because Unity.exe
# re-execs itself and the launched process may not be the one that did the work.
if (-not (Test-Path -LiteralPath $report)) {
  if ($launcherExit -ne 0) {
    Write-Warning "Unity exited with code $launcherExit and wrote no report"
    exit $launcherExit
  }
  Write-Warning 'stage-unity.json was not produced'
  exit 1
}
try {
  $result = Get-Content -LiteralPath $report -Raw | ConvertFrom-Json
  if ($null -eq $result -or $null -eq $result.exitCode -or $null -eq $result.stages) {
    throw 'Missing validation completion fields'
  }
  if (@($result.stages).Count -ne $config.stages.Count) { throw 'Unexpected stage count' }
  for ($i = 0; $i -lt $config.stages.Count; $i++) {
    if ($result.stages[$i].id -ne $config.stages[$i]) { throw 'Unexpected stage identity' }
  }
  $failed = @($result.stages | Where-Object { $_.error -or -not $_.path -or -not $_.inspection })
  # Name the failing stage and its reason: the report has it, and a bare exit code hides it.
  foreach ($stage in $failed) {
    $reason = if ($stage.error) { $stage.error } elseif ($stage.message) { $stage.message } else { 'no inspection produced' }
    Write-Warning "stage $($stage.id) failed: $reason"
  }
  if ($failed.Count -gt 0 -or $result.exitCode -ne 0) {
    Write-Warning "Unity validation reported exit code $($result.exitCode)"
    exit 1
  }
} catch {
  Write-Warning "Invalid or unsuccessful validation report: $_"
  exit 1
}
exit 0
