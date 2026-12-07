@echo off
rem Crée publication\eclosion.exe (Windows 64 bits, .NET inclus : rien à installer sur le PC qui le lance).
cd /d "%~dp0.."
dotnet publish bureau/TalentScout.Bureau -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o publication
if errorlevel 1 (echo. & echo Echec de la publication. & pause & exit /b 1)
echo.
echo Termine : publication\eclosion.exe
explorer publication
pause
