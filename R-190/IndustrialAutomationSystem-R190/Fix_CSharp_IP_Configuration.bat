@echo off
REM Fix C# Application IP Configuration
REM Changes all 192.168.1.100 to 192.168.0.100 in C# project

echo ========================================
echo  C# 應用程式IP配置修復工具
echo ========================================
echo.
echo 修復C#工業自動化系統中的IP配置
echo 從 192.168.1.100 改為 192.168.0.100
echo 從 Port 502 改為 Port 202 (RC70標準埠)
echo.

set "PROJECT_PATH=D:\C#\Projects\IndustrialAutomationSystem"
cd /d "%PROJECT_PATH%"

echo 步驟1: 備份配置文件...
if not exist "IPConfigBackup" mkdir "IPConfigBackup"
copy "src\IndustrialAutomation.Startup\appsettings.json" "IPConfigBackup\" >nul
copy "src\IndustrialAutomation.Startup\bin\Debug\net8.0-windows\appsettings.json" "IPConfigBackup\" >nul 2>&1
copy "startup-publish\appsettings.json" "IPConfigBackup\" >nul 2>&1

echo.
echo 步驟2: 修復C#代碼文件...

REM PowerShell script to fix all IP configurations
powershell -Command ^
"Get-ChildItem -Path '.' -Recurse -Include '*.cs','*.json' | ForEach-Object { " ^
"if ((Get-Content $_.FullName) -match '192\.168\.1\.100') { " ^
"Write-Host \"修復: $($_.FullName)\"; " ^
"(Get-Content $_.FullName) -replace '192\.168\.1\.100', '192.168.0.100' | Set-Content $_.FullName; " ^
"} " ^
"}"

echo.
echo 步驟3: 修復端口配置 (502 → 202)...
powershell -Command ^
"Get-ChildItem -Path '.' -Recurse -Include '*.json' | ForEach-Object { " ^
"if ((Get-Content $_.FullName) -match '\"Port\": 502') { " ^
"Write-Host \"修復端口: $($_.FullName)\"; " ^
"(Get-Content $_.FullName) -replace '\"Port\": 502', '\"Port\": 202' | Set-Content $_.FullName; " ^
"} " ^
"}"

echo.
echo 步驟4: 重新編譯應用程式...
dotnet build src/IndustrialAutomation.Startup/IndustrialAutomation.Startup.csproj

if %errorlevel% equ 0 (
    echo ✓ 應用程式編譯成功
    echo.
    echo 步驟5: 重新發布應用程式...
    dotnet publish src/IndustrialAutomation.Startup/IndustrialAutomation.Startup.csproj -c Release -o startup-publish-new --no-self-contained --force
    
    if %errorlevel% equ 0 (
        echo ✓ 應用程式發布成功
    ) else (
        echo ⚠ 發布失敗，但編譯成功
    )
) else (
    echo ✗ 編譯失敗，請檢查代碼錯誤
)

echo.
echo ========================================
echo 修復完成！
echo.
echo 現在你的C# UI應用程式配置為：
echo - Epson Robot IP: 192.168.0.100:202
echo - Keyence PLC IP: 192.168.0.101:8501
echo.
echo 備份文件位於: IPConfigBackup\
echo ========================================
echo.
pause