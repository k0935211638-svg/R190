# TrunRoll 翻轉 + 雷射檢平 功能使用說明

## 📋 功能概述

此功能在原有的 TrunRoll 翻轉流程中，新增了雷射檢平檢測，用於確保每個模組的擺放位置正確。

### 核心流程

```
每輪流程：Home → PickDown → PickTurn → Pick → 雷射檢平（2點） → 判斷 → Home
```

- **模組1**：`Pick1` → `Pick1Laser1` → `Pick1Laser2` → 檢平判斷
- **模組2**：`Pick2` → `Pick2Laser1` → `Pick2Laser2` → 檢平判斷
- **模組3**：`Pick3` → `Pick3Laser1` → `Pick3Laser2` → 檢平判斷

---

## 🛠️ 前置準備

### 1. RC70 點位教導

您需要在 RC70 教導以下 **6 個雷射檢平點位**：

| 點位名稱       | 說明                     |
|----------------|--------------------------|
| `Pick1Laser1`  | 模組1 雷射檢平點1         |
| `Pick1Laser2`  | 模組1 雷射檢平點2         |
| `Pick2Laser1`  | 模組2 雷射檢平點1         |
| `Pick2Laser2`  | 模組2 雷射檢平點2         |
| `Pick3Laser1`  | 模組3 雷射檢平點1         |
| `Pick3Laser2`  | 模組3 雷射檢平點2         |

**教導建議**：
- 兩個檢平點應該在模組的兩端（例如：左側和右側）
- Z 軸高度建議與 `Pick1`/`Pick2`/`Pick3` 相同或稍高
- 確保雷射頭能夠正常照射到待測表面

### 2. 雷射感測器連接

- **雷射頭連接**：確保雷射距離感測器已連接到 PLC
- **PLC 地址**：`EM5301` (固定)
- **數值讀取**：C# 系統會透過 `SimplePlcController` 讀取 `EM5301` 的數值

### 3. 蜂鳴器配置

- **OUT1** = 蜂鳴器（對應 `EM5100` bit 0）
- RC70 會在檢平失敗時自動開啟蜂鳴器（`On 0`）
- 重新檢平時會自動關閉蜂鳴器（`Off 0`）

---

## 🎮 操作步驟

### 步驟 1：啟動系統

1. 啟動 C# IndustrialAutomationSystem 程式
2. 確認 RC70 已連接（主畫面顯示連接狀態）
3. 確認 PLC 已連接（192.168.10.98:8501）

### 步驟 2：進入翻轉檢平頁面

1. 在左側導航欄點選 **📏 翻轉檢平**
2. 進入 TrunRoll 雷射檢平頁面

### 步驟 3：設定參數

在 **⚙️ 參數設定** 區域：

- **容許誤差值**：
  - 預設值：`100` counts
  - 說明：兩個雷射點的數值差異如果小於等於此值，判定為 OK
  - 建議：先使用 `LaserDistanceSensorTest123` 測試實際的雷射數值範圍

- **雷射穩定時間**：
  - 預設值：`0.5` 秒
  - 說明：機器人移動到檢平點後，等待此時間讓雷射穩定再讀取數值
  - 範圍：0 ~ 5 秒

### 步驟 4：啟動流程

1. 點擊 **🚀 啟動流程** 按鈕
2. 系統會發送 `trunroll,with_laser` 命令給 RC70
3. RC70 開始執行翻轉 + 雷射檢平流程

### 步驟 5：監控狀態

在 **📊 當前狀態** 區域，您可以看到：

- **狀態**：當前流程狀態（啟動中、雷射檢平中、完成等）
- **當前模組**：正在檢平的模組編號（1、2、3）
- **雷射值1**：第一個檢平點的雷射數值
- **雷射值2**：第二個檢平點的雷射數值
- **差異值**：`|值1 - 值2|`
- **檢平結果**：顯示 OK 或 ERROR

---

## ⚠️ 錯誤處理

### 檢平失敗時

當差異值 > 容許誤差時：

1. **RC70 動作**：
   - 停在 `PickXLaser2` 位置
   - 開啟蜂鳴器（`On 0`）
   - 等待 C# 回應

2. **C# UI 顯示**：
   - 錯誤訊息：紅色框顯示「模組X 雷射檢平失敗 - 請調整擺放位置」
   - 狀態：「等待人員處理」
   - 蜂鳴器響起

3. **人員操作**：
   - 檢查模組擺放位置
   - 調整模組使其水平
   - 點擊 **🔄 重新檢平** 按鈕

4. **系統動作**：
   - 關閉蜂鳴器
   - 重新執行當前模組的雷射檢平（回到 `PickXLaser1`）
   - 重複檢平流程

### 手動關閉蜂鳴器

如果需要手動關閉蜂鳴器而不重新檢平：

1. 切換到 **🔌 IO控制** 頁面
2. 關閉 **OUT1 (蜂鳴器)**

---

## 📈 歷史記錄與日誌

### 檢平歷史記錄

在 **📈 檢平歷史記錄** 表格中，您可以看到：

| 欄位   | 說明                        |
|--------|-----------------------------|
| 時間   | 檢平時間 (HH:mm:ss)         |
| 模組   | 模組編號 (1/2/3)            |
| 值1    | 第一個點的雷射值             |
| 值2    | 第二個點的雷射值             |
| 差異   | 計算出的差異值               |
| 結果   | ✅ (OK) 或 ❌ (ERROR)       |
| 狀態   | 詳細狀態描述                 |

**功能**：
- 點擊 **清除** 按鈕可清空歷史記錄
- 最多保留最近 50 筆記錄

### 操作日誌

在 **📝 操作日誌** 區域，您可以看到：

- 所有操作步驟的時間戳記日誌
- RC70 回應訊息
- 雷射讀取數值
- 錯誤訊息

**功能**：
- 點擊 **清除** 按鈕可清空日誌
- 最多保留最近 100 筆日誌

---

## 🔧 技術細節

### 通訊協定

#### C# → RC70

```
命令: trunroll,with_laser
```

#### RC70 → C#

```
1. laser_ready,1,1        ← RC70 移動到 Pick1Laser1，等待 C# 讀取
   C# 讀取 EM5301 → 儲存值1
   C# 回應: laser_next

2. laser_ready,1,2        ← RC70 移動到 Pick1Laser2，等待 C# 讀取
   C# 讀取 EM5301 → 儲存值2
   C# 計算差異 → 判斷
   C# 回應: laser_ok 或 laser_error

3. 如果 laser_error:
   RC70: laser_error_wait,1  ← 等待人員處理
   C#: laser_retry           ← 重新檢平

4. trunroll_ok            ← 全部完成
```

### 檔案清單

#### 新增檔案

1. **LaserCheckService.cs**
   - 路徑：`src/IndustrialAutomation.Infrastructure/Services/LaserCheckService.cs`
   - 功能：雷射檢平服務，負責讀取 PLC EM5301 並進行檢平判斷

2. **TrunRollLaserViewModel.cs**
   - 路徑：`src/IndustrialAutomation.InterfaceAdapters/ViewModels/TrunRollLaserViewModel.cs`
   - 功能：UI ViewModel，處理 UI 邏輯和狀態管理

3. **TrunRollLaserPage.xaml**
   - 路徑：`src/IndustrialAutomation.Presentation/Pages/TrunRollLaserPage.xaml`
   - 功能：UI 頁面

4. **TrunRollLaserPage.xaml.cs**
   - 路徑：`src/IndustrialAutomation.Presentation/Pages/TrunRollLaserPage.xaml.cs`
   - 功能：UI Code-behind

#### 修改檔案

1. **Main.prg** (RC70)
   - 路徑：`C:\EpsonRC70\projects\trunroll1002\Main.prg`
   - 修改：
     - 新增 `TrunRollWithLaser` 函數
     - 修改 `trunroll` 命令處理邏輯，支援 `with_laser` 參數

2. **Program.cs**
   - 路徑：`src/IndustrialAutomation.Startup/Program.cs`
   - 修改：在 DI 容器註冊 `LaserCheckService`、`TrunRollLaserViewModel`、`TrunRollLaserPage`

3. **NavigationViewModel.cs**
   - 路徑：`src/IndustrialAutomation.InterfaceAdapters/ViewModels/NavigationViewModel.cs`
   - 修改：新增「翻轉檢平」導航項目

---

## 📝 測試建議

### 測試前準備

1. **測試雷射感測器**：
   ```bash
   # 使用 LaserDistanceSensorTest123 測試
   cd D:\LaserDistanceSensorTest123
   dotnet run
   ```
   - 選項 1：連續監看 CH0
   - 觀察 EM5301 的數值範圍
   - 根據實際數值調整容許誤差值

2. **測試容許誤差**：
   - 先設定較大的容許誤差（例如：500）
   - 觀察實際的差異值
   - 逐步調整到合適的範圍

### 測試流程

1. **正常流程測試**：
   - 確保模組擺放正確
   - 啟動流程
   - 確認三個模組都能通過檢平

2. **錯誤處理測試**：
   - 故意將某個模組放歪
   - 啟動流程
   - 確認系統能偵測到錯誤並開啟蜂鳴器
   - 調整模組後點擊「重新檢平」
   - 確認能夠重新檢平成功

3. **多次重試測試**：
   - 測試連續多次檢平失敗的情況
   - 確認系統能夠正確循環重試

---

## ❓ 常見問題

### Q1: 為什麼雷射值一直是 0？

**可能原因**：
- PLC 未連接（檢查 192.168.10.98:8501）
- 雷射感測器未連接到 PLC
- EM5301 地址配置錯誤

**解決方法**：
1. 使用 `LaserDistanceSensorTest123` 測試 PLC 連接
2. 檢查雷射感測器接線
3. 確認 PLC 程式中 EM5301 的配置

### Q2: 檢平一直失敗怎麼辦？

**可能原因**：
- 容許誤差設定過小
- 雷射點位教導不正確
- 模組表面不平整

**解決方法**：
1. 先將容許誤差設大（例如：500）
2. 觀察實際的差異值
3. 檢查兩個雷射點位是否在模組的兩端
4. 確認雷射頭能正常照射

### Q3: 蜂鳴器無法關閉？

**解決方法**：
- 方案1：點擊「重新檢平」按鈕（推薦）
- 方案2：切換到 IO控制頁面，手動關閉 OUT1

### Q4: RC70 沒有回應怎麼辦？

**檢查項目**：
1. RC70 連接狀態（主畫面）
2. RC70 程式是否正在運行
3. 檢查 RC70 的 Print 輸出（RC70 控制器螢幕）
4. 確認點位 `PickXLaserX` 已正確教導

---

## 🔄 版本資訊

- **版本**：1.0.0
- **建立日期**：2025-10-20
- **作者**：Claude Code
- **支援模組數**：3 個模組
- **雷射感測器**：1 個（PLC EM5301）

---

## 📞 技術支援

如有問題，請檢查：

1. **操作日誌**：查看詳細的錯誤訊息
2. **RC70 Print 輸出**：查看 RC70 的執行狀態
3. **PLC 連接狀態**：確認 PLC 通訊正常

---

**祝您使用愉快！** 🎉
