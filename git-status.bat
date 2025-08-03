@echo off
echo ====================================
echo       RAPPELON API - GIT STATUS
echo ====================================
echo.

echo Checking Git status...
git status
echo.

echo Recent commits:
git log --oneline -5
echo.

echo Available branches:
git branch -a
echo.

echo ====================================
echo Quick Commands:
echo 1. git add .              (Stage all changes)
echo 2. git commit -m "msg"    (Commit with message)
echo 3. git push origin main   (Push to GitHub)
echo 4. git pull origin main   (Pull latest changes)
echo ====================================
echo.

pause
