using IndustrialAutomation.Application.Interfaces;
using IndustrialAutomation.Domain.Entities;
using IndustrialAutomation.Domain.ValueObjects;
using Microsoft.Extensions.Logging;

namespace IndustrialAutomation.Infrastructure.Services;

public class MotionHelper : IMotionHelper
{
    private readonly IEpsonRobotController _robotController;
    private readonly IPlcController _plcController;
    private readonly IIoHelper _ioHelper;
    private readonly ILogger<MotionHelper> _logger;

    public MotionHelper(
        IEpsonRobotController robotController,
        IPlcController plcController,
        IIoHelper ioHelper,
        ILogger<MotionHelper> logger)
    {
        _robotController = robotController;
        _plcController = plcController;
        _ioHelper = ioHelper;
        _logger = logger;
    }

    public async Task<ActionResult> ExecuteStepAsync(WorkflowStep step)
    {
        _logger.LogInformation("執行工作流程步驟: {StepName} - {ActionType}", step.Name, step.ActionType);

        try
        {
            ActionResult result = step.ActionType switch
            {
                WorkflowActionType.Move => await ExecuteMoveStepAsync(step),
                WorkflowActionType.Wait => await WaitAsync(GetIntParameter(step, "Duration", 1000)),
                WorkflowActionType.PLCOutput => await ExecutePLCOutputStepAsync(step),
                WorkflowActionType.PLCInput => await ExecutePLCInputStepAsync(step),
                WorkflowActionType.ArmPick => await ExecuteArmPickStepAsync(step),
                WorkflowActionType.ArmPlace => await ExecuteArmPlaceStepAsync(step),
                WorkflowActionType.ArmMove => await ExecuteArmMoveStepAsync(step),
                WorkflowActionType.RFIDRead => await ExecuteRFIDReadStepAsync(step),
                WorkflowActionType.RFIDWrite => await ExecuteRFIDWriteStepAsync(step),
                WorkflowActionType.SensorCheck => await ExecuteSensorCheckStepAsync(step),
                WorkflowActionType.IOOutput => await ExecuteIOOutputStepAsync(step),
                WorkflowActionType.IOInput => await ExecuteIOInputStepAsync(step),
                _ => ActionResult.Failure($"不支援的動作類型: {step.ActionType}")
            };

            if (result.IsSuccess)
            {
                _logger.LogInformation("步驟執行成功: {StepName}", step.Name);
            }
            else
            {
                _logger.LogError("步驟執行失敗: {StepName} - {ErrorMessage}", step.Name, result.Message);
            }

            return result;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "步驟執行異常: {StepName}", step.Name);
            return ActionResult.Failure($"步驟執行異常: {ex.Message}");
        }
    }

    public async Task<ActionResult> MoveAsync(Position position)
    {
        return await _robotController.MoveToPositionAsync(position);
    }

    public async Task<ActionResult> PickAsync(Position position)
    {
        return await _robotController.PickAsync(position);
    }

    public async Task<ActionResult> PlaceAsync(Position position)
    {
        return await _robotController.PlaceAsync(position);
    }

    public async Task<ActionResult> WaitAsync(int milliseconds)
    {
        _logger.LogInformation("等待 {Duration} ms", milliseconds);
        await Task.Delay(milliseconds);
        return ActionResult.Success($"等待 {milliseconds} ms 完成");
    }

    public async Task<ActionResult> SetPLCOutputAsync(int address, bool value)
    {
        return await _plcController.WriteDOAsync(address, value);
    }

    public async Task<ActionResult<bool>> ReadPLCInputAsync(int address)
    {
        return await _plcController.ReadDIAsync(address);
    }

    public async Task<ActionResult<string>> ReadRFIDAsync(int port)
    {
        return await _ioHelper.ReadRFIDAsync(port);
    }

    public async Task<ActionResult> WriteRFIDAsync(int port, string data)
    {
        return await _ioHelper.WriteRFIDAsync(port, data);
    }

    public async Task<ActionResult<bool>> CheckSensorAsync(int port)
    {
        return await _ioHelper.ReadSensorAsync(port);
    }

    public async Task<ActionResult> InitializeDevicesAsync()
    {
        _logger.LogInformation("初始化所有設備");

        var robotResult = await _robotController.ConnectAsync();
        var plcResult = await _plcController.ConnectAsync();
        var ioResult = await _ioHelper.ConnectAsync();

        var failures = new List<string>();

        if (!robotResult.IsSuccess) failures.Add($"機械手臂: {robotResult.Message}");
        if (!plcResult.IsSuccess) failures.Add($"PLC: {plcResult.Message}");
        if (!ioResult.IsSuccess) failures.Add($"IO模組: {ioResult.Message}");

        if (failures.Any())
        {
            return ActionResult.Failure($"設備初始化失敗: {string.Join("; ", failures)}");
        }

        return ActionResult.Success("所有設備初始化成功");
    }

    public async Task<ActionResult> DisconnectAllDevicesAsync()
    {
        _logger.LogInformation("斷開所有設備");

        await _robotController.DisconnectAsync();
        await _plcController.DisconnectAsync();
        await _ioHelper.DisconnectAsync();

        return ActionResult.Success("所有設備已斷開");
    }

    private async Task<ActionResult> ExecuteMoveStepAsync(WorkflowStep step)
    {
        var position = GetPositionParameter(step, "Position");
        if (position == null)
        {
            return ActionResult.Failure("Move 步驟缺少 Position 參數");
        }
        return await MoveAsync(position);
    }

    private async Task<ActionResult> ExecutePLCOutputStepAsync(WorkflowStep step)
    {
        var address = GetIntParameter(step, "Address", -1);
        var value = GetBoolParameter(step, "Value", false);

        if (address < 0)
        {
            return ActionResult.Failure("PLCOutput 步驟缺少 Address 參數");
        }

        return await SetPLCOutputAsync(address, value);
    }

    private async Task<ActionResult> ExecutePLCInputStepAsync(WorkflowStep step)
    {
        var address = GetIntParameter(step, "Address", -1);
        if (address < 0)
        {
            return ActionResult.Failure("PLCInput 步驟缺少 Address 參數");
        }

        var result = await ReadPLCInputAsync(address);
        return new ActionResult
        {
            IsSuccess = result.IsSuccess,
            Message = result.Message,
            Data = result.Data
        };
    }

    private async Task<ActionResult> ExecuteArmPickStepAsync(WorkflowStep step)
    {
        var position = GetPositionParameter(step, "Position");
        if (position == null)
        {
            return ActionResult.Failure("ArmPick 步驟缺少 Position 參數");
        }
        return await PickAsync(position);
    }

    private async Task<ActionResult> ExecuteArmPlaceStepAsync(WorkflowStep step)
    {
        var position = GetPositionParameter(step, "Position");
        if (position == null)
        {
            return ActionResult.Failure("ArmPlace 步驟缺少 Position 參數");
        }
        return await PlaceAsync(position);
    }

    private async Task<ActionResult> ExecuteArmMoveStepAsync(WorkflowStep step)
    {
        var position = GetPositionParameter(step, "Position");
        if (position == null)
        {
            return ActionResult.Failure("ArmMove 步驟缺少 Position 參數");
        }
        return await MoveAsync(position);
    }

    private async Task<ActionResult> ExecuteRFIDReadStepAsync(WorkflowStep step)
    {
        var port = GetIntParameter(step, "Port", -1);
        if (port < 0)
        {
            return ActionResult.Failure("RFIDRead 步驟缺少 Port 參數");
        }

        var result = await ReadRFIDAsync(port);
        return new ActionResult
        {
            IsSuccess = result.IsSuccess,
            Message = result.Message,
            Data = result.Data
        };
    }

    private async Task<ActionResult> ExecuteRFIDWriteStepAsync(WorkflowStep step)
    {
        var port = GetIntParameter(step, "Port", -1);
        var data = GetStringParameter(step, "Data", "");

        if (port < 0)
        {
            return ActionResult.Failure("RFIDWrite 步驟缺少 Port 參數");
        }

        if (string.IsNullOrEmpty(data))
        {
            return ActionResult.Failure("RFIDWrite 步驟缺少 Data 參數");
        }

        return await WriteRFIDAsync(port, data);
    }

    private async Task<ActionResult> ExecuteSensorCheckStepAsync(WorkflowStep step)
    {
        var port = GetIntParameter(step, "Port", -1);
        if (port < 0)
        {
            return ActionResult.Failure("SensorCheck 步驟缺少 Port 參數");
        }

        var result = await CheckSensorAsync(port);
        return new ActionResult
        {
            IsSuccess = result.IsSuccess,
            Message = result.Message,
            Data = result.Data
        };
    }

    private async Task<ActionResult> ExecuteIOOutputStepAsync(WorkflowStep step)
    {
        var port = GetIntParameter(step, "Port", -1);
        var value = GetBoolParameter(step, "Value", false);

        if (port < 0)
        {
            return ActionResult.Failure("IOOutput 步驟缺少 Port 參數");
        }

        return await _ioHelper.SetOutputAsync(port, value);
    }

    private async Task<ActionResult> ExecuteIOInputStepAsync(WorkflowStep step)
    {
        var port = GetIntParameter(step, "Port", -1);
        if (port < 0)
        {
            return ActionResult.Failure("IOInput 步驟缺少 Port 參數");
        }

        var result = await CheckSensorAsync(port);
        return new ActionResult
        {
            IsSuccess = result.IsSuccess,
            Message = result.Message,
            Data = result.Data
        };
    }

    private Position? GetPositionParameter(WorkflowStep step, string parameterName)
    {
        if (step.Parameters.TryGetValue(parameterName, out var value) && value is Position position)
        {
            return position;
        }
        return null;
    }

    private int GetIntParameter(WorkflowStep step, string parameterName, int defaultValue)
    {
        if (step.Parameters.TryGetValue(parameterName, out var value))
        {
            return value switch
            {
                int intValue => intValue,
                string strValue when int.TryParse(strValue, out var parsed) => parsed,
                _ => defaultValue
            };
        }
        return defaultValue;
    }

    private bool GetBoolParameter(WorkflowStep step, string parameterName, bool defaultValue)
    {
        if (step.Parameters.TryGetValue(parameterName, out var value))
        {
            return value switch
            {
                bool boolValue => boolValue,
                string strValue when bool.TryParse(strValue, out var parsed) => parsed,
                _ => defaultValue
            };
        }
        return defaultValue;
    }

    private string GetStringParameter(WorkflowStep step, string parameterName, string defaultValue)
    {
        if (step.Parameters.TryGetValue(parameterName, out var value))
        {
            return value?.ToString() ?? defaultValue;
        }
        return defaultValue;
    }
}