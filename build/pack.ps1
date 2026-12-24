<#
.SYNOPSIS
  Builds Event Pipeline Inspector, runs the tests and produces the NuGet packages in artifacts\ (nothing is published):
  HamzaBarrak.XrmToolBox.EventPipelineInspector (the XrmToolBox tool), HamzaBarrak.EventPipelineInspector.Core (the core)
  and HamzaBarrak.EventPipelineInspector.AssemblyScanner (the assembly scanner).
.PARAMETER Deploy
  Also copies the plugin into the local XrmToolBox Plugins folder (XrmToolBox must be closed).
#>
param(
    # XrmToolBox convention 1.YYYY.M.D: four parts at most for .NET and NuGet
    [string]$Version = "1." + (Get-Date -Format "yyyy.M.d"),
    [string]$ReleaseNotes = "Initial release.",
    [switch]$Deploy,
    [switch]$SkipTests
)
$ErrorActionPreference = "Stop"
$root = Split-Path $PSScriptRoot -Parent
$artifacts = Join-Path $root "artifacts"
$staging = Join-Path $PSScriptRoot "staging"
$xtbVersion = $Version

dotnet build "$root\EventPipelineInspector.sln" -c Release -nologo -p:Version=$xtbVersion
if ($LASTEXITCODE -ne 0) { throw "Build failed" }
if (-not $SkipTests) {
    dotnet test "$root\tests\EventPipelineInspector.Tests\EventPipelineInspector.Tests.csproj" -c Release --no-build -nologo
    if ($LASTEXITCODE -ne 0) { throw "Tests failed" }
}

# Plugins\EventPipelineInspector.dll (merged: Core, Dataverse, AssemblyScanner, Export.Excel, Xrm.Workflow.Core) + Plugins\EventPipelineInspector\<dependencies>
# Assemblies shared with XrmToolBox (SDK, Newtonsoft) are never shipped: their types must be the host's.
$shared = @("Microsoft.Xrm.Sdk", "Microsoft.Crm.Sdk.Proxy", "Newtonsoft.Json", "System.ServiceModel.Http", "System.ServiceModel.Primitives")
$merged = @("EventPipelineInspector", "EventPipelineInspector.Core", "EventPipelineInspector.Dataverse", "EventPipelineInspector.AssemblyScanner", "EventPipelineInspector.Export.Excel", "Xrm.Workflow.Core")
$bin = Join-Path $root "src\EventPipelineInspector.XTB\bin\Release\net48"
if (Test-Path $staging) { Remove-Item $staging -Recurse -Force }
$plugins = New-Item -ItemType Directory -Force (Join-Path $staging "Plugins")
$sub = New-Item -ItemType Directory -Force (Join-Path $plugins "EventPipelineInspector")
Copy-Item (Join-Path $bin "Merged\EventPipelineInspector.dll") $plugins
Get-ChildItem $bin -Filter *.dll | Where-Object { $merged -notcontains $_.BaseName -and $shared -notcontains $_.BaseName } |
    ForEach-Object { Copy-Item $_.FullName $sub }

# Package readme shown by nuget.org: relative links and images only work on GitHub, so they become absolute.
$github = "https://github.com/HamzaBARRAK/EventPipelineInspector"
$readme = [IO.File]::ReadAllText((Join-Path $root "README.md"))
$readme = [regex]::Replace($readme, '(!\[[^\]]*\])\((?!https?:|#)([^)]+)\)', "`$1(https://raw.githubusercontent.com/HamzaBARRAK/EventPipelineInspector/main/`$2)")
$readme = [regex]::Replace($readme, '\]\((?!https?:|#)([^)]+)\)', "]($github/blob/main/`$1)")
[IO.File]::WriteAllText((Join-Path $staging "README.md"), $readme, (New-Object Text.UTF8Encoding $false))

New-Item -ItemType Directory -Force $artifacts | Out-Null
$nuget = Join-Path $artifacts "nuget.exe"
if (-not (Test-Path $nuget)) {
    Invoke-WebRequest "https://dist.nuget.org/win-x86-commandline/v6.11.1/nuget.exe" -OutFile $nuget
}
& $nuget pack (Join-Path $PSScriptRoot "EventPipelineInspector.nuspec") -OutputDirectory $artifacts -BasePath $PSScriptRoot `
    -Properties "version=$xtbVersion;releaseNotes=$ReleaseNotes" -NoPackageAnalysis
if ($LASTEXITCODE -ne 0) { throw "Pack failed" }

# Core package (no XrmToolBox tag), built above with the same version.
dotnet pack "$root\src\EventPipelineInspector.Core\EventPipelineInspector.Core.csproj" -c Release --no-build -nologo -p:Version=$xtbVersion -o $artifacts
if ($LASTEXITCODE -ne 0) { throw "Core pack failed" }
dotnet pack "$root\src\EventPipelineInspector.AssemblyScanner\EventPipelineInspector.AssemblyScanner.csproj" -c Release --no-build -nologo -p:Version=$xtbVersion -o $artifacts
if ($LASTEXITCODE -ne 0) { throw "AssemblyScanner pack failed" }

if ($Deploy) {
    $target = Join-Path $env:APPDATA "MscrmTools\XrmToolBox\Plugins"
    # Files of the versions named "PipelineInspector": otherwise XrmToolBox lists the tool twice
    Remove-Item (Join-Path $target "PipelineInspector.dll"), (Join-Path $target "PipelineInspector") -Recurse -Force -ErrorAction SilentlyContinue
    # Library now merged into EventPipelineInspector.dll: a copy left by a previous version would never be used
    Remove-Item (Join-Path $target "EventPipelineInspector\EventPipelineInspector.Core.dll") -Force -ErrorAction SilentlyContinue
    Copy-Item (Join-Path $plugins "*") $target -Recurse -Force
    Write-Host "Deployed to $target"
}
Get-ChildItem $artifacts -Filter "*$xtbVersion*.*nupkg" | ForEach-Object { Write-Host "Package: $($_.Name)" }
