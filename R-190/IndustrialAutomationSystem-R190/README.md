# 🏭 工業自動化控制系統

![License](https://img.shields.io/badge/license-MIT-blue.svg)
![.NET](https://img.shields.io/badge/.NET-8.0-purple.svg)
![Architecture](https://img.shields.io/badge/Architecture-Clean-green.svg)

基於 **Clean Architecture** 架構的現代化工業自動化控制系統，整合 **Epson 機械手臂**、**Keyence PLC** 與 **即時IO控制**，提供完整的工業4.0解決方案。

## 🏗️ 系統架構

本系統嚴格遵循 **Clean Architecture** 分層原則，實現高度解耦、可測試、可維護的企業級架構：

```
┌─────────────────────────────────────────────────────────┐
│                    Presentation 層                      │
│              (WPF UI + XAML + UserControls)            │
├─────────────────────────────────────────────────────────┤
│                 InterfaceAdapters 層                     │
│          (ViewModels + Commands + Converters)           │
├─────────────────────────────────────────────────────────┤
│                   Application 層                        │
│              (UseCases + Interfaces + DTOs)             │
├─────────────────────────────────────────────────────────┤
│                 Infrastructure 層                       │
│        (Controllers + Drivers + External APIs)          │
├─────────────────────────────────────────────────────────┤
│                     Domain 層                          │
│          (Entities + ValueObjects + Rules)             │
└─────────────────────────────────────────────────────────┘
```

### 🔷 Domain 層（核心領域）
- **位置**: `src/IndustrialAutomation.Domain/`
- **職責**: 業務實體、領域邏輯、核心規則，完全獨立不依賴外部
- **核心實體**:
  - 📦 `IoChannel` - IO通道實體，支援即時屬性變化通知
  - 🤖 `WorkflowStep` - 工作流程步驟定義
  - 📍 `Position` - 3D座標位置定義
  - ⚙️ `DeviceStatus` - 設備狀態實體
  - 📋 `Workflow` - 完整工作流程實體
- **值對象**:
  - `ActionResult<T>` - 統一操作結果封裝
- **枚舉類型**:
  - `WorkflowActionType` - 工作流程動作類型
  - `DeviceType` - 設備類型定義
  - `PositionType` - 位置類型分類

### 🔶 Application 層（業務應用）
- **位置**: `src/IndustrialAutomation.Application/`
- **職責**: 業務流程協調、用例實現、不包含UI或技術細節
- **核心介面**:
  - 🤖 `IEpsonRobotController` - Epson機械手臂控制抽象
  - 🔌 `IPlcController` - Keyence PLC控制抽象
  - 📡 `IIoHelper` - IO操作輔助抽象
  - 🎯 `IMotionHelper` - 動作統一封裝抽象
  - 📖 `IBbuService` - BBU Excel文件處理服務
- **用例服務**:
  - `WorkflowExecutionUseCase` - 工作流程執行用例
  - `DeviceManagementUseCase` - 設備管理用例

### 🔸 Infrastructure 層（基礎設施）
- **位置**: `src/IndustrialAutomation.Infrastructure/`
- **職責**: 外部系統集成、硬體驅動、第三方服務實現
- **硬體控制器**:
  - 🤖 `EpsonRobotController` - Epson RC70連接與控制
  - 🏭 `EpsonRC70ProjectConnector` - Epson專案文件連接器
  - 🔌 `KeyencePlcController` - Keyence KV-8000 PLC控制
  - 📋 `BbuController` - BBU系統集成控制器
- **輔助服務**:
  - 📖 `BbuXlsxReader` - Excel文件讀取服務
  - 🎯 `MotionHelper` - 統一動作封裝實現

### 🔹 InterfaceAdapters 層（介面轉接）
- **位置**: `src/IndustrialAutomation.InterfaceAdapters/`
- **職責**: MVVM架構實現、數據綁定、UI邏輯協調
- **核心ViewModels**:
  - 🏠 `MainWindowViewModel` - 主視窗ViewModel
  - 📊 `DashboardPageViewModel` - 儀表板頁面
  - 🤖 `RobotControlPageViewModel` - 機械手臂控制頁面
  - 🔌 `IoControlPageViewModel` - IO控制頁面
  - ⚙️ `SettingsPageViewModel` - 系統設定頁面
  - 🎯 `NavigationViewModel` - 導航管理
- **IO控制專用**:
  - 🔌 `IoControlViewModel` - IO控制核心邏輯
  - 📡 `IoChannelViewModel` - 單一IO通道ViewModel
- **輔助組件**:
  - 🎨 各種Value Converters (BoolToOnOffConverter, BoolToConnectionColorConverter等)
  - 📋 RelayCommand實現

### 🔵 Presentation 層（展示層）
- **位置**: `src/IndustrialAutomation.Presentation/`
- **職責**: 純UI呈現、XAML定義、視覺效果，零業務邏輯
- **主要組件**:
  - 🏠 `MainWindow.xaml` - 主視窗界面
  - 📊 `DashboardPage.xaml` - 系統儀表板
  - 🤖 `RobotControlPage.xaml` - 機械手臂控制界面
  - 🔌 `IoControlPage.xaml` - **IO控制中心界面**
  - ⚙️ `SettingsPage.xaml` - 系統設定界面
- **自定義控件**:
  - 🎛️ `IoControlPanel.xaml` - **即時IO控制面板**
  - 🎨 豐富的UI樣式和動畫效果

### 🟡 Startup 層（啟動層）
- **位置**: `src/IndustrialAutomation.Startup/`
- **職責**: 應用程式啟動、依賴注入配置、系統初始化
- **核心文件**:
  - 🚀 `Program.cs` - 主程式入口與DI容器配置
  - ⚙️ `appsettings.json` - 系統配置文件

## ⚡ 核心功能特性

### 🔥 即時IO控制系統
- **圓形切換按鈕**: 直覺的DO (數位輸出) 控制界面
- **即時DI監控**: 每200ms更新DI (數位輸入) 狀態指示器  
- **雙向同步**: DO/DI狀態與PLC硬體即時同步
- **預設6通道**: 氣缸、夾爪、警示燈、傳送帶、感應器、電磁閥
- **操作歷史**: 完整的IO操作記錄與時間戳記
- **連接監控**: 即時PLC連接狀態與異常處理

### 🤖 Epson機械手臂集成
- **RC70專案連接**: 支援Epson RC70控制器集成
- **3D位置控制**: 精確的XYZ座標定位
- **動作流程**: Pick、Place、Move等標準機械手臂動作
- **安全監控**: 急停、錯誤狀態檢測與處理

### 🏭 Keyence PLC控制
- **KV-8000支援**: 完整的Keyence KV-8000 PLC控制
- **TCP/IP通訊**: 穩定的網路通訊協議
- **DO/DI映射**: 靈活的數位IO地址映射
- **字元讀寫**: 支援Word數據類型的讀寫操作

### 📋 BBU系統整合
- **Excel文件讀取**: 支援BBU ST宣告Excel文件解析
- **IO映射自動化**: 從Excel自動生成IO映射配置
- **連接設定**: 支援BBU系統的連接參數設定

## 🎯 架構設計原則

### 📌 Clean Architecture 核心規則
- **依賴反向**: 外層依賴內層，內層不依賴外層
- **職責分離**: 每層有明確的單一職責
- **介面隔離**: 通過介面實現層間解耦
- **可測試性**: 每層都可獨立進行單元測試

### 🔐 絕對原則
- **UI 不寫邏輯**: Presentation層只負責視覺呈現和數據綁定
- **ViewModel 不直接控制硬體**: 必須通過Application層介面
- **Infrastructure 不包含業務邏輯**: 只負責硬體驅動和外部API調用
- **Domain 完全獨立**: 不依賴任何外部框架或技術

### 🔄 數據流向規則
```
UI事件 → ViewModel → UseCase → Controller → 硬體設備
狀態變化 ← ViewModel ← UseCase ← Controller ← 硬體設備
```

### 🎛️ IO控制流程
- **DO控制**: 用戶點擊 → ViewModel → IoControlViewModel → PlcController → Keyence PLC
- **DI監控**: Keyence PLC → PlcController → IoChannel → IoChannelViewModel → UI更新
- **即時輪詢**: 200ms循環讀取DI狀態，確保即時反應

## 📁 詳細專案結構

```
IndustrialAutomationSystem/
├── src/                                           # 源碼目錄
│   ├── IndustrialAutomation.Domain/               # 🔷 領域層
│   │   ├── Entities/
│   │   │   ├── IoChannel.cs                      # IO通道實體 (支援PropertyChanged)
│   │   │   ├── WorkflowStep.cs                   # 工作流程步驟
│   │   │   ├── Position.cs                       # 3D位置座標
│   │   │   ├── DeviceStatus.cs                   # 設備狀態
│   │   │   └── Workflow.cs                       # 工作流程實體
│   │   ├── ValueObjects/
│   │   │   └── ActionResult.cs                   # 操作結果封裝
│   │   └── Enums/
│   │       ├── WorkflowActionType.cs             # 工作流程動作類型
│   │       ├── DeviceType.cs                     # 設備類型
│   │       └── PositionType.cs                   # 位置類型
│   │
│   ├── IndustrialAutomation.Application/          # 🔶 應用層
│   │   ├── Interfaces/
│   │   │   ├── IEpsonRobotController.cs          # 機械手臂控制抽象
│   │   │   ├── IPlcController.cs                 # PLC控制抽象
│   │   │   ├── IIoHelper.cs                      # IO輔助抽象
│   │   │   ├── IMotionHelper.cs                  # 動作封裝抽象
│   │   │   └── IBbuService.cs                    # BBU服務抽象
│   │   ├── UseCases/
│   │   │   ├── WorkflowExecutionUseCase.cs       # 工作流程執行用例
│   │   │   └── DeviceManagementUseCase.cs        # 設備管理用例
│   │   └── DTOs/                                 # 資料傳輸對象
│   │
│   ├── IndustrialAutomation.Infrastructure/       # 🔸 基礎設施層
│   │   ├── Controllers/
│   │   │   ├── EpsonRobotController.cs           # Epson機械手臂控制器
│   │   │   ├── EpsonRC70ProjectConnector.cs      # RC70專案連接器
│   │   │   ├── KeyencePlcController.cs           # Keyence PLC控制器
│   │   │   └── BbuController.cs                  # BBU控制器
│   │   ├── Services/
│   │   │   ├── BbuXlsxReader.cs                  # Excel讀取服務
│   │   │   ├── BbuService.cs                     # BBU服務實現
│   │   │   └── MotionHelper.cs                   # 動作封裝實現
│   │   └── Models/                               # 基礎設施層模型
│   │
│   ├── IndustrialAutomation.InterfaceAdapters/    # 🔹 介面轉接層
│   │   ├── ViewModels/
│   │   │   ├── MainWindowViewModel.cs            # 主視窗ViewModel
│   │   │   ├── NavigationViewModel.cs            # 導航管理
│   │   │   ├── DashboardPageViewModel.cs         # 儀表板
│   │   │   ├── RobotControlPageViewModel.cs      # 機械手臂控制
│   │   │   ├── IoControlPageViewModel.cs         # 🔥 IO控制頁面
│   │   │   ├── IoControlViewModel.cs             # 🔥 IO控制核心邏輯
│   │   │   ├── SettingsPageViewModel.cs          # 系統設定
│   │   │   └── ManualControlViewModel.cs         # 手動控制
│   │   ├── Converters/                           # 數據轉換器
│   │   │   ├── BoolToOnOffConverter.cs           # Bool轉ON/OFF
│   │   │   ├── BoolToConnectionColorConverter.cs # 連接狀態顏色
│   │   │   └── InverseBoolConverter.cs           # Bool反轉器
│   │   └── Commands/
│   │       └── RelayCommand.cs                   # 命令實現
│   │
│   ├── IndustrialAutomation.Presentation/         # 🔵 展示層
│   │   ├── MainWindow.xaml                       # 主視窗界面
│   │   ├── Pages/
│   │   │   ├── DashboardPage.xaml                # 儀表板頁面
│   │   │   ├── RobotControlPage.xaml             # 機械手臂控制頁面
│   │   │   ├── IoControlPage.xaml                # 🔥 IO控制中心頁面
│   │   │   └── SettingsPage.xaml                 # 系統設定頁面
│   │   ├── Controls/
│   │   │   └── IoControlPanel.xaml               # 🔥 即時IO控制面板
│   │   ├── Styles/                               # UI樣式定義
│   │   └── App.xaml                              # 應用程式資源
│   │
│   └── IndustrialAutomation.Startup/              # 🟡 啟動層
│       ├── Program.cs                            # 程式入口點 & DI配置
│       └── appsettings.json                      # 系統配置文件
│
├── tests/                                         # 測試目錄
│   └── IndustrialAutomation.Tests/                # 單元測試專案
│       ├── EpsonRC70IntegrationTests.cs          # Epson整合測試
│       └── PlcControllerTests.cs                 # PLC控制器測試
│
├── docs/                                          # 文件目錄
├── IndustrialAutomationSystem.sln                 # Solution檔案
└── README.md                                      # 📖 專案說明 (本文件)
```

## 💻 技術棧與依賴

### 核心技術
- **🔷 .NET 8.0**: 現代化的開發平台，支援最新C#功能
- **🖥️ WPF (Windows Presentation Foundation)**: 豐富的桌面UI框架  
- **🎨 XAML**: 宣告式UI標記語言
- **⚡ CommunityToolkit.Mvvm**: 現代化MVVM框架，支援Source Generators

### 架構與設計模式  
- **🏗️ Clean Architecture**: 分層架構設計原則
- **📱 MVVM (Model-View-ViewModel)**: UI設計模式
- **🔌 Dependency Injection**: Microsoft.Extensions.DependencyInjection
- **📋 Command Pattern**: RelayCommand實現

### 外部集成
- **📊 EPPlus**: Excel檔案讀取與解析 (.xlsx)
- **🔗 TCP/IP Socket**: 網路通訊協議
- **⏰ System.Threading.Tasks**: 異步編程支援
- **📝 Microsoft.Extensions.Logging**: 統一日誌記錄

### 測試框架
- **🧪 NUnit**: 單元測試框架
- **🔍 Moq**: Mock物件生成
- **🏃‍♂️ Test Runner**: Visual Studio & .NET CLI

## 🚀 快速開始

### 系統需求
- **操作系統**: Windows 10/11 (x64)
- **開發環境**: .NET 8.0 SDK
- **IDE**: Visual Studio 2022 或 VS Code + C# Extension

### 安裝步驟

1. **克隆專案**
   ```bash
   git clone <repository-url>
   cd IndustrialAutomationSystem
   ```

2. **還原套件**
   ```bash
   dotnet restore
   ```

3. **建置專案**
   ```bash
   dotnet build
   ```

4. **執行應用程式**
   ```bash
   # 方式1: 使用 .NET CLI
   dotnet run --project src/IndustrialAutomation.Startup
   
   # 方式2: 使用 Visual Studio
   # 將 IndustrialAutomation.Startup 設為啟動專案，按 F5
   ```

## ⚙️ 系統配置

### appsettings.json 完整配置

```json
{
  "DeviceSettings": {
    "EpsonRobot": {
      "IPAddress": "192.168.1.100",
      "Port": 502,
      "ConnectionTimeout": 5000,
      "ProjectPath": "C:\\EpsonRC70\\Projects\\DefaultProject"
    },
    "KeyencePLC": {
      "IPAddress": "192.168.1.101", 
      "Port": 8501,
      "ConnectionTimeout": 3000,
      "ModelType": "KV-8000"
    },
    "IoSettings": {
      "PollingInterval": 200,
      "MaxRetryCount": 3,
      "RetryDelay": 1000
    }
  },
  "Logging": {
    "LogLevel": {
      "Default": "Information",
      "Microsoft": "Warning",
      "IndustrialAutomation": "Debug"
    }
  }
}
```

### 預設IO通道配置

| 通道名稱 | DO地址 | DI地址 | 說明 | 圖示 |
|---------|-------|-------|------|-----|
| 氣缸1控制 | 0 | 0 | 主工作氣缸的進退控制 | 🔧 |
| 夾爪控制 | 1 | 1 | 機械手臂夾爪開關控制 | 🤏 |
| 警示燈 | 2 | 2 | 系統狀態警示燈控制 | 💡 |
| 傳送帶 | 3 | 3 | 產品傳送帶啟停控制 | ⚙️ |
| 感應器1 | 4 | 4 | 工件到位感應器 | 📡 |
| 電磁閥1 | 5 | 5 | 氣路控制電磁閥 | 🌊 |

## 🎮 使用指南

### 1. 系統啟動流程
1. **🔗 連接設備**: 導航至「IO控制」頁面，點擊「連接PLC」
2. **📊 監控狀態**: 觀察連接狀態指示器變為綠色「已連接」
3. **🎛️ 控制IO**: 點擊圓形DO按鈕控制輸出，觀察DI狀態指示器

### 2. IO控制操作
- **DO控制**: 點擊圓形按鈕切換數位輸出 (綠色=開啟, 灰色=關閉)
- **DI監控**: 橙色圓點表示輸入觸發，灰色表示未觸發
- **即時反應**: 系統每200ms自動更新所有IO狀態
- **操作歷史**: 查看右側操作歷史記錄，包含時間戳記和狀態

### 3. 機械手臂控制
- 導航至「機械手臂控制」頁面
- 配置RC70專案路徑和連接參數
- 執行預設動作流程或自定義動作序列

### 4. 系統監控
- **儀表板**: 查看系統整體狀態和關鍵指標
- **設定頁面**: 調整系統參數和連接設定
- **日誌記錄**: 所有操作和異常都有完整的日誌記錄

## 🎯 Clean Architecture 開發指南

### 給開發者的架構約束

```plaintext
🚫 嚴禁違反的架構原則：
1. UI層 (Presentation) 不可包含任何業務邏輯
2. ViewModel 不可直接調用硬體控制器
3. Infrastructure層不可包含業務規則
4. Domain層不可依賴任何外部框架

✅ 必須遵循的資料流向：
UI事件 → ViewModel → UseCase → Interface → Controller → Hardware
狀態更新 ← ViewModel ← UseCase ← Interface ← Controller ← Hardware
```

### AI開發助手指令模板

```
此專案嚴格遵循Clean Architecture五層架構：
- Domain: 純業務實體和規則，零外部依賴
- Application: 用例和介面定義，協調業務流程
- Infrastructure: 硬體驅動和外部API實現
- InterfaceAdapters: MVVM ViewModels和數據轉換
- Presentation: 純XAML UI，零邏輯

IO控制採用即時雙向同步：DO本地控制+PLC寫入，DI 200ms輪詢更新。
所有硬體操作必須通過IPlcController和IEpsonRobotController介面。
ViewModel只能調用Application層UseCase，不可直接控制硬體。
```