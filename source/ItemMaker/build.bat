@echo off
rem Rebuilds "Custom Item Maker.exe" in the game folder. Needs the .NET SDK for its compiler; the program itself needs nothing.
setlocal
for /f "tokens=1,2 delims=[]" %%a in ('dotnet --list-sdks') do for /f "tokens=1" %%v in ("%%a") do set "CSC=%%b\%%v\Roslyn\bincore\csc.dll"
set "F=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319"
if "%~1"=="" (set "OUT=%~dp0..\..\..\..\..\Custom Item Maker.exe") else (set "OUT=%~1")
dotnet "%CSC%" -nologo -noconfig -nostdlib -langversion:9 -target:winexe -optimize -platform:anycpu -out:"%OUT%" -win32icon:"%~dp0app.ico" -win32manifest:"%~dp0app.manifest" -resource:"%~dp0ui.xaml",ui.xaml -resource:"%~dp0app.ico",app.ico ^
 -r:"%F%\mscorlib.dll" -r:"%F%\System.dll" -r:"%F%\System.Core.dll" -r:"%F%\System.Xml.dll" -r:"%F%\System.Xaml.dll" -r:"%F%\System.Web.Extensions.dll" -r:"%F%\System.IO.Compression.dll" -r:"%F%\Microsoft.VisualBasic.dll" -r:"%F%\WPF\WindowsBase.dll" -r:"%F%\WPF\PresentationCore.dll" -r:"%F%\WPF\PresentationFramework.dll" -r:"%F%\WPF\UIAutomationTypes.dll" ^
 "%~dp0App.cs" "%~dp0Model.cs" "%~dp0Sets.cs" "%~dp0Entries.cs" "%~dp0Parts.cs" "%~dp0Shapes.cs" "%~dp0Facts.cs" "%~dp0Comfy.cs" "%~dp0Stories.cs" "%~dp0StoryPack.cs" "%~dp0Pictures.cs" "%~dp0Fonts.cs" "%~dp0Artwork.cs" "%~dp0Manga.cs" "%~dp0Tones.cs" "%~dp0Reader.cs" "%~dp0Events.cs" "%~dp0Songs.cs" "%~dp0MusicWindow.cs" "%~dp0StoryWindow.cs" "%~dp0Words.cs" "%~dp0Updates.cs" "%~dp0Share.cs" "%~dp0Sharing.cs" "%~dp0Slim.cs" "%~dp0Editor.cs" "%~dp0MainWindow.cs" "%~dp0..\shared\ModelFile.cs" "%~dp0..\shared\Decor.cs" "%~dp0..\shared\Charm.cs"
if errorlevel 1 (echo Build failed.) else (echo Built "%OUT%")
