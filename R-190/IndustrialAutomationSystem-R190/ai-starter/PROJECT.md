# PROJECT.md — {專案名稱} AI 協作準則

> **版本**: v1.0
> **專案**: {專案名稱}
> **描述**: {一句話描述專案用途}
> **最後更新**: {日期}

---

## ⚠️ 使用說明
**只需填寫 `{佔位符}` 的部分，其他已預設好**

---

## 0. 專案概述

### 專案資訊
| 項目 | 說明 |
|------|------|
| 專案名稱 | {專案名稱} |
| 專案類型 | Desktop（WPF 應用程式） |
| 主要語言 | C# |
| 框架 | WPF / MVVM |
| 目標版本 | .NET Framework 4.8 |

### 專案目的
{簡述專案的目標和用途，2-3 句話}

---

## 1. 技術限制

### 1.1 必須遵守
| 項目 | 規定 | 原因 |
|------|------|------|
| 目標框架 | .NET Framework 4.8 | 現場環境相容性 |
| UI 框架 | WPF / MVVM | 專案標準架構 |
| 專案分層 | Clean Architecture | 可維護性 |

### 1.2 禁止使用
| 項目 | 原因 |
|------|------|
| .NET 6+ 才有的 API | 框架相容性 |
| 新架構概念（CQRS、Mediator、EventBus） | 除非明確要求 |
| 新的大型套件 | 除非明確同意 |

---

## 2. 架構規範

### 2.1 分層結構
```
{專案名稱}/
├── {專案名稱}.Domain/           # 核心領域層（純邏輯）
├── {專案名稱}.Application/      # 應用服務層（流程編排）
├── {專案名稱}.Infrastructure/   # 基礎設施層（外部通訊）
├── {專案名稱}.Presentation/     # 展示層（UI/ViewModel）
└── {專案名稱}.Startup/          # 啟動層（DI 組裝）
```

### 2.2 各層職責

#### Domain（核心領域）
- **該放**: 錯誤碼定義、狀態枚舉、業務規則、純模型
- **不該放**: IO 操作、UI 元件、外部套件依賴、Thread/Sleep

#### Application（應用服務）
- **該放**: UseCase、介面定義、DTO、事件 Args、流程編排
- **不該放**: 具體實作、UI 元件、直接的設備/DB 通訊

#### Infrastructure（基礎設施）
- **該放**: 設備通訊實作、DB 存取、檔案操作、API 呼叫
- **不該放**: 業務邏輯、UI 元件

#### Presentation（展示層）
- **該放**: View、ViewModel、Converter、樣式
- **不該放**: 業務邏輯、設備通訊

### 2.3 依賴規則
```
Presentation → Application → Domain
Infrastructure → Application → Domain
Startup → 所有層（組裝）
```

**禁止的依賴**：
- ❌ Domain → 任何其他層
- ❌ Application → Infrastructure
- ❌ Application → Presentation
- ❌ Presentation → Infrastructure

---

## 3. 專案專屬規範

### 3.1 錯誤碼規範
{如果有專案專屬的錯誤碼系統，在此描述}
{沒有的話可以刪除此區塊}

### 3.2 Log 格式規範
| 類型 | 格式 | 使用時機 |
|------|------|----------|
| 成功 | `[OK] message` | 操作成功 |
| 失敗 | `[FAIL] message` | 操作失敗 |
| 錯誤 | `[ERROR] message` | 系統錯誤 |
| 資訊 | `[INFO] message` | 一般資訊 |

### 3.3 其他專屬規範
{如果有其他專案特有的規範，在此描述}
{例如：設備連線順序、按鈕互鎖邏輯等}

---

## 4. 命名規範

| 類型 | 規範 | 範例 |
|------|------|------|
| 類別 | PascalCase | `UserService` |
| 介面 | I + PascalCase | `IUserService` |
| 方法 | 動詞開頭 | `GetUser()`, `SaveData()` |
| 私有欄位 | _camelCase | `_repository` |
| 常數 | UPPER_SNAKE | `MAX_RETRY_COUNT` |
| ViewModel | 名稱 + ViewModel | `MainViewModel` |
| EventArgs | 名稱 + EventArgs | `ErrorEventArgs` |

---

## 5. 錯誤處理

### 5.1 錯誤處理流程
```
catch (Exception ex)
    → 轉換為專案錯誤碼/訊息
    → 記錄 Log（含關鍵上下文）
    → 觸發事件通知 UI
    → UI 根據嚴重等級決定顯示方式
```

### 5.2 錯誤分級
| 等級 | 說明 | 處理方式 |
|------|------|----------|
| Info | 僅供參考 | 記錄 Log |
| Warning | 需注意 | 記錄 + 狀態顯示 |
| Error | 操作失敗 | 記錄 + MessageBox |
| Critical | 嚴重錯誤 | 記錄 + MessageBox + 中斷操作 |

---

## 6. 專案護欄（紅線）

### 6.1 禁止直接改動
- ❌ {填寫此專案絕對不能碰的邏輯，例如：安全互鎖、支付流程}
- ❌ {沒有的話可以刪除}

### 6.2 改動必須包含
任何改動，回覆必須包含：
1. **修改檔案清單**（檔案 + 位置 + 目的）
2. **影響面分析**（可能影響哪些功能）
3. **測試步驟**（如何驗證）
4. **回滾方式**（如何恢復）

---

## 7. 常用命令

```bash
# 建置（Visual Studio）
右鍵專案 → Build

# 發布
右鍵專案 → Publish → 資料夾 → Release / net48

# 清理
右鍵專案 → Clean
```

---

## 8. 相關文件

| 文件 | 說明 |
|------|------|
| AI_RULES.md | AI 協作準則 |
| ARCHITECTURE_STANDARD.md | 架構設計標準 |
| PROJECT_TEMPLATE.md | 專案結構模板 |
| WORKFLOW_PLAYBOOK.md | 工作流程手冊 |
| PROMPT_MODULES.md | 提示詞模組庫 |

---

*填寫 {佔位符} 後即可使用*
