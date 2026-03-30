# F. UI 框架模組群

> **模組數量**: 4
> **職責**: WPF MVVM 基底架構、頁面導航、各功能頁面

---

## MOD-F01: WPF MVVM 基底框架

| 欄位 | 內容 |
|------|------|
| **模組 ID** | MOD-F01 |
| **分類** | F. UI 框架 |
| **層級** | InterfaceAdapters (Commands) + Presentation (Converters) |
| **來源專案** | A1-110-P (TrunRoll) |
| **通用標記** | `[通用]` — 所有 WPF 專案皆可使用 |

### 檔案清單

| 檔案 | 層級 | 用途 |
|------|------|------|
| `RelayCommand.cs` | InterfaceAdapters/Commands | ICommand 實作（含泛型版） |
| `BoolToConnectionColorConverter.cs` | Presentation/Converters | 連線狀態顏色轉換 |
| `BoolToConnectionBackgroundConverter.cs` | Presentation/Converters | 連線狀態背景色 |
| `BoolToOnOffConverter.cs` | Presentation/Converters | Bool → 開啟/關閉 文字 |
| `InverseBoolConverter.cs` | Presentation/Converters | Bool 反轉 |
| `InverseBooleanConverter.cs` | Presentation/Converters | Bool 反轉（另一版本） |
| `MonitoringButtonColorConverter.cs` | Presentation/Converters | 監控按鈕顏色 |
| `NullToVisibilityConverter.cs` | Presentation/Converters | Null → Collapsed |
| `StatusToColorConverter.cs` | Presentation/Converters | 狀態→顏色（多值） |
| `ServiceLocator.cs` | Application/Services | 靜態服務定位器 |

### 依賴模組
- 無（基底模組）

### 提供能力
- RelayCommand / RelayCommand\<T\>：標準 ICommand 綁定
- 8 個常用 Converter：狀態顏色、Bool 轉換、Null 處理
- ServiceLocator：全域服務存取（DI 補充用）

### 替換指引
- 這是基底模組，所有 WPF 專案直接複製使用
- 如改用 CommunityToolkit.Mvvm，可替換 RelayCommand

### 標籤
`#MVVM` `#WPF` `#Command` `#Converter` `#通用`

---

## MOD-F02: 導航系統

| 欄位 | 內容 |
|------|------|
| **模組 ID** | MOD-F02 |
| **分類** | F. UI 框架 |
| **層級** | InterfaceAdapters (VM) + Presentation (MainWindow) |
| **來源專案** | A1-110-P (TrunRoll) |

### 檔案清單

| 檔案 | 層級 | 用途 |
|------|------|------|
| `NavigationViewModel.cs` | InterfaceAdapters/ViewModels | 頁面導航 + 全域狀態監控 (459 行) |
| `MainWindow.xaml` | Presentation | 主視窗佈局 + DataTemplate 頁面映射 (532 行) |
| `MainWindow.xaml.cs` | Presentation | 主視窗 code-behind（Barcode COM 選擇） |
| `App.xaml` | Presentation | WPF 應用程式 + 全域樣式 |
| `App.xaml.cs` | Presentation | DI 啟動 + 主視窗建立 |

### 依賴模組
- MOD-F01 (MVVM 基底)

### 提供能力
- Tab 頁面切換導航
- DataTemplate 自動 View/ViewModel 映射
- 全域狀態列（時間、連線狀態、Barcode COM 選擇）
- 左側面板：Robot 狀態燈、雷射監控、快捷按鈕
- LabVIEW 風格工業 UI 佈局

### 頁面對應
```
Dashboard     ←→ DashboardPageViewModel / TrunRollLaserViewModel
AutoProcess   ←→ AutoProcessPageViewModel
RobotControl  ←→ RobotControlPageViewModel
IoControl     ←→ IoControlPageViewModel
Settings      ←→ SettingsPageViewModel
```

### 替換指引
| 場景 | 說明 |
|------|------|
| 增減頁面 | 在 NavigationVM 加/減 Tab，MainWindow 加/減 DataTemplate |
| 改 UI 風格 | 修改 MainWindow.xaml 和 App.xaml 樣式 |

### 標籤
`#導航` `#MainWindow` `#Tab` `#WPF` `#佈局`

---

## MOD-F03: IO 控制頁面

| 欄位 | 內容 |
|------|------|
| **模組 ID** | MOD-F03 |
| **分類** | F. UI 框架 |
| **層級** | InterfaceAdapters (VM) + Presentation (Page) |
| **來源專案** | A1-110-P (TrunRoll) |

### 檔案清單

| 檔案 | 層級 | 用途 |
|------|------|------|
| `IoControlPageViewModel.cs` | InterfaceAdapters/ViewModels | IO 控制 VM (1138 行) |
| `IoControlPage.xaml` | Presentation/Pages | IO 控制頁面 (353 行) |
| `IoControlPage.xaml.cs` | Presentation/Pages | Code-behind（空） |
| `IoControlPanel.xaml` | Presentation/Controls | IO 面板 UserControl (338 行) |
| `IoControlPanel.xaml.cs` | Presentation/Controls | Code-behind（空） |

### 依賴模組
- MOD-C01 (PLC IO 讀寫)
- MOD-F01 (MVVM 基底)

### 提供能力
- PLC IO Tab：33 DI 狀態指示 + 32 DO 切換按鈕
- Robot IO Tab：IN0~IN4 + OUT0~OUT3
- Conveyor IO：進出料 Handshake 信號
- 狀態燈色標（綠=ON, 灰=OFF）

### 標籤
`#IO` `#頁面` `#PLC` `#WPF` `#控制面板`

---

## MOD-F04: Robot 控制頁面

| 欄位 | 內容 |
|------|------|
| **模組 ID** | MOD-F04 |
| **分類** | F. UI 框架 |
| **層級** | InterfaceAdapters (VM) + Presentation (Page) |
| **來源專案** | A1-110-P (TrunRoll) |

### 檔案清單

| 檔案 | 層級 | 用途 |
|------|------|------|
| `RobotControlPageViewModel.cs` | InterfaceAdapters/ViewModels | Robot 控制 VM (1237 行) |
| `ManualControlViewModel_Simple.cs` | InterfaceAdapters/ViewModels | 簡化版手動控制 VM (837 行) |
| `RobotControlPage.xaml` | Presentation/Pages | Robot 控制頁面 (505 行) |
| `RobotControlPage.xaml.cs` | Presentation/Pages | Code-behind + JogDistanceConverter |
| `RobotControlPageSimple.xaml` | Presentation/Pages | 簡化版 Robot 控制頁 (540 行) |
| `RobotControlPageSimple.xaml.cs` | Presentation/Pages | Code-behind（空） |

### 依賴模組
- MOD-B01 (Robot 動作控制)
- MOD-B03 (Robot 點位同步)
- MOD-F01 (MVVM 基底)

### 提供能力
- Jog 十字鍵控制 (X/Y/Z/U 軸)
- 速度選擇 (Low/Mid/High)
- 點位 DataGrid（顯示 P0~P99，含 XYZUVW）
- Teach / Go / Jump 操作
- Motor ON/OFF 切換
- 當前位置即時顯示
- Auto Run（自動執行 IO + 動作序列）

### 標籤
`#Robot` `#頁面` `#Jog` `#點位` `#手動控制`

---

*此檔案屬於 module-registry，請搭配 INDEX.md 一起閱讀*
