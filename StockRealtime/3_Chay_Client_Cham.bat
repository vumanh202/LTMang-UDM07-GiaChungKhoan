@echo off
cd /d "%~dp0"
title StockClient - Cham (3000ms)
dotnet run --project StockClient -- 127.0.0.1 9000 3000
pause
