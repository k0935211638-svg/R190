@echo off
REM Configure PC Network for RC70 Connection
REM Run as Administrator

echo ========================================
echo       RC70 Network Configuration
echo ========================================
echo.
echo Setting PC IP to 192.168.0.101
echo RC70 should be configured to 192.168.0.100
echo.

REM Find the network adapter (usually Ethernet)
for /f "tokens=3*" %%i in ('netsh interface show interface ^| findstr "Connected"') do (
    set "adapter=%%j"
    goto :found
)

:found
echo Found network adapter: %adapter%
echo.

REM Configure the network settings
echo Configuring network settings...
netsh interface ip set address "%adapter%" static 192.168.0.101 255.255.255.0

if %errorlevel% equ 0 (
    echo ✓ Successfully configured PC IP to 192.168.0.101
) else (
    echo ✗ Failed to configure network. Make sure you are running as Administrator.
    pause
    exit /b 1
)

echo.
echo Testing connectivity to RC70...
ping -n 1 192.168.0.100 > nul
if %errorlevel% equ 0 (
    echo ✓ RC70 is reachable at 192.168.0.100
) else (
    echo ⚠ RC70 is not responding. Please check:
    echo   1. RC70 is powered on
    echo   2. Network cable is connected
    echo   3. RC70 IP is configured to 192.168.0.100
)

echo.
echo Configuration complete!
echo You can now use the C# TCP/IP client to connect to RC70
echo.
pause