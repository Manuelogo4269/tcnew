@echo off
cd /d "%~dp0"
set BIN_DIR=%~dp0lumn-windows

:: Cierra instancias en ejecucion para asegurar reemplazo limpio
taskkill /f /im Lumn.exe /im Lumn_v7.exe /im Lumn_v6.exe /im Lumn_v5.exe /im Lumn_v4.exe >nul 2>&1
timeout /t 1 /nobreak >nul 2>&1

:: Si existe version compilada Lumn_v7.exe, actualiza Lumn.exe
if exist "%BIN_DIR%\Lumn_v7.exe" (
    copy /y "%BIN_DIR%\Lumn_v7.exe" "%BIN_DIR%\Lumn.exe" >nul 2>&1
    del /f /q "%BIN_DIR%\Lumn_v7.exe" >nul 2>&1
)
del /f /q "%BIN_DIR%\Lumn_v6.exe" >nul 2>&1
del /f /q "%BIN_DIR%\Lumn_v5.exe" >nul 2>&1
del /f /q "%BIN_DIR%\Lumn_v4.exe" >nul 2>&1

start "" "%BIN_DIR%\Lumn.exe"
exit
