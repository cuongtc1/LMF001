@echo off
rem Opens the first six minutes: builds the game code, then starts at Orin's tree. "opening.bat --room=chase" starts in another room.
cd /d "%~dp0.."
dotnet build LumiFeast.csproj -v q -nologo || (pause & exit /b 1)
start "" "..\_github_tools\godot-spine-4.3-godot-4.7.2\godot-4.3-4.7.2-stable-mono.exe" --path . -- --opening --hero=lumi %*
