# MODULE REGISTRY — 程式模組資料庫總索引

> **版本**: v1.0
> **建立日期**: 2026-01-30
> **第一個來源專案**: A1-110-P (TrunRoll 翻滾雷射校正系統)
> **架構**: .NET 8.0 / WPF / Clean Architecture

---

## 1. 模組總覽表

| 模組 ID | 名稱 | 分類 | 層級 | 來源專案 |
|---------|------|------|------|----------|
| MOD-A01 | Epson Robot TCP 連線 | A. 設備連線 | App + Infra | A1-110-P |
| MOD-A02 | Keyence PLC TCP 連線 | A. 設備連線 | App + Infra + Adapter | A1-110-P |
| MOD-A03 | Barcode Scanner RS-232 連線 | A. 設備連線 | App (Service) | A1-110-P |
| MOD-A04 | 連線管理（設備設定） | A. 設備連線 | App + Infra | A1-110-P |
| MOD-B01 | Robot 動作控制 | B. Robot 控制 | App + Infra | A1-110-P |
| MOD-B02 | Robot IO 控制 | B. Robot 控制 | App + Infra + Adapter | A1-110-P |
| MOD-B03 | Robot 點位同步 | B. Robot 控制 | App + Infra | A1-110-P |
| MOD-C01 | PLC IO 讀寫映射 | C. PLC IO | Adapter (VM) | A1-110-P |
| MOD-C02 | Conveyor Handshake | C. PLC IO | Adapter (Service) | A1-110-P |
| MOD-D01 | TrunRoll 翻滾工序 | D. 自動流程 | App (Service) + SPEL+ | A1-110-P |
| MOD-D02 | Auto Cycle 循環管理 | D. 自動流程 | Adapter (VM) | A1-110-P |
| MOD-D03 | 雷射檢平服務 | D. 自動流程 | Adapter (Service) | A1-110-P |
| MOD-E01 | 錯誤碼系統 | E. 錯誤安全 | App (Service) | A1-110-P |
| MOD-E02 | 安全監控（UL 聯鎖） | E. 錯誤安全 | App (Service) | A1-110-P |
| MOD-F01 | WPF MVVM 基底框架 | F. UI 框架 | Adapter + Presentation | A1-110-P |
| MOD-F02 | 導航系統 | F. UI 框架 | Adapter (VM) + Presentation | A1-110-P |
| MOD-F03 | IO 控制頁面 | F. UI 框架 | Adapter (VM) + Presentation | A1-110-P |
| MOD-F04 | Robot 控制頁面 | F. UI 框架 | Adapter (VM) + Presentation | A1-110-P |
| MOD-G01 | EAP/MES API 整合 | G. EAP/MES | Domain + App (Service) | A1-110-P |
| MOD-H01 | Domain 模型 | H. 共用基礎 | Domain | A1-110-P |
| MOD-H02 | Log 與設定服務 | H. 共用基礎 | App (Service) | A1-110-P |
| MOD-H03 | DI 與啟動組裝 | H. 共用基礎 | Startup | A1-110-P |

**共計 22 個模組**

---

## 2. 依賴關係圖

```
H01 (Domain 模型) ─────────────────────────────────────────┐
  │                                                         │
  ├─← A01 (Robot 連線)                                     │
  ├─← A02 (PLC 連線)                                       │
  ├─← A03 (Scanner 連線)                                    │
  ├─← A04 (連線管理) ←── A01, A02, A03                      │
  │                                                         │
  ├─← B01 (動作控制) ←── A01                                │
  ├─← B02 (Robot IO) ←── A01                               │
  ├─← B03 (點位同步) ←── A01                                │
  │                                                         │
  ├─← C01 (PLC IO) ←── A02                                 │
  ├─← C02 (Conveyor) ←── A02, C01                          │
  │                                                         │
  ├─← D01 (TrunRoll) ←── B01, B02, C01                     │
  ├─← D02 (Auto Cycle) ←── D01, D03, A03, G01              │
  ├─← D03 (雷射檢平) ←── A02                                │
  │                                                         │
  ├─← E01 (錯誤碼)                                          │
  ├─← E02 (安全監控) ←── A01, A02                           │
  │                                                         │
  ├─← F01 (MVVM 基底)                                       │
  ├─← F02 (導航) ←── F01                                    │
  ├─← F03 (IO 頁面) ←── F01, C01                           │
  ├─← F04 (Robot 頁面) ←── F01, B01, B03                   │
  │                                                         │
  ├─← G01 (EAP API)                                        │
  │                                                         │
  ├─← H02 (Log/Config)                                     │
  └─← H03 (DI 啟動) ←── 所有模組                            │
```

---

## 3. AI 選取流程

```
1. 讀取新專案的「設備清單」和「功能需求」
2. 開啟 INDEX.md，比對模組總覽表的「提供能力」
3. 勾選需要的模組 ID
4. 開啟對應分類 .md，取得完整檔案清單
5. 檢查依賴關係圖，補齊所有依賴模組
6. 必帶模組：H01 (Domain)、H02 (Log)、H03 (DI)、F01 (MVVM)
7. 輸出：
   - 模組清單 + 檔案清單
   - 需要修改的部分（替換設備、改 IP/協定等）
   - 組裝順序（Domain → App → Infra → Adapter → Presentation → Startup）
```

---

## 4. 快速選取對照表

| 新專案有這個設備/需求... | 選這些模組 |
|--------------------------|-----------|
| Epson Robot (任何型號) | A01, B01, B02, B03 |
| Keyence PLC | A02, C01 |
| Barcode Scanner | A03 |
| 輸送帶 Conveyor | A02, C01, C02 |
| EAP/MES 整合 | G01 |
| 安全門/UL 認證 | E02 |
| 自動循環流程 | D02 + 對應工序模組 |
| 雷射檢測 | D03 |
| 基本 WPF 專案 | F01, F02, H01, H02, H03 |

---

## 5. 未來展望

### Phase 1（現在）— 建立基礎
- 以 A1-110-P (TrunRoll) 為第一個專案，建立 22 個模組
- 定義標準格式和分類體系
- 模組粒度：功能單元（Interface + Implementation 綁定）

### Phase 2 — 驗證與擴充
- 第二個專案完成後，回填新增模組
- 標記哪些模組是「通用版」（跨專案不需改動）
- 標記哪些模組需要「客製化」（換設備/協定）
- 建立「替換指引」SOP

### Phase 3 — AI 自動組裝
- 輸入設備清單 + 功能需求 → AI 自動產出專案骨架
- 自動複製所需 .cs 檔到新專案
- 自動生成 DI 註冊代碼和 appsettings.json
- 自動調整 namespace 和參照

---

## 6. 維護規則

1. **新增模組時**：先更新 INDEX.md 總覽表，再到對應分類 .md 新增詳細描述
2. **模組有多版本時**：在模組 ID 加後綴（如 MOD-A01-v2），保留舊版本
3. **跨專案共用**：模組被第二個專案使用後，標記為 `[通用]`
4. **專案特定**：只適用特定專案的模組，標記為 `[專用:A1-110-P]`

---

*此檔案為模組資料庫的入口，請搭配各分類 .md 一起閱讀*
