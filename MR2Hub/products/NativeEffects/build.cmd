@echo off
setlocal
if not defined AE_SDK_ROOT exit /b 2
if /i not "%VSCMD_ARG_TGT_ARCH%"=="x64" exit /b 3
cd /d "%~dp0"
set "SDK=%AE_SDK_ROOT%\Examples"
set "INCLUDE=%SDK%\Headers;%SDK%\Headers\SP;%SDK%\Headers\Win;%SDK%\Resources;%SDK%\Util;%INCLUDE%"
if not exist bin mkdir bin
call :effect Pulse /DPULSE || exit /b 1
call :effect Duotone /DDUOTONE || exit /b 1
call :effect Atmosphere /DATMOSPHERE || exit /b 1
call :effect ImpactShake /DIMPACT || exit /b 1
call :effect Chromatic /DCHROMATIC || exit /b 1
call :effect Vignette /DVIGNETTE || exit /b 1
call :effect BokehOverlay /DBOKEH_OVERLAY || exit /b 1
call :effect Bokeh /DBOKEH || exit /b 1
cl /nologo /EHsc /std:c++17 /MT /DMSWindows /DWIN32 /D_WINDOWS Checks.cpp /Fobin\Checks.obj /Fe:bin\Checks.exe || exit /b 1
bin\Checks.exe || exit /b 1
exit /b 0
:effect
set "out=bin\MR2%1"
cl /nologo /EP %2 EffectPiPL.r > "%out%.rr" || exit /b 1
"%SDK%\Resources\PiPLtool.exe" "%out%.rr" "%out%.rrc" || exit /b 1
cl /nologo /DMSWindows /EP "%out%.rrc" > "%out%.rc" || exit /b 1
rc /nologo /fo "%out%.res" "%out%.rc" || exit /b 1
cl /nologo /O2 /EHsc /std:c++17 /MT /LD /DMSWindows /DWIN32 /D_WINDOWS %2 Effect.cpp "%out%.res" /Fo"%out%.obj" /link /OUT:"%out%.aex" /IMPLIB:"%out%.lib" /Brepro || exit /b 1
exit /b 0
