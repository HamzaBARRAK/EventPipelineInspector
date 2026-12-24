<#
.SYNOPSIS
  Compares Event Pipeline Inspector before (published 1.2026.12.23) and after (branch core-phase2) on a Dataverse environment.
  Strictly read only: every request goes through a guard that refuses anything else than a read.
.EXAMPLE
  .\compare.ps1 -Url https://contoso.crm4.dynamics.com
.EXAMPLE
  .\compare.ps1 -Connection "AuthType=OAuth;Url=https://contoso.crm4.dynamics.com;Username=me@contoso.com;AppId=...;RedirectUri=...;LoginPrompt=Auto"
#>
param(
    [string]$Url,
    [string]$Connection,
    # Tables simulated (the ones with custom elements on Update)
    [int]$Tables = 300
)
$ErrorActionPreference = "Stop"
if (-not $Connection) {
    if (-not $Url) { throw "Give -Url (interactive sign-in) or -Connection." }
    # Interactive sign-in with the sample application registered by Microsoft for the Dataverse SDK tools.
    $Connection = "AuthType=OAuth;Url=$Url;AppId=51f81489-12ee-4a9e-aaae-a2591f45987d;RedirectUri=app://58145B91-0C36-4500-8554-080854F2AC97;LoginPrompt=Auto"
}
$out = Join-Path $PSScriptRoot ("out-" + (Get-Date -Format "yyyyMMdd-HHmmss"))
foreach ($version in "before", "after") {
    Write-Host "=== $version" -ForegroundColor Cyan
    & (Join-Path $PSScriptRoot "$version\EventPipelineInspector.Compare.exe") capture --connection $Connection --out (Join-Path $out $version) --tables $Tables
    if ($LASTEXITCODE -ne 0) { throw "Capture '$version' failed (exit code $LASTEXITCODE)" }
}
$report = Join-Path $out "report.md"
& (Join-Path $PSScriptRoot "after\EventPipelineInspector.Compare.exe") diff (Join-Path $out "before") (Join-Path $out "after") --report $report
Write-Host "Report: $report" -ForegroundColor Cyan
