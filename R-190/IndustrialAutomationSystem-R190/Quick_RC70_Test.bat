@echo off
echo ===================================
echo RC70 Quick Connection Test
echo Your RC70: 192.168.0.100
echo Your PC should be: 192.168.0.101
echo ===================================
echo.

echo Testing ping to RC70...
ping -n 4 192.168.0.100
echo.

echo Testing RC70 main port 202...
echo Trying to connect to 192.168.0.100:202
timeout /t 2 >nul
echo quit | telnet 192.168.0.100 202 2>nul
echo.

echo Testing RC70 IO port 203...
echo Trying to connect to 192.168.0.100:203
timeout /t 2 >nul
echo quit | telnet 192.168.0.100 203 2>nul
echo.

echo Testing RC70 emergency port 205...
echo Trying to connect to 192.168.0.100:205
timeout /t 2 >nul
echo quit | telnet 192.168.0.100 205 2>nul
echo.

echo ===================================
echo If all tests pass, your RC70 is ready!
echo If tests fail, check:
echo 1. RC70 IP is set to 192.168.0.100
echo 2. PC IP is set to 192.168.0.101
echo 3. Network cable is connected
echo 4. RC70 network service is running
echo ===================================
pause