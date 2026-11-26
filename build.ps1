param(
    [ValidateSet("Debug", "Release")]
    [string]$Configuration = "Debug",

    [ValidateSet("Development", "Test", "Acceptance", "Production")]
    [string]$Environment = "Development",

    [switch]$Restore,
    [switch]$Build,
    [switch]$Test,
    [switch]$Run,
    [switch]$Publish,
    [switch]$Clean,
    [switch]$All
)

$env:DOTNET_ENVIRONMENT = $Environment

$ErrorActionPreference = "Stop"

$Solution = "AzdoQualityMetrics.sln"
$Project = "src/AzdoQualityMetrics/AzdoQualityMetrics.csproj"
$TestProject = "tests/AzdoQualityMetrics.Tests/AzdoQualityMetrics.Tests.csproj"
$OutputDir = "artifacts/publish"

function Invoke-Step {
    param([string]$Name, [scriptblock]$Action)

    Write-Host "`n======================================" -ForegroundColor Cyan
    Write-Host " $Name" -ForegroundColor Cyan
    Write-Host "======================================" -ForegroundColor Cyan

    & $Action

    if ($LASTEXITCODE -ne 0) {
        throw "$Name failed with exit code $LASTEXITCODE"
    }
}

# Default action
if (-not ($Restore -or $Build -or $Test -or $Run -or $Publish -or $Clean -or $All)) {
    $All = $true
}

Write-Host "AzdoQualityMetrics Build Tool" -ForegroundColor Green
Write-Host "Configuration: $Configuration" -ForegroundColor Yellow
Write-Host "Environment:   $Environment" -ForegroundColor Yellow

dotnet --version

if ($LASTEXITCODE -ne 0) {
    throw ".NET SDK not found. Install .NET 8 SDK."
}

if ($Clean) {
    Invoke-Step "CLEAN" {
        dotnet clean $Solution -c $Configuration
        if ($LASTEXITCODE -ne 0) { throw "Clean failed" }

        if (Test-Path "artifacts") {
            Remove-Item "artifacts" -Recurse -Force
        }
    }
}

if ($All -or $Restore) {
    Invoke-Step "RESTORE" {
        dotnet restore $Solution
    }
}

if ($All -or $Build) {
    Invoke-Step "BUILD" {
        dotnet build $Solution -c $Configuration --no-restore
    }
}

if ($All -or $Test) {
    Invoke-Step "TEST" {
        dotnet test $TestProject -c $Configuration --no-build --logger "console;verbosity=normal"
    }
}

if ($Run) {
    Invoke-Step "RUN" {
        dotnet run --project $Project -c $Configuration
    }
}

if ($Publish) {
    Invoke-Step "PUBLISH WINDOWS X64" {
        dotnet publish $Project `
            -c Release `
            -r win-x64 `
            --self-contained true `
            -p:PublishSingleFile=true `
            -o $OutputDir
    }
}

Write-Host "`nOperation completed successfully!" -ForegroundColor Green