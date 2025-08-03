@echo off
echo ================================================
echo    RESTARTING RAPPELON API WITH REGEX UPDATES
echo ================================================
echo.

echo Stopping any running processes...
taskkill /f /im "Rappelon-api.exe" >nul 2>&1
taskkill /f /im "dotnet.exe" >nul 2>&1

echo.
echo Building updated code...
dotnet build

if %ERRORLEVEL% neq 0 (
    echo ❌ Build failed! Check for compilation errors.
    pause
    exit /b 1
)

echo ✅ Build successful!
echo.
echo Starting enhanced API with regex patterns...
echo.
echo 🚀 API will start with:
echo    ✅ Smart French keyword detection
echo    ✅ Regex pattern matching
echo    ✅ Enhanced scoring system
echo    ✅ Multiple label support
echo.

dotnet run
