using System.Text.Json;
using System.Text.Json.Nodes;
using AzdoQualityMetrics.Interfaces;
using Microsoft.Extensions.Configuration;

namespace AzdoQualityMetrics.Config;

public sealed class ConfigurationService : IConfigurationService
{
    private readonly string _basePath = Path.Combine(AppContext.BaseDirectory, "appsettings.json");
    private readonly SemaphoreSlim _saveLock = new(1, 1);

    public AzureDevOpsSettings Settings { get; }

    public ConfigurationService(IConfiguration configuration)
    {
        Settings = configuration.GetSection("AzureDevOps").Get<AzureDevOpsSettings>() ?? new();

    }

    public async Task SaveConnectionAsync(
        string organization,
        string project,
        CancellationToken cancellationToken = default)
    {
        var normalizedOrganization = organization.Trim();
        var normalizedProject = project.Trim();

        await _saveLock.WaitAsync(cancellationToken);
        try
        {
            // Save editable connection values to the runtime appsettings.json (the merged
            // deployment configuration). Source configuration files are never modified.
            // Never write the PAT here.
            var targetPath = _basePath;
            JsonObject root;

            if (File.Exists(targetPath))
            {
                var json = await File.ReadAllTextAsync(targetPath, cancellationToken);
                root = JsonNode.Parse(json) as JsonObject ?? new JsonObject();
            }
            else
            {
                root = new JsonObject();
            }

            var azureDevOps = root["AzureDevOps"] as JsonObject;
            if (azureDevOps is null)
            {
                azureDevOps = new JsonObject();
                root["AzureDevOps"] = azureDevOps;
            }

            azureDevOps["Organization"] = normalizedOrganization;
            azureDevOps["Project"] = normalizedProject;

            var output = root.ToJsonString(new JsonSerializerOptions { WriteIndented = true });
            await File.WriteAllTextAsync(targetPath, output, cancellationToken);

            Settings.Organization = normalizedOrganization;
            Settings.Project = normalizedProject;
        }
        finally
        {
            _saveLock.Release();
        }
    }
}
