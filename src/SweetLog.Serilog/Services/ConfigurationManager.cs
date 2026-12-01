using Microsoft.Extensions.Hosting;
using SweetLog.Serilog.Common.Data;
using System.Text.Json;

namespace SweetLog.Serilog.Services;

public sealed class ConfigurationManager
{
    public Configuration Data = new();

    private readonly string fileName = "sweetlog.json";
    private readonly string filePath;

    public ConfigurationManager(IHostEnvironment environment)
    {
        filePath = Path.Combine(environment.ContentRootPath, fileName);

        Console.WriteLine("Configuration Path: " + filePath);

        Data = GetOrCreateConfiguration();
    }

    public void Dispose() =>
        SetConfiguration();

    public Configuration GetOrCreateConfiguration()
    {
        Data = GetConfiguration() ?? CreateConfiguration();

        return Data;
    }

    public Configuration? GetConfiguration()
    {
        if (!File.Exists(filePath))
            return null;

        string json = File.ReadAllText(filePath);

        if (string.IsNullOrWhiteSpace(json))
            return null;

        return JsonSerializer.Deserialize<Configuration>(json, new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            WriteIndented = true
        });
    }

    public Configuration CreateConfiguration()
    {
        Data.NextBatchId = 0;

        WriteTextToFile(Data);

        return Data;
    }

    public void SetConfiguration()
    {
        if (!File.Exists(filePath))
            CreateConfiguration();

        WriteTextToFile(Data);
    }

    private void WriteTextToFile(Configuration configuration)
    {
        var json = JsonSerializer.Serialize(configuration, new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            WriteIndented = true
        });

        Console.WriteLine($"""
            WriteJsonTo: {filePath}:
            {json}
            """);

        File.WriteAllText(filePath, json);
    }
}
