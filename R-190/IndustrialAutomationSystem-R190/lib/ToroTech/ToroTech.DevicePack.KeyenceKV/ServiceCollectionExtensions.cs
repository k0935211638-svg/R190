using System;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using ToroTech.Core.Application;

namespace ToroTech.DevicePack.KeyenceKV
{
    public static class ServiceCollectionExtensions
    {
        public static IServiceCollection AddKeyenceKV(
            this IServiceCollection services, Action<KeyenceKvOptions> configure)
        {
            services.Configure(configure);
            RegisterByOptions(services);
            return services;
        }

        public static IServiceCollection AddKeyenceKV(
            this IServiceCollection services, IConfiguration section)
        {
            services.Configure<KeyenceKvOptions>(section);
            RegisterByOptions(services);
            return services;
        }

        private static void RegisterByOptions(IServiceCollection services)
        {
            services.AddSingleton<IPlcController>(sp =>
            {
                var opts = sp.GetRequiredService<IOptions<KeyenceKvOptions>>().Value;
                if (opts.UseFake)
                {
                    return new FakeKeyenceKvController(
                        sp.GetRequiredService<Microsoft.Extensions.Logging.ILogger<FakeKeyenceKvController>>());
                }
                return new KeyenceKvPlcController(
                    sp.GetRequiredService<IOptions<KeyenceKvOptions>>(),
                    sp.GetRequiredService<Microsoft.Extensions.Logging.ILogger<KeyenceKvPlcController>>());
            });

            // Also register IKeyenceEmWord pointing to the same instance
            services.AddSingleton<IKeyenceEmWord>(sp => (IKeyenceEmWord)sp.GetRequiredService<IPlcController>());
        }
    }
}
