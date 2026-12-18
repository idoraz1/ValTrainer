@echo off
rem Builds ValTrainer from source and starts it (Godot 4.7.2 .NET from tools\godot). Extra arguments go to the game,
rem e.g.  tools\play-source.cmd --screen playlists
setlocal
set "ROOT=%~dp0.."
set "GODOT=%~dp0godot\Godot_v4.7.2-stable_mono_win64\Godot_v4.7.2-stable_mono_win64.exe"
if not exist "%GODOT%" (
  echo Godot not found: %GODOT%
  exit /b 2
)
pushd "%ROOT%\ValTrainerGodot"
dotnet build ValTrainer.csproj -nologo -v q || (popd & exit /b 1)
popd
start "" "%GODOT%" --path "%ROOT%\ValTrainerGodot" -- %*
