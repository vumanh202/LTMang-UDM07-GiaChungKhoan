@echo off
cd /d "%~dp0"
title StockServer
dotnet run --project StockServer -- 127.0.0.1 9000 1000
pause
