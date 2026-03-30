@echo off
REM Fix RC70 System Network Configuration  
REM This fixes the RC70 controller system IP address configuration
REM Run as Administrator

echo ========================================
echo    RC70 系統網路配置修復工具
echo ========================================
echo.
echo 問題：RC70 UI顯示192.168.1.100且無法修改
echo 原因：這是RC70控制器系統層級的網路配置
echo 解決：修改系統配置文件
echo.

set "RC70_PATH=C:\EpsonRC70"
set "BACKUP_TIME=%DATE:/=-%_%TIME::=-%"
set "BACKUP_TIME=%BACKUP_TIME: =_%"
set "BACKUP_DIR=%RC70_PATH%\SystemNetworkBackup_%BACKUP_TIME%"

echo 創建備份目錄: %BACKUP_DIR%
if not exist "%BACKUP_DIR%" mkdir "%BACKUP_DIR%"

echo.
echo 步驟1: 備份現有配置文件...

REM Backup current system files
copy "%RC70_PATH%\Virtual\Mounted Volume\InitFileSrc.txt" "%BACKUP_DIR%\InitFileSrc_MountedVolume.txt" >nul 2>&1
copy "%RC70_PATH%\Virtual\InitVC\InitFileSrc.txt" "%BACKUP_DIR%\InitFileSrc_InitVC.txt" >nul 2>&1

REM Find and backup any other InitFileSrc.txt files
for /f "delims=" %%f in ('dir "%RC70_PATH%\InitFileSrc.txt" /s /b 2^>nul ^| findstr /v "Backup" ^| findstr /v "Simulator"') do (
    echo 備份: %%f
    for %%i in ("%%f") do copy "%%f" "%BACKUP_DIR%\InitFileSrc_%%~ni%%~xi" >nul 2>&1
)

echo.
echo 步驟2: 搜尋包含192.168.1.100的配置文件...

for /f "delims=" %%f in ('dir "%RC70_PATH%\*.txt" /s /b 2^>nul ^| findstr /v "Backup"') do (
    findstr /c:"192.168.1.100" "%%f" >nul 2>&1
    if !errorlevel! equ 0 (
        echo 找到: %%f
        for %%i in ("%%f") do copy "%%f" "%BACKUP_DIR%\%%~nxi" >nul 2>&1
    )
)

echo.
echo 步驟3: 修復網路配置...

REM Create PowerShell script to fix network configuration
(
echo # PowerShell script to fix RC70 network configuration
echo Write-Host "修復RC70網路配置文件..."
echo.
echo # Find all files containing 192.168.1.100
echo $files = Get-ChildItem -Path "%RC70_PATH%" -Recurse -Include "*.txt" ^| 
echo     Where-Object {$_.FullName -notmatch "Backup"} ^|
echo     Where-Object {$_.FullName -notmatch "projects"} ^|
echo     Where-Object {(Get-Content $_.FullName -ErrorAction SilentlyContinue^) -match "192\.168\.1\.100"}
echo.
echo foreach ($file in $files^) {
echo     Write-Host "修復文件: $($file.FullName^)"
echo     try {
echo         (Get-Content $file.FullName^) -replace '192\.168\.1\.100', '192.168.0.100' ^| Set-Content $file.FullName
echo         Write-Host "  ✓ 成功" -ForegroundColor Green
echo     } catch {
echo         Write-Host "  ✗ 失敗: $($_.Exception.Message^)" -ForegroundColor Red  
echo     }
echo }
echo.
echo Write-Host "網路配置修復完成"
) > "%BACKUP_DIR%\fix_network.ps1"

REM Execute PowerShell script
powershell -ExecutionPolicy Bypass -File "%BACKUP_DIR%\fix_network.ps1"

echo.
echo 步驟4: 驗證修復結果...

REM Verify the fix
findstr /r /s "192\.168\.0\.100" "%RC70_PATH%\*.txt" 2>nul | findstr /v "Backup" >nul
if %errorlevel% equ 0 (
    echo ✓ 找到修復後的配置文件包含192.168.0.100
) else (
    echo ⚠ 未找到包含192.168.0.100的配置文件
)

findstr /r /s "192\.168\.1\.100" "%RC70_PATH%\*.txt" 2>nul | findstr /v "Backup" >nul
if %errorlevel% equ 0 (
    echo ⚠ 仍有文件包含舊的192.168.1.100配置
) else (
    echo ✓ 已清除所有192.168.1.100配置
)

echo.
echo ========================================
echo 修復完成！
echo.
echo 重要步驟：
echo 1. 關閉RC70軟體
echo 2. 重新啟動RC70軟體  
echo 3. UI現在應該顯示192.168.0.100
echo 4. 如果UI仍無法修改，請重新啟動Windows
echo.
echo 備份文件位於: %BACKUP_DIR%
echo 如需復原，請從備份目錄手動還原文件
echo ========================================
echo.
pause