@ECHO OFF
REM Deletes build output and IDE cache folders. Folders that do not exist are skipped.
pushd "%~dp0"
ECHO.

CALL :clean "src\ScreenSketcher\bin"
CALL :clean "src\ScreenSketcher\obj"
CALL :clean "publish"
CALL :clean "setup_output"
CALL :clean ".vs"

popd
ECHO Done.
ECHO.
EXIT /B 0

:clean
IF NOT EXIST "%~1" (
    ECHO Skipped %~1 ^(not found^)
    EXIT /B 0
)
RMDIR /S /Q "%~1"
IF EXIST "%~1" (
    ECHO FAILED to delete %~1 ^(is a file or program still using it?^)
) ELSE (
    ECHO Deleted %~1
)
EXIT /B 0
