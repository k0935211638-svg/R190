'-------------------------------------------------------------------------------------------------------------------------------
'背景主程式，預設通訊開在#203，port = 57010
'-------------------------------------------------------------------------------------------------------------------------------
Global String g_RobotType$
Function Z_TestAB
	Power High
	Speed 40
	Accel 40, 40
	Do While True
		Go TestA
		Go TestB
	Loop
Fend
Function BgMain

	String Cmd$, Para_1$, Para_2$, Para_3$, Para_4$, Para_5$, Para_6$, Para_7$, Para_8$, Para_9$, Para_10$, Para_11$, Para_12$, Para_13$, Para_14$, Para_15$
	
	



	ShowMsg("Start background service.")

	Do
		'SetNet #203, "127.0.0.1", 50002, CRLF, NONE, 0
		OpenNet #203 As Server '開啟連接埠將控制器設為Sever端
		ShowMsg("Wait for connect to #203.")
		WaitNet #203 '等待該連接埠被連線
		ShowMsg("#203 connected!")
	
'接收命令迴圈
'Command,參數1,參數2,...,參數7B

		Do
			Input #203, Cmd$, Para_1$, Para_2$, Para_3$, Para_4$, Para_5$, Para_6$, Para_7$, Para_8$, Para_9$, Para_10$, Para_11$, Para_12$, Para_13$, Para_14$, Para_15$   '掃描連接埠接收指令
			Print Time$, ": ", "[203]Received: ", Cmd$, ",", Para_1$, ",", Para_2$, ",", Para_3$, ",", Para_4$, ",", Para_5$, ",", Para_6$, ",", Para_7$, ",", Para_8$, ",", Para_9$, ",", Para_10$, ",", Para_11$, ",", Para_12$, ",", Para_13$, ",", Para_14$, ",", Para_15$ '顯示接受到知指令
			Select Cmd$ '比對所接收的指令選取相對應動作函數
				Case "Set_Robot_Type" 'ok
					Set_Robot_Type(Para_1$)
				Case "Get_IO_Input" 'ok
					Get_IO_Input
				Case "Get_IO_Output" 'ok
					Get_IO_Output
				Case "Get_Joint" 'ok
					Get_Joint
				Case "Get_Point" 'ok
					Get_Point
				Case "Set_PointN"
					Set_PointN(Para_1$, Para_2$, Para_3$, Para_4$, Para_5$, Para_6$)
				Case "Get_PointN" 'ok
					Get_PointN(Para_1$)
			   	Case "Set_Output" 'ok
			   		Set_Output(Para_1$, Para_2$)
				Case "Reset_Error"
					Reset_Error
				Case "Reset_EMG"
					Reset_EMG
				Case "Get_Status"	'ok
					Get_Status
			   	Case "TestMsg"
			   		Print #203, "TestMsg,203,OK"
			   	Case "Main_Program_Start" 'ok
			   		StartMain main
			   		Print #203, "Main_Program_Start,1"
			   	Case "Main_Program_Pause" 'ok
			   		Halt main
			   		Print #203, "Main_Program_Pause,1"
			   	Case "Main_Program_Resume" 'ok
			   		Resume main
			   		Print #203, "Main_Program_Resume,1"
			   	Case "Close_Main_Port" 'ok
			   		ShowMsg("Program stop,close port 202")
			   		Print #203, "Close_Main_Port,1"
			   		CloseNet #202
			   	Case "Close_BG_Program" 'ok
			   		ShowMsg("Close port 203")
			   		'Print #203, "Close_BG_Program,1"
			   		CloseNet #203
			   		GoTo Do_Next_Loop
			    Default
			    	ShowMsg("Error Message")
					Print #203, Cmd$, ",203,NG"
			Send
		Loop
		eHandler:
			ShowMsg("[203]Error occured:")
			ShowErrorMsg
			ShowMsg("Close port 203")
			CloseNet #203
			Reset Error
			Reset
		Do_Next_Loop:
	Loop
Fend

'-------------------------------------------------------------------------------------------------------------------------------
'回傳時間訊息的Message Display
'-------------------------------------------------------------------------------------------------------------------------------
Function ShowMsg(Msg$ As String)
	Print Time$, ": ", Msg$
Fend

'-------------------------------------------------------------------------------------------------------------------------------
'顯示錯誤訊息的Displayer
'-------------------------------------------------------------------------------------------------------------------------------
Function ShowErrorMsg
	Integer errTask
	Integer Errflg
	Print "The Error code is ", Err '顯示錯誤待碼
	Print "The Error Message is ", ErrMsg$(Err) '顯示錯誤訊息
	errTask = Ert
	Errflg = 1
	If errTask > 0 Then
		Print "Task number in which error occurred is ", errTask
		Print "The line where the error occurred is Line ", Erl(errTask)
		If Era(errTask) > 0 Then
			Print "Joint which caused the error is ", Era(errTask)
		EndIf
	EndIf
Fend

'-------------------------------------------------------------------------------------------------------------------------------
'設定Reset Error，背景輸出，執行時如果main正在執行，則會導致main中斷，需要重新透過program start啟動
'TX: Reset_Error,1,1,1,1,1,1,1
'RX: Reset_Error,1
'-------------------------------------------------------------------------------------------------------------------------------
Function Reset_Error
	Reset Error
	Print #203, "Reset_Error,1"
Fend
'-------------------------------------------------------------------------------------------------------------------------------
'設定Reset EMG，背景輸出
'TX: Reset_EMG,1,1,1,1,1,1,1
'RX: Reset_EMG,1
'-------------------------------------------------------------------------------------------------------------------------------
Function Reset_EMG
	Reset
	Print #203, "Reset_EMG,1"
Fend
'-------------------------------------------------------------------------------------------------------------------------------
'設定Reset Error，背景輸出，執行時如果main正在執行，則會導致main中斷，需要重新透過program start啟動
'TX: Reset_Error,1,1,1,1,1,1,1
'RX: Reset_Error,1
'-------------------------------------------------------------------------------------------------------------------------------
Function Get_Status
	String D_Motor$, D_TEACH$, D_EMG$, D_ERROR$, D_AUTO$
	If Motor = Off Then
		D_Motor$ = "0"
		Else
		D_Motor$ = "1"
	EndIf
	If ErrorOn Then
		D_ERROR$ = "1"
		Else
		D_ERROR$ = "0"
	EndIf
	If EStopOn Then
		D_EMG$ = "1"
		Else
		D_EMG$ = "0"
	EndIf
	If CtrlInfo(7) Then
		D_AUTO$ = "1"
		D_TEACH$ = "0"
		Else
		D_AUTO$ = "0"
		D_TEACH$ = "1"
	EndIf
	'Print #203, "Get_Status,", D_Motor$, ",", D_TEACH$, ",", D_EMG$, ",", D_ERROR$, ",", D_AUTO$, ",", TaskState(1)
	Print #203, "Get_Status,", D_Motor$, ",", D_TEACH$, ",", D_EMG$, ",", D_ERROR$, ",", D_AUTO$, ",", CtrlInfo(1)
Fend

'-------------------------------------------------------------------------------------------------------------------------------
'讀取控制器IO板輸入狀態，背景輸出
'TX: Get_IO_Input,1,1,1,1,1,1,1
'RX: Get_IO_Input,5,9>>>5: 0000000000000101, 9: 0000100100000000  >> 0000100100000101
'-------------------------------------------------------------------------------------------------------------------------------
Function Get_IO_Input
'	Print #202, "Get_IO_Input,", In(0), ",", In(1), ",", In(2), ",", In(3), ",", In(4), ",", In(5), ",", In(6), ",", In(7), ",", In(8), ",", In(9), ",", In(10), ",", In(11), ",", In(12), ",", In(13), ",", In(14), ",", In(15)
	Print #203, "Get_IO_Input,", In(0), ",", In(1)
Fend

'-------------------------------------------------------------------------------------------------------------------------------
'讀取控制器IO板輸出狀態，背景輸出
'TX: Get_IO_Output,1,1,1,1,1,1,1
'RX: Get_IO_Outut,5,9>>>5: 0000000000000101, 9: 0000100100000000  >> 0000100100000101
'-------------------------------------------------------------------------------------------------------------------------------
Function Get_IO_Output
'	Print #202, "Get_IO_Output,", Out(0), ",", Out(1), ",", Out(2), ",", Out(3), ",", Out(4), ",", Out(5), ",", Out(6), ",", Out(7), ",", Out(8), ",", Out(9), ",", Out(10), ",", Out(11), ",", Out(12), ",", Out(13), ",", Out(14), ",", Out(15)
	Print #203, "Get_IO_Output,", Out(0), ",", Out(1)
Fend

'-------------------------------------------------------------------------------------------------------------------------------
'讀取Joint狀態，背景輸出
'TX: Get_Joint,1,1,1,1,1,1,1
'RX: Get_Joint,30,60,45,0(度,度,度,度)
'-------------------------------------------------------------------------------------------------------------------------------
Function Get_Joint
	If (g_RobotType$ = "Four_Axis") Then
		Print #203, "Get_Joint,", Agl(1), ",", Agl(2), ",", Agl(3), ",", Agl(4)
	Else
		Print #203, "Get_Joint,", Agl(1), ",", Agl(2), ",", Agl(3), ",", Agl(4), ",", Agl(5), ",", Agl(6)
	EndIf
	
Fend


'-------------------------------------------------------------------------------------------------------------------------------
'讀取Point狀態，背景輸出
'TX: Get_Point,1,1,1,1,1,1,1
'RX: Get_Point,10,10,10,45(mm,mm,mm,度)
'-------------------------------------------------------------------------------------------------------------------------------
Function Get_Point
	If (g_RobotType$ = "Four_Axis") Then
		Print #203, "Get_Point,", CX(CurPos), ",", CY(CurPos), ",", CZ(CurPos), ",", CU(CurPos), ",", Hand(CurPos)
	Else
		Print #203, "Get_Point,", CX(CurPos), ",", CY(CurPos), ",", CZ(CurPos), ",", CU(CurPos), ",", CV(CurPos), ",", CW(CurPos), ",", Hand(CurPos), ",", Elbow(CurPos), ",", Wrist(CurPos), ",", J1Flag(CurPos), ",", J4Flag(CurPos), ",", J6Flag(CurPos)
	EndIf
	
Fend

'-------------------------------------------------------------------------------------------------------------------------------
'設定output，前景輸出
'TX: Set_Output,5,0,1,1,1,1,1>>bit5=0
'RX: Set_Output,5,0
'-------------------------------------------------------------------------------------------------------------------------------
Function Set_Output(Para_1$ As String, Para_2$ As String)
	If (Val(Para_2$) = 0) Then
	Off Val(Para_1$)
	Else
	On Val(Para_1$)
	EndIf
	Print #203, "Set_Output,", Para_1$, ",", Para_2$
Fend

'-------------------------------------------------------------------------------------------------------------------------------
'設定點位表，背景輸出，設定點位數字(Number)、點位名稱(Name)、X座標(CX)、Y座標(CY)、Z座標(CZ)、旋轉(CU)
'TX: Set_PointN,17,Test_Point,50,50,100,45,1
'RX: Set_PointN,17,Test_Point,50,50,100,45
'-------------------------------------------------------------------------------------------------------------------------------
Function Set_PointN(Number$ As String, Name$ As String, CX$ As String, CY$ As String, CZ$ As String, CU$ As String)
	PLabel Val(Number$), Name$
	P(Val(Number$)) = XY(Val(CX$), Val(CY$), Val(CZ$), Val(CU$)) /R
	SavePoints "robot1.pts"
	Print #203, "Set_PointN,", Number$, ",", Name$, ",", CX$, ",", CY$, ",", CZ$, ",", CU$
Fend

'-------------------------------------------------------------------------------------------------------------------------------
'讀取點位表，背景輸出，設定點位數字(Number)
'TX: Get_PointN,17,1,1,1,1,1,1
'RX: Get_PointN,17,50,50,100,45
'-------------------------------------------------------------------------------------------------------------------------------
Function Get_PointN(Number$ As String)
	If (g_RobotType$ = "Four_Axis") Then
		Print #203, "Get_PointN,", Number$, ",", CX(P(Val(Number$))), ",", CY(P(Val(Number$))), ",", CZ(P(Val(Number$))), ",", CU(P(Val(Number$))), ",", Hand(P(Val(Number$)))
	Else
		Print #203, "Get_PointN,", Number$, ",", CX(P(Val(Number$))), ",", CY(P(Val(Number$))), ",", CZ(P(Val(Number$))), ",", CU(P(Val(Number$))), ",", CV(P(Val(Number$))), ",", CW(P(Val(Number$))), ",", Hand(P(Val(Number$))), ",", Elbow(P(Val(Number$))), ",", Wrist(P(Val(Number$))), ",", J1Flag(P(Val(Number$))), ",", J4Flag(P(Val(Number$))), ",", J6Flag(P(Val(Number$)))
	EndIf

Fend

'-------------------------------------------------------------------------------------------------------------------------------
'設定手臂型態，背景輸出
'TX: Set_Robot_Type,Six_Axis
'RX: Set_Robot_Type,Six_Axis
'-------------------------------------------------------------------------------------------------------------------------------
Function Set_Robot_Type(Para_1$ As String)
	Select Para_1$
		Case "Six_Axis"
			g_RobotType$ = "Six_Axis"
			Print #203, "Set_Robot_Type,", Para_1$
			ShowMsg(Para_1$)
		Case "Four_Axis"
			g_RobotType$ = "Four_Axis"
			Print #203, "Set_Robot_Type,", Para_1$
			ShowMsg(Para_1$)
		Default
			ShowMsg(Para_1$)
			Print #203, "Set_Robot_Type,", "NG"
	Send
Fend
