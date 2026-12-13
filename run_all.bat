@echo off
chcp 65001 >nul
echo ================================================================
echo  SPORTCHAIN VN - Khoi chay dong thoi Chatbot + Backend + WinForms
echo ================================================================

set "ROOT_DIR=%~dp0"
set "CHATBOT_DIR=%ROOT_DIR%Chat_bot"
set "API_DIR=%ROOT_DIR%src\backend\BTLtruc_quan.WebApi"
set "WINFORMS_DIR=%ROOT_DIR%src\frontend\BTLtruc_quan.WinForms"

if exist "%CHATBOT_DIR%\src\server.js" (
    if not exist "%CHATBOT_DIR%\.env" (
        if exist "%CHATBOT_DIR%\.env.example" (
            echo [1/3] Tao file Chat_bot\.env mac dinh tu .env.example...
            copy /Y "%CHATBOT_DIR%\.env.example" "%CHATBOT_DIR%\.env" >nul
        )
    )
    if not exist "%CHATBOT_DIR%\node_modules" (
        echo [1/3] Dang cai dat node_modules cho Chatbot...
        pushd "%CHATBOT_DIR%"
        call npm install
        popd
    )
    echo [1/3] Khoi chay SportChain AI Chatbot (Port 3001)...
    start "SportChain AI Chatbot (3001)" cmd /k "cd /d "%CHATBOT_DIR%" && node src/server.js"
)

echo [2/3] Khoi chay Backend WebApi (Port 5000)...
start "SportChain Backend WebApi (5000)" cmd /k "cd /d "%API_DIR%" && dotnet run"

echo [3/3] Cho 4 giay de Backend va Chatbot san sang...
timeout /t 4 /nobreak >nul

echo [3/3] Khoi chay giao dien WinForms...
cd /d "%WINFORMS_DIR%"
dotnet run
pause
