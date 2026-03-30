using System.Threading.Tasks;
using IndustrialAutomation.Application.Interfaces;
using IndustrialAutomation.Domain.Entities;
using IndustrialAutomation.Domain.ValueObjects;
using IndustrialAutomation.Infrastructure.Controllers;

namespace IndustrialAutomation.Startup;

/// <summary>
/// SimplePlcController 的適配器，實現 IPlcController 介面
/// </summary>
public class SimplePlcControllerAdapter : IPlcController
{
    private readonly SimplePlcController _simplePlc;

    public SimplePlcControllerAdapter(SimplePlcController simplePlc)
    {
        _simplePlc = simplePlc;
    }

    public bool IsConnected => _simplePlc.IsConnected;

    public async Task<ActionResult> ConnectAsync()
    {
        var success = await _simplePlc.ConnectAsync();
        return success ? ActionResult.Success() : ActionResult.Failure("PLC 連接失敗");
    }

    public async Task<ActionResult> ConnectAsync(string ipAddress, int port)
    {
        var success = await _simplePlc.ConnectAsync(ipAddress, port);
        return success ? ActionResult.Success() : ActionResult.Failure("PLC 連接失敗");
    }

    public async Task<ActionResult> DisconnectAsync()
    {
        await _simplePlc.DisconnectAsync();
        return ActionResult.Success();
    }

    public Task<ActionResult> WriteDOAsync(int address, bool value)
    {
        return Task.FromResult(ActionResult.Failure("SimplePlcController 不支持 DO 操作"));
    }

    public Task<ActionResult<bool>> ReadDIAsync(int address)
    {
        return Task.FromResult(ActionResult<bool>.Failure("SimplePlcController 不支持 DI 操作"));
    }

    public Task<ActionResult> WriteWordAsync(int address, int value)
    {
        return Task.FromResult(ActionResult.Failure("SimplePlcController 不支持 DM 地址寫入，請使用 EM 地址"));
    }

    public Task<ActionResult<int>> ReadWordAsync(int address)
    {
        return Task.FromResult(ActionResult<int>.Failure("SimplePlcController 不支持 DM 地址讀取，請使用 EM 地址"));
    }

    public async Task<ActionResult<int>> ReadEmWordAsync(string emAddress)
    {
        var (success, value) = await _simplePlc.ReadEmWordAsync(emAddress);
        return success
            ? ActionResult<int>.Success(value)
            : ActionResult<int>.Failure($"讀取 {emAddress} 失敗");
    }

    /// <summary>
    /// 寫入 EM 地址（用於雷射檢平、蜂鳴器等）
    /// </summary>
    public async Task<ActionResult> WriteEmWordAsync(string emAddress, ushort value)
    {
        var success = await _simplePlc.WriteEmWordAsync(emAddress, value);
        return success
            ? ActionResult.Success()
            : ActionResult.Failure($"寫入 {emAddress} = {value} 失敗");
    }

    public Task<DeviceStatus> GetStatusAsync()
    {
        return Task.FromResult(new DeviceStatus
        {
            DeviceName = "Simple PLC",
            DeviceType = DeviceType.KeyencePLC,
            IsConnected = _simplePlc.IsConnected,
            IsReady = _simplePlc.IsConnected,
            HasError = !_simplePlc.IsConnected,
            LastUpdateTime = System.DateTime.Now,
            ErrorMessage = _simplePlc.IsConnected ? "" : "未連接"
        });
    }
}
