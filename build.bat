@echo off
rem Rebuilds QuickSketch.exe using the C# compiler that ships with Windows. Nothing to install.
cd /d "%~dp0"
%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe /nologo /target:winexe /platform:anycpu /optimize+ /win32icon:src\app.ico /win32manifest:src\app.manifest /resource:src\template.dxf,template.dxf /out:QuickSketch.exe /r:System.dll,System.Core.dll,System.Drawing.dll,System.Windows.Forms.dll src\Model.cs src\Solver.cs src\Dxf.cs src\Tools.cs src\Canvas.cs src\Main.cs
