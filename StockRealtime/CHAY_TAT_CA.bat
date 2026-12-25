@echo off
cd /d "%~dp0"
start "StockServer" cmd /c "1_Chay_Server.bat"
timeout /t 3 /nobreak >nul
start "StockClient - Nhanh" cmd /c "2_Chay_Client_Nhanh.bat"
start "StockClient - Cham" cmd /c "3_Chay_Client_Cham.bat"
