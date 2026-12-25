@echo off
title NEXUS PC Control - Kaldırma
cls
echo.
echo ============================================
echo NEXUS PC Control - Uygulama Kaldırma
echo ============================================
echo.

-- Uygulama dosyalarını temizliyor
echo 1. Uygulama dosyaları temizleniyor...
if exist ./Nexus.App (
    rmdir /s /q ./Nexus.App
    echo [OK] Yayın klasörü silindi.
) else (
    echo [Bilgi] Yayın klasörü bulunamadı.
)
echo.

if exist bin\Release\net8.0\ (
    echo [Bilgi] Derleme artıkları temizleniyor...
    del /f /q bin\Release\net8.0\* 2>nul
    echo [OK] Artıklar temizlendi.
)
echo.

-- Konfigürasyon seçimi
echo 2. Kaldırma seçenekleri:
echo.
echo [1] Sadece uygulama dosyalarını kaldır (ayarlar korunur)
echo [2] Uygulama ve tüm ayarları tamamen kaldır
set /p choice="Seçiminiz (1-2): "

if %choice%==2 (
    if exist .env (
        echo [Bilgi] .env dosyası siliniyor...
        del /f .env
        echo [OK] .env silindi.
    )
    if exist config.example.json (
        echo [Bilgi] config.example.json siliniyor...
        del /f config.example.json
        echo [OK] config.example.json silindi.
    )
)

echo.
-- Kayıt defteri temizliği (isterse)
echo 3. Windows Registry temizliği (isteğe bağlı)
echo.
echo Bu seçenek, kayıt defterinde otomatik başlatma kaydını kaldırır.
echo Devam etmek istiyor musunuz? (Y/N)
set /p answer=">

if /i "%answer%" equ "y" (
    echo [Bilgi] Registry temizleniyor...
    reg delete "HKLM\Software\Microsoft\Windows\CurrentVersion\Run" /v "NexusPCControl" /f 2>nul
    reg delete "HKCU\Software\Microsoft\Windows\CurrentVersion\Run" /v "NexusPCControl" /f 2>nul
    echo [OK] Registry temizlendi.
)

echo.
echo ============================================
echo Kaldırma tamamlandı!
echo Uygulama tamamen kaldırıldı.
echo ============================================
pause