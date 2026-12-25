@echo off
title NEXUS PC Control - Uygulama Başlatma
cls
echo.
echo ============================================
echo NEXUS PC Control - Başlatılıyor
echo ============================================
echo.

-- .NET Runtime kontrolü
echo 1. .NET kontrol ediliyor...
if not exist "dotnet" (
    echo [HATA] dotnet komutu bulunamıyor!
    echo Lütfen .NET 8 SDK'yu yükleyin.
    pause
    exit /b 1
)
echo [OK] .NET bulunuyor.
echo.

-- Konfigürasyon kontrolü
echo 2. Konfigürasyon kontrol ediliyor...
if not exist .env (
    echo [UYARI] .env dosyası bulunamıyor!
    echo Ayarlar için install.bat'yi çalıştırmak veya .env.example'ı kopyalayın.
    pause
    exit /b 1
)
echo [OK] Konfigürasyon mevcut.
echo.

-- Uygulama başlatılıyor
echo 3. Uygulama başlatılıyor...
echo [Bilgi] Uygulama sistemi tepsisinde başlatılıyor...
echo.

dotnet run --project Nexus.Desktop %*

echo.
echo [Bilgi] Uygulama kapatıldı veya hata oluştu.
pause