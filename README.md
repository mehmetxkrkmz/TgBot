# NEXUS PC Control — ULTRA EDITION

Advanced Windows Desktop & Telegram Remote Kontrolü System

## Overview

NEXUS PC Control is a comprehensive personal computer management system that allows you to control your Windows 10 computer from Telegram and a modern desktop application. It provides full control over system resources, applications, media, files, and settings from a single centralized point.

## Architecture

The project is modular and follows a clean architecture pattern:

```
Nexus.sln
├── Nexus.Core          - Core library with shared types, results, events
├── Nexus.Desktop       - WPF desktop application with modern UI
├── Nexus.Agent         - Agent/module processing logic
├── Nexus.Telegram      - Telegram Bot API integration
├── Nexus.Modules       - Feature modules (automation, scheduling)
├── Nexus.Infrastructure - System integration (tray, performance, Windows API)
├── Nexus.Security      - Security and encryption
└── Nexus.Configuration - Configuration management
```

## Prerequisites

- Windows 10 (64-bit)
- .NET 8.0 Runtime
- Visual Studio 2022 or VS Code

## Installation

1. **Clone or extract the project**
2. **Restore dependencies:**
   ```powershell
   dotnet restore
   ```
3. **Build the project:**
   ```powershell
   dotnet build
   ```
4. **Configure environment:**
   - Copy `.env.example` to `.env`
   - Fill in your Telegram Bot Token and User ID
5. **Run the application:**
   ```powershell
   dotnet run --project Nexus.Desktop
   ```

## Configuration

### .env File

Create a `.env` file in the project root:

```
TELEGRAM_BOT_TOKEN=YOUR_BOT_TOKEN_HERE
TELEGRAM_ALLOWED_USER_ID=YOUR_TELEGRAM_USER_ID
```

### config.example.json

The application loads configuration from `config.example.json` which is generated on first run if not present.

## Features

### Core Features (v1.0)
- [x] System Tray integration (application stays running in tray)
- [x] Telegram Bot integration for remote control
- [x] Modern WPF UI with dark theme
- [x] System monitoring (CPU, RAM, Disk)
- [x] Computer management (lock, restart, shutdown)
- [x] Process management
- [x] Media control
- [x] Session control

### Advanced Features (Roadmap)
- [ ] Multi-monitor screen sharing
- [ ] File transfer over Telegram
- [ ] Scheduled automation tasks
- [ ] User access control/permissions
- [ ] Advanced security features
- [ ] Remote desktop streaming

## Usage

### From Telegram Bot

Send these commands to your bot:

```
/start - Show help and available commands
/dashboard - Get system dashboard
/lock - Lock the computer
/restart - Restart the computer (with confirmation)
/shutdown - Shutdown the computer (with confirmation and countdown)
/status - Get current system status
```

### From Desktop Application

- Click navigation menu items to navigate between sections
- System tray icon: right-click for menu options
- Double-click tray icon to show main window
- Window close minimizes to tray only

## Project Structure

| Project | Description |
|---------|-------------|
| `Nexus.Core` | Core types, OperationResult, DomainEvent, Identifier |
| `Nexus.Desktop` | WPF main application window and views |
| `Nexus.Agent` | Module processing and automation logic |
| `Nexus.Telegram` | Telegram Bot API client and message handling |
| `Nexus.Modules` | Automation and scheduler modules |
| `Nexus.Infrastructure` | System tray, performance counters, Windows API |
| `Nexus.Security` | Security, encryption, access control |
| `Nexus.Configuration` | JSON/ENV configuration management |

## Building for Distribution

```powershell
# Create setup package
dotnet publish -c Release -r win-x64 --self-contained false -o nexus-publish

# Or create a click-once deployment
dotnet publish -c Release -r win-x64 --self-contained true -o nexus-clickonce
```

## License

This project is created for personal use as a professional computer management system.