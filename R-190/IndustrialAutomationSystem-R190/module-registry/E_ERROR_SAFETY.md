# E. 錯誤處理與安全模組群

> **模組數量**: 2
> **職責**: 統一錯誤碼管理、安全聯鎖監控

---

## MOD-E01: 錯誤碼系統

| 欄位 | 內容 |
|------|------|
| **模組 ID** | MOD-E01 |
| **分類** | E. 錯誤安全 |
| **層級** | Application (Service) |
| **來源專案** | A1-110-P (TrunRoll) |

### 檔案清單

| 檔案 | 層級 | 用途 |
|------|------|------|
| `ErrorCodeService.cs` | Application/Services | 錯誤碼字典與查詢服務 (175 行) |

### 依賴模組
- 無（獨立模組）

### 提供能力
- 靜態錯誤碼字典（code → 描述 + 解決方案）
- 錯誤碼查詢
- 錯誤碼分類

### 錯誤碼範圍
```
1000~1099: Safety（安全相關）
1100~1199: PLC IO（PLC 輸入輸出）
1200~1299: Robot IO（機器人 IO）
1300~1399: Laser（雷射檢測）
1400~1499: Barcode（條碼掃描）
1500~1599: RC70/PLC Connection（連線）
1600~1699: Workflow（工序流程）
1700~1799: Robot（機器人動作）
```

### 替換指引
| 場景 | 說明 |
|------|------|
| 新增錯誤碼 | 在字典中新增 entry |
| 多語系 | 擴展字典結構加入語系欄位 |
| 持久化 | 改為從 JSON/DB 讀取錯誤碼定義 |

### 標籤
`#錯誤碼` `#ErrorCode` `#診斷` `#通用`

---

## MOD-E02: 安全監控（UL 聯鎖）

| 欄位 | 內容 |
|------|------|
| **模組 ID** | MOD-E02 |
| **分類** | E. 錯誤安全 |
| **層級** | Application (Service) |
| **來源專案** | A1-110-P (TrunRoll) |

### 檔案清單

| 檔案 | 層級 | 用途 |
|------|------|------|
| `SafetyMonitorService.cs` | Application/Services | 安全監控服務 (405 行) |

### 依賴模組
- MOD-A01 (Robot 連線 — IEpsonRobotController)
- MOD-A02 (PLC 連線 — IPlcController)

### 提供能力
- 安全門監控（PLC IN4 信號，50ms 輪詢）
- 門開啟 → 自動觸發 Emergency Stop
- 三色燈控制（Red/Yellow/Green + Buzzer）
- 安全狀態機：Idle → Standby → Running → EmergencyStop → Error
- 手動 Reset 復歸
- 事件通知：SafetyStateChanged、EmergencyStopTriggered

### 安全 IO 配置
```csharp
DoorSignalInputAddress = 3;        // PLC DI3 (門檢信號)
SafetyModuleOutputBit = 16;        // 安全模組輸出
RedLightOutputBit = 1;             // 紅燈
GreenLightOutputBit = 2;           // 綠燈
YellowLightOutputBit = 3;          // 黃燈
BuzzerOutputBit = 0;               // 蜂鳴器
```

### 狀態機轉換
```
Idle ──StartMonitoring──→ Standby
Standby ──SetRunning──→ Running
Running ──DoorOpen──→ EmergencyStop
EmergencyStop ──ManualReset──→ Standby
Any ──Error──→ Error ──Reset──→ Idle
```

### 替換指引
| 場景 | 說明 |
|------|------|
| 不同安全信號地址 | 修改 IO 常數 |
| 多安全門 | 擴展為多點監控 |
| 不需 UL 認證 | 可簡化為只監控不自動停機 |
| 增加光柵 | 新增光柵信號輸入判斷 |

### 標籤
`#安全` `#UL` `#聯鎖` `#Emergency` `#門檢` `#三色燈`

---

*此檔案屬於 module-registry，請搭配 INDEX.md 一起閱讀*
