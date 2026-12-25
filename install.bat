@echo off
title NEXUS PC Control - Kurulum Wizard
cls
echo.
echo ============================================
echo NEXUS PC Control - Kurulum Wizard
echo ============================================
echo.

-- Kontrol ediliyor: .NET 8 Runtime
echo.
echo 1. .NET 8 Runtime kontrol ediliyor...
ver >nul 2>&1
if %errorlevel% neq 0 (
    echo [HATA] .NET 8 Runtime bulunamıyor!
    echo Lütfen https://dotnet.microsoft.com/download/dotnet/8.0 adresinden indirin.
    pause
    exit /b 1
)
echo [OK] .NET 8 Runtime bulundu.
echo.

-- Kontrol ediliyor: Bağımlılıklar
echo 2. Bağımlılıklar yükleniyor...
dotnet restore
if %errorlevel% neq 0 (
    echo [HATA] Bağımlılıklar yüklenemedi!
    pause
    exit /b 1
)
echo [OK] Bağımlılıklar yüklendi.
echo.

-- Build et
echo 3. Uygulama derleniyor...
dotnet build -c Release
if %errorlevel% neq 0 (
    echo [HATA] Derleme başarısız!
    pause
    exit /b 1
)
echo [OK] Derleme başarılı.
echo.

-- Publish et
echo 4. Yayın paketi oluşturuyor...
dotnet publish -c Release -r win-x64 --self-contained true -o ./Nexus.App
if %errorlevel% neq 0 (
    echo [HATA] Yayın oluşturulamadı!
    pause
    exit /b 1
)
echo [OK] Yayın paketi oluşturuldu.
echo.

-- Konfigürasyon dosyası kontrolü
echo 5. Konfigürasyon kontrol ediliyor...
if not exist .env (
    echo [Bilgi] .env dosyası bulunamıyor, .env.example kopyalıyor...
    if exist .env.example (
        copy .env.example .env
    ) else (
        echo TELEGRAM_BOT_TOKEN=YOUR_BOT_TOKEN_HERE > .env
        echo TELEGRAM_ALLOWED_USER_ID=YOUR_TELEGRAM_USER_ID >> .env
    )
    echo [Bilgi] .env dosyası oluşturuldu. Lütfen doldurun.
) else (
    echo [OK] .env dosyası mevcut.
)
echo.

-- Sonuç
echo ============================================
echo Kurulum tamamlandı!
echo.
echo Uygulama klasöründe: ./NexusApp.exe
echo veya: dotnet run --project Nexus.Desktop
echo.
echo .env dosyasını düzenleyerek Telegram ayarlarını yapılandırın.
echo ============================================
pause