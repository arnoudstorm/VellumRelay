@echo off
setlocal
call "%~1\Common7\Tools\VsDevCmd.bat" -no_logo -arch=x64 -host_arch=x64
if errorlevel 1 exit /b 1
cl.exe /nologo /std:c++17 /MT /O2 /W4 /WX /utf-8 /EHsc /guard:cf /Fo"out\Supervisor.obj" /Fe"out\RelaySupervisor.exe" src\supervisor.cpp /link /DYNAMICBASE /NXCOMPAT
exit /b %ERRORLEVEL%
