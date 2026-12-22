@echo off
setlocal
echo ========================================================
echo       Building Antigravity Gateway (Release)
echo ========================================================
echo.

set "MSBUILD=C:\Windows\Microsoft.NET\Framework64\v4.0.30319\msbuild.exe"
set "CSCTOOL=%~dp0tools\roslyn_netfx"
set "SLN=%~dp0Antigravity Gateway.sln"

if not exist "%MSBUILD%" (
    echo [ERROR] msbuild.exe not found at %MSBUILD%
    pause
    exit /b 1
)

echo Compiling...
"%MSBUILD%" "%SLN%" /p:Configuration=Release "/p:CscToolPath=%CSCTOOL%" /p:LangVersion=9.0 /v:m

if errorlevel 1 (
    echo.
    echo [ERROR] Build failed!
    pause
    exit /b 1
)

echo.
echo ========================================================
echo [SUCCESS] Build completed!
echo Executable: %~dp0Antigravity Gateway\bin\Release\Antigravity Gateway.exe
echo ========================================================
echo.
pause
