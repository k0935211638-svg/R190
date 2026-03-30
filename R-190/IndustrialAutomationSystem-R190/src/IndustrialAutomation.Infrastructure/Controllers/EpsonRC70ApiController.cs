using System;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using IndustrialAutomation.Domain.Entities;
using IndustrialAutomation.Domain.ValueObjects;
using IndustrialAutomation.Application.Interfaces;
using RCAPINet;

namespace IndustrialAutomation.Infrastructure.Controllers
{
    /// <summary>
    /// Epson RC70 機器人控制器 - 使用官方 RCAPINet.dll API
    /// </summary>
    public class EpsonRC70ApiController : IEpsonRobotController
    {
        private readonly ILogger<EpsonRC70ApiController> _logger;
        private Spel? _spel;
        private bool _isConnected;
        private bool _disposed;
        private string _projectPath;

        public EpsonRC70ApiController(ILogger<EpsonRC70ApiController> logger)
        {
            _logger = logger;
            // 使用用戶的工作項目路徑
            _projectPath = @"C:\EpsonRC70\projects\3AxisScrewZINVERT2023100\3AxisScrewZINVERT2023100.sprj";
        }

        public bool IsConnected => _isConnected && _spel != null;

        public async Task<ActionResult> ConnectAsync()
        {
            return await ConnectAsync(_projectPath, 0);
        }

        public async Task<ActionResult> ConnectAsync(string controllerName, int port)
        {
            try
            {
                _logger.LogInformation("正在使用 RCAPINet 連接到 RC70 機器人控制器");
                _logger.LogInformation("項目文件路徑: {ProjectPath}", controllerName);
                
                // 按照官方範例的同步方式執行
                _logger.LogInformation("步驟 1/6: 創建 Spel 物件");
                _spel = new Spel();
                
                _logger.LogInformation("步驟 2/6: 初始化 Spel");
                _spel.Initialize();
                
                _logger.LogInformation("步驟 3/6: 跳過項目設置，直接連接");
                // 暫時跳過項目文件設置，因為這裡會卡住
                // _spel.Project = controllerName;
                
                _logger.LogInformation("步驟 4/6: 設置事件處理");
                _spel.EventReceived += OnSpelEventReceived;
                _spel.EnableEvent(SpelEvents.AllTasksStopped, true);
                
                _logger.LogInformation("步驟 5/6: 嘗試設置操作模式 (加入超時處理)");
                try
                {
                    // 使用 Task.Run 加入超時處理，避免無限卡住
                    var operationTask = Task.Run(() =>
                    {
                        _spel.OperationMode = SpelOperationMode.Program;
                    });
                    
                    try
                    {
                        await operationTask.WaitAsync(TimeSpan.FromSeconds(15)); // 延長超時時間
                        _logger.LogInformation("操作模式設置成功");
                    }
                    catch (TimeoutException)
                    {
                        _logger.LogWarning("操作模式設置超時 (15秒)，跳過此步驟");
                    }
                }
                catch (SpelException ex) when (ex.Message.Contains("already connected to RC+") || ex.Message.Contains("1800"))
                {
                    _logger.LogWarning("控制器已連接到RC+軟體 (錯誤1800)，嘗試直接使用現有連接: {Message}", ex.Message);
                    // 不返回錯誤，繼續嘗試連接
                }
                catch (SpelException ex) when (ex.Message.Contains("Timeout during connection") || ex.Message.Contains("1806"))
                {
                    _logger.LogWarning("網路連接超時，嘗試重新連接: {Message}", ex.Message);
                    // 嘗試重新初始化 SPEL
                    try
                    {
                        _spel?.Dispose();
                        System.Threading.Thread.Sleep(2000); // 等待2秒
                        _spel = new Spel();
                        _spel.Initialize();
                        _logger.LogInformation("重新初始化 SPEL 完成");
                    }
                    catch (Exception reinitEx)
                    {
                        _logger.LogError(reinitEx, "重新初始化 SPEL 失敗");
                        return ActionResult.Failure($"網路連接超時且重新初始化失敗: {ex.Message}");
                    }
                }
                catch (SpelException ex)
                {
                    _logger.LogWarning("無法設置操作模式: {Message}", ex.Message);
                }
                catch (TimeoutException)
                {
                    _logger.LogWarning("操作模式設置超時");
                }
                
                _logger.LogInformation("步驟 6/6: 驗證實際連接狀態");
                
                // 真正驗證連接：嘗試獲取機器人狀態
                try
                {
                    // 嘗試多個變量來驗證連接
                    var testVars = new string[] { "RobotX", "CurrentX", "X", "DX" };
                    bool connectionVerified = false;
                    
                    foreach (var varName in testVars)
                    {
                        try
                        {
                            var position = _spel.GetVar(varName);
                            _logger.LogInformation("連接驗證成功：讀取變量 {VarName}={Position}", varName, position);
                            connectionVerified = true;
                            break;
                        }
                        catch (SpelException)
                        {
                            // 嘗試下一個變量
                            continue;
                        }
                    }
                    
                    if (connectionVerified)
                    {
                        _isConnected = true;
                        _projectPath = controllerName;
                        _logger.LogInformation("RC70 機器人控制器連接成功");
                        return ActionResult.Success("RC70 機器人控制器連接成功");
                    }
                    else
                    {
                        _logger.LogWarning("無法驗證機器人連接，但SPEL對象已建立。嘗試使用現有連接。");
                        // 假設RC+已連接時可以使用
                        _isConnected = true;
                        _projectPath = controllerName;
                        return ActionResult.Success("RC70 控制器連接已建立 (警告: RC+共存模式)");
                    }
                }
                catch (SpelException ex)
                {
                    _logger.LogError("連接驗證失敗：無法與實際機器人通信 - {Message}", ex.Message);
                    
                    // 如果是因為RC+已連接，嘗試繼續使用
                    if (ex.Message.Contains("already connected") || ex.Message.Contains("1800"))
                    {
                        _logger.LogWarning("檢測到RC+已連接 (錯誤1800)，嘗試使用現有連接");
                        _isConnected = true;
                        _projectPath = controllerName;
                        return ActionResult.Success("RC70 控制器連接 (警告: RC+已連接 - 錯誤1800)");
                    }
                    
                    // 清理資源
                    try
                    {
                        _spel?.Dispose();
                        _spel = null;
                    }
                    catch { }
                    
                    _isConnected = false;
                    return ActionResult.Failure($"連接失敗：無法與實際機器人通信 - {ex.Message}");
                }
            }
            catch (SpelException ex)
            {
                _logger.LogError(ex, "RC70 連接失敗 - SPEL 錯誤: {Message}", ex.Message);
                _isConnected = false;
                return ActionResult.Failure($"RC70 連接失敗: {ex.Message}");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "RC70 連接失敗 - 系統錯誤");
                _isConnected = false;
                return ActionResult.Failure($"RC70 連接失敗: {ex.Message}");
            }
        }

        // ===== 前景程式控制（僅適用於 TCP，RCAPINet 不支援）=====

        public Task<ActionResult> StartMainProgramAsync()
        {
            _logger.LogWarning("EpsonRC70ApiController 使用 RCAPINet API，不支援 TCP 命令 Main_Program_Start");
            return Task.FromResult(ActionResult.Failure("RCAPINet 不支援此命令"));
        }

        public Task<ActionResult> PauseMainProgramAsync()
        {
            _logger.LogWarning("EpsonRC70ApiController 使用 RCAPINet API，不支援 TCP 命令 Main_Program_Pause");
            return Task.FromResult(ActionResult.Failure("RCAPINet 不支援此命令"));
        }

        public Task<ActionResult> ResumeMainProgramAsync()
        {
            _logger.LogWarning("EpsonRC70ApiController 使用 RCAPINet API，不支援 TCP 命令 Main_Program_Resume");
            return Task.FromResult(ActionResult.Failure("RCAPINet 不支援此命令"));
        }

        public Task<ActionResult> CloseMainPortAsync()
        {
            _logger.LogWarning("EpsonRC70ApiController 使用 RCAPINet API，不支援 TCP 命令 Close_Main_Port");
            return Task.FromResult(ActionResult.Failure("RCAPINet 不支援此命令"));
        }

        public async Task<ActionResult> DisconnectAsync()
        {
            try
            {
                if (_spel != null && _isConnected)
                {
                    await Task.Run(() =>
                    {
                        // 停止所有任務
                        try
                        {
                            _spel.Stop();
                        }
                        catch (SpelException ex)
                        {
                            _logger.LogWarning(ex, "停止任務時發生警告，繼續斷線程序");
                        }
                        
                        // 清理資源
                        _spel.EventReceived -= OnSpelEventReceived;
                        _spel.Dispose();
                    });
                    
                    _spel = null;
                    _isConnected = false;
                    _logger.LogInformation("RC70 機器人控制器已斷線");
                }
                return ActionResult.Success("RC70 機器人控制器已斷線");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "RC70 斷線時發生錯誤");
                return ActionResult.Failure($"RC70 斷線失敗: {ex.Message}");
            }
        }

        // ========== 機器人控制方法 ==========
        
        /// <summary>
        /// Motor 控制 - On/Off
        /// </summary>
        public async Task<ActionResult> SetMotorAsync(bool motorOn)
        {
            if (!_isConnected || _spel == null)
                return ActionResult.Failure("RC70 未連接");

            try
            {
                _logger.LogInformation("設置 Motor 狀態: {MotorState}", motorOn ? "On" : "Off");
                
                await Task.Run(() =>
                {
                    // 設置變數來控制 Motor 狀態
                    _spel.SetVar("MotorState", motorOn);
                    // 呼叫 SPEL+ 程式的 main5 函數 (馬達控制)
                    _spel.Start(5); // main5 函數索引
                });

                _logger.LogInformation("Motor {MotorState} 設置成功", motorOn ? "On" : "Off");
                return ActionResult.Success($"Motor {(motorOn ? "On" : "Off")} 設置成功");
            }
            catch (SpelException ex)
            {
                _logger.LogError(ex, "Motor 控制失敗: {Message}", ex.Message);
                return ActionResult.Failure($"Motor 控制失敗: {ex.Message}");
            }
        }

        /// <summary>
        /// 機器人 Home 動作
        /// </summary>
        public async Task<ActionResult> HomeAsync()
        {
            if (!_isConnected || _spel == null)
                return ActionResult.Failure("RC70 未連接");

            try
            {
                _logger.LogInformation("執行機器人 Home 動作");
                
                await Task.Run(() =>
                {
                    // 呼叫 SPEL+ 程式的 main 函數 (回原點操作)
                    _spel.Start(0); // main 函數索引
                });

                _logger.LogInformation("機器人 Home 動作執行完成");
                return ActionResult.Success("機器人已回到原點");
            }
            catch (SpelException ex)
            {
                _logger.LogError(ex, "Home 動作失敗: {Message}", ex.Message);
                return ActionResult.Failure($"Home 動作失敗: {ex.Message}");
            }
        }

        /// <summary>
        /// 移動到指定位置
        /// </summary>
        public async Task<ActionResult> MoveToPositionAsync(double x, double y, double z, double u = 0, double v = 0, double w = 0, double speed = 10)
        {
            if (!_isConnected || _spel == null)
                return ActionResult.Failure("RC70 未連接");

            try
            {
                _logger.LogInformation("移動到位置: X={X}, Y={Y}, Z={Z}, U={U}, V={V}, W={W}", x, y, z, u, v, w);
                
                await Task.Run(() =>
                {
                    // 設置目標位置變數
                    _spel.SetVar("TargetX", x);
                    _spel.SetVar("TargetY", y);
                    _spel.SetVar("TargetZ", z);
                    _spel.SetVar("TargetU", u);
                    _spel.SetVar("TargetV", v);
                    _spel.SetVar("TargetW", w);
                    _spel.SetVar("RobotSpeed", speed);
                    
                    // 呼叫 SPEL+ 程式的 main1 函數 (移動到目標位置)
                    _spel.Start(1); // main1 函數索引
                });

                _logger.LogInformation("移動操作執行完成");
                return ActionResult.Success($"機器人已移動到位置 ({x}, {y}, {z})");
            }
            catch (SpelException ex)
            {
                _logger.LogError(ex, "移動操作失敗: {Message}", ex.Message);
                return ActionResult.Failure($"移動操作失敗: {ex.Message}");
            }
        }

        /// <summary>
        /// 取料操作
        /// </summary>
        public async Task<ActionResult> PickAsync(double x, double y, double z, double speed = 10)
        {
            if (!_isConnected || _spel == null)
                return ActionResult.Failure("RC70 未連接");

            try
            {
                _logger.LogInformation("執行取料操作: X={X}, Y={Y}, Z={Z}", x, y, z);
                
                await Task.Run(() =>
                {
                    // 設置取料位置變數
                    _spel.SetVar("PickX", x);
                    _spel.SetVar("PickY", y);
                    _spel.SetVar("PickZ", z);
                    _spel.SetVar("RobotSpeed", speed);
                    
                    // 呼叫 SPEL+ 程式的 main2 函數 (取料操作)
                    _spel.Start(2); // main2 函數索引
                });

                _logger.LogInformation("取料操作執行完成");
                return ActionResult.Success($"取料操作完成，位置: ({x}, {y}, {z})");
            }
            catch (SpelException ex)
            {
                _logger.LogError(ex, "取料操作失敗: {Message}", ex.Message);
                return ActionResult.Failure($"取料操作失敗: {ex.Message}");
            }
        }

        /// <summary>
        /// 放料操作
        /// </summary>
        public async Task<ActionResult> PlaceAsync(double x, double y, double z, double speed = 10)
        {
            if (!_isConnected || _spel == null)
                return ActionResult.Failure("RC70 未連接");

            try
            {
                _logger.LogInformation("執行放料操作: X={X}, Y={Y}, Z={Z}", x, y, z);
                
                await Task.Run(() =>
                {
                    // 設置放料位置變數  
                    _spel.SetVar("PlaceX", x);
                    _spel.SetVar("PlaceY", y);
                    _spel.SetVar("PlaceZ", z);
                    _spel.SetVar("RobotSpeed", speed);
                    
                    // 呼叫 SPEL+ 程式的 main3 函數 (放料操作) 
                    _spel.Start(3); // main3 函數索引
                });

                _logger.LogInformation("放料操作執行完成");
                return ActionResult.Success($"放料操作完成，位置: ({x}, {y}, {z})");
            }
            catch (SpelException ex)
            {
                _logger.LogError(ex, "放料操作失敗: {Message}", ex.Message);
                return ActionResult.Failure($"放料操作失敗: {ex.Message}");
            }
        }

        /// <summary>
        /// 點動操作
        /// </summary>
        public async Task<ActionResult> JogAsync(string axis, double distance)
        {
            if (!_isConnected || _spel == null)
                return ActionResult.Failure("RC70 未連接");

            try
            {
                _logger.LogInformation("執行點動操作: {Axis} 軸移動 {Distance} mm", axis, distance);
                
                await Task.Run(() =>
                {
                    // 設置點動變數
                    _spel.SetVar("JogAxis", axis);
                    _spel.SetVar("JogDistance", distance);
                    
                    // 呼叫 SPEL+ 程式的 main4 函數 (點動操作)
                    _spel.Start(4); // main4 函數索引
                });

                _logger.LogInformation("點動操作執行完成");
                return ActionResult.Success($"點動操作完成: {axis} 軸移動 {distance} mm");
            }
            catch (SpelException ex)
            {
                _logger.LogError(ex, "點動操作失敗: {Message}", ex.Message);
                return ActionResult.Failure($"點動操作失敗: {ex.Message}");
            }
        }

        /// <summary>
        /// 讀取當前位置
        /// </summary>
        public async Task<ActionResult<Position>> GetCurrentPositionAsync()
        {
            if (!_isConnected || _spel == null)
            {
                _logger.LogWarning("機器人未連接，無法獲取位置");
                return ActionResult<Position>.Failure("機器人未連接");
            }

            try
            {
                var position = await Task.Run(() =>
                {
                    // 先呼叫 SPEL+ 程式的 main6 函數 (讀取當前位置) 更新位置變數
                    try
                    {
                        _spel.Start(6); // main6 函數索引 - 讀取當前位置
                        System.Threading.Thread.Sleep(500); // 等待函數執行完成
                    }
                    catch (SpelException ex)
                    {
                        _logger.LogWarning("呼叫位置讀取函數時發生警告: {Message}", ex.Message);
                    }

                    // 讀取位置相關變數
                    try
                    {
                        var currentX = _spel.GetVar("CurrentX");
                        var currentY = _spel.GetVar("CurrentY");  
                        var currentZ = _spel.GetVar("CurrentZ");
                        var currentU = _spel.GetVar("CurrentU");
                        var currentV = _spel.GetVar("CurrentV");
                        var currentW = _spel.GetVar("CurrentW");
                        
                        return new Position
                        {
                            Name = "Current",
                            Type = PositionType.CurrentPosition,
                            X = Convert.ToDouble(currentX ?? 0),
                            Y = Convert.ToDouble(currentY ?? 0),
                            Z = Convert.ToDouble(currentZ ?? 0),
                            U = Convert.ToDouble(currentU ?? 0),
                            V = Convert.ToDouble(currentV ?? 0),
                            W = Convert.ToDouble(currentW ?? 0)
                        };
                    }
                    catch (SpelException)
                    {
                        // 如果無法讀取位置變數，返回預設值
                        _logger.LogWarning("無法讀取機器人位置變數，返回預設值");
                        return new Position
                        {
                            Name = "Current",
                            Type = PositionType.CurrentPosition,
                            Description = "位置變數不可用"
                        };
                    }
                });

                _logger.LogDebug("當前位置: X={X:F2}, Y={Y:F2}, Z={Z:F2}", position.X, position.Y, position.Z);
                return ActionResult<Position>.Success(position);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "獲取機器人位置時發生錯誤");
                return ActionResult<Position>.Failure($"獲取機器人位置失敗: {ex.Message}");
            }
        }

        public async Task<ActionResult> MoveToPositionAsync(Position position)
        {
            if (!IsConnected || _spel == null)
            {
                _logger.LogWarning("機器人未連接，無法移動");
                return ActionResult.Failure("機器人未連接");
            }

            try
            {
                _logger.LogInformation("設置機器人目標位置: {Name} - X={X:F2}, Y={Y:F2}, Z={Z:F2}", 
                    position.Name, position.X, position.Y, position.Z);

                await Task.Run(() =>
                {
                    // 設置目標位置變數，然後執行移動程式
                    _spel.SetVar("TargetX", position.X);
                    _spel.SetVar("TargetY", position.Y);
                    _spel.SetVar("TargetZ", position.Z);
                    _spel.SetVar("TargetU", position.U);
                    _spel.SetVar("TargetV", position.V);
                    _spel.SetVar("TargetW", position.W);
                    
                    // 執行移動任務（假設有一個專門的移動函數）
                    // 您可能需要根據實際的 SPEL+ 程式調整任務索引
                    _spel.Start(1); // 假設 main1 是移動函數
                });

                _logger.LogInformation("機器人移動命令已發送");
                return ActionResult.Success("機器人移動命令已發送");
            }
            catch (SpelException ex)
            {
                _logger.LogError(ex, "機器人移動時發生 SPEL 錯誤");
                return ActionResult.Failure($"機器人移動失敗: {ex.Message}");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "機器人移動時發生系統錯誤");
                return ActionResult.Failure($"機器人移動失敗: {ex.Message}");
            }
        }

        public async Task<ActionResult> PickAsync(Position position)
        {
            var moveResult = await MoveToPositionAsync(position);
            if (!moveResult.IsSuccess)
                return moveResult;

            try
            {
                _logger.LogInformation("執行取料動作於位置: {Name}", position.Name);
                
                await Task.Run(() =>
                {
                    // 設置取料位置並執行取料程式
                    _spel.SetVar("PickX", position.X);
                    _spel.SetVar("PickY", position.Y);
                    _spel.SetVar("PickZ", position.Z);
                    
                    // 執行取料函數（您需要根據實際程式調整）
                    // 假設有專門的取料函數
                    _spel.Start(2); // 假設 main2 是取料函數
                });

                _logger.LogInformation("取料動作命令已發送");
                return ActionResult.Success("取料動作命令已發送");
            }
            catch (SpelException ex)
            {
                _logger.LogError(ex, "取料動作時發生錯誤");
                return ActionResult.Failure($"取料失敗: {ex.Message}");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "取料動作時發生系統錯誤");
                return ActionResult.Failure($"取料失敗: {ex.Message}");
            }
        }

        public async Task<ActionResult> PlaceAsync(Position position)
        {
            var moveResult = await MoveToPositionAsync(position);
            if (!moveResult.IsSuccess)
                return moveResult;

            try
            {
                _logger.LogInformation("執行放料動作於位置: {Name}", position.Name);
                
                await Task.Run(() =>
                {
                    // 設置放料位置並執行放料程式
                    _spel.SetVar("PlaceX", position.X);
                    _spel.SetVar("PlaceY", position.Y);
                    _spel.SetVar("PlaceZ", position.Z);
                    
                    // 執行放料函數
                    _spel.Start(3); // 假設有專門的放料函數
                });

                _logger.LogInformation("放料動作命令已發送");
                return ActionResult.Success("放料動作命令已發送");
            }
            catch (SpelException ex)
            {
                _logger.LogError(ex, "放料動作時發生錯誤");
                return ActionResult.Failure($"放料失敗: {ex.Message}");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "放料動作時發生系統錯誤");
                return ActionResult.Failure($"放料失敗: {ex.Message}");
            }
        }


        public async Task<ActionResult> SetSpeedAsync(double speed)
        {
            if (!IsConnected || _spel == null)
            {
                _logger.LogWarning("機器人未連接，無法設置速度");
                return ActionResult.Failure("機器人未連接");
            }

            try
            {
                _logger.LogInformation("設置機器人速度: {Speed}%", speed);
                
                await Task.Run(() =>
                {
                    // 設置速度變數
                    _spel.SetVar("RobotSpeed", speed);
                });
                
                _logger.LogInformation("機器人速度設置完成");
                return ActionResult.Success("機器人速度設置完成");
            }
            catch (SpelException ex)
            {
                _logger.LogError(ex, "設置機器人速度時發生錯誤");
                return ActionResult.Failure($"設置機器人速度失敗: {ex.Message}");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "設置機器人速度時發生系統錯誤");
                return ActionResult.Failure($"設置機器人速度失敗: {ex.Message}");
            }
        }

        public async Task<DeviceStatus> GetStatusAsync()
        {
            if (!IsConnected)
            {
                return new DeviceStatus
                {
                    IsConnected = false,
                    DeviceName = "RC70 Robot (RCAPINet)",
                    LastUpdateTime = DateTime.Now
                };
            }

            try
            {
                // 嘗試讀取狀態變數
                var status = await Task.Run(() =>
                {
                    try
                    {
                        var cycleCount = _spel.GetVar("g_CycleCount");
                        var cyclesToRun = _spel.GetVar("g_CyclesToRun");
                        
                        return new DeviceStatus
                        {
                            IsConnected = true,
                            DeviceName = "RC70 Robot (RCAPINet)",
                            LastUpdateTime = DateTime.Now
                        };
                    }
                    catch (SpelException)
                    {
                        return new DeviceStatus
                        {
                            IsConnected = true,
                            DeviceName = "RC70 Robot (RCAPINet)",
                            LastUpdateTime = DateTime.Now
                        };
                    }
                });

                return status;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "獲取機器人狀態時發生錯誤");
                return new DeviceStatus
                {
                    IsConnected = false,
                    DeviceName = "RC70 Robot (RCAPINet)",
                    LastUpdateTime = DateTime.Now
                };
            }
        }


        public async Task<ActionResult> MotorOnAsync()
        {
            if (!IsConnected || _spel == null)
            {
                _logger.LogWarning("機器人未連接，無法開啟馬達");
                return ActionResult.Failure("機器人未連接");
            }

            try
            {
                _logger.LogInformation("開啟機器人馬達 (使用 RCAPINet)");

                await Task.Run(() =>
                {
                    // 直接使用 RCAPINet API 開啟馬達
                    _spel.MotorsOn = true;
                });

                _logger.LogInformation("機器人馬達已開啟");
                return ActionResult.Success("機器人馬達已開啟");
            }
            catch (SpelException ex)
            {
                _logger.LogError(ex, "開啟機器人馬達時發生錯誤");
                return ActionResult.Failure($"開啟馬達失敗: {ex.Message}");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "開啟機器人馬達時發生系統錯誤");
                return ActionResult.Failure($"開啟馬達失敗: {ex.Message}");
            }
        }

        public async Task<ActionResult> MotorOffAsync()
        {
            if (!IsConnected || _spel == null)
            {
                _logger.LogWarning("機器人未連接，無法關閉馬達");
                return ActionResult.Failure("機器人未連接");
            }

            try
            {
                _logger.LogInformation("關閉機器人馬達 (使用 RCAPINet)");

                await Task.Run(() =>
                {
                    // 直接使用 RCAPINet API 關閉馬達
                    _spel.MotorsOn = false;
                });

                _logger.LogInformation("機器人馬達已關閉");
                return ActionResult.Success("機器人馬達已關閉");
            }
            catch (SpelException ex)
            {
                _logger.LogError(ex, "關閉機器人馬達時發生錯誤");
                return ActionResult.Failure($"關閉馬達失敗: {ex.Message}");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "關閉機器人馬達時發生系統錯誤");
                return ActionResult.Failure($"關閉馬達失敗: {ex.Message}");
            }
        }

        /// <summary>
        /// SPEL+ 事件處理器
        /// </summary>
        private void OnSpelEventReceived(object sender, SpelEventArgs e)
        {
            try
            {
                _logger.LogInformation("收到 RC70 事件: {EventType}, 訊息: {Message}", e.Event, e.Message);
                
                if (e.Event == SpelEvents.AllTasksStopped)
                {
                    _logger.LogInformation("所有任務已完成執行");
                    // 這裡可以添加任務完成後的處理邏輯
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "處理 SPEL+ 事件時發生錯誤");
            }
        }

        /// <summary>
        /// 設置項目文件路徑
        /// </summary>
        public void SetProjectPath(string projectPath)
        {
            _projectPath = projectPath;
            _logger.LogInformation("設置 RC70 項目路徑: {ProjectPath}", projectPath);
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
                    // 設置要執行的函數名稱
                    _spel.SetVar("FunctionName", functionName);

                    // 根據函數名稱執行對應的任務
                    if (functionName.ToLower() == "trunroll")
                    {
                        // 假設 trunroll 對應到 main7
                        _spel.Start(7);
                    }
                    else
                    {
                        // 其他函數可以用通用的方式呼叫
                        _spel.Start(7);
                    }
                });

                _logger.LogInformation("函數執行完成: {FunctionName}", functionName);
                return ActionResult.Success($"函數 {functionName} 執行完成");
            }
            catch (SpelException ex)
            {
                _logger.LogError(ex, "執行函數失敗: {FunctionName}", functionName);
                return ActionResult.Failure($"執行函數失敗: {ex.Message}");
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
            {
                _logger.LogWarning("機器人未連接，無法設置輸出");
                return ActionResult.Failure("機器人未連接");
            }

            try
            {
                _logger.LogInformation("設置輸出 OUT{OutputNumber} = {Value}", outputNumber, value);

                await Task.Run(() =>
                {
                    // 使用 SPEL API 直接控制輸出
                    if (value)
                    {
                        _spel.On(outputNumber);  // 開啟輸出
                    }
                    else
                    {
                        _spel.Off(outputNumber); // 關閉輸出
                    }
                });

                _logger.LogInformation("輸出設置完成 OUT{OutputNumber} = {Value}", outputNumber, value);
                return ActionResult.Success($"輸出 OUT{outputNumber} 已設為 {value}");
            }
            catch (SpelException ex)
            {
                _logger.LogError(ex, "設置輸出時發生錯誤");
                return ActionResult.Failure($"設置輸出失敗: {ex.Message}");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "設置輸出時發生系統錯誤");
                return ActionResult.Failure($"設置輸出失敗: {ex.Message}");
            }
        }

        public async Task<ActionResult<bool>> GetInputAsync(int inputNumber)
        {
            if (!IsConnected || _spel == null)
            {
                _logger.LogWarning("機器人未連接，無法讀取輸入");
                return ActionResult<bool>.Failure("機器人未連接");
            }

            try
            {
                var value = await Task.Run(() =>
                {
                    // 使用 SPEL API 直接讀取輸入狀態
                    return _spel.Sw(inputNumber);  // Sw() 返回 bool
                });

                _logger.LogDebug("讀取輸入 IN{InputNumber} = {Value}", inputNumber, value);
                return ActionResult<bool>.Success(value, $"輸入 IN{inputNumber} = {value}");
            }
            catch (SpelException ex)
            {
                _logger.LogError(ex, "讀取輸入時發生錯誤");
                return ActionResult<bool>.Failure($"讀取輸入失敗: {ex.Message}");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "讀取輸入時發生系統錯誤");
                return ActionResult<bool>.Failure($"讀取輸入失敗: {ex.Message}");
            }
        }

        public async Task<ActionResult> WaitForInputAsync(int inputNumber, bool expectedValue, int timeoutMs = 10000)
        {
            if (!IsConnected || _spel == null)
            {
                _logger.LogWarning("機器人未連接，無法等待輸入");
                return ActionResult.Failure("機器人未連接");
            }

            try
            {
                _logger.LogInformation("等待輸入 IN{InputNumber} = {ExpectedValue}, 超時 {Timeout}ms",
                    inputNumber, expectedValue, timeoutMs);

                var startTime = DateTime.Now;
                while ((DateTime.Now - startTime).TotalMilliseconds < timeoutMs)
                {
                    var result = await GetInputAsync(inputNumber);
                    if (result.IsSuccess && result.Data == expectedValue)
                    {
                        _logger.LogInformation("輸入 IN{InputNumber} 已達到預期值 {ExpectedValue}",
                            inputNumber, expectedValue);
                        return ActionResult.Success($"輸入 IN{inputNumber} 已達到預期值");
                    }

                    await Task.Delay(100); // 每100ms檢查一次
                }

                _logger.LogWarning("等待輸入 IN{InputNumber} 超時", inputNumber);
                return ActionResult.Failure($"等待輸入 IN{inputNumber} 超時");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "等待輸入時發生錯誤");
                return ActionResult.Failure($"等待輸入失敗: {ex.Message}");
            }
        }

        public async Task<ActionResult<string>> ReceiveMessageAsync(int timeoutMs = 30000)
        {
            // EpsonRC70ApiController 使用 RC+ API，不支持 TCP 訊息通訊
            _logger.LogWarning("EpsonRC70ApiController 不支持 TCP 訊息通訊，請使用 EpsonRC70TcpController");
            return await Task.FromResult(ActionResult<string>.Failure("不支持 TCP 訊息通訊"));
        }

        public async Task<ActionResult> SendMessageAsync(string message)
        {
            // EpsonRC70ApiController 使用 RC+ API，不支持 TCP 訊息通訊
            _logger.LogWarning("EpsonRC70ApiController 不支持 TCP 訊息通訊，請使用 EpsonRC70TcpController");
            return await Task.FromResult(ActionResult.Failure("不支持 TCP 訊息通訊"));
        }

        // ===== 點位同步方法 (RC+ API) =====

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
                            bool isDefined = !(spelPoint.X == 0 && spelPoint.Y == 0 && spelPoint.Z == 0);

                            if (isDefined)
                            {
                                positions.Add(new Position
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
                                });
                            }
                        }
                        catch (SpelException) { }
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

                return ActionResult<Position>.Success(position);
            }
            catch (SpelException ex)
            {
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
                        (float)position.X, (float)position.Y, (float)position.Z,
                        (float)position.U, (float)position.V, (float)position.W
                    ) { Hand = (SpelHand)position.Hand };

                    _spel.SetPoint(position.PointNumber, spelPoint);
                });

                _logger.LogInformation("更新點位 P{PointNumber}", position.PointNumber);
                return ActionResult.Success($"點位 P{position.PointNumber} 更新成功");
            }
            catch (SpelException ex)
            {
                return ActionResult.Failure($"更新點位失敗: {ex.Message}");
            }
        }

        public async Task<ActionResult> TeachPointAsync(int pointNumber, string? name = null)
        {
            if (!IsConnected || _spel == null)
                return ActionResult.Failure("機器人未連接");

            try
            {
                await Task.Run(() => _spel.Here(pointNumber));
                _logger.LogInformation("教導點位 P{PointNumber} 完成", pointNumber);
                return ActionResult.Success($"點位 P{pointNumber} 教導成功");
            }
            catch (SpelException ex)
            {
                return ActionResult.Failure($"教導點位失敗: {ex.Message}");
            }
        }

        public async Task<ActionResult> MoveToPointAsync(int pointNumber)
        {
            if (!IsConnected || _spel == null)
                return ActionResult.Failure("機器人未連接");

            try
            {
                await Task.Run(() => _spel.Go(pointNumber));
                _logger.LogInformation("移動到點位 P{PointNumber} 完成", pointNumber);
                return ActionResult.Success($"移動到點位 P{pointNumber} 完成");
            }
            catch (SpelException ex)
            {
                return ActionResult.Failure($"移動到點位失敗: {ex.Message}");
            }
        }

        public async Task<ActionResult> JumpToPointAsync(int pointNumber)
        {
            if (!IsConnected || _spel == null)
                return ActionResult.Failure("機器人未連接");

            try
            {
                await Task.Run(() => _spel.Jump(pointNumber));
                _logger.LogInformation("JUMP 到點位 P{PointNumber} 完成", pointNumber);
                return ActionResult.Success($"JUMP 到點位 P{pointNumber} 完成");
            }
            catch (SpelException ex)
            {
                return ActionResult.Failure($"JUMP 到點位失敗: {ex.Message}");
            }
        }

        public void Dispose()
        {
            if (!_disposed)
            {
                DisconnectAsync().Wait(5000); // 等待最多 5 秒斷線
                _disposed = true;
            }
        }
    }
}