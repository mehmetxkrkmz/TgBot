@echo off
title NEXUS PC Control - Derleme
cls
echo.
echo ============================================
echo NEXUS PC Control - Derleme İşlemi
echo ============================================
echo.

-- Derleme modu seçimi
echo 1. Derleme modu:
echo [1] Debug Modu (hızlı derleme, debug bilgileri içerir)
echo [2] Release Modu (optimize edilmiş, dağıtım için)
set /p choice="Seçiminiz (1-2): "

if %choice%==1 (
    echo [Bilgi] Debug modunda derleniyor...
    dotnet build
) else if %choice%==2 (
    echo [Bilgi] Release modunda optimize edilmiş derleniyor...
    dotnet build -c Release
) else (
    echo [HATA] Geçersiz seçim!
    pause
    exit /b 1
)

if %errorlevel% equ 0 (
    echo.
    echo [OK] Derleme başarılı!
    echo Çıktı klasörü: bin\Debug\ (veya bin\Release\)
) else (
    echo.
    echo [HATA] Derleme başarısız!
)

pause