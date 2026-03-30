namespace IndustrialAutomation.Application.Models;

/// <summary>
/// R-190 氣嘴組裝機 錯誤代碼對照表
/// </summary>
public static class ErrorCodeMap
{
    private static readonly Dictionary<ErrorCode, ErrorInfo> _map = new()
    {
        // ===== 1xxx 進出料站（主軌道）=====

        [ErrorCode.E1101] = new("Buffer 擋料氣缸上升逾時", "檢查氣壓/氣缸"),
        [ErrorCode.E1102] = new("出料擋料氣缸上升逾時", "檢查氣壓/氣缸"),
        [ErrorCode.E1103] = new("Buffer 擋料氣缸下降逾時", "檢查氣壓/氣缸"),
        [ErrorCode.E1104] = new("載板進料逾時", "檢查軌道/馬達"),
        [ErrorCode.E1105] = new("Buffer 擋料氣缸上升逾時（復位）", "檢查氣壓/氣缸"),
        [ErrorCode.E1106] = new("頂升氣缸上升逾時", "檢查氣壓/氣缸"),
        [ErrorCode.E1107] = new("底蓋無料", "檢查進料/感測器 IN16"),

        [ErrorCode.E1112] = new("頂升氣缸下降逾時", "檢查氣壓/氣缸"),
        [ErrorCode.E1113] = new("出料擋料氣缸下降逾時", "檢查氣壓/氣缸"),
        [ErrorCode.E1114] = new("出料逾時", "檢查軌道/馬達"),
        [ErrorCode.E1115] = new("出料擋料氣缸上升逾時（復位）", "檢查氣壓/氣缸"),

        // ===== 2xxx 供料機 =====

        [ErrorCode.E2001] = new("供料機推出逾時", "檢查側推氣缸 OUT57/IN29"),
        [ErrorCode.E2002] = new("供料機收回逾時", "檢查側推氣缸 OUT58"),
        [ErrorCode.E2003] = new("供料機送料逾時", "檢查輸送帶/振動盤 IN25+IN26"),
        [ErrorCode.E2004] = new("供料機側推到位逾時", "檢查 IN61 感測器"),

        // ===== 3xxx 分度盤 =====

        // --- 工位一：取料旋轉 ---
        [ErrorCode.E3101] = new("取料夾爪前進逾時", "檢查取料氣缸"),
        [ErrorCode.E3102] = new("取料吸料逾時", "檢查真空/氣壓"),
        [ErrorCode.E3103] = new("取料夾爪後退逾時", "檢查取料氣缸"),
        [ErrorCode.E3104] = new("取料真空確認失敗", "檢查真空感測器"),
        [ErrorCode.E3105] = new("旋轉區套位氣缸前進逾時", "檢查套位氣缸"),
        [ErrorCode.E3106] = new("放料到旋轉區逾時", "檢查放料動作"),
        [ErrorCode.E3107] = new("套位氣缸後退逾時", "檢查套位氣缸"),
        [ErrorCode.E3108] = new("真空破確認失敗", "檢查真空破動作"),
        [ErrorCode.E3109] = new("旋轉夾爪前進逾時", "檢查旋轉夾爪氣缸"),
        [ErrorCode.E3110] = new("旋轉夾爪夾取確認逾時", "檢查旋轉夾爪"),
        [ErrorCode.E3111] = new("旋轉氣缸旋轉逾時", "檢查旋轉氣缸"),
        [ErrorCode.E3112] = new("旋轉到位確認逾時", "檢查旋轉到位感測"),
        [ErrorCode.E3113] = new("到位夾爪前進逾時", "檢查到位夾爪氣缸"),
        [ErrorCode.E3114] = new("旋轉夾爪釋放逾時", "檢查旋轉夾爪"),
        [ErrorCode.E3115] = new("旋轉夾爪後退逾時", "檢查旋轉夾爪氣缸"),
        [ErrorCode.E3116] = new("旋轉氣缸回原位逾時", "檢查旋轉氣缸"),
        [ErrorCode.E3117] = new("到位夾爪夾取確認逾時", "檢查到位夾爪"),
        [ErrorCode.E3118] = new("到位夾爪後退逾時", "檢查到位夾爪氣缸"),

        // --- 工位一：解鎖氣缸 ---
        [ErrorCode.E3150] = new("工位一解鎖氣缸開逾時", "檢查 OUT65/IN65"),
        [ErrorCode.E3151] = new("工位一解鎖氣缸閉逾時", "檢查 OUT66/IN66"),

        // --- 工位二：螺絲鎖附 ---
        [ErrorCode.E3201] = new("螺絲站夾緊逾時", "檢查夾緊氣缸 OUT67"),
        [ErrorCode.E3202] = new("螺絲站真空吸逾時", "檢查真空 OUT33"),
        [ErrorCode.E3203] = new("螺絲站Z軸下降取料逾時", "檢查Z軸氣缸"),
        [ErrorCode.E3204] = new("螺絲站Z軸上升逾時", "檢查Z軸氣缸"),
        [ErrorCode.E3205] = new("螺絲站真空感知失敗（已重試3次）", "檢查 IN33 真空感測器/螺絲供料"),
        [ErrorCode.E3206] = new("螺絲站Y軸前進逾時", "檢查Y軸氣缸"),
        [ErrorCode.E3207] = new("螺絲站啟動鎖螺絲逾時", "檢查電動起子 OUT37"),
        [ErrorCode.E3208] = new("螺絲站Z軸下降鎖附逾時", "檢查Z軸氣缸"),
        [ErrorCode.E3209] = new("螺絲站鎖附等待逾時", "檢查鎖附動作"),
        [ErrorCode.E3210] = new("螺絲站停止鎖螺絲逾時", "檢查電動起子"),
        [ErrorCode.E3211] = new("螺絲站Z軸上升逾時", "檢查Z軸氣缸"),
        [ErrorCode.E3212] = new("螺絲站Y軸後退逾時", "檢查Y軸氣缸"),
        [ErrorCode.E3213] = new("螺絲站鬆開逾時", "檢查夾緊氣缸"),

        // --- 工位三：PLC 握手 ---
        [ErrorCode.E3301] = new("PLC Ready 逾時", "檢查外部 PLC 通訊 EM5230.0"),
        [ErrorCode.E3302] = new("工位三解鎖氣缸前進逾時", "檢查 OUT69/IN69"),
        [ErrorCode.E3303] = new("通知 PLC 可取料失敗", "檢查 EM5240.0 寫入"),
        [ErrorCode.E3304] = new("PLC 取料完成逾時", "檢查外部 PLC 通訊 EM5230.1"),
        [ErrorCode.E3305] = new("關閉通知失敗", "檢查 EM5240.0 清除"),
        [ErrorCode.E3306] = new("工位三解鎖氣缸後退逾時", "檢查 OUT70/IN70"),

        // --- 分度盤旋轉 ---
        [ErrorCode.E3900] = new("分度盤旋轉逾時", "檢查步進馬達"),
        [ErrorCode.E3901] = new("分度盤工位一異常有料", "手動清除工位一料件"),
        [ErrorCode.E3902] = new("分度盤旋轉前氣缸未復位", "檢查各工位氣缸狀態"),

        // ===== 5xxx Robot 手臂 =====

        [ErrorCode.E5001] = new("Robot 通用錯誤", "檢查 Robot 狀態/路徑"),
        [ErrorCode.E5002] = new("視覺取氣嘴失敗", "檢查視覺/供料機/夾爪"),
        [ErrorCode.E5003] = new("放氣嘴失敗", "檢查 Robot 路徑/PutCG0 點位"),
        [ErrorCode.E5004] = new("取產品+組裝失敗", "檢查 Robot 路徑/CY 夾爪"),

        // ===== 9xxx 系統安全 =====

        [ErrorCode.E9001] = new("緊急停止", "解除 E-Stop 後復歸"),
        [ErrorCode.E9002] = new("安全門開啟", "關閉安全門後復歸"),
        [ErrorCode.E9003] = new("PLC 通訊斷線", "檢查網路連線"),
        [ErrorCode.E9004] = new("Robot 通訊斷線", "檢查 Robot 連線"),
    };

    /// <summary>
    /// 取得錯誤資訊
    /// </summary>
    public static ErrorInfo Get(ErrorCode code)
    {
        if (_map.TryGetValue(code, out var info))
            return info;

        return new ErrorInfo($"未知錯誤 {code}", "請聯繫工程師");
    }

    /// <summary>
    /// 取得錯誤代碼的完整顯示文字
    /// </summary>
    public static string GetDisplayText(ErrorCode code)
    {
        var info = Get(code);
        return $"[{code}] {info.Message}";
    }

    /// <summary>
    /// 取得所有錯誤代碼（UI 用）
    /// </summary>
    public static IReadOnlyDictionary<ErrorCode, ErrorInfo> GetAll() => _map;
}
