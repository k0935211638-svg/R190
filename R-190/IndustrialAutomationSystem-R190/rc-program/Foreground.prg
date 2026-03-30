'-------------------------------------------------------------------------------------------------------------------------------
' 24BJ8 Foreground Program
' TCP Server on #202, port = 57020
' Handles: Motor control, Move commands, Custom functions (ExchangeA/B, SendToA/B, ReceiveFromA/B)
'
' 仿 NHL_EPSON_Program 架構設計
'-------------------------------------------------------------------------------------------------------------------------------

Global String g_RobotType$

Function main
    String Cmd$, Para_1$, Para_2$, Para_3$, Para_4$, Para_5$

    OnErr GoTo eHandler
    ShowMsg("24BJ8 Foreground program started.")

    Do
        OpenNet #202 As Server
        ShowMsg("Wait for Connect to #202")
        WaitNet #202
        ShowMsg("#202 connected!")

Do_Run:
        Do
            Input #202, Cmd$, Para_1$, Para_2$, Para_3$, Para_4$, Para_5$
            Print Time$, ": ", "[202]Received: ", Cmd$

            Select Cmd$
                ' ===== 基本控制 =====
                Case "Set_Motor_ON"
                    Set_Motor_ON
                Case "Set_Motor_OFF"
                    Set_Motor_OFF
                Case "GoHome"
                    GoHome

                ' ===== 三種動作模式 =====
                Case "ExchangeA"
                    ExchangeA
                Case "ExchangeB"
                    ExchangeB
                Case "SendToA"
                    SendToA
                Case "SendToB"
                    SendToB
                Case "ReceiveFromA"
                    ReceiveFromA
                Case "ReceiveFromB"
                    ReceiveFromB

                ' ===== 測試指令 =====
                Case "TestMsg"
                    Print #202, "TestMsg,202,OK"
                Case "Close_Main_Program"
                    GoTo Do_Func_End

                Default
                    Print #202, Cmd$, ",202,NG"
            Send
        Loop
    Loop

eHandler:
    ShowMsg("[202]Error occured:")
    ShowErrorMsg
    Print #202, "EPSON Robot Error Message:", Err, ",", ErrMsg$(Err)
    GoTo Do_Run

Do_Func_End:
Fend

'-------------------------------------------------------------------------------------------------------------------------------
' Initialize robot settings
'-------------------------------------------------------------------------------------------------------------------------------
Function Initialize_Robot
    Reset
    Power High
    Tool 0
Fend

'-------------------------------------------------------------------------------------------------------------------------------
' Motor ON
'-------------------------------------------------------------------------------------------------------------------------------
Function Set_Motor_ON
    Motor On
    Wait 0.2
    Initialize_Robot
    Print #202, "Set_Motor_ON,1"
Fend

'-------------------------------------------------------------------------------------------------------------------------------
' Motor OFF
'-------------------------------------------------------------------------------------------------------------------------------
Function Set_Motor_OFF
    Power Low
    Wait 0.2
    Motor Off
    Print #202, "Set_Motor_OFF,1"
Fend

'-------------------------------------------------------------------------------------------------------------------------------
' GoHome - 回安全位置
'-------------------------------------------------------------------------------------------------------------------------------
Function GoHome
    OnErr GoTo eHandler

    ' 關閉所有夾爪動作
    Off 0, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11

    ' 回 Home
    Jump Home1

    Print #202, "GoHome,1"
    Exit Function

eHandler:
    Print #202, "GoHome,0"
Fend

'-------------------------------------------------------------------------------------------------------------------------------
' ExchangeA - 交換A區
' 動作：進料區取新料 → A區取完成品 → 放新料 → 進料區放完成品
'
' 夾爪配置（仿 NHL）：
' 夾爪1: OUT0(真空), OUT3(閉合), OUT6(打開), OUT4(上), OUT5(下)
' 夾爪2: OUT8(上), OUT9(下), OUT10(打開), OUT11(閉合)
'-------------------------------------------------------------------------------------------------------------------------------
Function ExchangeA
    OnErr GoTo eHandler

    ' ===== 1. 從 Home 到進料區，夾爪1取新料 =====
    Jump Home1
    Jump GetPCB
    On 0           ' 夾爪1 真空 ON
    On 3           ' 夾爪1 閉合
    Wait 1

    ' ===== 2. 移動到 A 區 =====
    Jump PutPCB
    Off 0
    Off 3
    Wait 0.5
    On 2
    On 5
    Wait 1
    On 7           ' 定位銷
    Wait 1

    ' ===== 3. 到 A 區，夾爪2取完成品 + 夾爪1放新料 =====
    Jump PutGoods_A

    ' 夾爪2 下壓取完成品
    On 9
    Wait 1
    On 11          ' 夾爪2 閉合
    Wait 1.5

    ' 夾爪2 上升
    Off 9
    On 8
    Wait 0.5

    ' 夾爪1 放新料
    Off 7          ' 鬆開定位
    On 6           ' 夾爪1 打開
    Wait 0.5
    Off 5
    On 4

    ' ===== 4. 移動到出料區，夾爪2放完成品 =====
    Jump PutGoods_D
    Wait 1
    Off 11         ' 夾爪2 打開
    On 10
    Wait 0.5
    Off 9
    On 8

    ' ===== 5. 回 Home =====
    Jump Home1
    Off 2
    Off 4
    Off 6
    Off 8
    Off 10

    Print #202, "ExchangeA,1"
    Exit Function

eHandler:
    Print #202, "ExchangeA,0"
Fend

'-------------------------------------------------------------------------------------------------------------------------------
' ExchangeB - 交換B區（與A區相同結構，改用B區點位）
'-------------------------------------------------------------------------------------------------------------------------------
Function ExchangeB
    OnErr GoTo eHandler

    Jump Home1
    Jump GetPCB
    On 0
    On 3
    Wait 1

    Jump PutPCB
    Off 0
    Off 3
    Wait 0.5
    On 2
    On 5
    Wait 1
    On 7
    Wait 1

    Jump PutGoods_B

    On 9
    Wait 1
    On 11
    Wait 1.5

    Off 9
    On 8
    Wait 0.5

    Off 7
    On 6
    Wait 0.5
    Off 5
    On 4

    Jump PutGoods_D
    Wait 1
    Off 11
    On 10
    Wait 0.5
    Off 9
    On 8

    Jump Home1
    Off 2
    Off 4
    Off 6
    Off 8
    Off 10

    Print #202, "ExchangeB,1"
    Exit Function

eHandler:
    Print #202, "ExchangeB,0"
Fend

'-------------------------------------------------------------------------------------------------------------------------------
' SendToA - 單純送A區
' 動作：進料區取新料 → A區放新料
'-------------------------------------------------------------------------------------------------------------------------------
Function SendToA
    OnErr GoTo eHandler

    ' ===== 1. 到進料區取料 =====
    Jump Home1
    Jump GetPCB
    On 0           ' 夾爪1 吸取
    On 3
    Wait 1

    ' ===== 2. 移動到 A 區放料 =====
    Jump PutPCB
    Off 0
    Off 3
    Wait 0.5
    On 2
    On 5
    Wait 1
    On 7
    Wait 1
    Jump PutGoods_A
    Wait 1
    Off 7
    On 6           ' 夾爪1 打開
    Wait 0.5
    Off 5
    On 4

    ' ===== 3. 回 Home =====
    Jump Home1
    Off 2
    Off 4
    Off 6

    Print #202, "SendToA,1"
    Exit Function

eHandler:
    Print #202, "SendToA,0"
Fend

'-------------------------------------------------------------------------------------------------------------------------------
' SendToB - 單純送B區
'-------------------------------------------------------------------------------------------------------------------------------
Function SendToB
    OnErr GoTo eHandler

    Jump Home1
    Jump GetPCB
    On 0
    On 3
    Wait 1

    Jump PutPCB
    Off 0
    Off 3
    Wait 0.5
    On 2
    On 5
    Wait 1
    On 7
    Wait 1
    Jump PutGoods_B
    Wait 1
    Off 7
    On 6
    Wait 0.5
    Off 5
    On 4

    Jump Home1
    Off 2
    Off 4
    Off 6

    Print #202, "SendToB,1"
    Exit Function

eHandler:
    Print #202, "SendToB,0"
Fend

'-------------------------------------------------------------------------------------------------------------------------------
' ReceiveFromA - 單純收A區
' 動作：A區取完成品 → 出料區放完成品
'-------------------------------------------------------------------------------------------------------------------------------
Function ReceiveFromA
    OnErr GoTo eHandler

    ' ===== 1. 到 A 區取完成品 =====
    Jump Home1
    Jump GetGoods_A
    On 9           ' 夾爪2 下壓
    Wait 1
    On 11          ' 夾爪2 閉合
    Wait 1.5

    ' ===== 2. 移動到出料區 =====
    Jump PutGoods_D
    Wait 1
    Off 11         ' 夾爪2 打開
    On 10
    Wait 0.5
    Off 9          ' 夾爪2 上升
    On 8

    ' ===== 3. 回 Home =====
    Jump GetGoods_AZ
    Jump Home1
    Off 8
    Off 10

    Print #202, "ReceiveFromA,1"
    Exit Function

eHandler:
    Print #202, "ReceiveFromA,0"
Fend

'-------------------------------------------------------------------------------------------------------------------------------
' ReceiveFromB - 單純收B區
'-------------------------------------------------------------------------------------------------------------------------------
Function ReceiveFromB
    OnErr GoTo eHandler

    Jump Home1
    Jump GetGoods_B
    On 9
    Wait 1
    On 11
    Wait 1.5

    Jump PutGoods_D
    Wait 1
    Off 11
    On 10
    Wait 0.5
    Off 9
    On 8

    Jump GetGoods_BZ
    Jump Home1
    Off 8
    Off 10

    Print #202, "ReceiveFromB,1"
    Exit Function

eHandler:
    Print #202, "ReceiveFromB,0"
Fend

'-------------------------------------------------------------------------------------------------------------------------------
' ShowMsg - 顯示訊息（Console）
'-------------------------------------------------------------------------------------------------------------------------------
Function ShowMsg(msg$ As String)
    Print Time$, ": ", msg$
Fend

'-------------------------------------------------------------------------------------------------------------------------------
' ShowErrorMsg - 顯示錯誤訊息
'-------------------------------------------------------------------------------------------------------------------------------
Function ShowErrorMsg
    Print "Error Number: ", Err
    Print "Error Message: ", ErrMsg$(Err)
Fend
