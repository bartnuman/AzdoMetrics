# AzdoQualityMetrics

A .NET 8 / Avalonia desktop dashboard for Azure DevOps quality metrics: **registered bugs per 100 delivered effort**.

## Architecture

- Avalonia 11 UI with CommunityToolkit.Mvvm commands and observable view models.
- `IAzureDevOpsClient` isolates Azure DevOps REST calls.
- Calculation services isolate KPI, date-range and delivery-transition rules.
- Serilog writes rolling daily files under `logs/`.
- CSV export supports bugs, delivered work and KPI summary.

## Configuration

Edit `src/AzdoQualityMetrics/appsettings.json` before first launch:

```json
{
  "AzureDevOps": { "Organization": "your-org", "Project": "your-project", "Pat": "YOUR_PAT" }
}
```

The PAT is not exposed in the UI. Organization and Project are saved to the copied `appsettings.json` when Connect is used. Protect this file and never commit a real PAT.

## Running locally

Install the .NET 8 SDK, then run:

```bash
dotnet restore AzdoQualityMetrics.sln
dotnet run --project src/AzdoQualityMetrics/AzdoQualityMetrics.csproj
```

## Publishing

```bash
dotnet publish src/AzdoQualityMetrics/AzdoQualityMetrics.csproj -c Release -r win-x64 --self-contained true
```

## GitHub Actions

`.github/workflows/build.yml` restores, builds, tests and publishes Windows-x64 binaries as a workflow artifact.

## Azure DevOps permissions required

The PAT needs Work Items read access (at minimum the `vso.work` scope) and access to the target project. Project visibility and area path permissions must permit reading the relevant work items and classification nodes.

## CSV exports

Use the export actions in the Results tab to save Registered Bugs, Delivered Work, or KPI Summary CSV files. Files include column headers and UTF-8 encoding.

## Troubleshooting

- **401/403:** check PAT validity, `vso.work` scope and project permissions.
- **429:** retry after the Azure DevOps rate limit window.
- **No results:** check organization/project spelling, area selections, dates and completed states.
- **Missing Effort:** the item is skipped and a warning is recorded.
- **Configuration changes:** ensure the output directory's `appsettings.json` is writable.

## Screenshots

Add application screenshots here after running the application, for example `docs/screenshots/dashboard.png`.

## Environment-specific configuration

Configuration is transformed at build time. Keep shared defaults in `src/AzdoQualityMetrics/appsettings.json` and place only environment-specific overrides in one of these files:

- `appsettings.Development.json`
- `appsettings.Test.json`
- `appsettings.Acceptance.json`
- `appsettings.Production.json`

The build merges the selected overlay recursively into the base configuration. Objects are merged; arrays and scalar values in the overlay replace the corresponding base values. Missing values remain inherited from the base file. The source JSON files are not changed. The merged result is written under `obj/` and copied as the **only** `appsettings.json` to build and publish output; all source `appsettings*.json` files have `CopyToOutputDirectory` and `CopyToPublishDirectory` set to `Never`.

Select the environment before building or publishing:

```powershell
$env:DOTNET_ENVIRONMENT = "Development"
dotnet build src/AzdoQualityMetrics/AzdoQualityMetrics.csproj
dotnet publish src/AzdoQualityMetrics/AzdoQualityMetrics.csproj -c Release -r win-x64 --self-contained true -o artifacts/Windows-x64
```

Use `Test`, `Acceptance`, or `Production` in place of `Development` as required. `DOTNET_ENVIRONMENT` takes precedence over `ASPNETCORE_ENVIRONMENT`; if neither is set, the build uses `Production`. You can also override the selection explicitly with an MSBuild property, for example `dotnet publish -p:ConfigEnvironment=Acceptance`.

At runtime the application reads only the merged `appsettings.json`, followed by environment variables prefixed with `AZDOQUALITYMETRICS_`. The application saves editable Organization and Project values to the deployed `appsettings.json`; it does not modify the source configuration files or save the PAT. Do not commit a real PAT. Supply it through an environment variable:

```powershell
$env:AZDOQUALITYMETRICS_AzureDevOps__Pat = "YOUR_PERSONAL_ACCESS_TOKEN"
```

The `__` represents a configuration section separator, mapping to `AzureDevOps:Pat`.
