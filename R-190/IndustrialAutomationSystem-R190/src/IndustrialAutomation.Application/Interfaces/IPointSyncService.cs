using IndustrialAutomation.Domain.Entities;

namespace IndustrialAutomation.Application.Interfaces;

/// <summary>
/// RC70 點位同步服務介面
/// 使用 RC+ API 實現 C# ↔ RC70 雙向點位同步
/// </summary>
public interface IPointSyncService : IDisposable
{
    /// <summary>
    /// 點位變更事件 (當 RC70 點位變更時觸發)
    /// </summary>
    event EventHandler<PointsChangedEventArgs>? PointsChanged;

    /// <summary>
    /// 是否已連接到控制器
    /// </summary>
    bool IsConnected { get; }

    /// <summary>
    /// 取得所有點位 (從 RC70 控制器讀取)
    /// </summary>
    /// <param name="startPoint">起始點位編號</param>
    /// <param name="count">讀取數量</param>
    Task<List<Position>> GetAllPointsAsync(int startPoint = 0, int count = 100);

    /// <summary>
    /// 取得指定點位 (從 RC70 控制器讀取)
    /// </summary>
    Task<Position?> GetPointAsync(int pointNumber);

    /// <summary>
    /// 更新點位 (寫入 RC70 控制器)
    /// </summary>
    Task<bool> UpdatePointAsync(Position position);

    /// <summary>
    /// 批次更新點位
    /// </summary>
    Task<bool> UpdatePointsAsync(IEnumerable<Position> positions);

    /// <summary>
    /// 將當前位置教導到指定點位
    /// </summary>
    Task<bool> TeachPointAsync(int pointNumber, string? name = null);

    /// <summary>
    /// 移動到指定點位
    /// </summary>
    Task<bool> MoveToPointAsync(int pointNumber);

    /// <summary>
    /// 開始定期同步 (從 RC70 讀取點位)
    /// </summary>
    void StartAutoSync(int intervalMs = 5000);

    /// <summary>
    /// 停止定期同步
    /// </summary>
    void StopAutoSync();

    /// <summary>
    /// 手動觸發同步
    /// </summary>
    Task RefreshAsync();
}

/// <summary>
/// 點位變更事件參數
/// </summary>
public class PointsChangedEventArgs : EventArgs
{
    public List<Position> Points { get; }
    public PointChangeType ChangeType { get; }
    public int? ChangedPointNumber { get; }

    public PointsChangedEventArgs(List<Position> points, PointChangeType changeType, int? changedPointNumber = null)
    {
        Points = points;
        ChangeType = changeType;
        ChangedPointNumber = changedPointNumber;
    }
}

public enum PointChangeType
{
    /// <summary>
    /// 全部重新載入
    /// </summary>
    FullRefresh,

    /// <summary>
    /// 單一點位更新
    /// </summary>
    PointUpdated,

    /// <summary>
    /// 從 RC70 同步
    /// </summary>
    SyncFromController,

    /// <summary>
    /// 寫入 RC70
    /// </summary>
    SyncToController
}
