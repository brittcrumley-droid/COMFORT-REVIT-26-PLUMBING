@echo off
setlocal EnableExtensions DisableDelayedExpansion
title Install Comfort Plumbing

rem Installs or updates the add-in for the person who runs this file.
rem Keep this file in the same folder as Install.ps1 and the bin folder.

echo.
echo   COMFORT PLUMBING for Revit 2026
echo   Installing for %USERNAME% on %COMPUTERNAME%...
echo.

if not exist "%~dp0Install.ps1" goto MISSING
if not exist "%~dp0bin\Comfort.Plumbing.dll" goto MISSING

"%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe" -NoProfile -ExecutionPolicy Bypass -File "%~dp0Install.ps1"
if errorlevel 1 goto FAILED

echo.
echo ============================================================
echo   DONE. Comfort Plumbing is installed.
echo ============================================================
echo.
tasklist /FI "IMAGENAME eq Revit.exe" 2>nul | find /I "Revit.exe" >nul
if errorlevel 1 goto OPENREVIT
echo   Revit is open now. Save your work, then close and reopen Revit.
goto NEXT

:OPENREVIT
echo   Open Revit 2026.

:NEXT
echo   If Revit asks about an unsigned add-in, check that the name is
echo   Comfort Plumbing, then choose Always Load.
echo   Look for Plumbing on the COMFORT tab.
echo.
if not exist "%ProgramFiles%\Autodesk\Revit 2026\Revit.exe" (
    echo   NOTE: Revit 2026 was not found in its usual folder on this computer.
    echo   This add-in does not work in other Revit versions.
    echo.
)
pause
exit /b 0

:MISSING
echo   NOT INSTALLED. Some add-in files are missing from this folder:
echo   "%~dp0"
echo   Run this file from the I: drive folder. Do not copy it to your desktop.
echo.
pause
exit /b 1

:FAILED
echo.
echo   NOT INSTALLED. Take a picture of this window and send it to Britt.
echo.
pause
exit /b 1
