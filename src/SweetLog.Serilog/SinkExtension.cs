using Microsoft.Extensions.DependencyInjection;
using SweetLog.Serilog.Services.Dispatchers;
using SweetLog.Serilog.Services.Decoders;
using SweetLog.Serilog.Services.Encoders;
using SweetLog.Serilog.Common.Interfaces;
using SweetLog.Serilog.Services.Workers;
using SweetLog.Serilog.Services.Senders;
using SweetLog.Serilog.Services.Loops;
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
        services.AddSingleton<LogEncoder>();

        services.AddSingleton<UpdatedConfigurationDecoder>();
        services.AddSingleton<ReceivedAckDecoder>();
        services.AddSingleton<BatchesDecoder>();

        services.AddSingleton<ConfigurationSender>();
        services.AddSingleton<EmptyBatchSender>();
        services.AddSingleton<BatchResender>();

        services.AddSingleton<AcknowledgeProcessingLoop>();
        services.AddSingleton<ConfigurationResponseLoop>();
        services.AddSingleton<ConfigurationUpdateLoop>();
        services.AddSingleton<MessageReceivingLoop>();
        services.AddSingleton<BatchSendingLoop>();

        services.AddSingleton<IMessageDispatcher, ConfigurationRequestDispatcher>();
        services.AddSingleton<IMessageDispatcher, ConfigurationUpdateDispatcher>();
        services.AddSingleton<IMessageDispatcher, AcknowledgementDispatcher>();

        services.AddSingleton<ConfigurationManager>();
        services.AddSingleton<ClientSignals>();
        services.AddSingleton<MessageQueues>();
        services.AddSingleton<BufferManager>();
        services.AddSingleton<DiskBuffer>();
        services.AddSingleton<RamBuffer>();

        services.AddSingleton<Sink>();

        services.AddHostedService<LoopSupervisionWorker>();
    }

    public static LoggerConfiguration SweetLog(this LoggerSinkConfiguration sinkConfiguration, IServiceProvider services)
    {
        var sink = services.GetRequiredService<Sink>();

        return sinkConfiguration.Sink(sink);
    }
}
