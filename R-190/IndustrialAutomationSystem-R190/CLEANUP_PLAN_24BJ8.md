# 24BJ8 M1258 PCBA 組裝機 — 程式碼清理與架構修正計畫

> **基於**: R-100 (IndustrialAutomationSystem) 現有程式碼
> **目標**: 清除 R-100 專屬邏輯，保留通用架構 + BBU API，修正架構違規
> **日期**: 2026-02-02

---

## 0. 執行原則

- **穩定優先**：保守改動，優先相容與穩定
- **最小改動**：一次只做一件事，不做「順便」擴充
- **可回滾**：每個 Phase 完成後做一次 git commit
- **每步可編譯**：每個階段完成後確保專案可正常 build
- **先規劃後動手**：本文件即為規劃，確認後才開始執行

---

## 1. 清理完成後你會得到什麼

### 1.1 一個乾淨的「工業自動化通用底座」

清理後的程式碼是一個 **可直接啟動、可編譯、架構正確** 的 WPF 應用程式，包含：

```
┌──────────────────────────────────────────────────────┐
│                    你會得到的功能                       │
├──────────────────────────────────────────────────────┤
│                                                      │
│  ■ 設備連線管理（已驗證可用）                            │
│    ├── Epson Robot RC70 連線/斷線/狀態監控               │
│    ├── Keyence PLC TCP 連線/斷線/讀寫                   │
│    └── BBU API 連線/讀取/管理（保留）                    │
│                                                      │
│  ■ UI 框架（已驗證可用）                                │
│    ├── 主視窗 + 頁面導航框架                             │
│    ├── Dashboard 儀表板頁面                             │
│    ├── IO 監控/控制頁面（框架，IO 映射待填入）             │
│    ├── Robot 手動控制頁面                               │
│    ├── 設備設定頁面                                    │
│    └── 三色燈/連線狀態 UI Converter 元件                 │
│                                                      │
│  ■ 基礎服務（已驗證可用）                               │
│    ├── 錯誤碼服務框架（錯誤碼待填入）                     │
│    ├── 安全監控服務框架（IO 地址待更新）                   │
│    ├── 設備設定持久化（JSON 讀寫）                       │
│    ├── 點位同步服務（Epson RC70）                       │
│    ├── 動作執行引擎（Workflow Engine）                   │
│    └── RC70 視窗管理（IO Monitor, Simulator 等）         │
│                                                      │
│  ■ 架構骨架（Clean Architecture）                      │
│    ├── Domain：DeviceStatus, IoChannel, Position,      │
│    │          Workflow, ActionResult                   │
│    ├── Application：7 個通用介面 + UseCase 框架          │
│    ├── Infrastructure：設備控制器實作                    │
│    ├── InterfaceAdapters：10 個 ViewModel               │
│    ├── Presentation：5 個頁面 + 7 個 Converter           │
│    └── Startup：DI 容器 + 啟動設定                      │
│                                                      │
│  ■ 開發工具                                           │
│    └── RobotSimulator 模擬器（獨立專案）                 │
│                                                      │
└──────────────────────────────────────────────────────┘
```

### 1.2 清理後「不包含」的東西（需後續開發）

| 項目 | 說明 |
|------|------|
| 24BJ8 IO 映射 | 需根據 IO 表填入各站 Input/Output 定義 |
| 24BJ8 錯誤碼 | 需定義新專案的錯誤碼體系 |
| 各工站自動流程 | 鎖螺絲站/熱卯站/視覺站的流程邏輯需新寫 |
| ZY 軸伺服控制 | Panasonic 伺服 + KV-XH16EC 軸控需新增 |
| NG 滑台控制 | X/Y/Z 氣缸 + 夾抓邏輯需新寫 |
| 螺絲機通訊 | 與外部螺絲機 A/B 區的通訊協議需新增 |
| 自動流程頁面 | AutoProcessPage 需根據新流程重新設計 |

### 1.3 清理前後對比

| 指標 | 清理前 | 清理後 |
|------|--------|--------|
| .cs 檔案數 | 87 個 | **~57 個** |
| 架構違規數 | 9 個 | **0 個** |
| R-100 專屬程式碼 | ~5,000 行 | **0 行** |
| 可編譯 | 是 | **是** |
| 可啟動 | 是（R-100 功能） | **是（通用底座）** |

---

## 2. 現有架構總覽

```
Startup (入口+DI)
    ↓ 依賴全部層
Presentation (WPF UI — Pages, Dialogs, Converters)
    ↓
InterfaceAdapters (ViewModels, Commands)    ← ⚠️ 問題最多的層
    ↓
Application (Interfaces, Services, UseCases)
    ↓
Domain (Entities, Enums, ValueObjects)

Infrastructure (Controllers, Services — 設備實作)
    ↓
Application + Domain
```

---

## 3. 檔案分類總表

### 圖例
| 標記 | 意義 |
|------|------|
| ✅ 保留 | 通用架構，新專案可直接使用 |
| 🔧 保留+修改 | 結構可用，需清除 R-100 專屬內容 |
| ❌ 刪除 | R-100 專屬，新專案不需要 |
| ⚠️ 搬移 | 放錯層，需移到正確位置 |

---

### 3.1 Domain 層（9 檔）

| 檔案 | 處置 | 原因 |
|------|------|------|
| `Entities/DeviceStatus.cs` | ✅ 保留 | 通用設備狀態模型 |
| `Entities/IoChannel.cs` | ✅ 保留 | 通用 IO 通道抽象 |
| `Entities/Position.cs` | ✅ 保留 | 通用座標模型 |
| `Entities/Workflow.cs` | ✅ 保留 | 通用工作流引擎 |
| `Entities/WorkflowStep.cs` | ✅ 保留 | 通用工作流步驟 |
| `Entities/BbuStDeclaration.cs` | ✅ 保留 | **BBU API 保留** |
| `Entities/EapApiModels.cs` | ❌ 刪除 | R-100 MES/EAP 專屬（非 BBU） |
| `Enums/WorkflowActionType.cs` | 🔧 保留+修改 | 需移除 R-100 專屬 action（如 TrunRoll 相關） |
| `ValueObjects/ActionResult.cs` | ✅ 保留 | 通用結果模式 |

---

### 3.2 Application 層（18 檔）

#### Interfaces（8 檔）

| 檔案 | 處置 | 原因 |
|------|------|------|
| `Interfaces/IEpsonRobotController.cs` | ✅ 保留 | Epson Robot 介面 |
| `Interfaces/IPlcController.cs` | 🔧 保留+修改 | 移除 Keyence 專屬方法名→通用命名 |
| `Interfaces/IIoHelper.cs` | ✅ 保留 | 通用 IO 輔助介面 |
| `Interfaces/IMotionHelper.cs` | ✅ 保留 | 通用動作輔助介面 |
| `Interfaces/IDeviceSettingsService.cs` | ✅ 保留 | 通用設備設定介面 |
| `Interfaces/IPointSyncService.cs` | ✅ 保留 | 通用點位同步介面 |
| `Interfaces/IWindowService.cs` | ✅ 保留 | 通用視窗服務介面 |
| `Interfaces/IBbuService.cs` | ✅ 保留 | **BBU API 保留** |

#### Services（7 檔）

| 檔案 | 處置 | 原因 |
|------|------|------|
| `Services/ErrorCodeService.cs` | 🔧 保留+修改 | 保留框架，清空 R-100 錯誤碼 |
| `Services/RobotConnectionService.cs` | 🔧 保留+修改 | **1,528 行需大幅清理**：保留連線框架，刪除 TrunRoll/Laser 邏輯 |
| `Services/SafetyMonitorService.cs` | 🔧 保留+修改 | 安全監控框架可用，需更新 IO 地址 |
| `Services/AppSettingsService.cs` | 🔧 保留+修改 | 保留框架，清除 Laser 專屬設定 |
| `Services/ServiceLocator.cs` | ✅ 保留 | 通用 |
| `Services/BarcodeScannerService.cs` | ❌ 刪除 | IO 表無條碼掃描器 |
| `Services/EapApiService.cs` | ❌ 刪除 | R-100 MES/EAP 專屬（非 BBU） |

#### UseCases（3 檔）

| 檔案 | 處置 | 原因 |
|------|------|------|
| `UseCases/DeviceManagementUseCase.cs` | ✅ 保留 | 通用設備管理 |
| `UseCases/WorkflowExecutionUseCase.cs` | ✅ 保留 | 通用工作流執行 |
| `UseCases/BbuManagementUseCase.cs` | ✅ 保留 | **BBU API 保留** |

---

### 3.3 Infrastructure 層（16 檔）

#### Controllers（9 檔）

| 檔案 | 處置 | 原因 |
|------|------|------|
| `Controllers/EpsonRobotController.cs` | ✅ 保留 | Epson RCAPINet 控制器 |
| `Controllers/EpsonRC70ApiController.cs` | ✅ 保留 | RC70 API 控制器 |
| `Controllers/EpsonRC70ProjectConnector.cs` | ✅ 保留 | RC70 專案連接器 |
| `Controllers/EpsonRC70TcpController.cs` | ✅ 保留 | RC70 TCP 通訊 |
| `Controllers/KeyencePlcController.cs` | ✅ 保留 | Keyence PLC 通訊 |
| `Controllers/IoHelper.cs` | ✅ 保留 | 通用 IO 模擬/輔助 |
| `Controllers/BbuController.cs` | ✅ 保留 | **BBU API 保留** |
| `Controllers/EpsonRC70ScrewController.cs` | ❌ 刪除 | R-100 螺絲機控制專屬 |
| `Controllers/EpsonRC70SimulationTester.cs` | ❌ 刪除 | R-100 測試專屬 |

#### Services（6 檔）

| 檔案 | 處置 | 原因 |
|------|------|------|
| `Services/DeviceSettingsService.cs` | 🔧 保留+修改 | 保留框架，更新預設 IP/Port |
| `Services/MotionHelper.cs` | 🔧 保留+修改 | 保留動作框架，清除 R-100 專屬 action |
| `Services/PointSyncService.cs` | ✅ 保留 | 點位同步（Epson 通用） |
| `Services/WindowService.cs` | ✅ 保留 | 視窗服務（Epson 通用） |
| `Services/BbuService.cs` | ✅ 保留 | **BBU API 保留** |
| `Services/BbuXlsxReader.cs` | ✅ 保留 | **BBU API 保留** |

---

### 3.4 InterfaceAdapters 層（21 檔）— ⚠️ 問題最多

#### Commands（1 檔）

| 檔案 | 處置 | 原因 |
|------|------|------|
| `Commands/RelayCommand.cs` | ✅ 保留 | 通用 WPF Command |

#### Controllers（1 檔）

| 檔案 | 處置 | 原因 |
|------|------|------|
| `Controllers/SimplePlcController.cs` | ⚠️ **搬移到 Infrastructure** | PLC TCP 通訊不應在 InterfaceAdapters |

#### Services（2 檔）

| 檔案 | 處置 | 原因 |
|------|------|------|
| `Services/InfeedOutfeedService.cs` | ❌ 刪除 | R-100 進出料流程專屬（737 行業務邏輯） |
| `Services/LaserCheckService.cs` | ❌ 刪除 | R-100 雷射檢測專屬 |

#### ViewModels（17 檔）

| 檔案 | 處置 | 原因 |
|------|------|------|
| `ViewModels/MainViewModel.cs` | ✅ 保留 | 通用主視窗 ViewModel |
| `ViewModels/NavigationViewModel.cs` | ✅ 保留 | 通用導航 ViewModel |
| `ViewModels/DeviceStatusViewModel.cs` | ✅ 保留 | 通用設備狀態顯示 |
| `ViewModels/DeviceSettingsViewModel.cs` | 🔧 保留+修改 | 清除 R-100 專屬設定欄位 |
| `ViewModels/IoControlViewModel.cs` | ✅ 保留 | 通用 IO 控制 ViewModel |
| `ViewModels/RobotControlPageViewModel.cs` | 🔧 保留+修改 | 保留框架，清除 R-100 預設點位 |
| `ViewModels/ManualControlViewModel.cs` | 🔧 保留+修改 | 保留框架，清除 R-100 預設動作 |
| `ViewModels/SettingsPageViewModel.cs` | 🔧 保留+修改 | 清除 R-100 專屬設定 |
| `ViewModels/DashboardPageViewModel.cs` | 🔧 保留+修改 | 清除 R-100 專屬監控項目 |
| `ViewModels/IoControlPageViewModel.cs` | 🔧 保留+修改 | **1,138 行需大幅清理**：保留 IO 框架，清除 R-100 IO 映射 |
| `ViewModels/DashboardPageViewModel_Simple.cs` | ❌ 刪除 | R-100 簡化版 |
| `ViewModels/ManualControlViewModel_Simple.cs` | ❌ 刪除 | R-100 簡化版 |
| `ViewModels/AutoProcessPageViewModel.cs` | ❌ 刪除 | R-100 自動流程（714 行全部專屬） |
| `ViewModels/TrunRollLaserViewModel.cs` | ❌ 刪除 | TrunRoll 雷射專屬 |
| `ViewModels/ScrewOperationViewModel.cs` | ❌ 刪除 | 螺絲機操作專屬 |
| `ViewModels/RobotIoControlViewModel.cs` | ❌ 刪除 | R-100 Robot IO 專屬映射 |

---

### 3.5 Presentation 層

| 檔案 | 處置 | 原因 |
|------|------|------|
| `App.xaml` / `App.xaml.cs` | 🔧 保留+修改 | 更新 DI 註冊 |
| `MainWindow.xaml` / `.cs` | ✅ 保留 | 通用主視窗 |
| **Pages/** | | |
| `DashboardPage.xaml` / `.cs` | 🔧 保留+修改 | 清除 R-100 專屬 UI 元素 |
| `IoControlPage.xaml` / `.cs` | 🔧 保留+修改 | 清除 R-100 IO 標籤 |
| `RobotControlPage.xaml` / `.cs` | ✅ 保留 | 通用 Robot 控制頁 |
| `SettingsPage.xaml` / `.cs` | 🔧 保留+修改 | 清除 R-100 專屬設定欄位 |
| `MainDashboardPage.xaml` / `.cs` | ✅ 保留 | 通用主儀表板 |
| `RobotControlPageSimple.xaml` / `.cs` | ❌ 刪除 | R-100 簡化版 |
| `AutoProcessPage.xaml` / `.cs` | ❌ 刪除 | R-100 自動流程頁 |
| `TrunRollLaserPage.xaml` / `.cs` | ❌ 刪除 | TrunRoll 雷射頁 |
| **Dialogs/** | | |
| `LaserErrorDialog.xaml` / `.cs` | ❌ 刪除 | 雷射錯誤對話框 |
| `RobotIoErrorDialog.xaml` / `.cs` | 🔧 保留+修改 | 改為通用 IO 錯誤對話框 |
| **Controls/** | | |
| `IoControlPanel.xaml` / `.cs` | ✅ 保留 | 通用 IO 控制面板 |
| **Converters/** | | |
| `BoolToConnectionBackgroundConverter.cs` | ✅ 保留 | 通用 |
| `BoolToConnectionColorConverter.cs` | ✅ 保留 | 通用 |
| `BoolToOnOffConverter.cs` | ✅ 保留 | 通用 |
| `InverseBoolConverter.cs` | ✅ 保留 | 通用 |
| `InverseBooleanConverter.cs` | ❌ 刪除 | 與 InverseBoolConverter 重複 |
| `MonitoringButtonColorConverter.cs` | ✅ 保留 | 通用 |
| `NullToVisibilityConverter.cs` | ✅ 保留 | 通用 |
| `StatusToColorConverter.cs` | ✅ 保留 | 通用 |

---

### 3.6 Startup 層（2 檔）

| 檔案 | 處置 | 原因 |
|------|------|------|
| `Program.cs` | 🔧 保留+修改 | 更新 DI 容器註冊（移除 EAP/Barcode，保留 BBU） |
| `SimplePlcControllerAdapter.cs` | ⚠️ 搬移或重構 | 配合 SimplePlcController 搬移 |

---

### 3.7 其他專案

| 專案 | 處置 | 原因 |
|------|------|------|
| `RobotSimulator/` (6 檔) | ✅ 保留 | 開發階段有用的模擬工具 |
| `tests/` (2 檔) | 🔧 保留+修改 | 清除 R-100 專屬測試案例 |

---

## 4. 架構違規修正清單

### 4.1 嚴重違規（必須修正）

| # | 問題 | 檔案 | 修正方式 |
|---|------|------|----------|
| V1 | **Infrastructure 程式碼放在 InterfaceAdapters** | `SimplePlcController.cs` | 搬移至 `Infrastructure/Controllers/` |
| V2 | **業務流程邏輯放在 ViewModel** | `AutoProcessPageViewModel.cs` (714行) | 刪除（R-100 專屬） |
| V3 | **業務流程邏輯放在 InterfaceAdapters Service** | `InfeedOutfeedService.cs` (737行) | 刪除（R-100 專屬） |
| V4 | **PLC IO 編排邏輯放在 ViewModel** | `IoControlPageViewModel.cs` (1,138行) | 保留框架，抽取 IO 映射到設定檔 |
| V5 | **RobotConnectionService 混合業務邏輯** | `RobotConnectionService.cs` (1,528行) | 保留連線框架，刪除 TrunRoll/Laser 邏輯 |

### 4.2 中度違規（建議修正）

| # | 問題 | 檔案 | 修正方式 |
|---|------|------|----------|
| V6 | IPlcController 包含 Keyence 專屬方法名 | `IPlcController.cs` | 重新命名為通用名稱 |
| V7 | ViewModel 之間直接依賴 | `AutoProcessPageViewModel` → `IoControlPageViewModel` | 刪除後問題消失 |
| V8 | 重複的 Converter | `InverseBoolConverter` vs `InverseBooleanConverter` | 刪除重複的一個 |
| V9 | SimplePlcControllerAdapter 在 Startup | `SimplePlcControllerAdapter.cs` | 配合搬移重構 |

---

## 5. 執行步驟（建議順序）

### Phase 1：刪除 R-100 專屬檔案（最低風險）

刪除以下 **18 個 .cs 檔 + 4 組 .xaml 配對 + 1 個重複 Converter = 共 27 個檔案**：

```
# Domain
DELETE: Entities/EapApiModels.cs

# Application
DELETE: Services/BarcodeScannerService.cs
DELETE: Services/EapApiService.cs

# Infrastructure
DELETE: Controllers/EpsonRC70ScrewController.cs
DELETE: Controllers/EpsonRC70SimulationTester.cs

# InterfaceAdapters
DELETE: Services/InfeedOutfeedService.cs
DELETE: Services/LaserCheckService.cs
DELETE: ViewModels/AutoProcessPageViewModel.cs
DELETE: ViewModels/TrunRollLaserViewModel.cs
DELETE: ViewModels/ScrewOperationViewModel.cs
DELETE: ViewModels/RobotIoControlViewModel.cs
DELETE: ViewModels/DashboardPageViewModel_Simple.cs
DELETE: ViewModels/ManualControlViewModel_Simple.cs

# Presentation
DELETE: Pages/AutoProcessPage.xaml + .cs
DELETE: Pages/TrunRollLaserPage.xaml + .cs
DELETE: Pages/RobotControlPageSimple.xaml + .cs
DELETE: Dialogs/LaserErrorDialog.xaml + .cs
DELETE: Converters/InverseBooleanConverter.cs
```

**完成後**：修復所有編譯錯誤（移除 using、DI 註冊、導航項目）→ 確認 build 成功 → commit

---

### Phase 2：搬移錯放的檔案（架構修正）

```
MOVE: InterfaceAdapters/Controllers/SimplePlcController.cs
  →  Infrastructure/Controllers/SimplePlcController.cs

MOVE/REFACTOR: Startup/SimplePlcControllerAdapter.cs
  →  配合上述搬移更新
```

**完成後**：更新 .csproj 引用 → 確認 build 成功 → commit

---

### Phase 3：清理保留檔案中的 R-100 專屬內容

| 檔案 | 清理內容 |
|------|----------|
| `ErrorCodeService.cs` | 清空所有 R-100 錯誤碼（12100~17002），保留框架結構 |
| `RobotConnectionService.cs` | 刪除 `ExecuteTrunrollAsync()`、`HandleLaserReadyAsync()` 等方法，保留 `ConnectAsync()`、`DisconnectAsync()` 連線框架 |
| `AppSettingsService.cs` | 移除 LaserTolerance、LaserStabilizeTime 等 R-100 專屬設定 |
| `SafetyMonitorService.cs` | 更新 IO 地址為 24BJ8 的安全門信號 |
| `IoControlPageViewModel.cs` | 清除 R-100 的 33 Input / 32 Output 映射，保留 IO 讀寫框架 |
| `WorkflowActionType.cs` | 移除 TrunRoll 相關 enum 值 |
| `MotionHelper.cs` | 移除 TrunRoll 相關 action 處理 |
| `DashboardPageViewModel.cs` | 清除 R-100 專屬監控項目 |
| `Program.cs` | 移除 EAP、Barcode 的 DI 註冊（保留 BBU） |
| `DeviceSettingsService.cs` | 更新預設 IP/Port 為新專案值 |

**完成後**：確認 build 成功 → commit

---

### Phase 4：重新命名專案（選做）

```
IndustrialAutomationSystem-R100 → IndustrialAutomationSystem-24BJ8
```

---

## 6. 清理後預計保留的檔案結構

```
src/
├── IndustrialAutomation.Domain/
│   ├── Entities/
│   │   ├── BbuStDeclaration.cs      ✅ BBU 保留
│   │   ├── DeviceStatus.cs          ✅
│   │   ├── IoChannel.cs             ✅
│   │   ├── Position.cs              ✅
│   │   ├── Workflow.cs              ✅
│   │   └── WorkflowStep.cs          ✅
│   ├── Enums/
│   │   └── WorkflowActionType.cs    🔧
│   └── ValueObjects/
│       └── ActionResult.cs          ✅
│
├── IndustrialAutomation.Application/
│   ├── Interfaces/
│   │   ├── IBbuService.cs           ✅ BBU 保留
│   │   ├── IEpsonRobotController.cs ✅
│   │   ├── IPlcController.cs        🔧
│   │   ├── IIoHelper.cs             ✅
│   │   ├── IMotionHelper.cs         ✅
│   │   ├── IDeviceSettingsService.cs ✅
│   │   ├── IPointSyncService.cs     ✅
│   │   └── IWindowService.cs        ✅
│   ├── Services/
│   │   ├── ErrorCodeService.cs      🔧
│   │   ├── RobotConnectionService.cs 🔧
│   │   ├── SafetyMonitorService.cs  🔧
│   │   ├── AppSettingsService.cs    🔧
│   │   └── ServiceLocator.cs        ✅
│   └── UseCases/
│       ├── BbuManagementUseCase.cs  ✅ BBU 保留
│       ├── DeviceManagementUseCase.cs ✅
│       └── WorkflowExecutionUseCase.cs ✅
│
├── IndustrialAutomation.Infrastructure/
│   ├── Controllers/
│   │   ├── BbuController.cs            ✅ BBU 保留
│   │   ├── EpsonRobotController.cs     ✅
│   │   ├── EpsonRC70ApiController.cs   ✅
│   │   ├── EpsonRC70ProjectConnector.cs ✅
│   │   ├── EpsonRC70TcpController.cs   ✅
│   │   ├── KeyencePlcController.cs     ✅
│   │   ├── SimplePlcController.cs      ⚠️ 從 InterfaceAdapters 搬入
│   │   └── IoHelper.cs                 ✅
│   └── Services/
│       ├── BbuService.cs              ✅ BBU 保留
│       ├── BbuXlsxReader.cs           ✅ BBU 保留
│       ├── DeviceSettingsService.cs    🔧
│       ├── MotionHelper.cs            🔧
│       ├── PointSyncService.cs        ✅
│       └── WindowService.cs           ✅
│
├── IndustrialAutomation.InterfaceAdapters/
│   ├── Commands/
│   │   └── RelayCommand.cs           ✅
│   └── ViewModels/
│       ├── MainViewModel.cs           ✅
│       ├── NavigationViewModel.cs     ✅
│       ├── DeviceStatusViewModel.cs   ✅
│       ├── DeviceSettingsViewModel.cs 🔧
│       ├── IoControlViewModel.cs      ✅
│       ├── IoControlPageViewModel.cs  🔧
│       ├── RobotControlPageViewModel.cs 🔧
│       ├── ManualControlViewModel.cs  🔧
│       ├── DashboardPageViewModel.cs  🔧
│       └── SettingsPageViewModel.cs   🔧
│
├── IndustrialAutomation.Presentation/
│   ├── App.xaml / .cs                 🔧
│   ├── MainWindow.xaml / .cs          ✅
│   ├── Controls/
│   │   └── IoControlPanel.xaml / .cs  ✅
│   ├── Converters/                    ✅ (7 個通用 Converter)
│   ├── Dialogs/
│   │   └── RobotIoErrorDialog.xaml / .cs 🔧
│   └── Pages/
│       ├── DashboardPage.xaml / .cs   🔧
│       ├── MainDashboardPage.xaml / .cs ✅
│       ├── IoControlPage.xaml / .cs   🔧
│       ├── RobotControlPage.xaml / .cs ✅
│       └── SettingsPage.xaml / .cs    🔧
│
├── IndustrialAutomation.Startup/
│   ├── Program.cs                     🔧
│   └── appsettings.json              🔧
│
└── RobotSimulator/                    ✅ 保留
```

---

## 7. 統計摘要

| 項目 | 數量 |
|------|------|
| 刪除檔案 | **18 個** .cs + **8 個** .xaml/.cs 配對 + **1 個**重複 = **27 個檔案** |
| 搬移檔案 | **2 個** |
| 需修改檔案 | **17 個** |
| 完整保留檔案 | **~44 個**（含 BBU 的 7 個） |
| 架構違規修正 | **5 個嚴重 + 4 個中度** |

---

## 8. 24BJ8 新專案後續需新增的模組

根據 IO 表分析，清理完成後需要新增：

| 模組 | 對應 IO 表區段 | 說明 |
|------|---------------|------|
| 鎖螺絲站流程控制 | R004~R015, R3006~R3011 | Buffer→頂升→鎖螺絲→出料 |
| 熱卯站流程控制 | R200~R215, R3200~R3207 | Buffer→頂升→加熱下壓→出料 |
| 視覺站流程控制 | R304~R315, R3304~R3309 | Buffer→頂升→視覺檢測→NG分流 |
| NG 滑台控制 | R105~R111, R3106~R3111 | X/Y/Z 氣缸 + 夾抓 |
| 螺絲機通訊 | R403~R407, R3312~R3315 | A/B區 Ready/Finish/Alarm |
| ZY 軸伺服控制 | ZY軸接頭定義 | Panasonic 伺服 + KV-XH16EC 軸控 |
| 三色燈/蜂鳴器 | R3000~R3003 | 警示系統 |
| 安全模組 | R100~R104, R3100~R3101 | 安全門、安全模組復位 |
| 下層軌道 | R300~R303, R3300~R3301 | 回流軌道出料控制 |
| 螺絲機載盤 | R500~R509, R3208~R3215 | 載盤1/2 側推+下壓定位 |

---

## 9. 注意事項

1. **BBU 全部保留**：BbuStDeclaration、IBbuService、BbuManagementUseCase、BbuController、BbuService、BbuXlsxReader
2. **先不要動 .csproj 的 NuGet 套件**：EPPlus、System.IO.Ports 等新專案也會用到
3. **RCAPINet.dll 保留**：新專案也使用 Epson Robot
4. **Keyence PLC 通訊保留**：新專案也使用 Keyence KV 系列
5. **appsettings.json 清理**：移除 R-100 專屬設定，但保留結構
6. **bin/obj/publish 資料夾**：清理後建議刪除重新 build

---

## 10. 影響面分析

### 影響模組
- Domain：移除 1 個 Entity，修改 1 個 Enum
- Application：移除 2 個 Service，修改 4 個 Service
- Infrastructure：移除 2 個 Controller，搬入 1 個 Controller
- InterfaceAdapters：移除 8 個 ViewModel + 2 個 Service，修改 6 個 ViewModel
- Presentation：移除 4 個 Page + 1 個 Dialog + 1 個 Converter
- Startup：修改 DI 註冊

### 不影響的模組
- BBU 全鏈路（Domain → Application → Infrastructure）
- Epson Robot 連線全鏈路
- Keyence PLC 連線全鏈路
- RobotSimulator 獨立專案

### 風險評估
- 安全相關：無（安全監控框架保留，僅更新 IO 地址）
- 編譯風險：低（分階段執行，每步確認 build）
- 功能回歸：無（刪除的都是 R-100 專屬功能）

### 回滾方式
- 每個 Phase 獨立 commit，可用 `git revert` 回滾任一階段

---

*本文件由 AI 根據現有程式碼分析產生，遵循 ai-starter/AI_RULES.md 準則。執行前請確認每個項目。*
