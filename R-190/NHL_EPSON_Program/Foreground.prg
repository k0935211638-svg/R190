'-------------------------------------------------------------------------------------------------------------------------------
'�e���D�{���A�w�]�q�T�}�b#202�Aport = 57020
'-------------------------------------------------------------------------------------------------------------------------------


Function main

	String Cmd$, Para_1$, Para_2$, Para_3$, Para_4$, Para_5$, Para_6$, Para_7$, Para_8$, Para_9$, Para_10$, Para_11$, Para_12$, Para_13$, Para_14$, Para_15$




	OnErr GoTo eHandler
	ShowMsg("Foreground program started.")

	Do
		'SetNet #202, "127.0.0.1", 50001, CRLF, NONE, 0
		OpenNet #202 As Server '�}�ҳs����N����]��Sever��
		ShowMsg("Wait for Connect to #202")
		WaitNet #202 '���ݸӳs����Q�s�u
		ShowMsg("#202 connected!")

'�����R�O�j��
'Command,�Ѽ�1,�Ѽ�2,...,�Ѽ�7B
Do_Run:
		Do
			Input #202, Cmd$, Para_1$, Para_2$, Para_3$, Para_4$, Para_5$, Para_6$, Para_7$, Para_8$, Para_9$, Para_10$, Para_11$, Para_12$, Para_13$, Para_14$, Para_15$  '���y�s���𱵦����O
			Print Time$, ": ", "[202]Received: ", Cmd$, ",", Para_1$, ",", Para_2$, ",", Para_3$, ",", Para_4$, ",", Para_5$, ",", Para_6$, ",", Para_7$, ",", Para_8$, ",", Para_9$, ",", Para_10$, ",", Para_11$, ",", Para_12$, ",", Para_13$, ",", Para_14$, ",", Para_15$ '��ܱ����쪾���O
			Select Cmd$ '���ұ��������O����۹����ʧ@���?
				Case "Set_Motor_ON" 'ok
					Set_Motor_ON
				Case "Set_Motor_OFF" 'ok
					Set_Motor_OFF
				Case "Get_Tool"
					Get_Tool
				Case "Set_Tool" 'ok
					Set_Tool(Para_1$)
				Case "Get_Speed"
					Get_Speed
			   	Case "Set_PTP_Speed"
			   		Set_PTP_Speed(Para_1$, Para_2$, Para_3$)
			   	Case "Set_CP_Linear_Speed"
			   		Set_CP_Linear_Speed(Para_1$, Para_2$, Para_3$)
			   	Case "Set_CP_Rotation_Speed"
			   		Set_CP_Rotation_Speed(Para_1$, Para_2$, Para_3$)
			   	Case "Set_SpeedFactor" 'ok
			   		Set_SpeedFactor(Para_1$)
			   	Case "Set_Move_Speed"
			   		Set_Move_Speed(Para_1$, Para_2$, Para_3$, Para_4$, Para_5$, Para_6$)
			   	Case "Move_Joint" 'ok
			   		Move_Joint(Para_1$, Para_2$, Para_3$, Para_4$, Para_5$, Para_6$)
			   	Case "Move_Point" 'ok
			   		Move_Point(Para_1$, Para_2$, Para_3$, Para_4$, Para_5$, Para_6$, Para_7$, Para_8$, Para_9$, Para_10$, Para_11$, Para_12$, Para_13$)
			   	Case "Move_PointN" 'ok
			   		Move_PointN(Para_1$, Para_2$, Para_3$, Para_4$, Para_5$, Para_6$, Para_7$, Para_8$)
			   	Case "Customize" 'ok
			   		Customize
			   	Case "UpVision"
			   		Go_UpVision
			   	Case "GetCG_XYU"
			   		GetCG_XYU(Para_1$, Para_2$, Para_3$)
			   	Case "Put_Rose"
			   		Put_Rose
			   	Case "Get_Put_Deke"
			   		Get_Put_Deke
			   	Case "GoHome"
			   		Go_Home
			   	Case "TestMsg"
			   		Print #202, "TestMsg,202,OK"
			   	Case "Close_Main_Program" 'ok
			   		'Print #202, "Close_Main_Program,1"
			   		'ShowMsg("Program stop,close port 202")
			   		'CloseNet #202
			   		GoTo Do_Func_End
			    Default
					Print #202, Cmd$, ",202,NG"
			Send
		Loop
	Loop
		'���~�B�z�A��ܿ��~�N�X�������s�u
		eHandler: '���O�ΰʧ@���~�B�z
			ShowMsg("[202]Error occured:")
			ShowErrorMsg
			Print #202, "EPSON Robot Error Message:", Err, ",", ErrMsg$(Err)
			'ShowMsg("Close port 203")
			'CloseNet #203 '�]�����~�|�j�������Ƶ{���A�ҥH�ݭn���j�������Ƶ{����port
			'ShowMsg("Close port 202")
			'CloseNet #202 '�����s����
			GoTo Do_Run

Do_Func_End:
Fend

'-------------------------------------------------------------------------------------------------------------------------------
'��l�Ƶ{��
'�]�w�w�]�t�צ�m���Ѽ�
'-------------------------------------------------------------------------------------------------------------------------------
Function Initialize_Robot '��l�Ƥ��u
'	If Motor = Off Then Motor On '�P�_���u���F�O�_�E�ϡA�Y���_�h�}��
	'Power Low '�N�B��u�v�լ��C

	Reset '���m���
	'Off 1 '����Out1
	Power High '�N�B��u�v�լ���
	'Speed 100 '�]�w�B��t��
	'Accel 100, 100 '�B��[�t��
	'SpeedR 500 '�u�����t��
	'AccelR 2500, 2500 '�u�����[�t��
	'SpeedS 1000 '�u�ʲ��ʳt��
	'AccelS 10000, 10000 '4�b�i�H�]25000�u�ʲ��ʥ[�t��
	Tool 0
	
Fend

'-------------------------------------------------------------------------------------------------------------------------------
'�]�wPTP(Pose To Pose)Speed�ȡB�[�t�סB��t�סA�e����X
'TX: Set_PTP_Speed,75,1,1,1,1,1,1
'RX: Set_PTP_Speed,75,1,1
'-------------------------------------------------------------------------------------------------------------------------------
Function Set_PTP_Speed(Speed$ As String, Accel$ As String, Decel$ As String)
		Speed Val(Speed$) '�t�׳]�w��
		Accel Val(Accel$), Val(Decel$)
	Print #202, "Set_PTP_Speed,", Speed$, ",", Accel$, ",", Decel$
Fend
'-------------------------------------------------------------------------------------------------------------------------------
'�]�wCP(Continuous Path)Speed�ȡB�[�t�סB��t�סA�e����X
'TX: Set_CP_Linear_Speed,75,1,1,1,1,1,1
'RX: Set_CP_Linear_Speed,75,1,1
'-------------------------------------------------------------------------------------------------------------------------------
Function Set_CP_Linear_Speed(SpeedS$ As String, AccelS$ As String, DecelS$ As String)
		SpeedS Val(SpeedS$) '�t�׳]�w��
		AccelS Val(AccelS$), Val(DecelS$)
	Print #202, "Set_CP_Linear_Speed,", SpeedS$, ",", AccelS$, ",", DecelS$
Fend
'-------------------------------------------------------------------------------------------------------------------------------
'�]�wCP(Continuous Path)Speed�ȡB�[�t�סB��t�סA�e����X
'TX: Set_CP_Rotation_Speed,75,1,1,1,1,1,1
'RX: Set_CP_Rotation_Speed,75,1,1
'-------------------------------------------------------------------------------------------------------------------------------
Function Set_CP_Rotation_Speed(SpeedR$ As String, AccelR$ As String, DecelR$ As String)
		SpeedR Val(SpeedR$) '�t�׳]�w��
		AccelR Val(AccelR$), Val(DecelR$)
	Print #202, "Set_CP_Rotation_Speed,", SpeedR$, ",", AccelR$, ",", DecelR$
Fend

'-------------------------------------------------------------------------------------------------------------------------------
'�]�wSpeed��v�A�e����X
'TX: Set_SpeedFactor,75,1,1,1,1,1,1
'RX: Set_SpeedFactor,75
'-------------------------------------------------------------------------------------------------------------------------------
Function Set_SpeedFactor(SpeedFactor$ As String)
		SpeedFactor Val(SpeedFactor$)
	Print #202, "Set_SpeedFactor,", SpeedFactor$
Fend

'-------------------------------------------------------------------------------------------------------------------------------
'�]�wTool�A�e����X
'TX: Set_Tool,0,1,1,1,1,1,1
'RX: Set_Tool,0
'-------------------------------------------------------------------------------------------------------------------------------
Function Set_Tool(Tool$ As String)
		Tool Val(Tool$)
	Print #202, "Set_Tool,", Tool$
Fend

'-------------------------------------------------------------------------------------------------------------------------------
'�]�wMove_Joint�A�e����X�A�]�wJ1~J6
'TX: Move_Joint,MoveL,10.1,20.2,30.3,40.4,50.5,60.6
'RX: Move_Joint,MoveL,10.1,20.2,30.3,40.4,50.5,60.6,1
'-------------------------------------------------------------------------------------------------------------------------------
Function Move_Joint(J1$ As String, J2$ As String, J3$ As String, J4$ As String, J5$ As String, J6$ As String)
	If (g_RobotType$ = "Four_Axis") Then
		Go AglToPls(Val(J1$), Val(J2$), Val(J3$), Val(J4$))
	Else
		Go AglToPls(Val(J1$), Val(J2$), Val(J3$), Val(J4$), Val(J5$), Val(J6$))
	EndIf
		
	Print "Execute: ", "Move_Joint,", J1$, ",", J2$, ",", J3$, ",", J4$, ",", J5$, ",", J6$, " finished."
	Print #202, "Move_Joint", ",", J1$, ",", J2$, ",", J3$, ",", J4$, ",", J5$, ",", J6$, ",1"
	Exit Function
	eHandler:
		Print #202, "Move_Joint", ",", J1$, ",", J2$, ",", J3$, ",", J4$, ",", J5$, ",", J6$, ",0"
Fend

'-------------------------------------------------------------------------------------------------------------------------------
'�]�wMove Point�A�e����X�A�]�w���ʼ˦�(Type)�BCX�BCY�BCZ�BCU
'TX: Move_Point,MoveL,50,50,50,30,1,1
'RX: Move_Point,MoveL,50,50,50,30,1
'-------------------------------------------------------------------------------------------------------------------------------
Function Move_Point(Type$ As String, CX$ As String, CY$ As String, CZ$ As String, CU$ As String, CV$ As String, CW$ As String, Hand$ As String, Elbow$ As String, Wrist$ As String, J1Flag$ As String, J4Flag$ As String, J6Flag$ As String)
	'P(999) = XY(Val(CX$), Val(CY$), Val(CZ$), Val(CU$))
	String Direction$
	Direction$ = Hand$ + Elbow$ + Wrist$
	'ShowMsg(Direction$)
	
	If (g_RobotType$ = "Four_Axis") Then
		Select Type$
			Case "MoveL"
				If Hand$ = "L" Then
					Move XY(Val(CX$), Val(CY$), Val(CZ$), Val(CU$)) /L
				Else
					Move XY(Val(CX$), Val(CY$), Val(CZ$), Val(CU$)) /R
				EndIf
			Case "MoveJ"
				If Hand$ = "L" Then
					Go XY(Val(CX$), Val(CY$), Val(CZ$), Val(CU$)) /L
				Else
					Go XY(Val(CX$), Val(CY$), Val(CZ$), Val(CU$)) /R
				EndIf
			Default
				GoTo eHandler
		Send
	Else
		Select Type$
			Case "MoveL"
				Select Direction$
					Case "RANF" '/R/A/NF
						Move XY(Val(CX$), Val(CY$), Val(CZ$), Val(CU$), Val(CV$), Val(CW$)) /R /A /NF /J1F(Val(J1Flag$)) /J4F(Val(J4Flag$)) /J6F(Val(J6Flag$))
					Case "LANF" '/L/A/NF
						Move XY(Val(CX$), Val(CY$), Val(CZ$), Val(CU$), Val(CV$), Val(CW$)) /L /A /NF /J1F(Val(J1Flag$)) /J4F(Val(J4Flag$)) /J6F(Val(J6Flag$))
					Case "RBNF" '/R/B/NF
						Move XY(Val(CX$), Val(CY$), Val(CZ$), Val(CU$), Val(CV$), Val(CW$)) /R /B /NF /J1F(Val(J1Flag$)) /J4F(Val(J4Flag$)) /J6F(Val(J6Flag$))
					Case "LBNF" '/L/B/NF
						Move XY(Val(CX$), Val(CY$), Val(CZ$), Val(CU$), Val(CV$), Val(CW$)) /L /B /NF /J1F(Val(J1Flag$)) /J4F(Val(J4Flag$)) /J6F(Val(J6Flag$))
					Case "RAF" '/R/A/F
						Move XY(Val(CX$), Val(CY$), Val(CZ$), Val(CU$), Val(CV$), Val(CW$)) /R /A /F /J1F(Val(J1Flag$)) /J4F(Val(J4Flag$)) /J6F(Val(J6Flag$))
					Case "LAF" '/L/A/F
						Move XY(Val(CX$), Val(CY$), Val(CZ$), Val(CU$), Val(CV$), Val(CW$)) /L /A /F /J1F(Val(J1Flag$)) /J4F(Val(J4Flag$)) /J6F(Val(J6Flag$))
					Case "RBF" '/R/B/F
						Move XY(Val(CX$), Val(CY$), Val(CZ$), Val(CU$), Val(CV$), Val(CW$)) /R /B /F /J1F(Val(J1Flag$)) /J4F(Val(J4Flag$)) /J6F(Val(J6Flag$))
					Case "LBF" '/L/B/F
						Move XY(Val(CX$), Val(CY$), Val(CZ$), Val(CU$), Val(CV$), Val(CW$)) /L /B /F /J1F(Val(J1Flag$)) /J4F(Val(J4Flag$)) /J6F(Val(J6Flag$))
					Default
						GoTo eHandler
				Send
				
			Case "MoveJ"
				Select Direction$
					Case "RANF" '/R/A/NF
						Go XY(Val(CX$), Val(CY$), Val(CZ$), Val(CU$), Val(CV$), Val(CW$)) /R /A /NF /J1F(Val(J1Flag$)) /J4F(Val(J4Flag$)) /J6F(Val(J6Flag$))
					Case "LANF" '/L/A/NF
						Go XY(Val(CX$), Val(CY$), Val(CZ$), Val(CU$), Val(CV$), Val(CW$)) /L /A /NF /J1F(Val(J1Flag$)) /J4F(Val(J4Flag$)) /J6F(Val(J6Flag$))
					Case "RBNF" '/R/B/NF
						Go XY(Val(CX$), Val(CY$), Val(CZ$), Val(CU$), Val(CV$), Val(CW$)) /R /B /NF /J1F(Val(J1Flag$)) /J4F(Val(J4Flag$)) /J6F(Val(J6Flag$))
					Case "LBNF" '/L/B/NF
						Go XY(Val(CX$), Val(CY$), Val(CZ$), Val(CU$), Val(CV$), Val(CW$)) /L /B /NF /J1F(Val(J1Flag$)) /J4F(Val(J4Flag$)) /J6F(Val(J6Flag$))
					Case "RAF" '/R/A/F
						Go XY(Val(CX$), Val(CY$), Val(CZ$), Val(CU$), Val(CV$), Val(CW$)) /R /A /F /J1F(Val(J1Flag$)) /J4F(Val(J4Flag$)) /J6F(Val(J6Flag$))
					Case "LAF" '/L/A/F
						Go XY(Val(CX$), Val(CY$), Val(CZ$), Val(CU$), Val(CV$), Val(CW$)) /L /A /F /J1F(Val(J1Flag$)) /J4F(Val(J4Flag$)) /J6F(Val(J6Flag$))
					Case "RBF" '/R/B/F
						Go XY(Val(CX$), Val(CY$), Val(CZ$), Val(CU$), Val(CV$), Val(CW$)) /R /B /F /J1F(Val(J1Flag$)) /J4F(Val(J4Flag$)) /J6F(Val(J6Flag$))
					Case "LBF" '/L/B/F
						Go XY(Val(CX$), Val(CY$), Val(CZ$), Val(CU$), Val(CV$), Val(CW$)) /L /B /F /J1F(Val(J1Flag$)) /J4F(Val(J4Flag$)) /J6F(Val(J6Flag$))
					Default
						GoTo eHandler
				Send
				
			Default
				GoTo eHandler
		Send
	EndIf
	Print "Execute: ", "Move_Point,", Type$, ",", CX$, ",", CY$, ",", CZ$, ",", CU$, ",", CV$, ",", CW$, ",", Hand$, ",", Elbow$, ",", Wrist$, ",", J1Flag$, ",", J4Flag$, ",", J6Flag$, " finished."
	Print #202, "Move_Point,", Type$, ",", CX$, ",", CY$, ",", CZ$, ",", CU$, ",", CV$, ",", CW$, ",", Hand$, ",", Elbow$, ",", Wrist$, ",", J1Flag$, ",", J4Flag$, ",", J6Flag$, ",1"
	Exit Function
	eHandler:
		Print #202, "Move_Point,", Type$, ",", CX$, ",", CY$, ",", CZ$, ",", CU$, ",", CV$, ",", CW$, ",", Hand$, ",", Elbow$, ",", Wrist$, ",", J1Flag$, ",", J4Flag$, ",", J6Flag$, ",0"
Fend

'-------------------------------------------------------------------------------------------------------------------------------
'�]�wMove PointN�A�e����X�A�]�w���ʼ˦�(Type)�B�]�w�I��Ʀr(Number)�BOffset_CX�BOffset_CY�BOffset_CZ�BOffset_CU
'TX: Move_PointN,MoveL,17,50,50,50,30,1
'RX: Move_PointN,MoveL,17,50,50,50,30,1
'-------------------------------------------------------------------------------------------------------------------------------
Function Move_PointN(Type$ As String, Number$ As String, Offset_CX$ As String, Offset_CY$ As String, Offset_CZ$ As String, Offset_CU$ As String, Offset_CV$ As String, Offset_CW$ As String)
	'P(999) = XY(Val(Offset_CX$), Val(Offset_CY$), Val(Offset_CZ$), Val(Offset_CU$)) + P(Val(Number$))
	If (g_RobotType$ = "Four_Axis") Then
		Select Type$
			Case "MoveL"
				Move P(Val(Number$)) + XY(Val(Offset_CX$), Val(Offset_CY$), Val(Offset_CZ$), Val(Offset_CU$))
			Case "MoveJ"
				Go P(Val(Number$)) + XY(Val(Offset_CX$), Val(Offset_CY$), Val(Offset_CZ$), Val(Offset_CU$))
			Default
				GoTo eHandler
		Send
	Else
		Select Type$
			Case "MoveL"
				Move P(Val(Number$)) + XY(Val(Offset_CX$), Val(Offset_CY$), Val(Offset_CZ$), Val(Offset_CU$), Val(Offset_CV$), Val(Offset_CW$))
			Case "MoveJ"
				Go P(Val(Number$)) + XY(Val(Offset_CX$), Val(Offset_CY$), Val(Offset_CZ$), Val(Offset_CU$), Val(Offset_CV$), Val(Offset_CW$))
			Default
				GoTo eHandler
		Send
	EndIf
	
	Print "Execute: ", "Move_Point(", Number$, ") finished."
	Print #202, "Move_PointN,", Type$, ",", Number$, ",", Offset_CX$, ",", Offset_CY$, ",", Offset_CZ$, ",", Offset_CU$, ",", Offset_CV$, ",", Offset_CW$, ",1"
	Exit Function
	eHandler:
		Print #202, "Move_PointN,", Type$, ",", Number$, ",", Offset_CX$, ",", Offset_CY$, ",", Offset_CZ$, ",", Offset_CU$, ",", Offset_CV$, ",", Offset_CW$, ",0"
Fend
'-------------------------------------------------------------------------------------------------------------------------------
'Ū��Tool���A�A�e����X
'TX: Get_Tool,1,1,1,1,1,1,1
'RX: Get_Tool,2
'-------------------------------------------------------------------------------------------------------------------------------
Function Get_Tool
'	Print #202, "Get_IO_Output,", Out(0), ",", Out(1), ",", Out(2), ",", Out(3), ",", Out(4), ",", Out(5), ",", Out(6), ",", Out(7), ",", Out(8), ",", Out(9), ",", Out(10), ",", Out(11), ",", Out(12), ",", Out(13), ",", Out(14), ",", Out(15)
	Print #202, "Get_Tool,", Tool
Fend

'-------------------------------------------------------------------------------------------------------------------------------
'Ū��Speed�ʤ���A�e����X
'TX: Get_Speed,1,1,1,1,1,1,1
'RX: Get_Speed,75
'-------------------------------------------------------------------------------------------------------------------------------
Function Get_Speed
'	Print #202, "Get_IO_Output,", Out(0), ",", Out(1), ",", Out(2), ",", Out(3), ",", Out(4), ",", Out(5), ",", Out(6), ",", Out(7), ",", Out(8), ",", Out(9), ",", Out(10), ",", Out(11), ",", Out(12), ",", Out(13), ",", Out(14), ",", Out(15)
	Print #202, "Get_Speed,", SpeedFactor
Fend

'-------------------------------------------------------------------------------------------------------------------------------
'�]�wMove Speed�A�e����X�A�]�w�B��t��(Speed)�B�B��[�t��(Accel)�B�u�����t��(SpeedR)�B�u�����[�t��(AccelR)�B�u�ʲ��ʳt��(SpeedS)�B�u�ʲ��ʥ[�t��(AccelS)
'TX: Set_Move_Speed,50,100,1000,5000,2000,25000,1
'RX: Set_Move_Speed,50,100,1000,5000,2000,25000
'-------------------------------------------------------------------------------------------------------------------------------
Function Set_Move_Speed(Speed$ As String, Accel$ As String, SpeedR$ As String, AccelR$ As String, SpeedS$ As String, AccelS$ As String)
	Speed Val(Speed$) '�]�w�B��t��
	Accel Val(Accel$), Val(Accel$) '�B��[�t��
	SpeedR Val(SpeedR$) '�u�����t��
	AccelR Val(AccelR$), Val(AccelR$) '�u�����[�t��
	SpeedS Val(SpeedS$) '�u�ʲ��ʳt��
	AccelS Val(AccelS$), Val(AccelS$) '4�b�i�H�]25000�u�ʲ��ʥ[�t��
	Print #202, "Set_Move_Speed,", Speed$, ",", Accel$, ",", SpeedR$, ",", AccelR$, ",", SpeedS$, ",", AccelS$
Fend

'-------------------------------------------------------------------------------------------------------------------------------
'�]�wMotor ON�A�e����X
'TX: Set_Motor_ON,1,1,1,1,1,1,1
'RX: Set_Motor_ON,1
'-------------------------------------------------------------------------------------------------------------------------------
Function Set_Motor_ON
	Motor On
	Wait 0.2
	Initialize_Robot
	'Power High '�N�B��u�v�լ���
	Print #202, "Set_Motor_ON,1"
Fend

'-------------------------------------------------------------------------------------------------------------------------------
'�]�wMotor OFF�A�e����X
'TX: Set_Motor_OFF,1,1,1,1,1,1,1
'RX: Set_Motor_OFF,1
'-------------------------------------------------------------------------------------------------------------------------------
Function Set_Motor_OFF
	Power Low '�N�B��u�v�լ��C	
	Wait 0.2
	Motor Off
	Print #202, "Set_Motor_OFF,1"
Fend

'-------------------------------------------------------------------------------------------------------------------------------
'�Ȼs�ƩR�O�A�e����X
'TX: 
'RX:
'-------------------------------------------------------------------------------------------------------------------------------
Function Customize
	ShowMsg("Customize Function")
	Print #202, "Customize"
Fend

'-------------------------------------------------------------------------------------------------------------------------------
' UpVision ??移�??��??��? P112
' TX: UpVision,,,,,,,,,,,,,,,
' RX: UpVision,1
'-------------------------------------------------------------------------------------------------------------------------------
Function Go_UpVision
	Go Here :Z(620)
	Go UpVision :Z(620)
	Go UpVision
	On Light_Switch
	Print #202, "UpVision,1"
Fend

'-------------------------------------------------------------------------------------------------------------------------------
' GetCG_XYU ??視覺引�??��?（根??dU ?��? GetCG0 ??GetCG90 ?�基準�?�?
' TX: GetCG_XYU,{dX},{dY},{dU},,,,,,,,,,,,,
' RX: GetCG_XYU,1
' ?�註: dX/dY/dU ?�為?��? GetCG0 ?��?移�?（C# 端�?算�?
'       ??|dU| > 45° ?�改??GetCG90 ?�基準�??��? J6Flag ?��?導致多�? 360°
'-------------------------------------------------------------------------------------------------------------------------------
Function GetCG_XYU(dX$ As String, dY$ As String, dU$ As String)
	Off Light_Switch
	Real dX, dY, dU

	dX = Val(dX$)
	dY = Val(dY$)
	dU = Val(dU$)

	' GetCG0?�GetCG90 ?�已?�差??
	' ROBOT_DX=3.499, ROBOT_DY=-9.001, ROBOT_DU=89.592

	If dU > 46.0 Then
		' ?��? GetCG90，用 GetCG90 ?�基準�?J6F=0，�??�移�?
		Real adjX, adjY, adjU
		adjX = dX - 3.499
		adjY = dY - (-9.001)
		adjU = dU - 89.592

		Print "GetCG_XYU: base=GetCG90 dX=", adjX, " dY=", adjY, " dU=", adjU

		Go UpVision
		Go GetCG90 + XY(adjX, adjY, 0, adjU, 0, 0) /R /A /NF /J1F(0) /J4F(0) /J6F(0)
	Else
		' ?��? GetCG0，用 GetCG0 ?�基準�?J6F=1，�??�移�?
		Print "GetCG_XYU: base=GetCG0 dX=", dX, " dY=", dY, " dU=", dU

		Go UpVision
		Go GetCG0 + XY(dX, dY, 0, dU, 0, 0) /R /A /NF /J1F(0) /J4F(0) /J6F(1)
	EndIf

	' �?��伸出
	On 7
	Off 6
	Wait 0.5

	' 夾爪?��?（夾?��?
	On 5
	Off 4
	Wait 0.3

	' �?��?��?
	Off 7
	On 6
	Wait 0.5

	' ?��?後直上�??��?度�??��??��??�到供�?機�?構�?�?��歪�?�?
	Go Here :Z(620)

	' ?�到 UpVision 安全?�渡�?
	Go UpVision

	Print #202, "GetCG_XYU,1"
Fend

'-------------------------------------------------------------------------------------------------------------------------------
' Put_Rose ???�氣?�到?�度?�工位�? (P28: PutCG0)
' ?��?：home1 ??PutCG0 上方（�??��?度�????��? PutCG0 ???�空?�放?????��?安全高度 ??home1
' 使用工具：�?空吸/?��??��?覺�??��?一?�嘴�?
' TX: Put_Rose,,,,,,,,,,,,,,,
' RX: Put_Rose,1
'-------------------------------------------------------------------------------------------------------------------------------
Function Put_Rose
	' 1. �?home1 ?�發，移?�到 PutCG0 上方（�??��?�?Z=620�?
	Go home1
	Go PutCG0 :Z(620)

	' 2. ?��???PutCG0 ?��?�?
	Go PutCG0

	' 3. ?�空?�放?��?�?��伸出 + 夾爪?��??�放�?
	On 7
	Off 6
	Wait 0.3

	On 4
	Off 5
	Wait 0.3

	' 4. �?��?��?
	Off 7
	On 6
	Wait 0.3

	' 5. ?��?安全高度
	Go Here :Z(620)

	' 6. ??home1
	Go home1

	Print #202, "Put_Rose,1"
Fend

'-------------------------------------------------------------------------------------------------------------------------------
' Get_Put_Deke ??從�?度盤?�產??+ 組�??��??��?15步�?
' ?��?：home1 ??GetDeke ??CY夾�? ??Magic0???? ??CY?�出 ??PutDeke ??CY?��? ??Magic2?? ??home1
' 使用工具：CY 夾爪（Robot RC IO�?
'   Out 7/6: CY_Out/CY_In（夾?�氣缸推??縮�?�?
'   Out 5/4: CY_Close/CY_Open（夾?�夾/?��?
' TX: Get_Put_Deke,,,,,,,,,,,,,,,
' RX: Get_Put_Deke,1
'-------------------------------------------------------------------------------------------------------------------------------
Function Get_Put_Deke
	' Step 1: go home1
	Go home1

	' Step 2: go GetDeke (P31: ?�產?��?)
	Go GetDeke

	' Step 3: CY_Out ON / CY_In OFF ??夾爪?�出
	On 3
	Off 2
	Wait 0.5

	' Step 4: CY_Close ON / CY_Open OFF ??夾�??��?
	On 1
	Off 0
	Wait 0.3

	' Step 5: CY_In ON / CY_Out OFF ??夾爪縮�?帶產??
	Off 3
	On 2
	Wait 0.5

	' Step 6: go Magic0 (P32: ?�渡�?)
	Go Magic0

	' Step 7: go Magic1 (P33: ?�渡�?)
	Go Magic1

	' Step 8: go Magic2 (P34: ?�渡�?)
	Go Magic2

	' Step 9: CY_Out ON / CY_In OFF ??夾爪?�出準�???
	On 3
	Off 2
	Wait 0.5

	' Step 10: go PutDeke (P35: 載板?�置�?
	Go PutDeke

	' Step 11: CY_Open ON / CY_Close OFF ???��??��?
	On 0
	Off 1
	Wait 0.3

	' Step 12: CY_In ON / CY_Out OFF ??夾爪縮�?
	Off 3
	On 2
	Wait 0.5

	' Step 13: go Magic2 (P34: ?�?��?渡�?3)
	Go Magic2

	' Step 14: go Magic1 (P33: ?�?��?渡�?2)
	Go Magic1

	' Step 15: go home1
	Go home1

	Print #202, "Get_Put_Deke,1"
Fend

'-------------------------------------------------------------------------------------------------------------------------------
' Go_Home ????Home1 �?
' TX: GoHome,,,,,,,,,,,,,,,
' RX: GoHome,1
'-------------------------------------------------------------------------------------------------------------------------------
Function Go_Home
	Go Here :Z(620)
	Go home1
	Print #202, "GoHome,1"
Fend

