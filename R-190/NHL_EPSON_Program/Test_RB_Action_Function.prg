Function Get_Product_Action
	Go Get_Product_Buf
	On CY_Open
	Wait Sw(CY_Open_Senser)
	Off CY_Open
	
	On CY_Out
	Wait Sw(CY_Out_Senser)
	Off CY_Out

	Move Get_Product_Point
	
	On CY_Close
	Wait Sw(CY_Close_Senser)
	Off CY_Close
	
	On CY_In
	Wait Sw(CY_In_Senser)
	Off CY_In
	
	Move Get_Product_Buf
Fend

Function Before_Put_Product_Path
	Go Put_Product_Path1
	Move Put_Product_Path2
	Go Put_Product_Path3
Fend

Function Put_Product_Action
	On CY_Out
	Wait Sw(CY_Out_Senser)
	Off CY_Out
	
	Go Put_Product_Buf
	
	Move Put_Product_Point
	
	On CY_Open
	Wait Sw(CY_Open_Senser)
	Off CY_Open
	
	Move Here +Z(30)
	
	On CY_In
	Wait Sw(CY_In_Senser)
	Off CY_In
	
	Go Put_Product_Path3
	Go Put_Product_Path2
Fend

Function Get_Copper_Action
	Go Copper_Pic
	
	On Light_Switch
	Wait 2
	Off Light_Switch
	
	Go Get_Copper_Path1
	Go Get_Copper_Path2
	
	Move Get_Copper_Buf
	On CY_Copper_Open
	Wait Sw(CY_Copper_Open_Senser)
	Off CY_Copper_Open
	
	On CY_Copper_Out
	Wait Sw(CY_Copper_Out_Senser)
	Off CY_Copper_Out
	
	Move Get_Copper_Point
	
	On CY_Copper_Close
	Wait Sw(CY_Copper_Close_Senser)
	Off CY_Copper_Close
	
	On CY_Copper_In
	Wait Sw(CY_Copper_In_Senser)
	Off CY_Copper_In
	
	Move Get_Copper_Buf :Z(561)
	Move Get_Copper_Path2 :Z(561)
Fend

Function Put_Copper_Action
	Go Put_Copper_Path1
	
	Move Put_Copper_Buf
	On CY_Copper_Out
	Wait Sw(CY_Copper_Out_Senser)
	Off CY_Copper_Out
	
	Move Put_Copper_Point
	
	On CY_Copper_Open
	Wait Sw(CY_Copper_Open_Senser)
	Off CY_Copper_Open
	
	On CY_Copper_In
	Wait Sw(CY_Copper_In_Senser)
	Off CY_Copper_In
	
	Move Put_Copper_Buf
	
	On CY_Copper_Close
	Wait Sw(CY_Copper_Close_Senser)
	Off CY_Copper_Close
Fend

