# Moob

A remote control system for Windows PCs via a Telegram bot, developed in **C# (.NET 8)**. It allows you to monitor the status of specific games or launchers that are running, close them remotely, or shut down the computer directly from a Telegram chat.
Follow the below instruction for all the steps!!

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

## Installation 
**Clone the repository:**
   ```bash
   git clone [https://github.com/PippoValentini/Moob.git](https://github.com/PippoValentini/Moob.git)
   cd Moob

## Configuration and Start-up

### 1. Creating the Bot with BotFather
To create the bot, open Telegram, search for **@BotFather** and send the command `/newbot`. Follow the on-screen instructions to choose the bot’s name and username: once you’ve finished, BotFather will provide you with the **HTTP API Token** needed to connect it to the programme.

### 2. Entering the Token and User ID
Open the `Program.cs` file within the `Watchdog` project and enter the **Token** obtained from BotFather and your **Telegram User ID** (you can retrieve this by messaging the bot with `@userinfobot`):

```csharp
static string BotToken = ‘insert_here_your_bot_token’;
static long UserId = 123456789; // Your Telegram User ID

## How to add a new keyboard shortcut

To add a new command to the Telegram keyboard and close a specific application, follow these steps.

### 1. Find the application’s process name
To find out exactly which name to enter in the `KillProcess` command:

1. Launch the game or programme you want to control.
2. Press **`Ctrl + Shift + Esc`** to open the **Task Manager**.
3. Go to the **Processes** tab, find the open application, right-click on it and select **Go to details** (alternatively, open the **Details** tab directly and look for it in the list).
4. Note the file name in the **Name** column (for example, `Discord.exe`, `Spotify.exe` or `RainbowSix.exe`).
5. Remove the `.exe` extension: the name to use in the code will be `Discord`, `Spotify` or `RainbowSix`.

### 2. Add the key and command in `Program.cs`
Open the `Program.cs` file within the **`Watchdog`** project and make the following changes:

1. **Add the button** inside `ReplyKeyboardMarkup` in the `case ‘/START’:`:
EXAMPLE 
```csharp
   var keyboard = new ReplyKeyboardMarkup(new[]
   {
       new KeyboardButton[] { new KeyboardButton("KA") },
       new KeyboardButton[] { new KeyboardButton("U") },
       new KeyboardButton[] { new KeyboardButton("K FG") },
       new KeyboardButton[] { new KeyboardButton("K R6S") },
       new KeyboardButton[] { new KeyboardButton("SD") },
       new KeyboardButton[] { new KeyboardButton("K DISCORD") }, // <-- Nuovo tasto
   })
   {
       ResizeKeyboard = true
   };
   Add the action to the switch (text) using the button text in ALL CAPS (the bot automatically converts every message received to uppercase):
   case "K DISCORD":
    KillProcess("Discord"); // Process name found in Task Manager (without .exe)
    await bot.SendTextMessageAsync(chatId, "Killing Discord");
    break;
    
(Optional) If you want the new programme to be included in the global commands as well:

In UpdateUser(), add `await SendStatus(‘DC’, ‘Discord’);` to monitor its status using the U command.

In KillAll(), add KillProcess(‘Discord’); to close it along with the others using the KA command.
