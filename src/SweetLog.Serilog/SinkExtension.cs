using Microsoft.Extensions.DependencyInjection;
using SweetLog.Serilog.Messaging.Dispatchers;
using SweetLog.Serilog.Protocol.Decoders;
using SweetLog.Serilog.Protocol.Encoders;
using SweetLog.Serilog.Common.Interfaces;
using SweetLog.Serilog.Messaging.Senders;
using SweetLog.Serilog.Messaging.Loops;
using SweetLog.Serilog.Messaging;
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

        try
        {
            configure?.Invoke(options);
        }
        finally
        {
            services.AddSingleton(options);

            services.AddHostedService<LoopSupervisor>();

            services.AddSingleton<SendeableConfigurationEncoder>();
            services.AddSingleton<LogEncoder>();

            services.AddSingleton<UpdatedConfigurationDecoder>();
            services.AddSingleton<ReceivedAckDecoder>();
            services.AddSingleton<BatchesDecoder>();

            services.AddSingleton<AcknowledgeProcessingLoop>();
            services.AddSingleton<ConfigurationResponseLoop>();
            services.AddSingleton<ConfigurationUpdateLoop>();
            services.AddSingleton<MessageReceivingLoop>();
            services.AddSingleton<BatchSendingLoop>();

            services.AddSingleton<IMessageDispatcher, ConfigurationRequestDispatcher>();
            services.AddSingleton<IMessageDispatcher, ConfigurationUpdateDispatcher>();
            services.AddSingleton<IMessageDispatcher, AcknowledgementDispatcher>();

            services.AddSingleton<ConfigurationSender>();
            services.AddSingleton<EmptyBatchSender>();
            services.AddSingleton<BatchResender>();

            services.AddSingleton<MessageQueues>();

            services.AddSingleton<ClientConfiguration>();
            services.AddSingleton<ClientSignals>();
            services.AddSingleton<ClientLocks>();

            services.AddSingleton<BufferManager>();
            services.AddSingleton<DiskBuffer>();
            services.AddSingleton<RamBuffer>();

            services.AddSingleton<Sink>();
        }
    }

    public static LoggerConfiguration SweetLog(this LoggerSinkConfiguration sinkConfiguration, IServiceProvider services)
    {
        var sink = services.GetRequiredService<Sink>();

        return sinkConfiguration.Sink(sink);
    }
}
