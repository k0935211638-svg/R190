# .ai 資料夾 — AI 協作知識庫

## 快速開始

```bash
# 1. 複製到專案
cp -r ~/.claude/templates/ai-starter {專案路徑}/.ai

# 2. 填寫 PROJECT.md（專案名稱、描述、護欄）

# 3. 告訴 AI
請先閱讀 .ai 資料夾內的所有文件，了解專案規範，然後開始協助我
```

---

## 資料夾結構

```
.ai/
├── 🔒 鎖定區（不可改）
│   ├── AI_RULES.md              ← AI 工作準則
│   ├── ARCHITECTURE_STANDARD.md ← 架構標準
│   ├── PROJECT.md               ← ⭐ 專案設定（需填寫）
│   ├── PROJECT_TEMPLATE.md      ← 專案結構模板
│   ├── WORKFLOW_PLAYBOOK.md     ← 工作流程
│   └── PROMPT_MODULES.md        ← 提示詞模板
│
└── 📝 成長區（只能新增）
    ├── LEARNINGS.md             ← 踩雷記錄、學習筆記
    └── EXAMPLES.md              ← 常用寫法範例
```

---

## 鎖定區 vs 成長區

| | 🔒 鎖定區 | 📝 成長區 |
|--|----------|----------|
| **可以改嗎** | ❌ 絕對不能 | ✅ 只能新增 |
| **誰定的** | 你（老闆） | AI 建議 + 你確認 |
| **內容** | 基本原則、架構規範 | 踩雷記錄、寫法範例 |
| **比喻** | 公司規章 | 工作筆記 |

---

## 自動成長機制

AI 在對話中發現新東西時，會主動建議：

```markdown
## 建議更新知識庫

### LEARNINGS.md（新增）
- 2026-01-28: 不要在 ViewModel 直接寫檔案，要走 Infrastructure

### EXAMPLES.md（新增）
標準連線寫法
```csharp
// 程式碼範例
```
```

**你確認後，AI 才會新增到成長區**

---

## 回顧指令

對話結束時，可以問 AI：

```
這次對話有沒有值得記錄的？
- 踩到的雷 → LEARNINGS.md
- 好的寫法 → EXAMPLES.md

有的話幫我更新
```

---

## 檔案說明

| 檔案 | 需要改？ | 說明 |
|------|----------|------|
| **PROJECT.md** | ⭐ 要填 | 專案名稱、描述、護欄 |
| AI_RULES.md | 不用 | AI 工作模式、禁止事項 |
| ARCHITECTURE_STANDARD.md | 不用 | 架構設計標準 |
| PROJECT_TEMPLATE.md | 不用 | 專案結構、Checklist |
| WORKFLOW_PLAYBOOK.md | 不用 | 新增功能、修 Bug 流程 |
| PROMPT_MODULES.md | 不用 | 常用提示詞模板 |
| **LEARNINGS.md** | 自動長 | 踩雷記錄（AI 建議新增） |
| **EXAMPLES.md** | 自動長 | 寫法範例（AI 建議新增） |

---

*複製此資料夾，AI 就會越用越聰明*
