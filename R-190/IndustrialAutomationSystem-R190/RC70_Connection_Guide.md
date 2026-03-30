# Epson RC70 連接設定指南

## 概述
您的工業自動化系統現在已經整合了 Epson RC70 機器人的完整連接功能，使用官方的 RCAPINet.dll API。

## 🎯 功能特點

### ✅ 已實作功能
- ✅ 使用官方 RCAPINet.dll API 進行連接
- ✅ 完整的錯誤處理和例外管理  
- ✅ 事件系統支持（任務完成通知等）
- ✅ 位置控制和移動命令
- ✅ 取料和放料操作
- ✅ 回原點功能
- ✅ 馬達控制
- ✅ 速度設定
- ✅ 點動功能
- ✅ 狀態監控
- ✅ SPEL+ 變數讀寫

### 🔄 控制流程
系統使用基於 SPEL+ 程式的控制方式：
1. 透過變數設置參數（位置、速度等）
2. 執行對應的 SPEL+ 任務函數
3. 監聽任務完成事件
4. 讀取結果變數

## 📋 前置需求

### 1. RC70 控制器設定
確保您的 RC70 控制器已正確安裝和配置：

```
必要檔案路徑：
C:\EpsonRC70\exe\RCAPINet.dll        ✅ 已引用
C:\EpsonRC70\Projects\API_Demos\demo1\demo1.sprj  ← 需要確認
```

### 2. SPEL+ 項目文件
系統預設使用以下項目文件：
```
c:\EpsonRC70\Projects\API_Demos\demo1\demo1.sprj
```

如果您的項目文件在不同位置，請修改 `appsettings.json`：
```json
{
  "DeviceSettings": {
    "EpsonRobot": {
      "ProjectPath": "您的項目文件路徑.sprj",
      "UseRCAPINet": true
    }
  }
}
```

### 3. SPEL+ 程式要求
您的 SPEL+ 項目需要包含以下函數和變數：

#### 主要函數
- `main` - 回原點操作
- `main1` - 移動到指定位置
- `main2` - 取料操作  
- `main3` - 放料操作
- `main4` - 點動操作
- `main5` - 馬達控制

#### 必要變數
```spel
' 位置控制變數
Real CurrentX, CurrentY, CurrentZ, CurrentU, CurrentV, CurrentW
Real TargetX, TargetY, TargetZ, TargetU, TargetV, TargetW

' 操作變數
Real RobotSpeed
String JogAxis
Real JogDistance
Boolean MotorState

' 系統變數
Integer g_CycleCount, g_CyclesToRun, g_EventNumber
```

## 🔧 連接測試步驟

### 1. 檢查系統狀態
啟動應用程式後，檢查日誌輸出：
```
✅ 正常: "正在使用 RCAPINet 連接到 RC70 機器人控制器"
✅ 正常: "RC70 機器人控制器連接成功"
❌ 錯誤: 如看到 SpelException 或其他錯誤訊息
```

### 2. 手動測試連接
在 UI 中點擊"手臂控制"頁面：
- 連接狀態應顯示為綠色
- 連接按鈕應顯示"斷線"而非"連線"

### 3. 功能測試
嘗試以下操作：
1. **位置設定** - 在目標位置輸入 X, Y, Z 值
2. **移動測試** - 點擊"移動到目標位置"
3. **回原點** - 點擊"回原點"按鈕
4. **馬達控制** - 切換馬達開關

## 🚨 常見問題和解決方案

### 問題1: 連接失敗 - 找不到項目文件
**錯誤訊息**: `RC70 連接失敗: 找不到指定的項目文件`

**解決方案**:
1. 確認項目文件路徑是否正確
2. 檢查檔案權限
3. 修改 `appsettings.json` 中的 `ProjectPath`

### 問題2: SpelException - 初始化失敗
**錯誤訊息**: `RC70 連接失敗: Spel initialization failed`

**解決方案**:
1. 檢查 RC70 控制器是否開機和連接
2. 確認 RCAPINet.dll 版本相容性
3. 檢查 Windows 防火牆設定

### 問題3: 任務執行失敗
**錯誤訊息**: `機器人移動失敗: 任務執行錯誤`

**解決方案**:
1. 檢查 SPEL+ 程式是否包含對應的函數
2. 確認機器人在手動模式或程式模式
3. 檢查機器人馬達是否已開啟

### 問題4: 變數讀寫失敗
**錯誤訊息**: `無法讀取機器人位置變數`

**解決方案**:
1. 確認 SPEL+ 程式中定義了相關變數
2. 檢查變數名稱是否匹配
3. 確保變數已正確初始化

## 🛠️ 進階設定

### 自訂 SPEL+ 程式
您可以根據需要修改 SPEL+ 程式來支援更複雜的操作：

```spel
Function main
    ' 回原點程式
    Home
Fend

Function main1
    ' 移動程式
    Real x, y, z, u, v, w
    x = TargetX
    y = TargetY  
    z = TargetZ
    u = TargetU
    v = TargetV
    w = TargetW
    
    Go Pallet(x, y, z, u, v, w)
Fend

Function main2
    ' 取料程式
    Real x, y, z
    x = PickX
    y = PickY
    z = PickZ
    
    ' 移動到取料位置
    Go Pallet(x, y, z, 0, 0, 0)
    
    ' 控制氣缸或吸盤
    On 1
    Wait 0.5
Fend
```

### 客製化變數映射
如果您的 SPEL+ 程式使用不同的變數名稱，可以修改控制器程式：

```csharp
// 在 EpsonRC70ApiController.cs 中修改變數名稱
var currentX = _spel.GetVar("您的X位置變數名稱");
var currentY = _spel.GetVar("您的Y位置變數名稱");
```

## 📊 監控和日誌

系統提供詳細的日誌記錄：
- **連接狀態** - 連接/斷線事件
- **命令執行** - 每個機器人命令的執行狀態
- **錯誤處理** - 詳細的錯誤訊息和堆疊追蹤
- **事件通知** - SPEL+ 事件（如任務完成）

### 日誌等級配置
在 `appsettings.json` 中調整日誌等級：
```json
{
  "Logging": {
    "LogLevel": {
      "IndustrialAutomation.Infrastructure.Controllers.EpsonRC70ApiController": "Debug"
    }
  }
}
```

## 🔄 更新和維護

### 定期檢查項目
1. **RCAPINet.dll 版本** - 檢查是否有官方更新
2. **項目文件備份** - 定期備份您的 SPEL+ 項目
3. **連接穩定性** - 監控連接失敗率
4. **性能監控** - 追蹤命令執行時間

### 故障排除工具
系統提供多種診斷功能：
- 連接狀態檢查
- 變數值監控
- 事件日誌記錄
- 錯誤統計分析

## 📞 技術支援

如果遇到問題，請提供以下資訊：
1. 錯誤日誌的完整輸出
2. RC70 控制器型號和版本
3. SPEL+ 項目文件內容
4. 系統配置資訊

---

## 🎉 恭喜！

您的 RC70 機器人連接系統已經準備就緒！現在可以：
- ✅ 透過 UI 控制機器人移動
- ✅ 監控機器人狀態
- ✅ 執行自動化任務
- ✅ 整合到工作流程中

請確保按照本指南完成所有設定步驟，然後開始使用您的自動化系統！