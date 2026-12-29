@echo off
setlocal EnableExtensions DisableDelayedExpansion
title COMFORT REVIT 26 PLUMBING - GitHub Sync

rem Keep this file on your desktop and run it from there.
rem ============================================================
rem  SETTINGS - change these lines if anything moves
rem ============================================================
set "REPO=https://github.com/brittcrumley-droid/COMFORT-REVIT-26-PLUMBING.git"
set "DEST=I:\AutoCAD 2004\LISP\BRITT\beta\Revit\COMFORT PLUMBING"
set "BRANCH=main"
rem ============================================================

rem Git refuses folders on a network drive unless told they are safe.
rem This applies only while this window is open.
set "GIT_CONFIG_COUNT=1"
set "GIT_CONFIG_KEY_0=safe.directory"
set "GIT_CONFIG_VALUE_0=*"

where git >nul 2>&1
if errorlevel 1 goto NOGIT

if not exist "%DEST%\" mkdir "%DEST%" 2>nul
if not exist "%DEST%\" goto NOFOLDER
cd /d "%DEST%"
if errorlevel 1 goto NOFOLDER

:MENU
echo.
echo ============================================================
echo   COMFORT REVIT 26 PLUMBING
echo   %DEST%
echo ============================================================
echo   1  PULL  - get the latest from GitHub
echo   2  PUSH  - send my changes to GitHub
echo   3  CHECK - show what is different, change nothing
echo   4  EXIT
echo.
set "CHOICE="
set /p "CHOICE=Type 1, 2, 3 or 4 and press Enter: "
if not defined CHOICE goto END
set "CHOICE=%CHOICE:"=%"
if "%CHOICE%"=="1" goto PULL
if "%CHOICE%"=="2" goto PUSH
if "%CHOICE%"=="3" goto CHECK
if "%CHOICE%"=="4" goto END
goto MENU

rem ------------------------------------------------------------
:PULL
echo.
call :CONNECTED
if errorlevel 1 goto FIRSTPULL
echo Getting the latest from GitHub...
git fetch origin
if errorlevel 1 goto NOCONNECT
git merge --ff-only origin/%BRANCH%
if errorlevel 1 goto PULLBLOCKED
echo.
echo DONE. This folder has the latest from GitHub.
goto MENU

:FIRSTPULL
echo First time here. Connecting this folder to GitHub...
echo If a GitHub sign-in window opens, sign in as brittcrumley-droid.
if not exist ".git\HEAD" git init -q
if not exist ".git\HEAD" goto NOFOLDER
git symbolic-ref HEAD refs/heads/%BRANCH%
git remote add origin "%REPO%" 2>nul
git remote set-url origin "%REPO%"
git fetch origin
if errorlevel 1 goto NOCONNECT
git checkout -b %BRANCH% --track origin/%BRANCH%
if errorlevel 1 goto FIRSTBLOCKED
echo.
echo DONE. The add-in files are now in this folder.
goto MENU

rem ------------------------------------------------------------
:PUSH
echo.
call :CONNECTED
if errorlevel 1 goto PULLFIRST
git status --porcelain | findstr "." >nul
if errorlevel 1 goto SENDSAVED

echo These changes will be sent to GitHub:
echo    M = changed    D = deleted    ?? = new
echo.
git status --short
echo.
set "OK="
set /p "OK=Send all of these? Type Y or N: "
if not defined OK goto CANCELLED
set "OK=%OK:"=%"
if /i not "%OK%"=="Y" goto CANCELLED

set "MSG=Update from work computer"
set /p "MSG=Short note about what changed (or just press Enter): "
set "MSG=%MSG:"=%"
if not defined MSG set "MSG=Update from work computer"

git config user.name >nul
if errorlevel 1 git config --local user.name "brittcrumley-droid"
git config user.email >nul
if errorlevel 1 git config --local user.email "brittcrumley-droid@users.noreply.github.com"

git add -A
if errorlevel 1 goto SAVEFAILED
git commit -q -m "%MSG%"
if errorlevel 1 goto SAVEFAILED

:SENDSAVED
echo Checking GitHub for newer work before sending...
git fetch origin
if errorlevel 1 goto NOCONNECT
git rebase origin/%BRANCH%
if errorlevel 1 goto CONFLICT
git push origin HEAD:%BRANCH%
if errorlevel 1 goto PUSHFAILED
echo.
echo DONE. GitHub and this folder match.
goto MENU

rem ------------------------------------------------------------
:CHECK
echo.
call :CONNECTED
if errorlevel 1 goto PULLFIRST
git fetch origin
if errorlevel 1 goto NOCONNECT
echo.
echo --- Changed in this folder, not sent yet ---
git status --short
git --no-pager log --oneline origin/%BRANCH%..HEAD
echo.
echo --- New on GitHub, not in this folder yet ---
git --no-pager log --oneline HEAD..origin/%BRANCH%
echo.
echo A blank section means nothing is waiting there.
goto MENU

rem ------------------------------------------------------------
rem  Returns 0 when this folder has already been pulled once
:CONNECTED
if not exist ".git\HEAD" exit /b 1
git rev-parse --verify -q HEAD >nul 2>&1
if errorlevel 1 exit /b 1
exit /b 0

rem ------------------------------------------------------------
:NOGIT
echo.
echo Git for Windows is not installed on this computer.
echo Install it from https://git-scm.com/download/win
echo and keep the default choices. Then run this file again.
echo.
pause
goto END

:NOFOLDER
echo.
echo Cannot open or write to this folder:
echo   %DEST%
echo Check that the I: drive is connected and that you can save files there.
echo Do not use "Run as administrator". It can hide network drives.
echo.
pause
goto END

:NOCONNECT
echo.
echo STOPPED. Could not reach the repository on GitHub.
echo Check the internet connection, and sign in as brittcrumley-droid if asked.
echo Your files were not changed.
goto MENU

:FIRSTBLOCKED
echo.
echo STOPPED. This folder already has different files with the same names
echo as files on GitHub. They are listed above. Nothing was overwritten.
echo Move or rename those files, then choose 1 again.
goto MENU

:PULLBLOCKED
echo.
echo STOPPED. You have changes here that overlap with GitHub.
echo Nothing was overwritten. Choose 2 to send your changes first.
goto MENU

:PULLFIRST
echo This folder is not connected to GitHub yet. Choose 1 first.
goto MENU

:CANCELLED
echo Cancelled. Nothing was sent.
goto MENU

:SAVEFAILED
echo.
echo STOPPED. Git could not record the changes. See the message above.
echo Nothing was sent. Close Revit and Visual Studio, then try again.
goto MENU

:CONFLICT
git rebase --abort 2>nul
echo.
echo STOPPED. The same file was changed here and on GitHub.
echo Nothing was sent, and your version is still in this folder.
echo Copy the message above to Claude to get the two versions combined.
goto MENU

:PUSHFAILED
echo.
echo STOPPED. GitHub did not accept the changes. See the message above.
echo Your changes are safe in this folder. Choose 2 to try again.
goto MENU

:END
endlocal
