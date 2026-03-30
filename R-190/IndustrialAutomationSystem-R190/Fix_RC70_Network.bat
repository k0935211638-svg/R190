@echo off
REM Fix RC70 Network Configuration
REM This script modifies RC70 configuration files to change IP from 192.168.1.100 to 192.168.0.100

echo ========================================
echo    RC70 Network Configuration Fix
echo ========================================
echo.
echo Changing RC70 IP from 192.168.1.100 to 192.168.0.100
echo.

set "RC70_PATH=C:\EpsonRC70"
set "BACKUP_PATH=%RC70_PATH%\NetworkBackup_%DATE:/=-%_%TIME::=-%"
set "BACKUP_PATH=%BACKUP_PATH: =_%"

echo Creating backup directory: %BACKUP_PATH%
if not exist "%BACKUP_PATH%" mkdir "%BACKUP_PATH%"

REM Find and backup configuration files
echo Searching for configuration files...

REM Backup InitFileSrc.txt files
for /f "delims=" %%f in ('dir "%RC70_PATH%\*.txt" /s /b 2^>nul ^| findstr InitFileSrc') do (
    echo Backing up: %%f
    copy "%%f" "%BACKUP_PATH%\" >nul 2>&1
)

REM Backup project configuration files  
for /f "delims=" %%f in ('dir "%RC70_PATH%\projects\*.sprj" /s /b 2^>nul') do (
    echo Backing up: %%f  
    copy "%%f" "%BACKUP_PATH%\" >nul 2>&1
)

REM Create network configuration update script
echo Creating network update script...
(
echo rem Update RC70 network configuration
echo rem Change IP from 192.168.1.100 to 192.168.0.100
echo.
echo REM Update Virtual controller configuration
echo if exist "%RC70_PATH%\Virtual\Mounted Volume\InitFileSrc.txt" ^(
echo     powershell -Command "^(Get-Content '%RC70_PATH%\Virtual\Mounted Volume\InitFileSrc.txt'^) -replace '192\.168\.1\.100', '192.168.0.100' | Set-Content '%RC70_PATH%\Virtual\Mounted Volume\InitFileSrc.txt'"
echo ^)
echo.
echo REM Update project configuration
echo if exist "%RC70_PATH%\projects\3AxisScrewZINVERT2023100\InitFileSrc.txt" ^(
echo     powershell -Command "^(Get-Content '%RC70_PATH%\projects\3AxisScrewZINVERT2023100\InitFileSrc.txt'^) -replace '192\.168\.1\.100', '192.168.0.100' | Set-Content '%RC70_PATH%\projects\3AxisScrewZINVERT2023100\InitFileSrc.txt'"
echo ^)
echo.
echo REM Update project files
echo for %%%%f in ^("%RC70_PATH%\projects\3AxisScrewZINVERT2023100\*.sprj"^) do ^(
echo     powershell -Command "^(Get-Content '%%%%f'^) -replace '192\.168\.1\.100', '192.168.0.100' | Set-Content '%%%%f'"
echo ^)
echo.
echo REM Update any CurrentStatus.txt files
echo for %%%%f in ^("%RC70_PATH%\*.txt"^) do ^(
echo     if exist "%%%%f" ^(
echo         powershell -Command "^(Get-Content '%%%%f'^) -replace '192\.168\.1\.100', '192.168.0.100' | Set-Content '%%%%f'" 2^>nul
echo     ^)
echo ^)
) > "%BACKUP_PATH%\update_network.bat"

echo.
echo Running network configuration update...
call "%BACKUP_PATH%\update_network.bat"

REM Verify changes
echo.
echo Verifying network configuration changes...
findstr /r "192\.168\.0\.100" "%RC70_PATH%\Virtual\Mounted Volume\InitFileSrc.txt" >nul 2>&1
if %errorlevel% equ 0 (
    echo ✓ Virtual controller configuration updated successfully
) else (
    echo ⚠ Virtual controller configuration not found or not updated
)

findstr /r "192\.168\.0\.100" "%RC70_PATH%\projects\3AxisScrewZINVERT2023100\*.sprj" >nul 2>&1
if %errorlevel% equ 0 (
    echo ✓ Project configuration updated successfully  
) else (
    echo ⚠ Project configuration not found or not updated
)

echo.
echo ========================================
echo Configuration update completed!
echo.
echo IMPORTANT: Please restart RC70 software to apply changes
echo.
echo Backup files are saved in: %BACKUP_PATH%
echo If you need to restore, run the backup files from this directory
echo ========================================
echo.
pause