using System;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace ToroTech.DevicePack.KeyenceMotion;

/// <summary>
/// KeyenceMotion Device Pack DI 擴展方法
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// 註冊 KeyenceMotion 控制器服務
    /// </summary>
    /// <param name="services">服務集合</param>
    /// <param name="configureOptions">配置選項委派</param>
    /// <returns>服務集合</returns>
    public static IServiceCollection AddKeyenceMotion(
        this IServiceCollection services,
        Action<KeyenceMotionOptions>? configureOptions = null)
    {
        // 配置選項
        if (configureOptions != null)
        {
            services.Configure(configureOptions);
        }
        else
        {
            services.Configure<KeyenceMotionOptions>(_ => { });
        }

        // 註冊控制器
        services.AddSingleton<KeyenceMotionController>();
        services.AddSingleton<IMotionController>(sp => sp.GetRequiredService<KeyenceMotionController>());

        return services;
    }

    /// <summary>
    /// 註冊 KeyenceMotion 控制器服務 (使用預設配置)
    /// </summary>
    /// <param name="services">服務集合</param>
    /// <param name="options">配置選項</param>
    /// <returns>服務集合</returns>
    public static IServiceCollection AddKeyenceMotion(
        this IServiceCollection services,
        KeyenceMotionOptions options)
    {
        services.AddSingleton(Options.Create(options));
        services.AddSingleton<KeyenceMotionController>();
        services.AddSingleton<IMotionController>(sp => sp.GetRequiredService<KeyenceMotionController>());

        return services;
    }

    /// <summary>
    /// 註冊 Fake KeyenceMotion 控制器 (用於測試)
    /// </summary>
    /// <param name="services">服務集合</param>
    /// <param name="configureOptions">配置選項委派</param>
    /// <returns>服務集合</returns>
    public static IServiceCollection AddFakeKeyenceMotion(
        this IServiceCollection services,
        Action<KeyenceMotionOptions>? configureOptions = null)
    {
        if (configureOptions != null)
        {
            services.Configure(configureOptions);
        }
        else
        {
            services.Configure<KeyenceMotionOptions>(o => o.UseFake = true);
        }

        services.AddSingleton<FakeKeyenceMotionController>();
        services.AddSingleton<IMotionController>(sp => sp.GetRequiredService<FakeKeyenceMotionController>());

        return services;
    }

    /// <summary>
    /// 根據配置自動選擇實際或 Fake 控制器
    /// </summary>
    /// <param name="services">服務集合</param>
    /// <param name="configureOptions">配置選項委派</param>
    /// <returns>服務集合</returns>
    public static IServiceCollection AddKeyenceMotionAuto(
        this IServiceCollection services,
        Action<KeyenceMotionOptions> configureOptions)
    {
        var options = new KeyenceMotionOptions();
        configureOptions(options);

        if (options.UseFake)
        {
            return services.AddFakeKeyenceMotion(configureOptions);
        }
        else
        {
            return services.AddKeyenceMotion(configureOptions);
        }
    }
}
