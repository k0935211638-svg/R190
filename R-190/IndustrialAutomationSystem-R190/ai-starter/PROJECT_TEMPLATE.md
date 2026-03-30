# PROJECT_TEMPLATE.md — 專案結構模板

> **版本**: v1.0
> **適用範圍**: 通用（所有專案）
> **目的**: 定義專案結構、檔案組織與新增功能的標準流程
> **備註**: 範例以 Clean Architecture 分層為例，請根據專案調整

---

## 1. 專案結構總覽

```
FanucAutomationSystem/
├── .ai/                              # AI 協作知識庫
│   ├── AI_RULES.md
│   ├── ARCHITECTURE_STANDARD.md
│   ├── PROJECT_TEMPLATE.md
│   ├── WORKFLOW_PLAYBOOK.md
│   └── PROMPT_MODULES.md
├── src/
│   ├── FanucAutomation.Domain/       # 核心領域層
│   ├── FanucAutomation.Application/  # 應用服務層
│   ├── FanucAutomation.Infrastructure/ # 基礎設施層
│   ├── FanucAutomation.Presentation/ # 展示層 (WPF)
│   └── FanucAutomation.Startup/      # 啟動層 (進入點)
├── docs/                             # 文件與 PDF
├── Libraries/                        # 第三方 DLL
├── logs/                             # 執行時期 Log
├── publish/                          # 發布輸出
└── FanucAutomationSystem.sln         # 解決方案檔
```

---

## 2. 各層職責與結構

### 2.1 Domain 層（核心領域）

**職責**：純業務邏輯，無任何外部依賴

```
FanucAutomation.Domain/
├── Entities/
│   ├── PlcErrorDefinitions.cs    # 錯誤碼定義（常數 + ErrorTable）
│   ├── PlcErrorSeverity.cs       # 嚴重等級枚舉
│   ├── RobotPosition.cs          # 機器人位置模型
│   └── TorqueResult.cs           # 扭力結果模型
├── ValueObjects/
│   ├── IpAddress.cs              # IP 位址值物件
│   └── RegisterAddress.cs        # 暫存器位址
├── Rules/
│   └── SafetyRules.cs            # 安全規則
└── Enums/
    ├── CycleState.cs             # 循環狀態
    └── ConnectionState.cs        # 連線狀態
```

**該放**：錯誤碼定義、狀態枚舉、業務規則、純模型
**不該放**：IO 操作、UI 元件、第三方套件依賴

---

### 2.2 Application 層（應用服務）

**職責**：定義介面、編排流程、處理事件

```
FanucAutomation.Application/
├── Interfaces/
│   ├── IPlcController.cs         # PLC 控制介面
│   ├── IFanucClient.cs           # 機械手臂介面
│   ├── ITorqueDriver.cs          # 扭力起子介面
│   ├── ILaserMarker.cs           # 雷射標記介面
│   ├── PlcErrorEventArgs.cs      # 錯誤事件參數
│   └── ConnectionStateChangedEventArgs.cs
├── UseCases/
│   ├── AutoCycleUseCase.cs       # 自動循環流程
│   ├── ManualOperationUseCase.cs # 手動操作流程
│   └── ConnectionUseCase.cs      # 連線管理流程
├── DTOs/
│   ├── CycleStatusDto.cs         # 循環狀態 DTO
│   └── DeviceStatusDto.cs        # 設備狀態 DTO
└── Services/
    ├── LogService.cs             # Log 服務
    └── ConfigService.cs          # 設定服務
```

**該放**：介面定義、UseCase、DTO、事件 Args、應用服務
**不該放**：具體實作、UI 元件、直接的設備通訊

---

### 2.3 Infrastructure 層（基礎設施）

**職責**：實作 Application 層定義的介面

```
FanucAutomation.Infrastructure/
├── Devices/
│   ├── PlcController.cs          # PLC 實作（MC Protocol）
│   ├── FanucClient.cs            # 機械手臂實作
│   ├── TorqueDriver.cs           # 扭力起子實作
│   └── LaserMarker.cs            # 雷射標記實作
├── Communication/
│   ├── TcpClientWrapper.cs       # TCP 封裝
│   └── SerialPortWrapper.cs      # 串口封裝
├── Persistence/
│   ├── FileLogger.cs             # 檔案 Log
│   └── CsvWriter.cs              # CSV 寫入
└── Configuration/
    └── AppSettings.cs            # 應用設定
```

**該放**：設備通訊實作、檔案操作、資料庫存取
**不該放**：業務邏輯、UI 元件

---

### 2.4 Presentation 層（展示層）

**職責**：UI 顯示、使用者互動、ViewModel

```
FanucAutomation.Presentation/
├── Views/
│   ├── MainWindow.xaml           # 主視窗
│   ├── MainWindow.xaml.cs        # Code-behind（最小化）
│   └── Components/
│       ├── StatusPanel.xaml      # 狀態面板
│       └── ControlPanel.xaml     # 控制面板
├── ViewModels/
│   ├── MainViewModel.cs          # 主視窗 ViewModel
│   └── ViewModelBase.cs          # ViewModel 基底類別
├── Converters/
│   ├── BoolToVisibilityConverter.cs
│   └── StateToColorConverter.cs
└── Resources/
    ├── Styles.xaml               # 樣式定義
    └── Colors.xaml               # 顏色定義
```

**該放**：View、ViewModel、Converter、樣式
**不該放**：業務邏輯、設備通訊

---

### 2.5 Startup 層（啟動層）

**職責**：程式進入點、依賴注入組裝

```
FanucAutomation.Startup/
├── App.xaml                      # WPF 應用程式
├── App.xaml.cs                   # 啟動邏輯
├── Program.cs                    # 進入點（可選）
└── DependencyInjection/
    └── ServiceConfiguration.cs   # DI 設定
```

---

## 3. 新增功能 Checklist

### 3.1 新增設備連線功能

```markdown
## Checklist：新增 [設備名稱] 連線功能

### Step 1: Domain 層
- [ ] 在 `Entities/` 新增設備相關模型（如需要）
- [ ] 在 `Enums/` 新增設備狀態枚舉（如需要）

### Step 2: Application 層（定義介面）
- [ ] 在 `Interfaces/` 新增 `I{Device}Client.cs`
  - [ ] 定義 `ConnectAsync()` / `DisconnectAsync()`
  - [ ] 定義 `IsConnected` 屬性
  - [ ] 定義連線狀態變更事件
  - [ ] 定義錯誤事件

### Step 3: Infrastructure 層（實作介面）
- [ ] 在 `Devices/` 新增 `{Device}Client.cs`
  - [ ] 實作 `I{Device}Client` 介面
  - [ ] 實作通訊協定
  - [ ] 實作錯誤轉換（使用 PlcErrorDefinitions）

### Step 4: Presentation 層（UI 綁定）
- [ ] 在 ViewModel 新增設備連線命令
- [ ] 新增連線狀態屬性
- [ ] 訂閱設備事件
- [ ] 在 View 新增連線按鈕/狀態顯示

### Step 5: 連線前置驗證
- [ ] 確認此設備的連線順序（參考 AI_RULES.md 3.4）
- [ ] 實作前置條件檢查

### Step 6: 測試驗證
- [ ] 測試正常連線流程
- [ ] 測試連線失敗處理
- [ ] 測試斷線重連
- [ ] 測試 Log 輸出格式
```

---

### 3.2 新增錯誤碼

```markdown
## Checklist：新增錯誤碼 [code]

### Step 1: 確認錯誤碼範圍
- [ ] 確認錯誤碼屬於哪個類別（參考 AI_RULES.md 3.1）
  - 1000-1099: Connection
  - 1100-1199: Communication
  - ...
  - 1600-1699: Safety (Critical)

### Step 2: 修改 PlcErrorDefinitions.cs
- [ ] 在對應區域新增常數
  ```csharp
  public const int {ERROR_NAME} = {code};
  ```

- [ ] 在 ErrorTable 新增描述
  ```csharp
  { {ERROR_NAME}, ("{English desc}", "{Chinese desc}", PlcErrorSeverity.{Level}) },
  ```

- [ ] 在 GetErrorCodeName() 新增 case
  ```csharp
  case {ERROR_NAME}: return "{ERROR_NAME}";
  ```

### Step 3: 驗證
- [ ] 確認 `GetErrorDescription({code})` 回傳正確
- [ ] 確認 `GetErrorSeverity({code})` 回傳正確
- [ ] 確認 `FormatErrorLog({code})` 格式正確
```

---

### 3.3 新增 UI 操作按鈕

```markdown
## Checklist：新增 UI 操作按鈕 [按鈕名稱]

### Step 1: 確認按鈕控制範圍
- [ ] 此按鈕是否受 `IsOperationButtonsEnabled` 控制？
- [ ] 此按鈕是否需要其他前置條件？

### Step 2: ViewModel
- [ ] 新增 Command 屬性
  ```csharp
  public ICommand {ButtonName}Command { get; }
  ```

- [ ] 新增 CanExecute 邏輯
  ```csharp
  private bool CanExecute{ButtonName}()
  {
      return IsOperationButtonsEnabled && /* 其他條件 */;
  }
  ```

- [ ] 新增 Execute 邏輯

### Step 3: View
- [ ] 在 XAML 新增按鈕
  ```xaml
  <Button Content="{按鈕文字}"
          Command="{Binding {ButtonName}Command}"
          IsEnabled="{Binding IsOperationButtonsEnabled}"/>
  ```

### Step 4: 測試
- [ ] 測試按鈕在各狀態下的啟用/禁用
- [ ] 測試操作成功時的 Log
- [ ] 測試操作失敗時的錯誤處理
```

---

### 3.4 新增/修改 Log 輸出

```markdown
## Checklist：新增/修改 Log 輸出

### Step 1: 確認 Log 類型
- [ ] 成功訊息：`[OK]message`
- [ ] 失敗訊息：`[FAIL]message`
- [ ] 錯誤碼：`E[code](desc)`
- [ ] 進度訊息：`>>> message`
- [ ] 設備訊息：`[Device] message`

### Step 2: 確認 Log 內容
- [ ] 包含時間戳記（自動）
- [ ] 包含操作結果
- [ ] 包含關鍵參數（目標值、實際值）
- [ ] 失敗時包含錯誤原因

### Step 3: 實作
```csharp
// 成功
UpdateStatus("[OK]Operation completed successfully");

// 失敗
UpdateStatus("[FAIL]Operation failed - {reason}");

// 錯誤碼
UpdateStatus(PlcErrorDefinitions.FormatErrorLog(errorCode, additionalInfo));

// 進度
UpdateStatus($">>> Step {step}/{total}: {description}");
```

### Step 4: 驗證
- [ ] Log 顯示在 StatusWindow
- [ ] Log 寫入檔案
- [ ] Log 格式符合規範
```

---

## 4. 檔案命名規範

| 類型 | 命名規則 | 範例 |
|------|----------|------|
| 介面 | `I{Name}.cs` | `IPlcController.cs` |
| 實作類別 | `{Name}.cs` | `PlcController.cs` |
| ViewModel | `{Name}ViewModel.cs` | `MainViewModel.cs` |
| View | `{Name}.xaml` | `MainWindow.xaml` |
| EventArgs | `{Name}EventArgs.cs` | `PlcErrorEventArgs.cs` |
| DTO | `{Name}Dto.cs` | `CycleStatusDto.cs` |
| 枚舉 | `{Name}.cs` | `ConnectionState.cs` |
| 常數/定義 | `{Name}Definitions.cs` | `PlcErrorDefinitions.cs` |

---

## 5. 專案參照關係

```
Startup
  ├── Presentation
  │     └── Application
  │           └── Domain
  └── Infrastructure
        └── Application
              └── Domain
```

**禁止的參照**：
- ❌ Domain → 任何其他層
- ❌ Application → Infrastructure
- ❌ Application → Presentation
- ❌ Presentation → Infrastructure

---

## 6. 必備檔案清單

每個新專案必須包含：

### Domain 層
- [ ] `PlcErrorDefinitions.cs` - 錯誤碼定義
- [ ] `PlcErrorSeverity.cs` - 嚴重等級枚舉

### Application 層
- [ ] `PlcErrorEventArgs.cs` - 錯誤事件參數
- [ ] 各設備介面定義

### Infrastructure 層
- [ ] 各設備實作類別

### Presentation 層
- [ ] `MainWindow.xaml` - 主視窗
- [ ] `MainViewModel.cs` - 主 ViewModel

### Startup 層
- [ ] `App.xaml` - WPF 應用程式

### .ai 資料夾
- [ ] `AI_RULES.md`
- [ ] `ARCHITECTURE_STANDARD.md`
- [ ] `PROJECT_TEMPLATE.md`
- [ ] `WORKFLOW_PLAYBOOK.md`
- [ ] `PROMPT_MODULES.md`

---

*最後更新：2026-01-28*
