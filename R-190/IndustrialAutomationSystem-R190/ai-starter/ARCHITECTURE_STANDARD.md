# ARCHITECTURE_STANDARD.md — 架構設計標準

> **版本**: v1.0
> **適用範圍**: 通用（所有專案）
> **目的**: 定義架構模式、設計規範與禁止範例
> **備註**: 範例以工廠自動化專案為例，請根據專案類型調整

---

## 1. 分層架構總覽

```
┌─────────────────────────────────────────────────────────┐
│                    Presentation                          │
│              (Views, ViewModels, Binding)                │
├─────────────────────────────────────────────────────────┤
│                     Application                          │
│         (UseCases, Interfaces, DTOs, Events)            │
├─────────────────────────────────────────────────────────┤
│                       Domain                             │
│           (Entities, ValueObjects, Rules)                │
├─────────────────────────────────────────────────────────┤
│                   Infrastructure                         │
│          (PLC, Robot, IO, Database, Files)              │
└─────────────────────────────────────────────────────────┘
```

**依賴方向**：外層依賴內層，內層不知道外層存在
- Presentation → Application → Domain
- Infrastructure → Application（實作介面）

---

## 2. 核心設計模式

### 2.1 錯誤處理模式

| 項目 | 規範 | 現有實作 | Anti-pattern |
|------|------|----------|--------------|
| 錯誤定義 | 集中定義錯誤碼常數 | `PlcErrorDefinitions.cs` | ❌ 散落在各處的 magic number |
| 錯誤傳遞 | 使用 EventArgs 傳遞 | `PlcErrorEventArgs` | ❌ 直接 throw Exception 到 UI |
| 錯誤分級 | 使用 Severity 枚舉 | `PlcErrorSeverity` | ❌ 所有錯誤都用 MessageBox |
| 錯誤格式 | `E[code](desc)` | `FormatErrorLog()` | ❌ 自由格式的錯誤訊息 |

**正確範例**：
```csharp
// ✅ 正確：使用錯誤碼 + 事件傳遞
var errorArgs = new PlcErrorEventArgs
{
    ErrorCode = PlcErrorDefinitions.CONNECTION_LOST,
    ErrorDescription = PlcErrorDefinitions.GetErrorDescription(1003),
    Severity = PlcErrorDefinitions.GetErrorSeverity(1003),
    AdditionalInfo = $"PLC ({ipAddress})",
    Timestamp = DateTime.Now
};
OnPlcError?.Invoke(this, errorArgs);
```

**禁止範例**：
```csharp
// ❌ 禁止：直接 throw + 自由格式訊息
throw new Exception("PLC 連線失敗！");

// ❌ 禁止：在 Infrastructure 層直接顯示 MessageBox
MessageBox.Show("連線錯誤");
```

---

### 2.2 事件通知模式

| 項目 | 規範 | 現有實作 | Anti-pattern |
|------|------|----------|--------------|
| 事件定義 | Application 層定義 | `PlcErrorEventArgs` | ❌ 在 Infrastructure 定義 UI 事件 |
| 事件 Payload | 使用 DTO/EventArgs | 明確的資料結構 | ❌ 使用 object 或 dynamic |
| 事件命名 | `SomethingChanged/Updated` | `OnPlcError` | ❌ 模糊的事件名稱 |
| UI 更新 | 必須回到 UI Thread | `Dispatcher.Invoke` | ❌ 背景執行緒直接更新 UI |

**正確範例**：
```csharp
// ✅ Application 層定義事件介面
public interface IPlcController
{
    event EventHandler<PlcErrorEventArgs> OnPlcError;
    event EventHandler<ConnectionStateChangedEventArgs> OnConnectionStateChanged;
}

// ✅ ViewModel 訂閱並切回 UI Thread
private void HandlePlcError(object sender, PlcErrorEventArgs e)
{
    Application.Current.Dispatcher.Invoke(() =>
    {
        UpdateStatus(e.FormattedLog);
        if (e.RequiresCyclePause)
        {
            ShowErrorDialog(e);
        }
    });
}
```

**禁止範例**：
```csharp
// ❌ 禁止：事件 payload 使用 object
public event EventHandler<object> OnSomethingHappened;

// ❌ 禁止：背景執行緒直接操作 UI
Task.Run(() => {
    txtStatus.Text = "更新中...";  // 會 crash
});
```

---

### 2.3 介面抽象模式

| 項目 | 規範 | 現有實作 | Anti-pattern |
|------|------|----------|--------------|
| 介面定義位置 | Application 層 | `IPlcController`, `IFanucClient` | ❌ 在 Infrastructure 定義 |
| 介面實作位置 | Infrastructure 層 | `PlcController`, `FanucClient` | ❌ 在 Application 直接實作 |
| 依賴注入 | 透過建構子注入 | Startup 組裝 | ❌ new 具體類別 |

**正確範例**：
```csharp
// ✅ Application 層定義介面
namespace FanucAutomation.Application.Interfaces
{
    public interface IPlcController
    {
        Task<bool> ConnectAsync(string ip, int port);
        Task DisconnectAsync();
        event EventHandler<PlcErrorEventArgs> OnPlcError;
    }
}

// ✅ Infrastructure 層實作
namespace FanucAutomation.Infrastructure.Devices
{
    public class PlcController : IPlcController
    {
        // 實作細節
    }
}
```

**禁止範例**：
```csharp
// ❌ 禁止：在 ViewModel 直接 new 具體類別
public class MainViewModel
{
    private PlcController _plc = new PlcController();  // 緊耦合
}

// ❌ 禁止：在 Application 層寫通訊實作
public class PlcUseCase
{
    public void Connect()
    {
        var socket = new Socket(...);  // 應該在 Infrastructure
    }
}
```

---

### 2.4 狀態控制模式

| 項目 | 規範 | 現有實作 | Anti-pattern |
|------|------|----------|--------------|
| 按鈕互鎖 | 統一控制屬性 | `IsOperationButtonsEnabled` | ❌ 各按鈕各自控制 |
| 機器人狀態 | 讀取暫存器判斷 | `R[3]=0` 表示閒置 | ❌ 假設機器人狀態 |
| 連線狀態 | 明確的狀態機 | `IsConnected` 屬性 | ❌ 用 try-catch 判斷連線 |

**正確範例**：
```csharp
// ✅ 統一的按鈕互鎖控制
public bool IsOperationButtonsEnabled
{
    get => _isOperationButtonsEnabled;
    set
    {
        _isOperationButtonsEnabled = value;
        OnPropertyChanged();
        // 所有操作按鈕自動連動
    }
}

// ✅ Auto Cycle 暫停時，等待機器人完成
private async Task PauseCycleAsync()
{
    _isPaused = true;

    // 等待機器人動作完成 (R[3]=0)
    while (await _fanucClient.ReadRegisterAsync("R[3]") != 0)
    {
        await Task.Delay(100);
    }

    IsOperationButtonsEnabled = true;  // 機器人閒置後才啟用按鈕
}
```

**禁止範例**：
```csharp
// ❌ 禁止：各按鈕各自控制
btnRollerFeed.IsEnabled = someCondition1;
btnRollerUnload.IsEnabled = someCondition2;  // 容易不同步

// ❌ 禁止：不等待機器人完成就啟用按鈕
private void PauseCycle()
{
    _isPaused = true;
    IsOperationButtonsEnabled = true;  // 危險！機器人可能還在動
}
```

---

### 2.5 連線驗證模式

| 項目 | 規範 | 現有實作 | Anti-pattern |
|------|------|----------|--------------|
| 連線順序 | 扭力起子 → 雷射 → 機械手臂 | 前置條件驗證 | ❌ 任意順序連線 |
| 前置驗證 | 連線前檢查依賴設備 | `ValidatePrerequisites()` | ❌ 連線後才發現問題 |
| 錯誤提示 | 明確說明缺少什麼 | 具體的警告訊息 | ❌ 模糊的錯誤訊息 |

**正確範例**：
```csharp
// ✅ 機械手臂連線前驗證
public async Task<bool> ConnectRobotAsync()
{
    // 前置條件：扭力起子必須已連線
    if (!_torqueDriver.IsConnected)
    {
        ShowWarning("Please connect Torque Driver first");
        return false;
    }

    // 前置條件：雷射必須已連線
    if (!_laser.IsConnected)
    {
        ShowWarning("Please connect Laser first");
        return false;
    }

    // 前置條件都滿足，開始連線
    return await _fanucClient.ConnectAsync();
}
```

**禁止範例**：
```csharp
// ❌ 禁止：不檢查就連線
public async Task ConnectRobotAsync()
{
    await _fanucClient.ConnectAsync();  // 可能導致後續操作失敗
}
```

---

## 3. Log 設計規範

### 3.1 Log 格式標準

| 類型 | 格式 | 顏色 | 使用時機 |
|------|------|------|----------|
| 成功 | `[OK]message` | 綠色 | 操作成功完成 |
| 失敗 | `[FAIL]message` | 紅色 | 操作失敗 |
| 錯誤碼 | `E[code](desc)` | 紅色 | 系統錯誤 |
| 進度 | `>>> message` | 黃色 | 狀態更新/等待中 |
| 設備 | `[Device] message` | 預設 | 設備專屬訊息 |
| 阻擋 | `X message` | 紅色 | 操作被阻擋 |

### 3.2 Log 內容規範

**必須包含的資訊**：
- 時間戳記
- 操作結果（成功/失敗）
- 關鍵參數（目標值、實際值、設備 ID）
- 錯誤原因（如果失敗）

**正確範例**：
```
[10:30:15] [OK] Screw 1: 0.85 Nm (Target: 0.80 Nm) - OK
[10:30:45] E[1603](Positive pressure low)
[10:30:45] >>> Auto cycle paused due to error 1603. Press [Resume] to continue...
[10:31:20] [FAIL]Connection timeout - PLC (192.168.0.100:9600)
```

**禁止範例**：
```
// ❌ 禁止：資訊不足
[10:30:15] 成功
[10:30:45] 錯誤
[10:31:20] 連線失敗
```

---

## 4. 資料流向規範

```
使用者操作
    ↓
ViewModel (指令轉發)
    ↓
Application UseCase (流程編排)
    ↓
Domain (業務規則驗證)
    ↓
Application Interfaces (抽象介面)
    ↓
Infrastructure (實際通訊)
    ↓
設備回應
    ↓
Infrastructure (解析回應)
    ↓
Application (錯誤轉換/事件觸發)
    ↓
ViewModel (UI 更新)
    ↓
View (顯示結果)
```

---

## 5. 檔案組織規範

### Domain 層
```
FanucAutomation.Domain/
├── Entities/
│   ├── PlcErrorDefinitions.cs    # 錯誤碼定義
│   ├── PlcErrorSeverity.cs       # 嚴重等級枚舉
│   └── ...
├── ValueObjects/
└── Rules/
```

### Application 層
```
FanucAutomation.Application/
├── Interfaces/
│   ├── IPlcController.cs         # PLC 介面
│   ├── IFanucClient.cs           # 機械手臂介面
│   ├── PlcErrorEventArgs.cs      # 錯誤事件參數
│   └── ...
├── UseCases/
├── DTOs/
└── Services/
```

### Infrastructure 層
```
FanucAutomation.Infrastructure/
├── Devices/
│   ├── PlcController.cs          # PLC 實作
│   ├── FanucClient.cs            # 機械手臂實作
│   └── ...
├── Communication/
└── Persistence/
```

### Presentation 層
```
FanucAutomation.Presentation/
├── Views/
│   └── MainWindow.xaml
├── ViewModels/
│   └── MainViewModel.cs
└── Converters/
```

---

## 6. Anti-pattern 總覽（禁止清單）

| 類別 | Anti-pattern | 正確做法 |
|------|--------------|----------|
| 錯誤處理 | 直接 throw Exception 到 UI | 轉換為錯誤碼 + 事件 |
| 錯誤處理 | 在 Infrastructure 顯示 MessageBox | 透過事件讓 UI 決定 |
| 分層 | ViewModel 寫業務邏輯 | 業務邏輯放 Application |
| 分層 | Application 直接操作 Socket | Socket 操作放 Infrastructure |
| 依賴 | new 具體類別 | 依賴注入 |
| 執行緒 | 背景執行緒直接更新 UI | Dispatcher.Invoke |
| 狀態 | 各按鈕各自控制啟用狀態 | 統一控制屬性 |
| 連線 | 不檢查前置條件就連線 | 先驗證依賴設備 |
| Log | 模糊不清的錯誤訊息 | 包含完整上下文 |
| 安全 | 不等待機器人完成就操作 | 確認 R[3]=0 |

---

*最後更新：2026-01-28*
