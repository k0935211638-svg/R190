using System;

namespace IndustrialAutomation.Application.Services;

/// <summary>
/// 簡單的服務定位器，用於在無法使用依賴注入的場景中獲取服務
/// </summary>
public static class ServiceLocator
{
    private static IServiceProvider? _serviceProvider;

    /// <summary>
    /// 設置服務提供者
    /// </summary>
    public static void SetServiceProvider(IServiceProvider serviceProvider)
    {
        _serviceProvider = serviceProvider;
    }

    /// <summary>
    /// 獲取服務
    /// </summary>
    public static T? GetService<T>() where T : class
    {
        return _serviceProvider?.GetService(typeof(T)) as T;
    }
}
