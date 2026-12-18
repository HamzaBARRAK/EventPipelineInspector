<#
.SYNOPSIS
  Builds Event Pipeline Inspector, runs the tests and produces the XrmToolBox NuGet package.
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

dotnet build "$root\PipelineInspector.sln" -c Release -nologo -p:Version=$xtbVersion
if ($LASTEXITCODE -ne 0) { throw "Build failed" }
if (-not $SkipTests) {
    dotnet test "$root\tests\PipelineInspector.Tests\PipelineInspector.Tests.csproj" -c Release --no-build -nologo
    if ($LASTEXITCODE -ne 0) { throw "Tests failed" }
}

# Plugins\PipelineInspector.dll + Plugins\PipelineInspector\<dependencies>
# Assemblies shared with XrmToolBox (SDK, Newtonsoft) are never shipped: their types must be the host's.
$shared = @("Microsoft.Xrm.Sdk", "Microsoft.Crm.Sdk.Proxy", "Newtonsoft.Json", "System.ServiceModel.Http", "System.ServiceModel.Primitives")
$bin = Join-Path $root "src\PipelineInspector.XTB\bin\Release\net48"
if (Test-Path $staging) { Remove-Item $staging -Recurse -Force }
$plugins = New-Item -ItemType Directory -Force (Join-Path $staging "Plugins")
$sub = New-Item -ItemType Directory -Force (Join-Path $plugins "PipelineInspector")
Copy-Item (Join-Path $bin "PipelineInspector.dll") $plugins
Get-ChildItem $bin -Filter *.dll | Where-Object { $_.Name -ne "PipelineInspector.dll" -and $shared -notcontains $_.BaseName } |
    ForEach-Object { Copy-Item $_.FullName $sub }

New-Item -ItemType Directory -Force $artifacts | Out-Null
$nuget = Join-Path $artifacts "nuget.exe"
if (-not (Test-Path $nuget)) {
    Invoke-WebRequest "https://dist.nuget.org/win-x86-commandline/v6.11.1/nuget.exe" -OutFile $nuget
}
& $nuget pack (Join-Path $PSScriptRoot "PipelineInspector.nuspec") -OutputDirectory $artifacts -BasePath $PSScriptRoot `
    -Properties "version=$xtbVersion;releaseNotes=$ReleaseNotes" -NoPackageAnalysis
if ($LASTEXITCODE -ne 0) { throw "Pack failed" }

if ($Deploy) {
    $target = Join-Path $env:APPDATA "MscrmTools\XrmToolBox\Plugins"
    Copy-Item (Join-Path $plugins "*") $target -Recurse -Force
    Write-Host "Deployed to $target"
}
Write-Host "Package: $(Get-ChildItem $artifacts -Filter *.nupkg | Sort-Object LastWriteTime | Select-Object -Last 1)"
