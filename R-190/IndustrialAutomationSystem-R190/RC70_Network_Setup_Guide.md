# RC70 網路設定完整指南

## 問題說明
RC70軟體UI顯示192.168.1.100但無法修改，這是因為專案配置為虛擬控制器模式。

## ✅ 已修復的內容

### 1. 專案配置修復
已將 `3AxisScrewZINVERT2023100.sprj` 從虛擬模式改為實體RC70連線：

**修改前:**
```
sType="Virtual"
sIPAddress="127.0.0.1" 
sControllerTypeName="Virtual"
```

**修改後:**
```
sType="Ethernet"
sIPAddress="192.168.0.100"
sControllerTypeName="RC700-A"
```

### 2. C# 客戶端設定
已確認正確設定：
```csharp
private const string RC70_IP = "192.168.0.100";
```

## 🔧 設定步驟

### 步驟1: 重啟RC70軟體
1. 關閉 EpsonRC70 軟體
2. 重新開啟 EpsonRC70
3. 打開專案 `3AxisScrewZINVERT2023100`

### 步驟2: 檢查連線設定
現在UI應該顯示：
- **控制器類型**: RC700-A (不再是Virtual)
- **IP地址**: 192.168.0.100 
- **連線類型**: Ethernet

### 步驟3: 設定PC網路
執行 `Configure_PC_Network.bat` (以管理員權限執行):
```
PC IP: 192.168.0.101
RC70 IP: 192.168.0.100
子網遮罩: 255.255.255.0
```

### 步驟4: 如果仍有問題
執行 `Fix_RC70_Network.bat` 來修復所有配置文件中的IP地址。

## 🧪 測試連線

### 方法1: 使用C# TCP客戶端
```bash
dotnet run --project src/RobotSimulator/CSharpTcpClient.cs
```

### 方法2: 簡單連線測試
```cmd
ping 192.168.0.100
telnet 192.168.0.100 202
```

## 📝 軸頁面控制命令

連線成功後可使用以下命令：
- `enablemotor` - 啟動馬達
- `homerobot` - 機器人歸零
- `movejoint,1,45` - 移動關節1到45度
- `jogaxis,2,5` - 關節2增量5度
- `readposition` - 讀取位置
- `rjoint` - 讀取關節角度

## ⚠️ 注意事項

1. **確保RC70硬體已正確設定網路IP為192.168.0.100**
2. **如果UI仍顯示舊IP，請重啟RC70軟體**
3. **網路連線問題請先確認實體網路連接**
4. **防火牆需允許端口202, 203, 205**

## 🔄 恢復備份
如需恢復到虛擬模式，將專案配置改回：
```
sType="Virtual"
sIPAddress="127.0.0.1"
sControllerTypeName="Virtual"
```