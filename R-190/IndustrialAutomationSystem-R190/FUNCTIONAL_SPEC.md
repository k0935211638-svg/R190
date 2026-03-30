# 功能說明書 — 工業自動化螺絲鎖付 / TrunRoll 檢平系統

> **版本**: v1.0
> **專案**: IndustrialAutomationSystem-trunroll
> **最後更新**: 2026-01-30

---

## 目錄

1. [系統概覽](#1-系統概覽)
2. [硬體架構](#2-硬體架構)
3. [連線功能](#3-連線功能)
4. [自動流程](#4-自動流程)
5. [手動操作](#5-手動操作)
6. [錯誤處理流程](#6-錯誤處理流程)
7. [UI 頁面說明](#7-ui-頁面說明)
8. [SPEL+ 機器人程式](#8-spel-機器人程式)

---

## 1. 系統概覽

### 1.1 專案目的

本系統為 **工業自動化 TrunRoll 翻轉 + 雷射檢平** 系統，主要功能：

1. **TrunRoll 翻轉作業**：機器人夾取模組 → 翻轉 → 放入治具，處理 3 個模組（M1/M2/M3）
2. **雷射檢平**：每個模組放置後，以 Keyence PLC 讀取雷射感測器進行兩點檢平
3. **MES/EAP 整合**：透過 EAP API 與中控系統進行 Station_Verify / Start / End 握手
4. **條碼掃描**：HoneyWell 3320g 條碼掃描器讀取載盤 Pallet ID
5. **安全監控**：門檢信號 (IN4) 聯鎖，UL 認證安全機制

### 1.2 技術棧

| 項目 | 說明 |
|------|------|
| 框架 | .NET 8.0 / WPF / MVVM |
| 架構 | Clean Architecture（5 層分離） |
| 機器人 | Epson T6-B602S (4 軸 SCARA)，RC70 控制器 |
| PLC | Keyence KV-8000，TCP ASCII 協議 |
| 雷射感測器 | 透過 PLC EM5301 地址讀取 |
| 條碼掃描器 | HoneyWell 3320g，RS-232 (115200, 8-N-1) |
| BBU | HANTAS ParaMon 工具監控 |

### 1.3 軟體分層

```
IndustrialAutomation.Startup/           # 啟動層（DI 組裝、進入點）
IndustrialAutomation.Presentation/      # 展示層（WPF View、XAML）
IndustrialAutomation.InterfaceAdapters/ # 介面適配器（ViewModel、Command）
IndustrialAutomation.Application/       # 應用服務（UseCase、介面、Service）
IndustrialAutomation.Infrastructure/    # 基礎設施（設備通訊實作）
IndustrialAutomation.Domain/            # 核心領域（模型、枚舉、值物件）
```

---

## 2. 硬體架構

### 2.1 系統連接圖

```
┌──────────────────────┐   TCP/202    ┌───────────────────┐
│  C# WPF Application  │ ←──────────→ │ Epson RC70 Robot  │
│  (192.168.0.101)     │   TCP/203    │ (192.168.0.100)   │
│                      │ ←──────────→ │   (IO 監控)        │
│                      │   TCP/205    │                   │
│                      │ ←──────────→ │   (緊急停止)       │
└──────────┬───────────┘              └───────────────────┘
           │                                    │
           │ TCP/8501                            │ 機械控制
           ▼                                    ▼
┌──────────────────────┐              ┌───────────────────┐
│  Keyence KV-8000 PLC │              │ 夾爪/旋轉氣壓缸    │
│  (192.168.10.102)    │              │ IN0~IN4 / OUT0~OUT3│
└──────────────────────┘              └───────────────────┘
           │
           │ EM5301
           ▼
┌──────────────────────┐
│  雷射位移感測器        │
│  (透過 PLC 讀值)      │
└──────────────────────┘
```

### 2.2 RC70 端口配置

| 端口 | 用途 | 處理位置 |
|------|------|----------|
| 202 | 主命令端口（機器人控制） | Main.prg 直接處理 |
| 203 | IO 監控端口 | NetworkServer.prg → IOServer (Task 66) |
| 205 | 緊急停止端口 | NetworkServer.prg → EmergencyServer (Task 67) |

### 2.3 機器人 IO 定義

| IO | 名稱 | 方向 | 說明 |
|----|------|------|------|
| IN0 (Sw(0)) | 夾爪開 | 輸入 | ON = 夾爪已開啟 |
| IN1 (Sw(1)) | 夾爪閉 | 輸入 | ON = 夾爪已夾緊 |
| IN2 (Sw(2)) | 旋轉原位 | 輸入 | ON = 旋轉氣壓缸在原位 |
| IN3 (Sw(3)) | 旋轉到位 | 輸入 | ON = 旋轉氣壓缸已到位 |
| IN4 (Sw(4)) | 有料檢知 | 輸入 | ON = 偵測到物料 |
| OUT0 (On/Off 0) | 夾爪開 | 輸出 | ON = 開啟夾爪 |
| OUT1 (On/Off 1) | 夾爪閉 | 輸出 | ON = 關閉夾爪 |
| OUT2 (On/Off 2) | 旋轉回原位 | 輸出 | ON = 旋轉回原位 |
| OUT3 (On/Off 3) | 旋轉到位 | 輸出 | ON = 旋轉到目標位 |

---

## 3. 連線功能

### 3.1 Epson RC70 機器人連線

**實作檔案**：
- 介面：`IEpsonRobotController.cs`（Application 層）
- TCP 實作：`EpsonRC70TcpController.cs`（Infrastructure 層）
- API 實作：`EpsonRC70ApiController.cs`（使用 RCAPINet.dll）
- 連線服務：`RobotConnectionService.cs`（Application 層）

**連線流程**：

```
使用者點擊「連線」
    ↓
RobotConnectionService.ConnectAsync()
    ↓
EpsonRC70TcpController.ConnectAsync("192.168.0.100", 202)
    ↓
建立 TCP 連線 → 啟動接收執行緒
    ↓
驗證連線（發送測試命令）
    ↓
連線成功 → 啟動位置輪詢（每 2 秒）
```

**TCP 命令格式**（C# → RC70）：
```
cmd,parameter1,parameter2,MX,MY,MZ,MU,HP
```

**支援的命令**：

| 命令 | 說明 | 範例 |
|------|------|------|
| `move` | 移動到絕對座標 | `move,,,100.5,200.3,-50.0,0.0,` |
| `getscrew` | 執行 AutoScrew 流程 | `getscrew,,,,,,,` |
| `trunroll` | 執行 TrunRoll 翻轉流程 | `trunroll,,,,,,,` |
| `getpoint` | 讀取指定點位 | `getpoint,23,,,,,,` |
| `setpoint` | 設定點位座標 | `setpoint,23,,100,200,-50,0,L` |
| `teachpoint` | 教導當前位置 | `teachpoint,23,,,,,,` |
| `gotopoint` | 移動到點位 | `gotopoint,23,,,,,,` |
| `jumppoint` | 門型移動到點位 | `jumppoint,23,,,,,,` |
| `enablemotor` | 馬達開啟 | `enablemotor,,,,,,,` |
| `disablemotor` | 馬達關閉 | `disablemotor,,,,,,,` |
| `homerobot` | 機器人歸零 | `homerobot,,,,,,,` |
| `requestio` | 查詢 IO 狀態 | 透過 port 203 |

### 3.2 Keyence PLC 連線

**實作檔案**：
- 介面：`IPlcController.cs`（Application 層）
- 實作：`KeyencePlcController.cs`（Infrastructure 層）
- 簡化版：`SimplePlcController.cs`（InterfaceAdapters 層）

**連線參數**：
- IP：192.168.10.102
- Port：8501
- 協議：ASCII 命令（`RDS`/`WRS` + `\r\n`）

**支援的操作**：

| 命令 | 格式 | 說明 |
|------|------|------|
| 讀取 EM 字元 | `RDS EM{addr} 0001` | 回傳 16 進位值 |
| 寫入 EM 字元 | `WRS EM{addr} 0001 {value}` | 回傳 `OK` |

**雷射值讀取**：讀取 `EM5301` 地址獲得雷射位移感測器值。

### 3.3 條碼掃描器連線

**實作檔案**：`BarcodeScannerService.cs`（Application 層）

**連線參數**：
- 介面：RS-232（COM Port）
- 波特率：115200
- 格式：8-N-1
- 行尾：CR+LF
- DTR/RTS：Enabled

**運作方式**：
1. 使用者在主視窗右上角選擇 COM Port
2. 自動連線並持續監聽串口
3. 自動流程中觸發掃描（發送 `0x16 0x54 0x0D 0x6F 0x01`）
4. 等待回傳條碼（30 秒超時）
5. 超時後彈出重試/NG 對話框

### 3.4 EAP 中控系統連線

**實作檔案**：`EapApiService.cs`（Application 層）

**通訊方式**：HTTP POST JSON

**握手流程**：

| 順序 | API | 用途 |
|------|-----|------|
| 1 | `Station_Connect` | 設備上線通知 |
| 2 | `Station_Verify` | 驗證載盤/模組是否允許加工 |
| 3 | `Station_Start` | 通知開始加工 |
| 4 | `Station_End` | 通知加工結束，回報結果 (OK/NG) |
| 5 | `Station_Disconnect` | 設備離線通知 |

### 3.5 連線順序要求

```
1. PLC 連線（Keyence KV-8000）
2. 機器人連線（Epson RC70）
3. 條碼掃描器連線（選擇 COM Port）
4. EAP 中控連線（HTTP 驗證）
```

---

## 4. 自動流程

### 4.1 TrunRoll 翻轉 + 雷射檢平主流程

**實作檔案**：
- C# 端：`TrunRollLaserViewModel.cs`（1795 行）
- SPEL+ 端：`Foreground.prg` → `TrunRollWithLaser` 函數

```
┌─────────────────────────────────────────────────────────────┐
│                    完整自動流程                                │
├─────────────────────────────────────────────────────────────┤
│                                                             │
│  步驟 1: 進料 (Infeed)                                       │
│  ├── PLC OUT9:off, OUT10:off, OUT11:on, OUT12:off           │
│  ├── 等待 IN6=ON + IN7=ON (載盤到位 + 擋塊到位)               │
│  └── 超時 60 秒                                              │
│                                                             │
│  步驟 2: 掃描條碼                                             │
│  ├── 觸發 HoneyWell 3320g 掃描                               │
│  ├── 等待 30 秒                                              │
│  ├── 成功 → 記錄 Pallet ID                                   │
│  └── 失敗 → 彈出對話框（重掃 / 流入 NG）                       │
│                                                             │
│  步驟 3: EAP 握手                                            │
│  ├── Station_Verify（驗證載盤）                               │
│  ├── Station_Start（開始加工）                                │
│  └── 失敗 → 流入 NG                                         │
│                                                             │
│  步驟 4: 執行 TrunRoll（RC70 機器人）                          │
│  ├── C# 發送 "trunroll" 命令到 RC70 port 202                 │
│  ├── RC70 執行 TrunRollWithLaser 函數                        │
│  │   ├── Step 4: Home → 確認 IO (IN0=1, IN2=1)              │
│  │   ├── Step 5: Pick1 → 夾取模組 1                          │
│  │   ├── Step 6: PickTurn1 → 翻轉模組 1                      │
│  │   ├── Step 7: PickDown1 → 放下模組 1                      │
│  │   ├── Step 8: M1Home → 回原點                             │
│  │   │   └── ✉ 發送 "trunroll_m1_done" 給 C#                │
│  │   │   └── C# 執行雷射檢平 M1                              │
│  │   ├── Step 9~12: 重複 Pick2/PickTurn2/PickDown2/M2Home   │
│  │   │   └── ✉ 發送 "trunroll_m2_done"                      │
│  │   │   └── C# 執行雷射檢平 M2                              │
│  │   ├── Step 13~16: 重複 Pick3/PickTurn3/PickDown3/M3Home  │
│  │   │   └── ✉ 發送 "trunroll_m3_done"                      │
│  │   │   └── C# 執行雷射檢平 M3                              │
│  │   └── 全部完成 → 發送 "trunroll_ok"                        │
│  └── C# 接收結果，更新狀態                                    │
│                                                             │
│  步驟 5: 雷射檢平（每個模組放置後）                             │
│  ├── 讀取雷射值 1（PLC EM5301）                               │
│  ├── 機器人移到第 2 檢測點                                    │
│  ├── 讀取雷射值 2（PLC EM5301）                               │
│  ├── 計算差值 = |值1 - 值2|                                   │
│  ├── 差值 ≤ 容許值 → OK                                      │
│  └── 差值 > 容許值 → NG                                      │
│      ├── 第一次 NG → 彈出對話框（重檢 / 確認 NG）              │
│      └── 第二次 NG → 彈出對話框（僅確認 NG）                   │
│                                                             │
│  步驟 6: EAP 回報                                            │
│  ├── Station_End（回報加工結果）                               │
│  └── Status_Code: 0=OK, 1+=NG                               │
│                                                             │
│  步驟 7: 出料 (Outfeed)                                      │
│  ├── PLC OUT9:off, OUT10:on, OUT11:off, OUT12:on            │
│  └── 載盤退出                                               │
│                                                             │
└─────────────────────────────────────────────────────────────┘
```

### 4.2 TrunRoll 單一模組詳細流程（SPEL+ 端）

以模組 1 為例（M2、M3 邏輯相同，點位不同）：

```
Step 5: Pick1
  ├── 確認 IO: IN0=1(夾爪開), IN2=1(旋轉原位)
  ├── 失敗 → 通報 C# "Home IO check failed"
  ├── Jump Pick1（移動到取料位）
  ├── Off 0, On 1（關閉夾爪 = 夾取）
  ├── Wait Sw(1)=On, 5（等待夾爪閉合確認，5 秒超時）
  ├── 確認 IN4=1（有料檢知）
  └── 失敗 → 通報 C# "Pick1 gripper or material failed"

Step 6: PickTurn1
  ├── Jump PickTurn1（移動到翻轉位）
  ├── 確認 IN4=1（物料還在）
  ├── 失敗 → 通報 C# "PickTurn1 material dropped"
  ├── Off 2, On 3（觸發旋轉）
  ├── Wait Sw(3)=On, 10（等待旋轉到位，10 秒超時）
  └── 失敗 → 通報 C# "PickTurn1 rotate or material failed"

Step 7: PickDown1
  ├── Jump PickDown1（移動到放置位）
  ├── 確認 IN4=1（物料還在）
  ├── 失敗 → 通報 C# "PickDown1 material dropped"
  ├── On 0, Off 1（開啟夾爪 = 放下）
  ├── Wait Sw(0)=On, 5（等待夾爪開啟確認）
  └── 失敗 → 通報 C# "PickDown1 gripper open failed"

Step 8: M1Home
  ├── 確認 IO 狀態
  ├── 失敗 → 通報 C# "M1 home IO check failed"
  ├── Jump hoem（回原點）
  ├── On 2, Off 3（旋轉回原位）
  ├── Wait Sw(2)=On, 10（等待旋轉歸位）
  ├── 失敗 → 通報 C# "M1 rotate home failed"
  └── 成功 → Print #202, "trunroll_m1_done"
```

### 4.3 AutoProcessPage 自動流程（簡化版）

**實作檔案**：`AutoProcessPageViewModel.cs`

此為簡化版自動流程，步驟與 TrunRollLaserViewModel 類似但較精簡：

```
步驟 1: 設置 OUT9:off, OUT10:off, OUT11:on, OUT12:off
步驟 2: 等待 IN6=ON + IN7=ON（進料到位）
步驟 3: OUT11:off（停止進料）
步驟 4: 掃描條碼
步驟 4.5: EAP Station_Verify + Station_Start
步驟 5: 執行 trunroll（機器人翻轉 + 雷射檢平）
步驟 6: trunroll 結束
步驟 7: 設置 OUT9:off, OUT10:on, OUT11:off, OUT12:on（出料）
```

### 4.4 RobotControlPage 自動運行

**實作檔案**：`RobotControlPageViewModel.cs`

此為機器人控制頁面的自動運行，整合 IO 控制和 trunroll：

```
步驟 1: 設置進料 IO
步驟 2: 等待載盤到位
步驟 3: 停止進料輸送帶
步驟 4.5: 掃描條碼（帶重試機制）
步驟 5: 執行 trunroll
步驟 7: 設置出料 IO
```

---

## 5. 手動操作

### 5.1 機器人手動控制

**實作檔案**：
- `ManualControlViewModel_Simple.cs`（InterfaceAdapters 層）
- `RobotControlPageViewModel.cs`（InterfaceAdapters 層）

**功能列表**：

| 功能 | 說明 |
|------|------|
| JOG 控制 | X+/X-/Y+/Y-/Z+/Z-/U+/U- 增量移動 |
| 移動到座標 | 輸入 X/Y/Z 絕對座標，執行 Go 移動 |
| 點位管理 | 從 RC70 同步點位表、編輯、教導 |
| Go 移動 | 直線移動到指定點位 |
| Jump 移動 | 門型移動到指定點位（先升 Z → 水平移 → 降 Z） |
| Teach | 將當前位置記錄到指定點位號 |
| 馬達 On/Off | 馬達電源控制 |
| 速度調整 | 1%~100% 速度選擇 |
| SoftHome | 軟體歸零 |
| Auto Screw | 執行自動鎖螺絲流程 |

### 5.2 IO 手動控制

**實作檔案**：
- PLC IO：`IoControlPageViewModel.cs`（33 輸入 + 32 輸出）
- 機器人 IO：`RobotIoControlViewModel.cs`

**PLC IO 操作**：
- 讀取 IN 狀態（透過 PLC EM 地址解析 HEX → Binary 位元）
- 切換 OUT 狀態（寫入 PLC EM 地址）
- 輸送帶握手 IO（IN6/IN7 進出料信號）

**機器人 IO 操作**：
- 夾爪開/閉（OUT0/OUT1）
- 旋轉原位/到位（OUT2/OUT3）
- 快速動作按鈕：夾爪開、夾爪閉、旋轉

---

## 6. 錯誤處理流程

### 6.1 錯誤碼定義

**實作檔案**：`ErrorCodeService.cs`

| 錯誤碼 | 類別 | 說明 |
|--------|------|------|
| 1001 | 安全 | 門檢異常 (IN4) - 安全門未關閉 |
| 2001 | PLC IO | PLC 通訊失敗 |
| 2002 | PLC IO | PLC 讀取超時 |
| 2003 | PLC IO | PLC 寫入失敗 |
| 3001 | Robot IO | 夾爪開啟異常 (IN0) |
| 3002 | Robot IO | 夾爪關閉異常 (IN1) |
| 3003 | Robot IO | 旋轉原位異常 (IN2) |
| 3004 | Robot IO | 旋轉到位異常 (IN3) |
| 3005 | Robot IO | 有料檢知異常 (IN4) |
| 4001 | 雷射 | 雷射值讀取失敗 |
| 4002 | 雷射 | 雷射檢平 NG (超出容許值) |
| 5001 | 條碼 | 條碼掃描超時 |
| 5002 | 條碼 | 條碼格式錯誤 |
| 6001 | RC70 連線 | RC70 連線失敗 |
| 6002 | RC70 連線 | RC70 連線逾時 |
| 6003 | PLC 連線 | PLC 連線失敗 |
| 7001 | 流程 | EAP 驗證失敗 |
| 7002 | 流程 | 工站回報失敗 |
| 8001 | 機器人 | 機器人動作超時 |
| 8002 | 機器人 | 機器人碰撞異常 |

### 6.2 TrunRoll IO 錯誤處理流程

**實作檔案**：
- C# 端：`RobotConnectionService.cs` → `HandleTrunrollError()`
- SPEL+ 端：`Foreground.prg` → IO 檢查失敗邏輯

```
RC70 偵測到 IO 異常
    ↓
發送錯誤訊息給 C#：
  "trunroll_io_error,{錯誤描述},{IN0},{IN1},{IN2},{IN3},{IN4}"
    ↓
C# 接收並解析 IO 狀態
    ↓
彈出 RobotIoErrorDialog（顯示 IO 狀態燈號）
    ↓
┌──── 使用者選擇「復歸」────→ C# 發送 "robot_reset" 到 RC70
│                               ↓
│                          RC70 根據 resumeStep 執行對應復歸子程序：
│                          ├── ResetToPickReady（夾爪開、旋轉原位）
│                          ├── ResetFromGripperFail（先開夾爪再回 hoem）
│                          ├── ResetWithGripperHold（夾著物料回 hoem）
│                          ├── ResetToGripperOpen（開夾爪）
│                          ├── ResetToRotateHome（旋轉回原位）
│                          └── ResetToHome（完整歸零）
│                               ↓
│                          RC70 發送 "robot_reset_ok"
│                               ↓
│                          跳回失敗步驟繼續執行
│
└──── 使用者選擇「取消」────→ C# 發送 "robot_cancel" 到 RC70
                                ↓
                           RC70 根據 resumeStep 執行取消子程序：
                           ├── CancelFromPick（開夾爪放料 → 回 hoem）
                           ├── CancelWithGripperHold（夾著料回 hoem）
                           └── CancelToHome（直接回 hoem）
                                ↓
                           RC70 發送 "trunroll_ng"
                                ↓
                           C# 標記為 NG → 出料
```

### 6.3 雷射檢平 NG 處理

```
雷射差值 > 容許值
    ↓
第一次 NG：
  ├── 彈出 LaserErrorDialog（顯示值1、值2、差值、容許值）
  ├── 「重檢」→ 機器人重新執行檢平點位 → 重新讀值
  └── 「確認 NG」→ 標記該模組 NG
    ↓
第二次 NG（重檢後仍 NG）：
  ├── 彈出 LaserErrorDialog（無「重檢」按鈕）
  └── 「確認 NG」→ 標記該模組 NG → 繼續下一模組
```

### 6.4 安全監控

**實作檔案**：`SafetyMonitorService.cs`

```
安全監控啟動（每 50ms 輪詢）
    ↓
讀取 PLC IN3（門檢信號）
    ↓
門檢信號 OFF（門被打開）
    ↓
觸發 EmergencyStop：
  ├── 設定三色燈：紅燈 ON、綠燈 OFF、蜂鳴器 ON
  ├── 安全模組 OUT16 → OFF
  ├── 通知 UI 更新狀態
  └── 等待手動復位
    ↓
手動復位（ManualResetAsync）：
  ├── 確認門檢信號 ON（門已關閉）
  ├── 重置安全模組
  ├── 恢復三色燈
  └── 返回 Standby 狀態
```

### 6.5 SPEL+ 錯誤處理

RC70 端所有函數都使用 `OnErr GoTo eHandler` 模式：

```spel
Function SomeCommand
    OnErr GoTo eHandler
    ' ... 正常邏輯 ...
    Print #202, Cmd$ + "_ok"
    Exit Function

eHandler:
    Print #202, Cmd$ + "_err", ErrMsg$(Err)
Fend
```

---

## 7. UI 頁面說明

### 7.1 主視窗 (MainWindow)

**實作檔案**：`MainWindow.xaml` (532 行)

**佈局**：

```
┌──────────────────────────────────────────────────────────┐
│  標題列：系統名稱 + 時間 + 條碼掃描器 COM Port 選擇       │
├─────────┬────────────────────────────────────────────────┤
│ 左側面板 │              主內容區域                         │
│         │                                                │
│ 狀態燈號 │    （根據選中頁籤顯示對應頁面）                  │
│ ├─ Motor│                                                │
│ ├─ Run  │                                                │
│ ├─ Error│                                                │
│ ├─ IN0  │                                                │
│ ├─ IN1  │                                                │
│ ├─ IN2  │                                                │
│ ├─ IN3  │                                                │
│ ├─ IN4  │                                                │
│         │                                                │
│ 雷射監控 │                                                │
│ ├─ 數值  │                                                │
│ ├─ 狀態  │                                                │
│         │                                                │
│ 翻轉控制 │                                                │
│ ├─ Cycle│                                                │
│ ├─ Auto │                                                │
│         │                                                │
├─────────┤                                                │
│ 頁籤導覽 │                                                │
│ ├─ 主面板│                                                │
│ ├─ 自動  │                                                │
│ ├─ 機器人│                                                │
│ ├─ IO   │                                                │
│ ├─ 設定  │                                                │
└─────────┴────────────────────────────────────────────────┘
```

### 7.2 主面板頁 (MainDashboardPage)

**ViewModel**：`TrunRollLaserViewModel.cs`

**功能**：
- 流程控制（啟動/停止自動運行）
- 條碼顯示
- 完成件數統計
- 雷射檢平參數設定（容許值、穩定延遲）
- 安全監控狀態
- M1/M2/M3 模組狀態方塊（綠=OK、紅=NG、灰=未檢）
- 檢平歷史記錄 DataGrid
- 操作日誌

### 7.3 自動流程頁 (AutoProcessPage)

**ViewModel**：`AutoProcessPageViewModel.cs`

**功能**：
- 自動運行啟動/停止
- 目前步驟狀態顯示
- 條碼資訊
- 完成件數
- 操作日誌

### 7.4 機器人控制頁 (RobotControlPage)

**ViewModel**：`RobotControlPageViewModel.cs`

**功能**：
- 點位表格（從 RC70 同步，支援編輯/教導）
- JOG 控制十字鍵（X/Y/Z/U 軸）
- JOG 距離選擇（0.1/0.5/1.0/5.0/10.0 mm）
- 當前位置即時顯示
- 速度選擇（10%/20%/50%/100%）
- Go / Jump 執行模式切換
- SoftHome（軟體歸零）
- 自動運行與暫停

### 7.5 IO 控制頁 (IoControlPage)

**ViewModel**：`IoControlPageViewModel.cs`

**功能（兩個分頁）**：

**PLC IO 分頁**：
- 33 個輸入指示燈（IN0~IN32，從 PLC EM 地址讀取）
- 32 個輸出切換按鈕（OUT0~OUT31）
- 輸送帶握手 IO（IN6 進料到位、IN7 擋塊到位）

**機器人 IO 分頁**：
- 5 個輸入指示燈（IN0~IN4：夾爪/旋轉/有料）
- 4 個輸出切換按鈕（OUT0~OUT3：夾爪/旋轉控制）
- 快速動作：夾爪開/閉、旋轉

### 7.6 設定頁 (SettingsPage)

**ViewModel**：`SettingsPageViewModel.cs`

**功能**：
- Epson 機器人設定（IP、Port、連線逾時）
- Keyence PLC 設定（IP、Port）
- IO 模組設定（COM Port、波特率）
- 系統偏好（語言、主題、自動儲存間隔、Log 保留天數）
- 設定管理（儲存/還原預設/匯入/匯出）

### 7.7 簡易機器人控制頁 (RobotControlPageSimple)

**ViewModel**：`ManualControlViewModel_Simple.cs`

**功能**：
- 連線狀態與位置顯示
- 目標座標輸入與移動
- RC70 點位同步管理
- 快速操作（速度滑桿、馬達、Auto Screw、ProbeTest）
- JOG 十字鍵
- 操作日誌

---

## 8. SPEL+ 機器人程式

### 8.1 程式檔案

| 檔案 | 位置 | 說明 |
|------|------|------|
| Foreground.prg | NHL_EPSON_Program/ | 主程式（Main 函數 + 所有命令處理） |
| AxisControl.prg | trunroll1002/ | 軸控制命令（movejoint/jogaxis/homerobot/enablemotor） |
| NetworkServer.prg | trunroll1002/ | 背景任務（IOServer port 203、EmergencyServer port 205） |

### 8.2 Foreground.prg 架構

```
Main 函數
  ├── 初始化全域變數
  ├── OpenNet #202 As Server（等待 C# 連線）
  ├── 啟動背景任務：
  │   ├── Xqt IOServer, 66    （port 203）
  │   └── Xqt EmergencyServer, 67（port 205）
  └── 主迴圈：
      ├── 接收命令（Line Input #202）
      ├── ParseCommandInMain（解析逗號分隔參數）
      └── Select Cmd$
          ├── "enablemotor"  → enablemotor
          ├── "disablemotor" → disablemotor
          ├── "homerobot"    → homerobot
          ├── "move"         → 座標移動
          ├── "getscrew"     → AutoScrew
          ├── "trunroll"     → TrunRollWithLaser
          ├── "getpoint"     → GetPointCmd
          ├── "setpoint"     → SetPointCmd
          ├── "teachpoint"   → TeachPointCmd
          ├── "gotopoint"    → GotoPointCmd
          ├── "jumppoint"    → JumpPointCmd
          ├── "requestio"    → IO 狀態查詢
          ├── "setoutput"    → 設定輸出
          ├── "speed"        → 設定速度
          ├── "probetest"    → 測試探針
          └── "testul"       → UL 測試循環

TrunRollWithLaser 函數（核心流程）
  ├── Step 4~8:  模組 1（Pick1/PickTurn1/PickDown1/M1Home）
  ├── Step 9~12: 模組 2（Pick2/PickTurn2/PickDown2/M2Home）
  ├── Step 13~16: 模組 3（Pick3/PickTurn3/PickDown3/M3Home）
  ├── IO 檢查失敗 → 通報 C# + 等待復歸/取消
  ├── 復歸子程序（6 種）
  └── 取消子程序（3 種）
```

### 8.3 關鍵點位

| 點位名稱 | 用途 |
|----------|------|
| hoem | 原點（安全位置） |
| Pick1 / Pick2 / Pick3 | 3 個模組的夾取位置 |
| PickTurn1 / PickTurn2 / PickTurn3 | 翻轉位置 |
| PickDown1 / PickDown2 / PickDown3 | 放置位置 |
| GetScrew | 取螺絲位置（AutoScrew 用） |

### 8.4 SCARA 機器人注意事項

1. **左右手配置**：XY() 函數必須指定 `/L`（左手）或 `/R`（右手），否則會報錯 2265
2. **Move vs Go**：Move 使用線性插值，Go 使用關節插值
3. **Jump**：門型移動（先升 Z → 水平移動 → 降 Z），適合避障
4. **點位存儲**：`SavePoints "Master.pts"` 將點位存入磁碟，否則重開遺失
5. **Hand() 函數**：讀取當前手臂配置（0=Right, 1=Left）

---

*最後更新：2026-01-30*
