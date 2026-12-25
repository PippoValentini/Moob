# Moob

A remote control system for Windows PCs via a Telegram bot, developed in **C# (.NET 8)**. It allows you to monitor the status of specific games or launchers that are running, close them remotely, or shut down the computer directly from a Telegram chat.

## Solution Structure

The solution consists of two projects:

* **Watchdog**: a console application that manages the Telegram bot, receives authorised commands, monitors active processes, terminates them and manages the shutdown of the PC.
* **Launcherr**: a startup executable that launches `Watchdog.exe` in the background without displaying the console window (`WindowStyle.Hidden`).

---

## Prerequisites

The following must be installed on the target PC:
* [.NET 8 Runtime (Windows x64)](https://builds.dotnet.microsoft.com/dotnet/Runtime/8.0.19/dotnet-runtime-8.0.19-win-x64.exe) to run the application.
* **.NET 8 SDK** (if you wish to compile the solution directly on the machine).
* A **Telegram bot** created via [@BotFather](https://t.me/BotFather) and your own **Telegram User ID**.

---

## Installation and Configuration

1. **Clone the repository:**
   ```bash
   git clone [https://github.com/PippoValentini/Moob.git](https://github.com/PippoValentini/Moob.git)
   cd Moob

Translated with DeepL.com (free version)
