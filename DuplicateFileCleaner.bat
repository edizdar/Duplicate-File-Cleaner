@echo off
setlocal
set "ROOT=%~dp0"

if exist "%ROOT%src\DuplicateSlayer.App\bin\Release\net10.0-windows10.0.19041.0\DuplicateFileCleaner.exe" (
    start "" "%ROOT%src\DuplicateSlayer.App\bin\Release\net10.0-windows10.0.19041.0\DuplicateFileCleaner.exe"
    exit /b 0
)

if exist "%ROOT%src\DuplicateSlayer.App\bin\Debug\net10.0-windows10.0.19041.0\DuplicateFileCleaner.exe" (
    start "" "%ROOT%src\DuplicateSlayer.App\bin\Debug\net10.0-windows10.0.19041.0\DuplicateFileCleaner.exe"
    exit /b 0
)

echo Duplicate File Cleaner derleniyor ve baslatiliyor...
dotnet run --project "%ROOT%src\DuplicateSlayer.App\DuplicateSlayer.App.csproj"
