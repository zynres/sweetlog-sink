using Microsoft.Extensions.Hosting;
using SweetLog.Serilog.Common.Data;
using System.Text.Json;

namespace SweetLog.Serilog.Services;

public sealed class ConfigurationManager
{
    public Configuration Data { get; private set; } = new();

    public long NextBatchId = 1;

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
        Data = GetConfiguration() ?? SetConfiguration();

        if (Data.NextBatchId == 0)
        {
            Data.NextBatchId = 1;
            NextBatchId = 1;
        }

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

            var conf = JsonSerializer.Deserialize<Configuration>(json, new JsonSerializerOptions
            {
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
                WriteIndented = true
            });

            NextBatchId = conf.NextBatchId;

            return conf;
        }
    }

    public Configuration SetConfiguration()
    {
        WriteTextToFile(Data);

        return Data;
    }

    private void WriteTextToFile(Configuration configuration)
    {
        lock (sync)
        {
            configuration.NextBatchId = NextBatchId;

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
