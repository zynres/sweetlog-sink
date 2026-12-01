using Microsoft.Extensions.DependencyInjection;
using SweetLog.Serilog.Services.Receivers;
using SweetLog.Serilog.Services.Decoders;
using SweetLog.Serilog.Services.Encoders;
using SweetLog.Serilog.Common.Interfaces;
using SweetLog.Serilog.Services.Workers;
using SweetLog.Serilog.Services.Senders;
using SweetLog.Serilog.Services;
using SweetLog.Serilog.Buffer;
using Serilog.Configuration;
using Serilog;

namespace SweetLog.Serilog;

public static class SinkExtension
{
    public static void AddSweetLog(this IServiceCollection services, Action<SinkOptions>? configure = null)
    {
        var options = new SinkOptions();

        configure?.Invoke(options);

        services.AddSingleton(options);

        services.AddSingleton<SendeableConfigurationEncoder>();
        services.AddSingleton<HeartbeatEncoder>();
        services.AddSingleton<LogEncoder>();

        services.AddSingleton<UpdatedConfigurationDecoder>();
        services.AddSingleton<ReceivedHeartbeatDecoder>();
        services.AddSingleton<BatchesDecoder>();

        services.AddSingleton<ConfigurationSender>();
        services.AddSingleton<BatchSender>();

        services.AddSingleton<HeartbeatSendingLoop>();
        services.AddSingleton<BatchSendingLoop>();

        services.AddSingleton<IReceiver, ConfigurationUpdatingReceiver>();
        services.AddSingleton<IReceiver, ConfigurationSendingReceiver>();
        services.AddSingleton<IReceiver, HeartbeatReceiver>();

        services.AddSingleton<ConfigurationManager>();
        services.AddSingleton<BufferManager>();
        services.AddSingleton<DiskBuffer>();
        services.AddSingleton<RamBuffer>();

        services.AddSingleton<Sink>();

        services.AddHostedService<DataSenderWorker>();
    }

    public static LoggerConfiguration SweetLog(this LoggerSinkConfiguration sinkConfiguration, IServiceProvider services)
    {
        var sink = services.GetRequiredService<Sink>();

        return sinkConfiguration.Sink(sink);
    }
}
