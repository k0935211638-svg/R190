using System.Threading;
using System.Threading.Tasks;

namespace IndustrialAutomation.Application.Interfaces;

/// <summary>
/// LabVIEW 視覺 TCP 客戶端介面
/// 連線同一台電腦的 LabVIEW TCP Server (127.0.0.1:9999)
/// </summary>
public interface IVisionTcpClient
{
    bool IsConnected { get; }

    Task<bool> ConnectAsync(string ip = "127.0.0.1", int port = 9999);
    Task DisconnectAsync();

    /// <summary>
    /// 發送指令並等待回應
    /// </summary>
    /// <param name="command">指令字串（如 "RobotVision,$"）</param>
    /// <param name="timeoutMs">逾時毫秒</param>
    /// <returns>回應字串，失敗回傳 null</returns>
    Task<string?> SendCommandAsync(string command, int timeoutMs = 10000);
}
