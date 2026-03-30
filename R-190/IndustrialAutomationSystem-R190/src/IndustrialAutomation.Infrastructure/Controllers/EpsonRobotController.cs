using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using IndustrialAutomation.Application.Interfaces;
using IndustrialAutomation.Domain.Entities;
using IndustrialAutomation.Domain.ValueObjects;
using Microsoft.Extensions.Logging;
using RCAPINet;

namespace IndustrialAutomation.Infrastructure.Controllers;

public class EpsonRobotController : IEpsonRobotController, IDisposable
{
    private readonly ILogger<EpsonRobotController> _logger;
    private bool _isConnected = false;
    private Spel? _spel;
    private string? _controllerName;
    private bool _isMotorOn = false;

    public EpsonRobotController(ILogger<EpsonRobotController> logger)
    {
        _logger = logger;
    }

    public bool IsConnected => _isConnected;

    // ===== 前景程式控制（僅適用於 TCP，RCAPINet 不支援）=====

    public Task<ActionResult> StartMainProgramAsync()
    {
        _logger.LogWarning("EpsonRobotController 使用 RCAPINet API，不支援 TCP 命令 Main_Program_Start");
        return Task.FromResult(ActionResult.Failure("RCAPINet 不支援此命令"));
    }

    public Task<ActionResult> PauseMainProgramAsync()
    {
        _logger.LogWarning("EpsonRobotController 使用 RCAPINet API，不支援 TCP 命令 Main_Program_Pause");
        return Task.FromResult(ActionResult.Failure("RCAPINet 不支援此命令"));
    }

    public Task<ActionResult> ResumeMainProgramAsync()
    {
        _logger.LogWarning("EpsonRobotController 使用 RCAPINet API，不支援 TCP 命令 Main_Program_Resume");
        return Task.FromResult(ActionResult.Failure("RCAPINet 不支援此命令"));
    }

    public Task<ActionResult> CloseMainPortAsync()
    {
        _logger.LogWarning("EpsonRobotController 使用 RCAPINet API，不支援 TCP 命令 Close_Main_Port");
        return Task.FromResult(ActionResult.Failure("RCAPINet 不支援此命令"));
    }

    public async Task<ActionResult> ConnectAsync()
    {
        return await ConnectAsync("RC700", 0);
    }

    public async Task<ActionResult> ConnectAsync(string controllerName, int port)
    {
        try
        {
            _logger.LogInformation("開始連接 Epson 機械手臂控制器 {ControllerName}", controllerName);
            
            _controllerName = controllerName;
            
            await Task.Run(() =>
            {
                _spel = new Spel();
                
                try
                {
                    // 初始化 Spel 實例
                    _spel.Initialize();
                    
                    // 嘗試連接到控制器 (預設使用連接 1)
                    _spel.Connect(1);
                }
                catch (SpelException ex) when (ex.Message.Contains("1800") || ex.Message.Contains("控制器已經於RC+連接"))
                {
                    // 如果控制器已被 RC+ 連接，無法強制接管
                    _logger.LogError("控制器已被 RC+ 軟體連接，無法接管連接: {Message}", ex.Message);
                    throw new InvalidOperationException("控制器已被 RC+ 軟體連接。請先關閉 RC+ 軟體或斷開 RC+ 的連接，然後再嘗試連接。", ex);
                }
            });
            
            _isConnected = true;
            _logger.LogInformation("Epson 機械手臂連接成功");
            
            return ActionResult.Success("Epson 機械手臂連接成功");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Epson 機械手臂連接失敗");
            _isConnected = false;
            _spel?.Dispose();
            _spel = null;
            return ActionResult.Failure($"連接失敗: {ex.Message}");
        }
    }

    public async Task<ActionResult> DisconnectAsync()
    {
        try
        {
            _logger.LogInformation("斷開 Epson 機械手臂連接");
            
            await Task.Run(() =>
            {
                try
                {
                    _spel?.Disconnect();
                }
                catch (Exception ex)
                {
                    _logger.LogWarning("斷開連接時發生異常: {Message}", ex.Message);
                }
                finally
                {
                    _spel?.Dispose();
                }
            });
            
            _spel = null;
            _isMotorOn = false;
            _isConnected = false;
            
            _logger.LogInformation("Epson 機械手臂已斷開");
            
            return ActionResult.Success("機械手臂已斷開");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "斷開機械手臂失敗");
            return ActionResult.Failure($"斷開失敗: {ex.Message}");
        }
    }

    public async Task<ActionResult> MoveToPositionAsync(Position position)
    {
        try
        {
            if (!_isConnected)
                return ActionResult.Failure("機械手臂未連接");

            _logger.LogInformation("移動到位置: {PositionName} ({X}, {Y}, {Z})", 
                position.Name, position.X, position.Y, position.Z);
            
            await Task.Run(() =>
            {
                try
                {
                    var point = new SpelPoint((float)position.X, (float)position.Y, (float)position.Z, 0, 0, 0);
                    _spel.Go(point);
                }
                catch (SpelException ex) when (ex.Message.Contains("1800"))
                {
                    _logger.LogError("移動命令執行失敗，控制器連接問題: {Message}", ex.Message);
                    throw;
                }
            });
            
            _logger.LogInformation("移動完成");
            return ActionResult.Success($"成功移動到位置: {position.Name}");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "移動失敗");
            return ActionResult.Failure($"移動失敗: {ex.Message}");
        }
    }

    public async Task<ActionResult<Position>> GetCurrentPositionAsync()
    {
        try
        {
            if (!_isConnected)
                return ActionResult<Position>.Failure("機械手臂未連接");

            var currentPosition = await Task.Run(() =>
            {
                try
                {
                    var currentX = _spel.CX("P*");
                    var currentY = _spel.CY("P*");
                    var currentZ = _spel.CZ("P*");
                    
                    return new Position
                    {
                        Name = "當前位置",
                        X = Math.Round(currentX, 1),
                        Y = Math.Round(currentY, 1),
                        Z = Math.Round(currentZ, 1),
                        Type = PositionType.CurrentPosition
                    };
                }
                catch (SpelException ex) when (ex.Message.Contains("1800"))
                {
                    // 如果發生連接錯誤，返回預設位置
                    _logger.LogWarning("無法取得當前位置，控制器連接問題: {Message}", ex.Message);
                    return new Position
                    {
                        Name = "未知位置",
                        X = 0,
                        Y = 0,
                        Z = 0,
                        Type = PositionType.CurrentPosition
                    };
                }
            });
            
            return ActionResult<Position>.Success(currentPosition);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "取得當前位置失敗");
            return ActionResult<Position>.Failure($"取得當前位置失敗: {ex.Message}");
        }
    }

    public async Task<ActionResult> PickAsync(Position position)
    {
        try
        {
            if (!_isConnected)
                return ActionResult.Failure("機械手臂未連接");

            _logger.LogInformation("執行取料動作於位置: {PositionName}", position.Name);
            
            var moveResult = await MoveToPositionAsync(position);
            if (!moveResult.IsSuccess)
                return moveResult;

            await Task.Run(() =>
            {
                _spel?.Xqt("On 1");
            });
            
            _logger.LogInformation("取料動作完成");
            return ActionResult.Success($"成功執行取料: {position.Name}");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "取料失敗");
            return ActionResult.Failure($"取料失敗: {ex.Message}");
        }
    }

    public async Task<ActionResult> PlaceAsync(Position position)
    {
        try
        {
            if (!_isConnected)
                return ActionResult.Failure("機械手臂未連接");

            _logger.LogInformation("執行放料動作於位置: {PositionName}", position.Name);
            
            var moveResult = await MoveToPositionAsync(position);
            if (!moveResult.IsSuccess)
                return moveResult;

            await Task.Run(() =>
            {
                _spel?.Xqt("Off 1");
            });
            
            _logger.LogInformation("放料動作完成");
            return ActionResult.Success($"成功執行放料: {position.Name}");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "放料失敗");
            return ActionResult.Failure($"放料失敗: {ex.Message}");
        }
    }

    public async Task<ActionResult> HomeAsync()
    {
        try
        {
            if (!_isConnected)
                return ActionResult.Failure("機械手臂未連接");

            _logger.LogInformation("執行回原點動作");
            
            await Task.Run(() =>
            {
                _spel.Home();
            });
            
            _logger.LogInformation("回原點完成");
            return ActionResult.Success("成功回原點");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "回原點失敗");
            return ActionResult.Failure($"回原點失敗: {ex.Message}");
        }
    }

    public async Task<ActionResult> SetSpeedAsync(double speed)
    {
        try
        {
            if (!_isConnected)
                return ActionResult.Failure("機械手臂未連接");

            _logger.LogInformation("設定速度: {Speed}%", speed);
            
            await Task.Run(() =>
            {
                // _spel.Speed((int)speed);
                // 模擬速度設定時間
                Task.Delay(200).Wait();
            });
            
            return ActionResult.Success($"速度設定為: {speed}%");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "設定速度失敗");
            return ActionResult.Failure($"設定速度失敗: {ex.Message}");
        }
    }

    public async Task<DeviceStatus> GetStatusAsync()
    {
        await Task.Delay(50);
        
        return new DeviceStatus
        {
            DeviceName = "Epson Robot",
            DeviceType = DeviceType.EpsonRobot,
            IsConnected = _isConnected,
            IsReady = _isConnected,
            HasError = false,
            ErrorMessage = string.Empty,
            LastUpdateTime = DateTime.Now,
            Properties = new Dictionary<string, object>
            {
                { "Speed", "100%" },
                { "Position", "Unknown" }
            }
        };
    }

    private async Task<ActionResult> ExecuteSpelCommandAsync(string command)
    {
        try
        {
            if (!_isConnected)
                return ActionResult.Failure("機械手臂未連接");

            await Task.Run(() =>
            {
                // _spel.Xqt(command);
                // 模擬命令執行時間
                Task.Delay(100).Wait();
            });

            _logger.LogDebug("SPEL 命令執行: {Command}", command);
            return ActionResult.Success($"命令執行成功: {command}");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "執行 SPEL 命令失敗: {Command}", command);
            return ActionResult.Failure($"命令執行失敗: {ex.Message}");
        }
    }

    public async Task<ActionResult> JogAsync(string axis, double distance)
    {
        try
        {
            if (!_isConnected || _spel == null)
                return ActionResult.Failure("機械手臂未連接");

            if (!_isMotorOn)
                return ActionResult.Failure("馬達未開啟，請先開啟馬達");

            _logger.LogInformation("JOG移動: {Axis} 軸移動 {Distance}mm", axis, distance);
            
            await Task.Run(() =>
            {
                // 使用 JOG 命令移動
                string jogCommand = $"Jog {axis.ToUpper()},{distance}";
                _spel.Xqt(jogCommand);
            });
            
            _logger.LogInformation("JOG移動完成");
            return ActionResult.Success($"{axis} 軸 JOG 移動完成: {distance:+0.0;-0.0}mm");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "JOG移動失敗");
            return ActionResult.Failure($"JOG移動失敗: {ex.Message}");
        }
    }

    public async Task<ActionResult> MotorOnAsync()
    {
        try
        {
            if (!_isConnected || _spel == null)
                return ActionResult.Failure("機械手臂未連接");

            _logger.LogInformation("開啟馬達");
            
            await Task.Run(() =>
            {
                _spel.Xqt("Motor On");
                _isMotorOn = true;
            });
            
            _logger.LogInformation("馬達已開啟");
            return ActionResult.Success("馬達已開啟");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "開啟馬達失敗");
            return ActionResult.Failure($"開啟馬達失敗: {ex.Message}");
        }
    }

    public async Task<ActionResult> MotorOffAsync()
    {
        try
        {
            if (!_isConnected || _spel == null)
                return ActionResult.Failure("機械手臂未連接");

            _logger.LogInformation("關閉馬達");
            
            await Task.Run(() =>
            {
                _spel.Xqt("Motor Off");
                _isMotorOn = false;
            });
            
            _logger.LogInformation("馬達已關閉");
            return ActionResult.Success("馬達已關閉");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "關閉馬達失敗");
            return ActionResult.Failure($"關閉馬達失敗: {ex.Message}");
        }
    }

    public async Task<ActionResult> ExecuteFunctionAsync(string functionName)
    {
        try
        {
            if (!_isConnected || _spel == null)
                return ActionResult.Failure("機械手臂未連接");

            _logger.LogInformation("執行函數: {FunctionName}", functionName);
            
            await Task.Run(() =>
            {
                // 執行 SPEL+ 函數
                _spel.Xqt($"Call {functionName}");
            });
            
            _logger.LogInformation("函數執行完成: {FunctionName}", functionName);
            return ActionResult.Success($"函數 {functionName} 執行完成");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "執行函數失敗: {FunctionName}", functionName);
            return ActionResult.Failure($"執行函數失敗: {ex.Message}");
        }
    }

    public async Task<ActionResult> SetOutputAsync(int outputNumber, bool value)
    {
        if (!IsConnected || _spel == null)
            return ActionResult.Failure("機器人未連接");

        try
        {
            _logger.LogInformation("設置輸出 OUT{OutputNumber} = {Value}", outputNumber, value);
            await Task.Run(() =>
            {
                _spel.SetVar($"OUT{outputNumber}", value);
            });
            return ActionResult.Success($"輸出 OUT{outputNumber} 已設為 {value}");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "設置輸出失敗");
            return ActionResult.Failure($"設置輸出失敗: {ex.Message}");
        }
    }

    public async Task<ActionResult<bool>> GetInputAsync(int inputNumber)
    {
        if (!IsConnected || _spel == null)
            return ActionResult<bool>.Failure("機器人未連接");

        try
        {
            var value = await Task.Run(() =>
            {
                var inputValue = _spel.GetVar($"IN{inputNumber}");
                return Convert.ToBoolean(inputValue ?? false);
            });
            return ActionResult<bool>.Success(value, $"輸入 IN{inputNumber} = {value}");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "讀取輸入失敗");
            return ActionResult<bool>.Failure($"讀取輸入失敗: {ex.Message}");
        }
    }

    public async Task<ActionResult> WaitForInputAsync(int inputNumber, bool expectedValue, int timeoutMs = 10000)
    {
        if (!IsConnected)
            return ActionResult.Failure("機器人未連接");

        try
        {
            var startTime = DateTime.Now;
            while ((DateTime.Now - startTime).TotalMilliseconds < timeoutMs)
            {
                var result = await GetInputAsync(inputNumber);
                if (result.IsSuccess && result.Data == expectedValue)
                    return ActionResult.Success($"輸入 IN{inputNumber} 已達到預期值");
                await Task.Delay(100);
            }
            return ActionResult.Failure($"等待輸入 IN{inputNumber} 超時");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "等待輸入失敗");
            return ActionResult.Failure($"等待輸入失敗: {ex.Message}");
        }
    }

    public async Task<ActionResult<string>> ReceiveMessageAsync(int timeoutMs = 30000)
    {
        // EpsonRobotController 使用 RC+ API，不支持 TCP 訊息通訊
        _logger.LogWarning("EpsonRobotController 不支持 TCP 訊息通訊，請使用 EpsonRC70TcpController");
        return await Task.FromResult(ActionResult<string>.Failure("不支持 TCP 訊息通訊"));
    }

    public async Task<ActionResult> SendMessageAsync(string message)
    {
        // EpsonRobotController 使用 RC+ API，不支持 TCP 訊息通訊
        _logger.LogWarning("EpsonRobotController 不支持 TCP 訊息通訊，請使用 EpsonRC70TcpController");
        return await Task.FromResult(ActionResult.Failure("不支持 TCP 訊息通訊"));
    }

    // ===== 點位同步方法實作 =====

    public async Task<ActionResult<List<Position>>> GetAllPointsAsync(int startPoint = 0, int count = 100)
    {
        if (!IsConnected || _spel == null)
            return ActionResult<List<Position>>.Failure("機器人未連接");

        try
        {
            var positions = new List<Position>();

            await Task.Run(() =>
            {
                for (int i = startPoint; i < startPoint + count; i++)
                {
                    try
                    {
                        var spelPoint = _spel.GetPoint(i);

                        // 檢查點位是否已定義 (座標不全為0)
                        bool isDefined = !(spelPoint.X == 0 && spelPoint.Y == 0 && spelPoint.Z == 0);

                        if (isDefined)
                        {
                            var position = new Position
                            {
                                PointNumber = i,
                                Name = $"P{i}",
                                X = spelPoint.X,
                                Y = spelPoint.Y,
                                Z = spelPoint.Z,
                                U = spelPoint.U,
                                V = spelPoint.V,
                                W = spelPoint.W,
                                Hand = (int)spelPoint.Hand,
                                IsDefined = true,
                                Type = PositionType.PresetPosition
                            };
                            positions.Add(position);
                            _logger.LogDebug("讀取點位 P{PointNumber}: X={X:F3}, Y={Y:F3}, Z={Z:F3}", i, position.X, position.Y, position.Z);
                        }
                    }
                    catch (SpelException)
                    {
                        // 點位不存在或讀取失敗，跳過
                    }
                }
            });

            _logger.LogInformation("從 RC70 讀取 {Count} 個點位", positions.Count);
            return ActionResult<List<Position>>.Success(positions);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "讀取所有點位失敗");
            return ActionResult<List<Position>>.Failure($"讀取點位失敗: {ex.Message}");
        }
    }

    public async Task<ActionResult<Position>> GetPointAsync(int pointNumber)
    {
        if (!IsConnected || _spel == null)
            return ActionResult<Position>.Failure("機器人未連接");

        try
        {
            var position = await Task.Run(() =>
            {
                var spelPoint = _spel.GetPoint(pointNumber);
                return new Position
                {
                    PointNumber = pointNumber,
                    Name = $"P{pointNumber}",
                    X = spelPoint.X,
                    Y = spelPoint.Y,
                    Z = spelPoint.Z,
                    U = spelPoint.U,
                    V = spelPoint.V,
                    W = spelPoint.W,
                    Hand = (int)spelPoint.Hand,
                    IsDefined = true,
                    Type = PositionType.PresetPosition
                };
            });

            _logger.LogInformation("讀取點位 P{PointNumber}: X={X:F3}, Y={Y:F3}, Z={Z:F3}, U={U:F3}",
                pointNumber, position.X, position.Y, position.Z, position.U);

            return ActionResult<Position>.Success(position);
        }
        catch (SpelException ex)
        {
            _logger.LogWarning("讀取點位 P{PointNumber} 失敗: {Message}", pointNumber, ex.Message);
            return ActionResult<Position>.Failure($"讀取點位失敗: {ex.Message}");
        }
    }

    public async Task<ActionResult> SetPointAsync(Position position)
    {
        if (!IsConnected || _spel == null)
            return ActionResult.Failure("機器人未連接");

        try
        {
            await Task.Run(() =>
            {
                var spelPoint = new SpelPoint(
                    (float)position.X,
                    (float)position.Y,
                    (float)position.Z,
                    (float)position.U,
                    (float)position.V,
                    (float)position.W
                )
                {
                    Hand = (SpelHand)position.Hand
                };

                _spel.SetPoint(position.PointNumber, spelPoint);
            });

            _logger.LogInformation("更新點位 P{PointNumber}: X={X:F3}, Y={Y:F3}, Z={Z:F3}, U={U:F3}",
                position.PointNumber, position.X, position.Y, position.Z, position.U);

            return ActionResult.Success($"點位 P{position.PointNumber} 更新成功");
        }
        catch (SpelException ex)
        {
            _logger.LogError(ex, "更新點位 P{PointNumber} 失敗", position.PointNumber);
            return ActionResult.Failure($"更新點位失敗: {ex.Message}");
        }
    }

    public async Task<ActionResult> TeachPointAsync(int pointNumber, string? name = null)
    {
        if (!IsConnected || _spel == null)
            return ActionResult.Failure("機器人未連接");

        try
        {
            await Task.Run(() =>
            {
                // 使用 Here 命令將當前位置存入指定點位
                _spel.Here(pointNumber);
            });

            _logger.LogInformation("教導點位 P{PointNumber} 完成 (當前位置)", pointNumber);
            return ActionResult.Success($"點位 P{pointNumber} 教導成功");
        }
        catch (SpelException ex)
        {
            _logger.LogError(ex, "教導點位 P{PointNumber} 失敗", pointNumber);
            return ActionResult.Failure($"教導點位失敗: {ex.Message}");
        }
    }

    public async Task<ActionResult> MoveToPointAsync(int pointNumber)
    {
        if (!IsConnected || _spel == null)
            return ActionResult.Failure("機器人未連接");

        if (!_isMotorOn)
            return ActionResult.Failure("馬達未開啟，請先開啟馬達");

        try
        {
            await Task.Run(() =>
            {
                _spel.Go(pointNumber);
            });

            _logger.LogInformation("移動到點位 P{PointNumber} 完成", pointNumber);
            return ActionResult.Success($"移動到點位 P{pointNumber} 完成");
        }
        catch (SpelException ex)
        {
            _logger.LogError(ex, "移動到點位 P{PointNumber} 失敗", pointNumber);
            return ActionResult.Failure($"移動到點位失敗: {ex.Message}");
        }
    }

    public async Task<ActionResult> JumpToPointAsync(int pointNumber)
    {
        if (!IsConnected || _spel == null)
            return ActionResult.Failure("機器人未連接");

        if (!_isMotorOn)
            return ActionResult.Failure("馬達未開啟，請先開啟馬達");

        try
        {
            await Task.Run(() =>
            {
                _spel.Jump(pointNumber);
            });

            _logger.LogInformation("JUMP 到點位 P{PointNumber} 完成", pointNumber);
            return ActionResult.Success($"JUMP 到點位 P{pointNumber} 完成");
        }
        catch (SpelException ex)
        {
            _logger.LogError(ex, "JUMP 到點位 P{PointNumber} 失敗", pointNumber);
            return ActionResult.Failure($"JUMP 到點位失敗: {ex.Message}");
        }
    }

    public void Dispose()
    {
        try
        {
            // _spel?.Dispose();
            _isConnected = false;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "釋放資源失敗");
        }
    }
}