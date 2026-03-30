using System.Collections.Generic;
using System.Threading.Tasks;
using IndustrialAutomation.Application.Interfaces;
using IndustrialAutomation.Domain.Entities;
using IndustrialAutomation.Domain.ValueObjects;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace IndustrialAutomation.Application.UseCases;

public class DeviceManagementUseCase
{
    private readonly IEpsonRobotController _robotController;
    private readonly IPlcController _plcController;
    private readonly IIoHelper _ioHelper;
    private readonly IConfiguration _configuration;
    private readonly ILogger<DeviceManagementUseCase> _logger;

    public DeviceManagementUseCase(
        IEpsonRobotController robotController,
        IPlcController plcController,
        IIoHelper ioHelper,
        IConfiguration configuration,
        ILogger<DeviceManagementUseCase> logger)
    {
        _robotController = robotController;
        _plcController = plcController;
        _ioHelper = ioHelper;
        _configuration = configuration;
        _logger = logger;
    }

    public async Task<ActionResult> ConnectAllDevicesAsync()
    {
        _logger.LogInformation("開始連接RC70機器人");

        var robotIpAddress = _configuration.GetValue<string>("DeviceSettings:EpsonRobot:IPAddress")!;
        var robotPort = _configuration.GetValue<int>("DeviceSettings:EpsonRobot:Port");
        
        var robotResult = await _robotController.ConnectAsync(robotIpAddress, robotPort);

        if (!robotResult.IsSuccess)
        {
            _logger.LogError("RC70機器人連接失敗: {ErrorMessage}", robotResult.Message);
            return ActionResult.Failure($"RC70機器人連接失敗: {robotResult.Message}");
        }

        _logger.LogInformation("RC70機器人連接成功");
        return ActionResult.Success("RC70機器人連接成功");
    }

    public async Task<ActionResult> DisconnectAllDevicesAsync()
    {
        _logger.LogInformation("開始斷開RC70機器人");

        await _robotController.DisconnectAsync();

        _logger.LogInformation("RC70機器人已斷開");
        return ActionResult.Success("RC70機器人已斷開");
    }

    public async Task<List<DeviceStatus>> GetAllDeviceStatusAsync()
    {
        var statuses = new List<DeviceStatus>();

        statuses.Add(await _robotController.GetStatusAsync());

        return statuses;
    }
}