using IndustrialAutomation.Application.Interfaces;
using IndustrialAutomation.Domain.Entities;
using Microsoft.Extensions.Logging;
using RCAPINet;

namespace IndustrialAutomation.Infrastructure.Services;

/// <summary>
/// RC70 點位同步服務 (使用 RC+ API)
/// 提供雙向同步: C# ↔ RC70 控制器
/// </summary>
public class PointSyncService : IPointSyncService
{
    private readonly ILogger<PointSyncService> _logger;
    private readonly Spel _spel;
    private readonly object _lockObject = new();
    private List<Position> _cachedPoints = new();
    private Timer? _syncTimer;
    private bool _isDisposed;

    public event EventHandler<PointsChangedEventArgs>? PointsChanged;

    public bool IsConnected => _spel != null;

    public PointSyncService(Spel spel, ILogger<PointSyncService> logger)
    {
        _spel = spel ?? throw new ArgumentNullException(nameof(spel));
        _logger = logger;
        _logger.LogInformation("PointSyncService 初始化完成 (使用 RC+ API)");
    }

    public async Task<List<Position>> GetAllPointsAsync(int startPoint = 0, int count = 100)
    {
        var positions = new List<Position>();

        await Task.Run(() =>
        {
            lock (_lockObject)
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
                            var position = ConvertToPosition(spelPoint, i);
                            positions.Add(position);
                            _logger.LogDebug("讀取點位 P{PointNumber}: X={X:F3}, Y={Y:F3}, Z={Z:F3}, U={U:F3}",
                                i, position.X, position.Y, position.Z, position.U);
                        }
                    }
                    catch (SpelException ex)
                    {
                        // 點位不存在或讀取失敗，跳過
                        _logger.LogDebug("點位 P{PointNumber} 讀取失敗: {Message}", i, ex.Message);
                    }
                }
            }
        });

        lock (_lockObject)
        {
            _cachedPoints = positions.ToList();
        }

        _logger.LogInformation("從 RC70 讀取 {Count} 個點位", positions.Count);
        OnPointsChanged(new PointsChangedEventArgs(positions, PointChangeType.FullRefresh));

        return positions;
    }

    public async Task<Position?> GetPointAsync(int pointNumber)
    {
        return await Task.Run(() =>
        {
            try
            {
                lock (_lockObject)
                {
                    var spelPoint = _spel.GetPoint(pointNumber);
                    var position = ConvertToPosition(spelPoint, pointNumber);

                    _logger.LogInformation("讀取點位 P{PointNumber}: X={X:F3}, Y={Y:F3}, Z={Z:F3}, U={U:F3}",
                        pointNumber, position.X, position.Y, position.Z, position.U);

                    return position;
                }
            }
            catch (SpelException ex)
            {
                _logger.LogWarning("讀取點位 P{PointNumber} 失敗: {Message}", pointNumber, ex.Message);
                return null;
            }
        });
    }

    public async Task<bool> UpdatePointAsync(Position position)
    {
        return await Task.Run(() =>
        {
            try
            {
                lock (_lockObject)
                {
                    var spelPoint = ConvertToSpelPoint(position);
                    _spel.SetPoint(position.PointNumber, spelPoint);

                    // 更新快取
                    var existing = _cachedPoints.FirstOrDefault(p => p.PointNumber == position.PointNumber);
                    if (existing != null)
                    {
                        var index = _cachedPoints.IndexOf(existing);
                        _cachedPoints[index] = position;
                    }
                    else
                    {
                        _cachedPoints.Add(position);
                        _cachedPoints = _cachedPoints.OrderBy(p => p.PointNumber).ToList();
                    }

                    _logger.LogInformation("更新點位 P{PointNumber}: X={X:F3}, Y={Y:F3}, Z={Z:F3}, U={U:F3}",
                        position.PointNumber, position.X, position.Y, position.Z, position.U);

                    OnPointsChanged(new PointsChangedEventArgs(
                        _cachedPoints.ToList(),
                        PointChangeType.SyncToController,
                        position.PointNumber));

                    return true;
                }
            }
            catch (SpelException ex)
            {
                _logger.LogError(ex, "更新點位 P{PointNumber} 失敗", position.PointNumber);
                return false;
            }
        });
    }

    public async Task<bool> UpdatePointsAsync(IEnumerable<Position> positions)
    {
        var success = true;
        foreach (var position in positions)
        {
            var result = await UpdatePointAsync(position);
            if (!result) success = false;
        }
        return success;
    }

    public async Task<bool> TeachPointAsync(int pointNumber, string? name = null)
    {
        return await Task.Run(() =>
        {
            try
            {
                lock (_lockObject)
                {
                    // 使用 Here 命令將當前位置存入指定點位
                    _spel.Here(pointNumber);

                    _logger.LogInformation("教導點位 P{PointNumber} 完成 (當前位置)", pointNumber);

                    // 讀取剛存入的點位
                    var spelPoint = _spel.GetPoint(pointNumber);
                    var position = ConvertToPosition(spelPoint, pointNumber);
                    position.Name = name ?? $"P{pointNumber}";

                    // 更新快取
                    var existing = _cachedPoints.FirstOrDefault(p => p.PointNumber == pointNumber);
                    if (existing != null)
                    {
                        var index = _cachedPoints.IndexOf(existing);
                        _cachedPoints[index] = position;
                    }
                    else
                    {
                        _cachedPoints.Add(position);
                        _cachedPoints = _cachedPoints.OrderBy(p => p.PointNumber).ToList();
                    }

                    OnPointsChanged(new PointsChangedEventArgs(
                        _cachedPoints.ToList(),
                        PointChangeType.PointUpdated,
                        pointNumber));

                    return true;
                }
            }
            catch (SpelException ex)
            {
                _logger.LogError(ex, "教導點位 P{PointNumber} 失敗", pointNumber);
                return false;
            }
        });
    }

    public async Task<bool> MoveToPointAsync(int pointNumber)
    {
        return await Task.Run(() =>
        {
            try
            {
                lock (_lockObject)
                {
                    _spel.Go(pointNumber);
                    _logger.LogInformation("移動到點位 P{PointNumber} 完成", pointNumber);
                    return true;
                }
            }
            catch (SpelException ex)
            {
                _logger.LogError(ex, "移動到點位 P{PointNumber} 失敗", pointNumber);
                return false;
            }
        });
    }

    public void StartAutoSync(int intervalMs = 5000)
    {
        StopAutoSync();

        _syncTimer = new Timer(async _ =>
        {
            try
            {
                await RefreshAsync();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "自動同步點位失敗");
            }
        }, null, 0, intervalMs);

        _logger.LogInformation("開始自動同步點位 (間隔: {Interval}ms)", intervalMs);
    }

    public void StopAutoSync()
    {
        _syncTimer?.Dispose();
        _syncTimer = null;
        _logger.LogInformation("停止自動同步點位");
    }

    public async Task RefreshAsync()
    {
        var oldPoints = _cachedPoints.ToList();
        var newPoints = await GetAllPointsAsync();

        // 比較是否有變更
        var hasChanges = false;
        foreach (var newPoint in newPoints)
        {
            var oldPoint = oldPoints.FirstOrDefault(p => p.PointNumber == newPoint.PointNumber);
            if (oldPoint == null ||
                Math.Abs(oldPoint.X - newPoint.X) > 0.001 ||
                Math.Abs(oldPoint.Y - newPoint.Y) > 0.001 ||
                Math.Abs(oldPoint.Z - newPoint.Z) > 0.001 ||
                Math.Abs(oldPoint.U - newPoint.U) > 0.001)
            {
                hasChanges = true;
                _logger.LogInformation("偵測到點位 P{PointNumber} 變更", newPoint.PointNumber);
            }
        }

        if (hasChanges)
        {
            OnPointsChanged(new PointsChangedEventArgs(newPoints, PointChangeType.SyncFromController));
        }
    }

    private Position ConvertToPosition(SpelPoint spelPoint, int pointNumber)
    {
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
    }

    private SpelPoint ConvertToSpelPoint(Position position)
    {
        return new SpelPoint(
            (float)position.X,
            (float)position.Y,
            (float)position.Z,
            (float)position.U,
            (float)position.V,
            (float)position.W
        )
        {
            Hand = (RCAPINet.SpelHand)position.Hand
        };
    }

    protected virtual void OnPointsChanged(PointsChangedEventArgs e)
    {
        PointsChanged?.Invoke(this, e);
    }

    public void Dispose()
    {
        if (_isDisposed) return;
        _isDisposed = true;

        StopAutoSync();
        GC.SuppressFinalize(this);
    }
}
