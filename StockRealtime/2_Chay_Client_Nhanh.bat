@echo off
cd /d "%~dp0"
title StockClient - Nhanh (0ms)
dotnet run --project StockClient -- 127.0.0.1 9000 0
pause
