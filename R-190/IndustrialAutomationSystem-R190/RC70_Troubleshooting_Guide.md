# RC70 網路連線故障排除指南

## 錯誤代碼 2906/2909 解決方案

當你遇到以下錯誤時：
```
!!Error: 2909 File: Main.prg, Line: 71
Ethernet port is not open.The Error code is 2906
The Error Message is Ethernet port was not configured.
```

這表示RC70的乙太網路埠未正確配置或連接。

## 快速診斷步驟

### 1. 執行診斷工具
```bash
# 在專案目錄執行
dotnet run --project src/RobotSimulator
# 選擇選項 5: RC70 Network Diagnostic Tool
```

### 2. 檢查硬體連接
- ✅ 確認網路線已正確連接RC70和PC
- ✅ 檢查網路線是否損壞
- ✅ 確認RC70電源已開啟
- ✅ 檢查網路埠LED燈號狀態

### 3. RC70網路設定檢查
#### 在RC70教導器上：
1. 按下 `MENU` 鍵
2. 選擇 `Setup` -> `Network` 或 `Communication`
3. 檢查以下設定：
   - IP Address: 你的RC70是 192.168.0.100
   - Subnet Mask: 255.255.255.0
   - Gateway: (直接連接時留空)

### 4. PC網路設定
#### 自動設定（推薦）：
```bash
# 執行IP設定助手
dotnet run --project src/RobotSimulator
# 選擇選項 6: RC70 IP Configuration Helper
```

#### 手動設定：
1. 開啟 `控制台` -> `網路和網際網路` -> `網路和共用中心`
2. 點選 `變更介面卡設定`
3. 右鍵點選乙太網路介面卡 -> `內容`
4. 選擇 `Internet Protocol Version 4 (TCP/IPv4)` -> `內容`
5. 設定如下：
   - IP位址: 192.168.0.101 (與RC70同網段)
   - 子網路遮罩: 255.255.255.0
   - 預設閘道: (留空)

## 常見問題解決方案

### 問題1: 無法變更RC70 IP設定
**症狀**: RC70教導器無法修改網路設定
**解決方案**:
1. 確認你有管理員權限
2. 嘗試重置RC70到出廠設定
3. 使用SPEL+開發環境修改設定
4. 檢查RC70系統版本是否支援網路功能

### 問題2: PC能ping到RC70但無法連接
**症狀**: `ping 192.168.0.100` 成功，但程式連接失敗
**解決方案**:
```bash
# 測試RC70埠
telnet 192.168.0.100 202
telnet 192.168.0.100 203
telnet 192.168.0.100 205
```

如果連接被拒絕：
1. 檢查RC70的網路服務是否已啟動
2. 確認RC70程式中的 `OpenNet` 指令正確執行
3. 檢查防火牆設定

### 問題3: Windows防火牆阻擋連接
**解決方案**:
```bash
# 以管理員身分執行
netsh advfirewall firewall add rule name="RC70 Main" dir=in action=allow protocol=TCP localport=202
netsh advfirewall firewall add rule name="RC70 IO" dir=in action=allow protocol=TCP localport=203
netsh advfirewall firewall add rule name="RC70 EMG" dir=in action=allow protocol=TCP localport=205
```

或執行自動產生的批次檔：
```
Setup_RC70_Firewall.bat
```

## RC70網路配置參數

### 你的RC70設定
- **IP Address**: 192.168.0.100
- **Subnet Mask**: 255.255.255.0
- **Main Port**: 202
- **IO Port**: 203
- **Emergency Port**: 205

### 你的PC設定
- **IP Address**: 192.168.0.101
- **Subnet Mask**: 255.255.255.0
- **Gateway**: (留空)

## 程式碼修改建議

### 增加錯誤處理
在你的Main.prg中，修改網路連接部分：

```basic
Function Main
OnErr GoTo eHandler

' 嘗試開啟網路連接前，先檢查網路狀態
Print "Checking network configuration..."

' 添加重試機制
Integer retryCount = 0
Integer maxRetries = 3

RetryConnection:
OnErr GoTo NetworkError

OpenNet #202 As Server
WaitNet #202
Print "Network connection established on port 202"

' 其他網路連接...
Xqt iothread
Xqt EmgCheck

Print "All network connections active"
goto MainLoop

NetworkError:
retryCount = retryCount + 1
If retryCount <= maxRetries Then
    Print "Network connection failed, retry ", retryCount, " of ", maxRetries
    Wait 2  ' 等待2秒後重試
    CloseNet #202  ' 確保關閉連接
    GoTo RetryConnection
Else
    Print "Failed to establish network connection after ", maxRetries, " attempts"
    Print "Please check:"
    Print "1. Network cable connection"
    Print "2. IP configuration" 
    Print "3. PC firewall settings"
    GoTo eHandler
EndIf

MainLoop:
' 你的主程式邏輯...

eHandler:
Print "Error occurred: ", Err, " - ", ErrMsg$(Err)
' 錯誤處理邏輯...
Fend
```

## 診斷檢查清單

### RC70端檢查
- [ ] 電源已開啟
- [ ] 網路線已連接
- [ ] IP設定正確 (192.168.0.100)
- [ ] 子網路遮罩正確 (255.255.255.0)
- [ ] 網路服務已啟動
- [ ] 防火牆設定允許連接

### PC端檢查  
- [ ] 網路介面卡已啟用
- [ ] IP設定正確 (192.168.0.101)
- [ ] 子網路遮罩正確 (255.255.255.0)
- [ ] 可以ping到RC70
- [ ] 防火牆允許相關埠
- [ ] 沒有其他程式占用埠202/203/205

### 程式檢查
- [ ] OpenNet指令語法正確
- [ ] 埠號設定正確 (202, 203, 205)
- [ ] 錯誤處理機制完整
- [ ] 網路超時設定合理

## 進階診斷

### 使用工具診斷
```bash
# 執行完整診斷
dotnet run --project src/RobotSimulator
# 選擇選項 5，執行完整網路診斷

# 掃描網路中的RC70設備
# 工具會自動掃描常用IP範圍，尋找RC70設備
```

### 手動測試連接
```bash
# 測試ping連接
ping 192.168.0.100

# 測試埠連接
telnet 192.168.0.100 202

# 使用我們的測試客戶端
dotnet run --project src/RobotSimulator
# 選擇選項 2，連接到實際RC70進行測試
```

## 聯絡支援

如果以上步驟都無法解決問題，請收集以下資訊：

1. RC70型號和系統版本
2. 網路配置截圖
3. 錯誤訊息完整內容
4. 診斷工具的輸出結果
5. 網路硬體配置說明

執行以下命令收集診斷資訊：
```bash
dotnet run --project src/RobotSimulator
# 選擇選項 5，將結果保存為診斷報告
```