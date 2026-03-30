# EXAMPLES.md — 常用寫法範例庫

> **性質**: 成長區（只能新增，不能刪改）
> **目的**: 累積專案常用的程式碼寫法，讓 AI 照著寫

---

## 📌 使用規則

1. **只能新增**，不能刪除或修改已有的範例
2. 每個範例要有**標題**和**說明**
3. 範例要**完整可用**，不要只寫片段

---

## 🔗 連線相關

### 標準設備連線寫法
```csharp
// Application 層 - 介面定義
public interface IDeviceClient
{
    Task<bool> ConnectAsync(string ip, int port);
    Task DisconnectAsync();
    bool IsConnected { get; }
    event EventHandler<ConnectionStateChangedEventArgs> OnConnectionStateChanged;
    event EventHandler<DeviceErrorEventArgs> OnError;
}

// Infrastructure 層 - 實作
public class DeviceClient : IDeviceClient
{
    public async Task<bool> ConnectAsync(string ip, int port)
    {
        try
        {
            // 連線邏輯
            OnConnectionStateChanged?.Invoke(this, new ConnectionStateChangedEventArgs(true));
            return true;
        }
        catch (Exception ex)
        {
            OnError?.Invoke(this, new DeviceErrorEventArgs(errorCode, ex.Message));
            return false;
        }
    }
}
```

---

## ❌ 錯誤處理相關

### 標準錯誤處理寫法
```csharp
try
{
    // 操作
    UpdateStatus("[OK] Operation completed successfully");
}
catch (SpecificException ex)
{
    var errorCode = MapToErrorCode(ex);
    UpdateStatus($"E[{errorCode}]({GetErrorDescription(errorCode)})");
    OnError?.Invoke(this, new ErrorEventArgs(errorCode, ex.Message));
}
catch (Exception ex)
{
    UpdateStatus($"[FAIL] Unexpected error: {ex.Message}");
    LogError(ex);
}
```

---

## 📝 Log 相關

### 標準 Log 格式
```csharp
// 成功
UpdateStatus("[OK] PLC connected successfully");

// 失敗
UpdateStatus("[FAIL] Connection timeout - Device (192.168.0.100)");

// 錯誤碼
UpdateStatus($"E[{errorCode}]({errorDescription})");

// 進度
UpdateStatus($">>> [Cycle #{cycleNumber}] Step {step}/{total}: {description}");

// 設備訊息
UpdateStatus($"[{deviceName}] {message}");
```

---

## 🔘 按鈕命令相關

### 標準 Command 寫法
```csharp
// ViewModel
public ICommand SaveCommand { get; }

public MainViewModel()
{
    SaveCommand = new RelayCommand(ExecuteSave, CanExecuteSave);
}

private bool CanExecuteSave()
{
    return IsOperationButtonsEnabled && !IsBusy;
}

private async void ExecuteSave()
{
    try
    {
        IsBusy = true;
        await _service.SaveAsync();
        UpdateStatus("[OK] Data saved successfully");
    }
    catch (Exception ex)
    {
        UpdateStatus($"[FAIL] Save failed: {ex.Message}");
    }
    finally
    {
        IsBusy = false;
    }
}
```

---

## 🔄 UI 更新相關

### 跨執行緒 UI 更新
```csharp
private void UpdateUI(Action action)
{
    if (Application.Current.Dispatcher.CheckAccess())
    {
        action();
    }
    else
    {
        Application.Current.Dispatcher.Invoke(action);
    }
}

// 使用
UpdateUI(() =>
{
    StatusText = "Updated";
    Items.Add(newItem);
});
```

---

## 📁 新增範例區

<!-- 在下方新增更多範例，格式同上 -->

---

*此檔案會隨著專案開發持續成長*
