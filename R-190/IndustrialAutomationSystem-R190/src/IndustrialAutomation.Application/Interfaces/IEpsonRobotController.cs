using IndustrialAutomation.Domain.Entities;
using IndustrialAutomation.Domain.ValueObjects;

namespace IndustrialAutomation.Application.Interfaces;

public interface IEpsonRobotController
{
    Task<ActionResult> ConnectAsync();
    Task<ActionResult> ConnectAsync(string controllerName, int port);
    Task<ActionResult> DisconnectAsync();

    // ===== 前景程式控制（透過 Background.prg #203）=====

    /// <summary>
    /// 啟動前景程式（RC 執行 StartMain main，開啟 #202 Server）
    /// </summary>
    Task<ActionResult> StartMainProgramAsync();

    /// <summary>
    /// 暫停前景程式（RC 執行 Halt main）
    /// </summary>
    Task<ActionResult> PauseMainProgramAsync();

    /// <summary>
    /// 繼續前景程式（RC 執行 Resume main）
    /// </summary>
    Task<ActionResult> ResumeMainProgramAsync();

    /// <summary>
    /// 關閉前景程式的 TCP Port（RC 執行 CloseNet #202）
    /// </summary>
    Task<ActionResult> CloseMainPortAsync();
    Task<ActionResult> MoveToPositionAsync(Position position);
    Task<ActionResult> PickAsync(Position position);
    Task<ActionResult> PlaceAsync(Position position);
    Task<ActionResult> HomeAsync();
    Task<ActionResult> SetSpeedAsync(double speed);
    Task<DeviceStatus> GetStatusAsync();
    Task<ActionResult<Position>> GetCurrentPositionAsync();
    Task<ActionResult> JogAsync(string axis, double distance);
    Task<ActionResult> MotorOnAsync();
    Task<ActionResult> MotorOffAsync();
    Task<ActionResult> ExecuteFunctionAsync(string functionName);
    Task<ActionResult> SetOutputAsync(int outputNumber, bool value);
    Task<ActionResult<bool>> GetInputAsync(int inputNumber);
    Task<ActionResult> WaitForInputAsync(int inputNumber, bool expectedValue, int timeoutMs = 10000);
    Task<ActionResult<string>> ReceiveMessageAsync(int timeoutMs = 30000);
    Task<ActionResult> SendMessageAsync(string message);
    bool IsConnected { get; }

    // ===== 點位同步方法 (RC+ API) =====

    /// <summary>
    /// 取得所有點位 (從 RC70 控制器讀取)
    /// </summary>
    Task<ActionResult<List<Position>>> GetAllPointsAsync(int startPoint = 0, int count = 100);

    /// <summary>
    /// 取得指定點位
    /// </summary>
    Task<ActionResult<Position>> GetPointAsync(int pointNumber);

    /// <summary>
    /// 更新點位 (寫入 RC70 控制器)
    /// </summary>
    Task<ActionResult> SetPointAsync(Position position);

    /// <summary>
    /// 將當前位置教導到指定點位
    /// </summary>
    Task<ActionResult> TeachPointAsync(int pointNumber, string? name = null);

    /// <summary>
    /// 移動到指定點位（直線 GO）
    /// </summary>
    Task<ActionResult> MoveToPointAsync(int pointNumber);

    /// <summary>
    /// 門型移動到指定點位（JUMP）
    /// </summary>
    Task<ActionResult> JumpToPointAsync(int pointNumber);
}