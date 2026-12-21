using Microsoft.Extensions.Hosting;
using SweetLog.Serilog.Common.Data;
using System.Text.Json;

namespace SweetLog.Serilog.Services;

public sealed class ConfigurationManager
{
    public Configuration Data { get; private set; } = new();

    private readonly Lock sync = new();

    private readonly string fileName = "sweetlog.json";
    private readonly string filePath;

    public ConfigurationManager(IHostEnvironment environment)
    {
        filePath = Path.Combine(environment.ContentRootPath, fileName);

        Console.WriteLine("Configuration Path: " + filePath);

        Data = GetOrCreateConfiguration();
    }

    public Configuration GetOrCreateConfiguration()
    {
        Data = GetConfiguration() ?? CreateConfiguration();

        if (Data.NextBatchId == 0)
            Data.NextBatchId = 1;

        return Data;
    }

    public Configuration? GetConfiguration()
    {
        lock (sync)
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
    }

    public Configuration CreateConfiguration()
    {
        WriteTextToFile(Data);

        return Data;
    }

    public void SetConfiguration()
    {
        if (!File.Exists(filePath))
            CreateConfiguration();
        else
            WriteTextToFile(Data);
    }

    private void WriteTextToFile(Configuration configuration)
    {
        lock (sync)
        {
            var json = JsonSerializer.Serialize(configuration, new JsonSerializerOptions
            {
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
                WriteIndented = true
            });

            Console.WriteLine($"""
                [Update Configuration]
                 ClientName: {configuration.ClientName},
                 NextBatchId: {configuration.NextBatchId}
                """);

            File.WriteAllText(filePath, json);
        }
    }
}
