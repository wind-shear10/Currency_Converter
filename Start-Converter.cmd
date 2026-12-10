@echo off
start "CurrencyConverter API" /D "%~dp0api" "%~dp0api\CurrencyConverter.Api.exe" --urls http://localhost:5233
start "" /D "%~dp0app" "%~dp0app\CurrencyConverter.app.exe"
