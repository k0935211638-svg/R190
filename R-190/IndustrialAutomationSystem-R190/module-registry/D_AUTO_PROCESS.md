# D. 自動流程模組群

> **模組數量**: 3
> **職責**: 自動循環流程、工序執行、雷射檢測

---

## MOD-D01: TrunRoll 翻滾工序

| 欄位 | 內容 |
|------|------|
| **模組 ID** | MOD-D01 |
| **分類** | D. 自動流程 |
| **層級** | Application (Service) + SPEL+ |
| **來源專案** | A1-110-P (TrunRoll) |
| **專案特定** | `[專用:A1-110-P]` — 工序邏輯為專案特定，但架構可復用 |

### 檔案清單

| 檔案 | 層級 | 用途 |
|------|------|------|
| `RobotConnectionService.cs` | Application/Services | `ExecuteTrunrollAsync()` 方法 (在 1528 行檔案中) |
| `Main.prg` | SPEL+ (RC70) | `TrunRollWithLaser` 函式 — 含 IO 驗證、翻滾動作、雷射等待 |

### 依賴模組
- MOD-B01 (Robot 動作控制)
- MOD-B02 (Robot IO — 夾爪/旋轉)
- MOD-C01 (PLC IO — Module 定位信號)

### 提供能力
- 三模組 (M1/M2/M3) 翻滾校正工序
- 每模組流程：Pick → 翻轉 → Place → 等待雷射 → 讀結果
- IO 驗證（每步驟前確認 IN 狀態）
- 錯誤復歸子程式（Reset / Cancel）
- C# ↔ SPEL+ 訊息協定（TCP 命令 + 回應等待）

### SPEL+ TrunRollWithLaser 流程
```
1. Go SafeZ
2. For each Module (1~3):
   a. Go Pick{n}      ← 取料位
   b. 驗證 IO (IN0~IN4)
   c. Gripper Close (OUT1 ON)
   d. Wait IN1 (夾爪閉感測)
   e. Go PickTurn{n}   ← 翻轉位
   f. Rotate ON (OUT2 ON)
   g. Wait IN3 (旋轉到位)
   h. Go PickDown{n}   ← 放料位
   i. Gripper Open (OUT0 ON)
   j. Wait IN0 (夾爪開感測)
   k. Send "laser_ready" → C#
   l. Wait C# "laser_done" 或 "laser_ng"
3. Go SafeZ
4. Send "trunroll_done"
```

### 替換指引
| 場景 | 說明 |
|------|------|
| 模組數量不同 | 修改 SPEL+ 迴圈次數，調整點位 |
| 不需要雷射 | 使用 `TrunRoll`（無雷射版本） |
| 換其他工序 | 保留架構（C# ↔ SPEL+ 訊息協定），替換動作內容 |

### 標籤
`#工序` `#TrunRoll` `#翻滾` `#雷射` `#SPEL+` `#專用`

---

## MOD-D02: Auto Cycle 循環管理

| 欄位 | 內容 |
|------|------|
| **模組 ID** | MOD-D02 |
| **分類** | D. 自動流程 |
| **層級** | InterfaceAdapters (ViewModel) |
| **來源專案** | A1-110-P (TrunRoll) |

### 檔案清單

| 檔案 | 層級 | 用途 |
|------|------|------|
| `TrunRollLaserViewModel.cs` | InterfaceAdapters/ViewModels | 自動循環主控 VM (1795 行) |
| `AutoProcessPageViewModel.cs` | InterfaceAdapters/ViewModels | 備用自動流程 VM (714 行) |

### 依賴模組
- MOD-D01 (TrunRoll 工序)
- MOD-D03 (雷射檢平)
- MOD-A03 (Barcode Scanner)
- MOD-G01 (EAP API)
- MOD-C02 (Conveyor Handshake)
- MOD-E02 (安全監控)
- MOD-F01 (MVVM 基底)

### 提供能力
- Auto Cycle 啟動 / 停止 / 暫停
- 完整單 Cycle 流程編排：
  1. Infeed 進料
  2. Barcode 掃碼
  3. EAP Verify → Start
  4. TrunRoll 工序
  5. 雷射檢平判定
  6. EAP End
  7. Outfeed 出料
- Cycle 計數與狀態追蹤
- NG 處理對話框（重檢 / 確認 NG）
- Robot IO Error 對話框
- Log 即時記錄

### Auto Cycle 狀態機
```
Idle → Starting → Running → (Paused) → Completing → Idle
                     ↓
                   Error → Reset → Idle
```

### 替換指引
| 場景 | 說明 |
|------|------|
| 不同工序 | 替換步驟 4 的 TrunRoll 為新工序 |
| 不需 EAP | 移除步驟 3、6 |
| 不需 Conveyor | 移除步驟 1、7 |

### 標籤
`#自動循環` `#Cycle` `#流程編排` `#狀態機`

---

## MOD-D03: 雷射檢平服務

| 欄位 | 內容 |
|------|------|
| **模組 ID** | MOD-D03 |
| **分類** | D. 自動流程 |
| **層級** | InterfaceAdapters (Service) |
| **來源專案** | A1-110-P (TrunRoll) |

### 檔案清單

| 檔案 | 層級 | 用途 |
|------|------|------|
| `LaserCheckService.cs` | InterfaceAdapters/Services | 雷射檢平邏輯 (含 Result 類別) |

### 依賴模組
- MOD-A02 (PLC 連線 — SimplePlcController 讀取 EM 暫存器)

### 提供能力
- 讀取雷射感測值（PLC EM5301 暫存器）
- 兩點比較判定（差值 vs 容許值）
- 穩定延遲（等待雷射值穩定後讀取）
- 單模組完整檢平流程（讀兩點 → 比較 → 回傳結果）
- 結果資料結構：`LaserCheckResult`（OK/NG、差值、時間戳）

### 關鍵參數
```csharp
ToleranceValue = 100;          // 容許差值
StabilizeDelaySeconds = 0.5;   // 穩定等待秒數
LASER_EM_ADDRESS = "EM5301";   // PLC 雷射值暫存器
```

### 替換指引
| 場景 | 說明 |
|------|------|
| 換雷射型號 | 改 EM 地址和讀值格式 |
| 改容許值 | 調整 `ToleranceValue` |
| 多點檢測 | 擴展為 N 點比較 |

### 標籤
`#雷射` `#檢平` `#品質檢測` `#Tolerance`

---

*此檔案屬於 module-registry，請搭配 INDEX.md 一起閱讀*
