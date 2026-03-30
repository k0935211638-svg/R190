namespace IndustrialAutomation.Application.Interfaces;

/// <summary>
/// 手臂動作指令客戶端介面（連接 Foreground.prg TCP Server, Port 57020）
/// 職責：動作指令（Move、自訂流程函式、馬達控制、速度設定）
/// IO 控制不在此介面，由 IEpsonRobotController (Port 2001) 負責
/// </summary>
public interface IRobotActionClient
{
    Task<bool> ConnectAsync();
    Task DisconnectAsync();
    bool IsConnected { get; }

    /// <summary>
    /// 通用指令發送（送出 "command,p1,p2,...\r\n"，等待回應）
    /// </summary>
    Task<(bool Success, string Response)> SendActionAsync(string command, params string[] parameters);

    // 馬達控制
    Task<bool> SetMotorOnAsync();
    Task<bool> SetMotorOffAsync();

    // 速度設定
    Task<bool> SetSpeedFactorAsync(int factor);
    Task<bool> SetPtpSpeedAsync(int speed, int accel, int decel);

    // 動作指令
    Task<bool> MoveJointAsync(double j1, double j2, double j3, double j4, double j5, double j6);

    // 電池組裝動作（手動控制用）
    Task<bool> GetBatteryAsync();
    Task<bool> PutBatteryAsync(string num);

    // 連線測試
    Task<bool> TestConnectionAsync();

    /// <summary>
    /// 取得當前左右手位置
    /// </summary>
    /// <returns>EPSON 定義: 1=Righty(R), 2=Lefty(L), 0=失敗</returns>
    Task<int> GetHandAsync();
}
