# H. 共用基礎設施模組群

> **模組數量**: 3
> **職責**: Domain 模型、Log/設定服務、DI 啟動組裝

---

## MOD-H01: Domain 模型

| 欄位 | 內容 |
|------|------|
| **模組 ID** | MOD-H01 |
| **分類** | H. 共用基礎 |
| **層級** | Domain |
| **來源專案** | A1-110-P (TrunRoll) |
| **通用標記** | `[通用]` — 所有專案的基底模型 |

### 檔案清單

| 檔案 | 層級 | 用途 |
|------|------|------|
| `Position.cs` | Domain/Entities | 機器人點位模型 (XYZUVW + PointType) |
| `IoChannel.cs` | Domain/Entities | IO 通道模型 (DI/DO + PropertyChanged) |
| `Workflow.cs` | Domain/Entities | 工作流程模型 (Steps + Status) |
| `WorkflowStep.cs` | Domain/Entities | 工作流程步驟模型 |
| `WorkflowActionType.cs` | Domain/Enums | 工序動作枚舉 (Move/Wait/IO/Pick/Place...) |
| `DeviceStatus.cs` | Domain/Entities | 設備狀態模型 + DeviceType 枚舉 |
| `ActionResult.cs` | Domain/ValueObjects | 操作結果封裝 (Success/Failure + 泛型版) |
| `BbuStDeclaration.cs` | Domain/ValueObjects | BBU 宣告模型（IO 映射、連線設定） |

### 依賴模組
- 無（最底層，不依賴任何模組）

### 提供能力
- `Position`：Robot 點位 (P0~P99)，含 PointNumber、XYZUVW、Hand、Type
- `IoChannel`：IO 通道 (DI/DO)，含 PropertyChanged 通知
- `Workflow` + `WorkflowStep`：可配置工序流程
- `DeviceStatus`：統一設備狀態查詢格式
- `ActionResult` / `ActionResult<T>`：所有操作的統一回傳格式
- `WorkflowActionType`：13 種標準動作類型

### 替換指引
| 場景 | 說明 |
|------|------|
| 6軸 Robot | Position 已有 RX/RY/RZ，不用改 |
| 新設備類型 | 在 DeviceType 枚舉加入新值 |
| 新動作類型 | 在 WorkflowActionType 枚舉加入新值 |

### 標籤
`#Domain` `#Model` `#Entity` `#ValueObject` `#通用`

---

## MOD-H02: Log 與設定服務

| 欄位 | 內容 |
|------|------|
| **模組 ID** | MOD-H02 |
| **分類** | H. 共用基礎 |
| **層級** | Application (Service) |
| **來源專案** | A1-110-P (TrunRoll) |

### 檔案清單

| 檔案 | 層級 | 用途 |
|------|------|------|
| `AppSettingsService.cs` | Application/Services | 使用者設定持久化 (236 行) |

### 依賴模組
- 無（獨立模組）

### 提供能力
- 設定存到 JSON 檔（AppData 資料夾）
- 支援的設定項：
  - Barcode Scanner COM Port
  - Robot IP / PLC IP
  - 雷射 Tolerance 值
  - EAP Server URL / Token / Station ID
- 設定自動載入/儲存

### 補充說明
- Log 使用 .NET 內建 `ILogger<T>`（透過 DI 注入）
- Console + File Log 在 Startup 層設定

### 標籤
`#設定` `#Config` `#JSON` `#AppData` `#通用`

---

## MOD-H03: DI 與啟動組裝

| 欄位 | 內容 |
|------|------|
| **模組 ID** | MOD-H03 |
| **分類** | H. 共用基礎 |
| **層級** | Startup |
| **來源專案** | A1-110-P (TrunRoll) |

### 檔案清單

| 檔案 | 層級 | 用途 |
|------|------|------|
| `Program.cs` | Startup | 程式進入點 + DI 註冊 |
| `appsettings.json` | Startup | 設備連線預設參數 |

### 依賴模組
- 所有其他模組（Startup 層組裝所有依賴）

### 提供能力
- .NET Generic Host 建立
- DI Container 註冊：
  - Infrastructure 實作 → Application 介面
  - ViewModels 註冊
  - Services 註冊（Singleton / Transient）
- appsettings.json 載入
- Log 配置（Console + Level）
- 主視窗啟動

### DI 註冊範例
```csharp
services.AddSingleton<IEpsonRobotController, EpsonRC70TcpController>();
services.AddSingleton<IPlcController, KeyencePlcController>();
services.AddSingleton<SimplePlcController>();
services.AddSingleton<RobotConnectionService>();
services.AddSingleton<BarcodeScannerService>();
services.AddSingleton<SafetyMonitorService>();
services.AddSingleton<NavigationViewModel>();
// ... 更多 VM 和 Service
```

### appsettings.json 結構
```json
{
  "DeviceSettings": {
    "EpsonRobot": { "IPAddress": "", "Port": 2001 },
    "KeyencePLC": { "IPAddress": "", "Port": 8501 },
    "BarcodeScanner": { "ComPort": "COM1" }
  },
  "WorkflowSettings": {
    "DefaultTimeout": 30000,
    "MaxRetries": 3
  }
}
```

### 替換指引
| 場景 | 說明 |
|------|------|
| 增減模組 | 在 Program.cs 加/減 DI 註冊 |
| 換 Implementation | 改 DI 註冊的右側實作類別 |
| 改設備 IP | 修改 appsettings.json |

### 標籤
`#DI` `#Startup` `#Host` `#Config` `#組裝`

---

*此檔案屬於 module-registry，請搭配 INDEX.md 一起閱讀*
