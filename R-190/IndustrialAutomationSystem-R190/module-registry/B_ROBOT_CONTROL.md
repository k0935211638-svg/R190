# B. Robot 控制模組群

> **模組數量**: 3
> **職責**: 機器人動作控制、IO 控制、點位管理與同步

---

## MOD-B01: Robot 動作控制

| 欄位 | 內容 |
|------|------|
| **模組 ID** | MOD-B01 |
| **分類** | B. Robot 控制 |
| **層級** | Application (Service) + SPEL+ |
| **來源專案** | A1-110-P (TrunRoll) |

### 檔案清單

| 檔案 | 層級 | 用途 |
|------|------|------|
| `RobotConnectionService.cs` | Application/Services | Robot 連線與動作控制整合服務 (1528 行) |
| `Main.prg` | SPEL+ (RC70) | 主程式：命令接收、動作執行、TrunRoll 流程 |
| `AxisControl.prg` | SPEL+ (RC70) | 各軸控制：Jog、Joint、Home、Motor |

### 依賴模組
- MOD-A01 (Robot TCP 連線 — IEpsonRobotController)

### 提供能力
- Motor ON/OFF
- Home 歸零
- Speed 設定 (Low 10 / Mid 50 / High 100)
- Jog 各軸移動（增量式）
- Move to Point（PTP / Linear）
- 連線狀態管理與事件通知
- 執行 SPEL+ Function（透過 TCP 命令）

### RobotConnectionService 核心方法
```
ConnectAsync() / DisconnectAsync()
SetSpeedAsync(level)
JogAxisAsync(axis, distance)
ExecuteTrunrollAsync()         ← 觸發 TrunRoll 工序
SendCommandAsync(cmd, params)  ← 通用命令發送
```

### 適用設備
- Epson T6-B602S SCARA (4軸)
- 其他 Epson RC70 系列

### 替換指引
| 場景 | 說明 |
|------|------|
| 換 Robot 型號 | 修改 SPEL+ 程式的動作參數（速度/加速度/點位） |
| 換 Robot 品牌 | 重寫 RobotConnectionService 的命令格式 |

### 標籤
`#Robot` `#動作` `#SPEL+` `#控制` `#Jog` `#Motor`

---

## MOD-B02: Robot IO 控制

| 欄位 | 內容 |
|------|------|
| **模組 ID** | MOD-B02 |
| **分類** | B. Robot 控制 |
| **層級** | Application + InterfaceAdapters (VM) |
| **來源專案** | A1-110-P (TrunRoll) |

### 檔案清單

| 檔案 | 層級 | 用途 |
|------|------|------|
| `RobotIoControlViewModel.cs` | InterfaceAdapters/ViewModels | Robot IO 控制 ViewModel (465 行) |

### 依賴模組
- MOD-A01 (Robot 連線 — IEpsonRobotController)
- MOD-F01 (MVVM 基底 — RelayCommand)

### 提供能力
- Robot IN0~IN4 輸入狀態讀取與顯示
- Robot OUT0~OUT3 輸出控制
- Gripper 夾爪開/關快捷操作
- Rotate 旋轉 ON/OFF 快捷操作
- IO 狀態輪詢（定時刷新）

### Robot IO 對應表
```
IN0: 夾爪開（感測）    OUT0: 夾爪開
IN1: 夾爪閉（感測）    OUT1: 夾爪閉
IN2: 旋轉原位          OUT2: 旋轉 ON
IN3: 旋轉到位          OUT3: 旋轉 OFF
IN4: 有料（物料偵測）
```

### 標籤
`#Robot` `#IO` `#Gripper` `#Rotate` `#輸入` `#輸出`

---

## MOD-B03: Robot 點位同步

| 欄位 | 內容 |
|------|------|
| **模組 ID** | MOD-B03 |
| **分類** | B. Robot 控制 |
| **層級** | Application (Interface) + Infrastructure (Service) |
| **來源專案** | A1-110-P (TrunRoll) |

### 檔案清單

| 檔案 | 層級 | 用途 |
|------|------|------|
| `IPointSyncService.cs` | Application/Interfaces | 點位同步介面定義 |
| `PointSyncService.cs` | Infrastructure/Services | RC+ API 點位同步實作 (323 行) |

### 依賴模組
- MOD-A01 (Robot 連線)
- MOD-H01 (Domain — Position 模型)

### 提供能力
- C# ↔ RC70 雙向點位同步
- 讀取 RC70 所有點位 (P0~P99)
- 更新 RC70 點位
- Teach 教導當前位置
- Move to Point（移動到已存點位）
- 自動同步（Timer 定時刷新）
- 點位變更事件通知

### 標籤
`#Robot` `#點位` `#同步` `#Teach` `#RC70`

---

*此檔案屬於 module-registry，請搭配 INDEX.md 一起閱讀*
