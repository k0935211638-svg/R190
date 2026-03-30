# A. 設備連線模組群

> **模組數量**: 4
> **職責**: 各類設備的通訊連線建立、斷線偵測、重連機制

---

## MOD-A01: Epson Robot TCP 連線

| 欄位 | 內容 |
|------|------|
| **模組 ID** | MOD-A01 |
| **分類** | A. 設備連線 |
| **層級** | Application (Interface) + Infrastructure (Implementation) |
| **來源專案** | A1-110-P (TrunRoll) |

### 檔案清單

| 檔案 | 層級 | 用途 |
|------|------|------|
| `IEpsonRobotController.cs` | Application/Interfaces | Robot 控制介面定義 |
| `EpsonRC70TcpController.cs` | Infrastructure/Controllers | TCP 實作（原生 Socket，Port 202/203/205） |
| `EpsonRC70ApiController.cs` | Infrastructure/Controllers | RC+ API 實作（RCAPINet DLL） |
| `EpsonRobotController.cs` | Infrastructure/Controllers | RC+ API 備用實作 |
| `EpsonRC70ProjectConnector.cs` | Infrastructure/Controllers | 專案連線器（含多軸移動） |

### 依賴模組
- MOD-H01 (Domain 模型 — Position, DeviceStatus, ActionResult)

### 提供能力
- TCP 三通道連線（Main 202, IO 203, Emergency 205）
- RC+ API 連線（透過 RCAPINet.dll）
- SPEL+ 命令發送與回應解析
- Motor ON/OFF、Home、Speed 設定
- 連線狀態查詢
- 斷線偵測

### 適用設備
- Epson T6-B602S SCARA (RC70 控制器)
- 其他 Epson RC70 系列機器人（4軸/6軸）

### 通訊協定
- TCP Socket，ASCII CSV 格式
- 命令格式：`cmd,param1,param2,...`
- 回應格式：`cmd_ok,data` 或 `cmd_err,message`

### 替換指引
| 場景 | 要改的檔案 | 說明 |
|------|-----------|------|
| 換其他 Epson 型號 | 不用改 | Interface 通用 |
| 換 FANUC Robot | 新增 `FanucTcpController.cs` 實作 `IEpsonRobotController`（建議改名為 `IRobotController`） |
| 換 ABB/KUKA | 同上，新增對應 Implementation |

### 搭配 SPEL+ 程式
- `Main.prg` — 主程式（Port 202 命令處理）
- `NetworkServer.prg` — IOServer (203) + EmergencyServer (205)

### 標籤
`#連線` `#Robot` `#TCP` `#Epson` `#RC70` `#SCARA`

---

## MOD-A02: Keyence PLC TCP 連線

| 欄位 | 內容 |
|------|------|
| **模組 ID** | MOD-A02 |
| **分類** | A. 設備連線 |
| **層級** | Application (Interface) + Infrastructure (Implementation) + InterfaceAdapters (簡化版) |
| **來源專案** | A1-110-P (TrunRoll) |

### 檔案清單

| 檔案 | 層級 | 用途 |
|------|------|------|
| `IPlcController.cs` | Application/Interfaces | PLC 控制介面定義 |
| `KeyencePlcController.cs` | Infrastructure/Controllers | Keyence ASCII TCP 實作 |
| `SimplePlcController.cs` | InterfaceAdapters/Controllers | 簡化版直接 TCP 實作（EM 暫存器） |

### 依賴模組
- MOD-H01 (Domain 模型 — DeviceStatus, ActionResult)

### 提供能力
- TCP 連線 (預設 Port 8501)
- ASCII 命令讀寫 DM/EM 暫存器
- DO 位元輸出控制
- DI 位元輸入讀取
- Word 讀寫 (16-bit)
- EM Word 讀寫（擴展暫存器）

### 適用設備
- Keyence KV-8000
- Keyence KV-7000 系列
- 其他支援 ASCII TCP 的 Keyence PLC

### 通訊協定
- TCP Socket，ASCII 命令
- 讀取：`RDS {address} {count}\r\n` → 回應 hex 值
- 寫入：`WRS {address} {count} {value}\r\n` → 回應 `OK`

### 替換指引
| 場景 | 要改的檔案 | 說明 |
|------|-----------|------|
| 換 Mitsubishi PLC | 新增 `MitsubishiPlcController.cs`，改用 MC Protocol |
| 換 Siemens PLC | 新增 `SiemensPlcController.cs`，改用 S7 Protocol |
| 換 Modbus 設備 | 新增 `ModbusPlcController.cs`，改用 Modbus TCP |

### 標籤
`#連線` `#PLC` `#TCP` `#Keyence` `#ASCII`

---

## MOD-A03: Barcode Scanner RS-232 連線

| 欄位 | 內容 |
|------|------|
| **模組 ID** | MOD-A03 |
| **分類** | A. 設備連線 |
| **層級** | Application (Service) |
| **來源專案** | A1-110-P (TrunRoll) |

### 檔案清單

| 檔案 | 層級 | 用途 |
|------|------|------|
| `BarcodeScannerService.cs` | Application/Services | Scanner RS-232 服務 |

### 依賴模組
- 無（獨立模組）

### 提供能力
- RS-232 串口連線 (115200, 8-N-1, DTR+RTS)
- 自動讀取掃碼結果（ReadLine 非同步迴圈）
- 觸發掃描命令（HoneyWell 3320g 格式）
- 等待掃碼（含 Timeout）
- 事件通知（BarcodeReceived / Connected / Disconnected）
- 可用 COM Port 列舉

### 適用設備
- HoneyWell 3320g
- 其他支援 RS-232 + CR/LF 結尾的掃碼器

### 替換指引
| 場景 | 要改的檔案 | 說明 |
|------|-----------|------|
| 換其他 RS-232 Scanner | 改 `TriggerScan()` 的觸發命令即可 |
| 換 USB HID Scanner | 需重寫為鍵盤輸入攔截模式 |

### 標籤
`#連線` `#Scanner` `#RS232` `#SerialPort` `#Barcode`

---

## MOD-A04: 連線管理（設備設定）

| 欄位 | 內容 |
|------|------|
| **模組 ID** | MOD-A04 |
| **分類** | A. 設備連線 |
| **層級** | Application (Interface) + Infrastructure (Service) |
| **來源專案** | A1-110-P (TrunRoll) |

### 檔案清單

| 檔案 | 層級 | 用途 |
|------|------|------|
| `IDeviceSettingsService.cs` | Application/Interfaces | 設備設定介面 + DTO |
| `DeviceSettingsService.cs` | Infrastructure/Services | 設定讀寫實作（appsettings.json） |
| `DeviceManagementUseCase.cs` | Application/UseCases | 設備連線編排 |

### 依賴模組
- MOD-A01 (Robot 連線)
- MOD-A02 (PLC 連線)
- MOD-A03 (Scanner 連線)
- MOD-H01 (Domain 模型)

### 提供能力
- 統一管理所有設備的 IP/Port/COM/Timeout 設定
- 設定持久化到 appsettings.json
- 全設備連線/斷線編排
- 設備狀態彙總查詢

### 替換指引
- 新增設備時：在 `IDeviceSettingsService.cs` 加入對應 Get/Update 方法
- 改用資料庫儲存設定：替換 `DeviceSettingsService.cs` 實作

### 標籤
`#連線` `#設定` `#管理` `#Config`

---

*此檔案屬於 module-registry，請搭配 INDEX.md 一起閱讀*
