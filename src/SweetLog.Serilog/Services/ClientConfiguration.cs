using Microsoft.Extensions.Hosting;
using SweetLog.Serilog.Common.Data;
using System.Text.Json;

namespace SweetLog.Serilog.Services;

public sealed class ClientConfiguration
{
    private Configuration data { get; set; } = null!;
    private long nextBatchId;

    private readonly JsonSerializerOptions jsonOptions;
    private readonly string fileName = "sweetlog.json";
    private readonly string filePath;

    private readonly SinkOptions options;
    private readonly ClientLocks locks;

    public ClientConfiguration(IHostEnvironment environment, SinkOptions options, ClientLocks locks)
    {
        filePath = Path.Combine(environment.ContentRootPath, fileName);

        jsonOptions = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            WriteIndented = true
        };

        this.options = options;
        this.locks = locks;

        Initialize();
    }

    private void Initialize()
    {
        data = Load() ?? CreateDefault();

        lock (locks.Configuration)
        {
            Interlocked.Exchange(ref nextBatchId, data.NextBatchId);

            data.BatchSize = Math.Max(data.BatchSize, options.BatchSize);

            options.BatchSize = data.BatchSize;

            data.ReadQuantum = Math.Max(0, data.ReadQuantum);

            SaveCore();
        }
    }

    public long IncrementId() => Interlocked.Increment(ref nextBatchId);

    public void Update(Action<Configuration> update)
    {
        lock (locks.Configuration)
        {
            update(data);

            ValidateProperties();

            SaveCore();
        }
    }

    public T Read<T>(Func<Configuration, T> reader)
    {
        lock (locks.Configuration)
        {
            return reader(data);
        }
    }

    public Configuration? Load()
    {
        lock (locks.Configuration)
        {
            if (data != null)
            {
                ValidateProperties();
                SaveCore();
            }

            if (!File.Exists(filePath))
                return null;

            string json = File.ReadAllText(filePath);

            if (string.IsNullOrWhiteSpace(json))
                return null;

            var conf = JsonSerializer.Deserialize<Configuration>(json, jsonOptions);

            return conf;
        }
    }

    public void Save()
    {
        lock (locks.Configuration)
        {
            ValidateProperties();
            SaveCore();
        }
    }

    private void ValidateProperties()
    {
        long nextId = Interlocked.Read(in nextBatchId);

        if (nextId > data.NextBatchId)
            data.NextBatchId = nextId;
        else
            Interlocked.Exchange(ref nextBatchId, data.NextBatchId);

        data.BatchSize = Math.Max(data.BatchSize, options.BatchSize);

        options.BatchSize = data.BatchSize;

        data.ReadQuantum = Math.Max(0, data.ReadQuantum);
    }

    private void SaveCore()
    {
        var json = JsonSerializer.Serialize(data, jsonOptions);

        File.WriteAllText(filePath, json);
    }

    private Configuration CreateDefault() =>
        new()
        {
            NextBatchId = 0,
            BatchSize = options.BatchSize
        };
}
