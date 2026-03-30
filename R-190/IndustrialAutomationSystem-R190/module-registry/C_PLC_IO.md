# C. PLC IO 控制模組群

> **模組數量**: 2
> **職責**: PLC 數位 IO 讀寫映射、輸送帶進出料 Handshake

---

## MOD-C01: PLC IO 讀寫映射

| 欄位 | 內容 |
|------|------|
| **模組 ID** | MOD-C01 |
| **分類** | C. PLC IO |
| **層級** | InterfaceAdapters (ViewModel) |
| **來源專案** | A1-110-P (TrunRoll) |

### 檔案清單

| 檔案 | 層級 | 用途 |
|------|------|------|
| `IoControlPageViewModel.cs` | InterfaceAdapters/ViewModels | PLC IO 控制頁面 VM (1138 行) |

### 依賴模組
- MOD-A02 (PLC 連線 — SimplePlcController)
- MOD-F01 (MVVM 基底 — RelayCommand)

### 提供能力
- 33 點 DI 輸入即時讀取（EM 暫存器 hex → 單 bit 解析）
- 32 點 DO 輸出控制
- Conveyor Handshake IO 專用控制
- Robot IO 狀態顯示（IN0~IN4, OUT0~OUT3）
- 輪詢模式（500ms 週期）
- 公開方法 `SetOutputAsync(bit, value)` / `GetInputAsync(bit)`

### IO 映射方式
```csharp
// 讀取 EM5100 (16-bit hex) → 解析各 bit
var result = await _plcController.ReadEmWordHexStringAsync("EM5100");
// bit 0 = IN0, bit 1 = IN1, ...
bool in0 = (hexValue & 0x0001) != 0;
```

### 替換指引
| 場景 | 說明 |
|------|------|
| 改 IO 點數 | 修改 EM 地址範圍和 bit 解析邏輯 |
| 換 PLC 品牌 | 只要 MOD-A02 有對應 Implementation 即可 |

### 標籤
`#PLC` `#IO` `#DI` `#DO` `#EM暫存器` `#bit解析`

---

## MOD-C02: Conveyor Handshake

| 欄位 | 內容 |
|------|------|
| **模組 ID** | MOD-C02 |
| **分類** | C. PLC IO |
| **層級** | InterfaceAdapters (Service) |
| **來源專案** | A1-110-P (TrunRoll) |

### 檔案清單

| 檔案 | 層級 | 用途 |
|------|------|------|
| `InfeedOutfeedService.cs` | InterfaceAdapters/Services | 進出料 Handshake 服務 (737 行) |

### 依賴模組
- MOD-A02 (PLC 連線)
- MOD-C01 (IO 讀寫 — SetOutputAsync / GetInputAsync)

### 提供能力
- Infeed（進料）流程：Lift 升降 + Block 擋板 + 輸送帶啟停
- Outfeed（出料）流程：同上反向
- Handshake 信號等待（IN 到位確認）
- 暫停/恢復控制
- 錯誤重試機制
- Timeout 保護

### Conveyor IO 對照
```
進料側：
  OUT8: Lift 升      IN8: Lift 到位上
  OUT9: Block 開     IN9: Block 開到位
  OUT10: 輸送帶 RUN  IN10: 載盤到位

出料側：
  OUT11: Lift 降     IN11: Lift 到位下
  OUT12: Block 開    IN12: Block 開到位
  OUT13: 輸送帶 RUN  IN13: 載盤離開
```

### 替換指引
| 場景 | 說明 |
|------|------|
| IO 地址不同 | 修改 OUT/IN 編號常數 |
| 不需要 Lift/Block | 刪除對應步驟，保留輸送帶啟停 |
| 單向（只有進料或出料） | 只使用 Infeed 或 Outfeed 方法 |

### 標籤
`#PLC` `#Conveyor` `#Handshake` `#進料` `#出料` `#Lift` `#Block`

---

*此檔案屬於 module-registry，請搭配 INDEX.md 一起閱讀*
