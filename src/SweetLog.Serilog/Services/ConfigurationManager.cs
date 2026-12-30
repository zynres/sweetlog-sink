using Microsoft.Extensions.Hosting;
using SweetLog.Serilog.Common.Data;
using System.Text.Json;

namespace SweetLog.Serilog.Services;

public sealed class ConfigurationManager
{
    public Configuration Data { get; private set; }
    public long NextBatchId = 1;

    private readonly SinkOptions options;
    private readonly Lock sync = new();
    private readonly string fileName = "sweetlog.json";
    private readonly string filePath;

    public ConfigurationManager(IHostEnvironment environment, SinkOptions options)
    {
        filePath = Path.Combine(environment.ContentRootPath, fileName);

        Console.WriteLine("Configuration Path: " + filePath);

        this.options = options;
    }

    public void Initialization()
    {
        Data = GetOrCreateConfiguration();
    }

    public Configuration GetOrCreateConfiguration()
    {
        Data = GetConfiguration() ?? SetConfiguration();

        if (Data.NextBatchId == 0)
        {
            Data.NextBatchId = 1;
            Interlocked.Add(ref NextBatchId, 1);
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
            long nextId = Interlocked.Read(in NextBatchId);

            if (nextId != 1)
                configuration.NextBatchId = nextId;

            if (Data.BatchSize > options.BatchSize)
                options.BatchSize = Data.BatchSize;
            else if (options.BatchSize > Data.BatchSize)
                Data.BatchSize = options.BatchSize;

            var json = JsonSerializer.Serialize(configuration, new JsonSerializerOptions
            {
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
                WriteIndented = true
            });

            File.WriteAllText(filePath, json);
        }
    }
}
