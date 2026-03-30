# G. EAP/MES 整合模組群

> **模組數量**: 1
> **職責**: 與 EAP Server 的 HTTP JSON API 通訊

---

## MOD-G01: EAP/MES API 整合

| 欄位 | 內容 |
|------|------|
| **模組 ID** | MOD-G01 |
| **分類** | G. EAP/MES |
| **層級** | Domain (Models) + Application (Service) |
| **來源專案** | A1-110-P (TrunRoll) |

### 檔案清單

| 檔案 | 層級 | 用途 |
|------|------|------|
| `EapApiModels.cs` | Domain/Entities | EAP API Request/Response 模型 (198 行) |
| `EapApiService.cs` | Application/Services | EAP HTTP 通訊服務 (399 行) |

### 依賴模組
- MOD-H01 (Domain 模型 — 共用 namespace)

### 提供能力
- Station_Connect（設備上線通知）
- Station_Disconnect（設備離線通知）
- Station_Verify（工單驗證：Pallet ID → 取得 Frame Data）
- Station_Start（開工回報）
- Station_End（完工回報 + 各模組 Status Code）
- HTTP POST JSON 格式通訊
- Bearer Token 認證
- 回應成功/失敗判定（ResponseMessage == "ok"）

### API 格式
```json
// Request
{
  "Function_Name": "Station_Verify",
  "Function_UID": "guid",
  "Content": {
    "Station_ID": "A1-110-P",
    "Pallet_ID": "barcode_value"
  }
}

// Response
{
  "Function_Name": "Station_Verify",
  "Function_UID": "guid",
  "Response_Message": "ok",
  "Content": {
    "Station_ID": "A1-110-P",
    "Frame_Data": [
      { "Module_ID": "M1", "Status_Code": "0", "Last_Station": "" }
    ]
  }
}
```

### 設定參數
```csharp
// 從 AppSettingsService 讀取
EapServerUrl      // EAP Server URL
EapAuthToken      // Bearer Token
EapStationId      // 站點 ID
```

### 替換指引
| 場景 | 說明 |
|------|------|
| EAP Server URL 不同 | 修改 appsettings.json |
| API 格式不同 | 修改 `EapApiModels.cs` 的 JSON 屬性映射 |
| 不需 EAP | 不引入此模組即可 |
| 改用 WebSocket | 重寫 `EapApiService.cs` 的通訊方式 |

### 標籤
`#EAP` `#MES` `#API` `#HTTP` `#JSON` `#工單` `#驗證`

---

*此檔案屬於 module-registry，請搭配 INDEX.md 一起閱讀*
