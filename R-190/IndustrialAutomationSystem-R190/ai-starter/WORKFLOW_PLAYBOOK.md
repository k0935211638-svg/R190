# WORKFLOW_PLAYBOOK.md — 工作流程手冊

> **版本**: v1.0
> **適用範圍**: 通用（所有專案）
> **目的**: 定義常見開發任務的標準流程

---

## 1. 新增功能流程

### 1.1 標準功能開發流程

```
┌─────────────────────────────────────────────────────────┐
│  1. 需求釐清                                              │
│     ↓                                                    │
│  2. Domain 模型（如需要）                                  │
│     ↓                                                    │
│  3. Application 介面 + UseCase                           │
│     ↓                                                    │
│  4. Infrastructure 實作                                   │
│     ↓                                                    │
│  5. Presentation ViewModel 綁定                          │
│     ↓                                                    │
│  6. View UI                                              │
│     ↓                                                    │
│  7. 測試驗證                                              │
└─────────────────────────────────────────────────────────┘
```

### 1.2 詳細步驟說明

#### Step 1: 需求釐清
- 確認功能範圍
- 確認影響的設備/模組
- 確認是否涉及安全相關邏輯
- 確認 Log 輸出需求

#### Step 2: Domain 模型
- 新增/修改 Entities（如需要）
- 新增/修改 Enums（如需要）
- **不涉及任何 IO 操作**

#### Step 3: Application 介面 + UseCase
- 定義介面（如 `INewDevice.cs`）
- 定義事件參數（如 `NewDeviceEventArgs.cs`）
- 實作 UseCase 流程編排

#### Step 4: Infrastructure 實作
- 實作 Application 定義的介面
- 實作通訊協定
- 實作錯誤轉換（使用 PlcErrorDefinitions）

#### Step 5: ViewModel 綁定
- 新增 Command
- 新增狀態屬性
- 訂閱事件
- 實作 UI 邏輯

#### Step 6: View UI
- 新增 XAML 元件
- 綁定 ViewModel 屬性
- 設定樣式

#### Step 7: 測試驗證
- 正常流程測試
- 異常流程測試
- Log 輸出驗證

---

## 2. 修 Bug 流程

### 2.1 標準修 Bug 流程

```
┌─────────────────────────────────────────────────────────┐
│  1. 確認錯誤碼/Log                                        │
│     ↓                                                    │
│  2. 定位問題層                                            │
│     ↓                                                    │
│  3. 分析根因                                              │
│     ↓                                                    │
│  4. 最小改動修復                                          │
│     ↓                                                    │
│  5. 驗證 Log 輸出                                         │
│     ↓                                                    │
│  6. 回歸測試                                              │
└─────────────────────────────────────────────────────────┘
```

### 2.2 詳細步驟說明

#### Step 1: 確認錯誤碼/Log
```
錯誤訊息範例：
[10:30:45] E[1003](Connection lost) - PLC (192.168.0.100)

解析：
- 錯誤碼：1003
- 類別：Connection Errors（1000-1099）
- 嚴重等級：Critical（會暫停 Auto Cycle）
- 附加資訊：PLC IP 192.168.0.100
```

#### Step 2: 定位問題層

| 錯誤類型 | 可能的問題層 |
|----------|-------------|
| 連線錯誤（1000-1099） | Infrastructure（通訊） |
| 通訊錯誤（1100-1199） | Infrastructure（協定解析） |
| 安全錯誤（1600-1699） | Application（互鎖邏輯）或 Infrastructure（訊號讀取） |
| UI 異常 | Presentation（ViewModel/View） |
| 流程錯誤 | Application（UseCase） |

#### Step 3: 分析根因
- 檢查相關程式碼
- 確認輸入/輸出
- 確認狀態變化
- 確認執行緒問題

#### Step 4: 最小改動修復
- **只修問題本身**
- 不「順便」重構
- 不改動其他功能

#### Step 5: 驗證 Log 輸出
- 確認錯誤訊息正確
- 確認修復後正常 Log

#### Step 6: 回歸測試
- 測試修復的功能
- 測試相關功能未受影響

---

## 3. 新增錯誤碼流程

### 3.1 標準流程

```
┌─────────────────────────────────────────────────────────┐
│  1. 確認錯誤碼範圍                                        │
│     ↓                                                    │
│  2. 新增常數定義                                          │
│     ↓                                                    │
│  3. 新增 ErrorTable 描述                                  │
│     ↓                                                    │
│  4. 新增 GetErrorCodeName case                           │
│     ↓                                                    │
│  5. 驗證                                                  │
└─────────────────────────────────────────────────────────┘
```

### 3.2 詳細步驟

#### Step 1: 確認錯誤碼範圍

| 範圍 | 類別 | 說明 |
|------|------|------|
| 1000-1099 | Connection Errors | 連線問題 |
| 1100-1199 | Communication Errors | 通訊問題 |
| 1200-1299 | Heartbeat/Monitoring | 監控問題 |
| 1300-1399 | Read Errors | 讀取問題 |
| 1400-1499 | Write Errors | 寫入問題 |
| 1500-1599 | I/O Errors | IO 問題 |
| 1600-1699 | **Safety Errors** | 安全問題（Critical） |
| 1700-1799 | Conveyor Errors | 輸送帶問題 |
| 1800-1899 | Cylinder Errors | 氣壓缸問題 |
| 1900-1999 | Other Errors | 其他 |

#### Step 2: 新增常數定義

```csharp
// PlcErrorDefinitions.cs - 在對應區域新增
public const int NEW_ERROR_NAME = 1xxx;
```

#### Step 3: 新增 ErrorTable 描述

```csharp
// PlcErrorDefinitions.cs - ErrorTable
{ NEW_ERROR_NAME, ("English description", "Chinese description", PlcErrorSeverity.Error) },
```

#### Step 4: 新增 GetErrorCodeName case

```csharp
// PlcErrorDefinitions.cs - GetErrorCodeName()
case NEW_ERROR_NAME: return "NEW_ERROR_NAME";
```

#### Step 5: 驗證

```csharp
// 確認以下都正確
PlcErrorDefinitions.GetErrorDescription(1xxx);  // 應回傳描述
PlcErrorDefinitions.GetErrorSeverity(1xxx);     // 應回傳嚴重等級
PlcErrorDefinitions.FormatErrorLog(1xxx);       // 應回傳 E[1xxx](...)
PlcErrorDefinitions.GetErrorCodeName(1xxx);     // 應回傳 "NEW_ERROR_NAME"
```

---

## 4. 新增/修改 Log 流程

### 4.1 標準流程

```
┌─────────────────────────────────────────────────────────┐
│  1. 確認 Log 類型                                         │
│     ↓                                                    │
│  2. 確認 Log 內容                                         │
│     ↓                                                    │
│  3. 確認 Log 位置                                         │
│     ↓                                                    │
│  4. 實作 Log 輸出                                         │
│     ↓                                                    │
│  5. 驗證輸出格式                                          │
└─────────────────────────────────────────────────────────┘
```

### 4.2 詳細步驟

#### Step 1: 確認 Log 類型

| 類型 | 格式 | 使用時機 |
|------|------|----------|
| 成功 | `[OK]message` | 操作成功完成 |
| 失敗 | `[FAIL]message` | 操作失敗 |
| 錯誤碼 | `E[code](desc)` | 系統錯誤（使用 PlcErrorDefinitions） |
| 進度 | `>>> message` | 狀態更新、等待中 |
| 設備 | `[Device] message` | 設備專屬訊息 |
| 阻擋 | `X message` | 操作被阻擋 |

#### Step 2: 確認 Log 內容

**必須包含**：
- 操作結果（成功/失敗）
- 關鍵參數（目標值、實際值、設備 ID）
- 失敗時的錯誤原因

**範例**：
```
✅ 好：[OK] Screw 1: 0.85 Nm (Target: 0.80 Nm) - OK
✅ 好：[FAIL]Connection timeout - PLC (192.168.0.100:9600)
✅ 好：>>> [Cycle #1] Step 3/8: Waiting for robot ready...

❌ 差：[OK] 完成
❌ 差：[FAIL] 錯誤
❌ 差：>>> 等待中
```

#### Step 3: 確認 Log 位置

| 操作類型 | Log 位置 |
|----------|----------|
| 設備通訊 | Infrastructure 層 |
| 流程步驟 | Application UseCase |
| UI 操作回饋 | ViewModel |
| 錯誤事件 | 事件處理器 |

#### Step 4: 實作 Log 輸出

```csharp
// 成功訊息
UpdateStatus("[OK]PLC connected successfully");

// 失敗訊息
UpdateStatus($"[FAIL]Connection timeout - {deviceName} ({ipAddress})");

// 錯誤碼（使用 PlcErrorDefinitions）
UpdateStatus(PlcErrorDefinitions.FormatErrorLog(errorCode, additionalInfo));
// 輸出：E[1003](Connection lost) - PLC (192.168.0.100)

// 進度訊息
UpdateStatus($">>> [Cycle #{cycleNumber}] Step {step}/{total}: {description}");

// 設備訊息
UpdateStatus($"[{deviceName}] {message}");
```

#### Step 5: 驗證輸出格式

- [ ] Log 顯示在 StatusWindow
- [ ] Log 格式符合規範
- [ ] Log 包含足夠的上下文資訊
- [ ] Log 寫入檔案（如有）

---

## 5. 發布打包流程

### 5.1 標準流程

```
┌─────────────────────────────────────────────────────────┐
│  1. 確認版本號                                            │
│     ↓                                                    │
│  2. 確認所有功能正常                                       │
│     ↓                                                    │
│  3. Visual Studio Publish                                │
│     ↓                                                    │
│  4. 複製依賴 DLL                                          │
│     ↓                                                    │
│  5. 測試發布版本                                          │
│     ↓                                                    │
│  6. 部署到目標機台                                        │
└─────────────────────────────────────────────────────────┘
```

### 5.2 詳細步驟

#### Step 1: 確認版本號
- 更新 AssemblyInfo.cs 版本號
- 更新 README 版本說明（如有）

#### Step 2: 確認所有功能正常
- 執行所有主要功能測試
- 確認無未修復的 Bug

#### Step 3: Visual Studio Publish
1. 右鍵專案 → Publish
2. 選擇「資料夾」模式
3. 設定 Configuration: Release
4. 設定 Target Framework: net48
5. 點擊 Publish

#### Step 4: 複製依賴 DLL
- 確認 Libraries/ 中的 DLL 已複製到輸出
- 確認第三方套件 DLL 已包含

#### Step 5: 測試發布版本
- 在乾淨環境測試
- 確認所有功能正常
- 確認 Log 輸出正確

#### Step 6: 部署到目標機台
- 複製整個發布資料夾
- 確認 .NET Framework 4.8 已安裝
- 測試連線設備

---

## 6. Code Review 檢查清單

### 6.1 架構檢查

- [ ] 是否遵循分層架構？
- [ ] 依賴方向是否正確？
- [ ] 業務邏輯是否放在正確的層？

### 6.2 錯誤處理檢查

- [ ] 是否使用 PlcErrorDefinitions 錯誤碼？
- [ ] 是否正確轉換例外？
- [ ] 是否記錄足夠的 Log？

### 6.3 安全檢查

- [ ] 是否影響互鎖邏輯？
- [ ] 是否影響安全相關功能？
- [ ] 是否有等待機器人狀態？

### 6.4 UI 檢查

- [ ] 是否在 UI Thread 更新？
- [ ] 按鈕啟用/禁用是否正確？
- [ ] Log 格式是否符合規範？

### 6.5 測試檢查

- [ ] 正常流程是否測試？
- [ ] 異常流程是否測試？
- [ ] 邊界條件是否測試？

---

## 7. 緊急修復流程

### 7.1 現場緊急修復

```
┌─────────────────────────────────────────────────────────┐
│  1. 確認問題現象                                          │
│     ↓                                                    │
│  2. 查看 Log 定位問題                                      │
│     ↓                                                    │
│  3. 評估影響範圍                                          │
│     ↓                                                    │
│  4. 最小改動修復（禁止大改）                                │
│     ↓                                                    │
│  5. 現場測試驗證                                          │
│     ↓                                                    │
│  6. 記錄修改內容                                          │
└─────────────────────────────────────────────────────────┘
```

### 7.2 注意事項

- **禁止**在現場進行大規模重構
- **禁止**修改與問題無關的程式碼
- **必須**記錄所有修改內容
- **必須**在修復後進行完整測試
- **必須**回報修改內容給開發團隊

---

*最後更新：2026-01-28*
