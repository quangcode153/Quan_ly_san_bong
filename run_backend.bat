@echo off
chcp 65001 >nul
echo ========================================================
echo  BTL TRUC QUAN - Khoi chay Backend Web API + AI Chatbot
echo ========================================================

set "ROOT_DIR=%~dp0"
set "CHATBOT_DIR=%ROOT_DIR%Chat_bot"

if exist "%CHATBOT_DIR%\src\server.js" (
    if not exist "%CHATBOT_DIR%\.env" (
        if exist "%CHATBOT_DIR%\.env.example" (
            echo [Chatbot] Tao file Chat_bot\.env mac dinh tu .env.example...
            copy /Y "%CHATBOT_DIR%\.env.example" "%CHATBOT_DIR%\.env" >nul
        )
    )
    if not exist "%CHATBOT_DIR%\node_modules" (
        echo [Chatbot] Dang cai dat node_modules lan dau...
        pushd "%CHATBOT_DIR%"
        call npm install
        popd
    )
    echo [Chatbot] Dang khoi chay SportChain AI Chatbot tren cong 3001...
    start "SportChain AI Chatbot (3001)" cmd /k "cd /d "%CHATBOT_DIR%" && node src/server.js"
) else (
    echo [Chatbot] Khong tim thay Chat_bot\src\server.js, bo qua khoi chay Chatbot.
)

echo [Backend] Dang khoi chay BTLtruc_quan.WebApi tren cong 5000...
cd /d "%ROOT_DIR%src\backend\BTLtruc_quan.WebApi"
dotnet run
pause
