# Moob



A remote control system for Windows PCs via a Telegram bot, developed in **C# (.NET 8)**. It allows you to monitor the status of specific games or launchers that are running, close them remotely, or shut down the computer directly from a Telegram chat.



Commands and keyboard buttons are managed **dynamically via a local `commands.json` file**, so you can add or remove buttons directly from Telegram without editing the source code or recompiling.



---



## Project Structure



The solution now consists of a single project:



- **Watchdog**: a background Windows application (`<OutputType>WinExe</OutputType>`) that manages the Telegram bot, receives authorized commands, monitors active processes, terminates them, handles PC shutdown, and dynamically manages custom buttons via `commands.json`.



*(Note: the previous `Launcherr` project is no longer needed since `Watchdog.exe` runs silently in the background without opening a console window.)*



---



## Prerequisites



The following must be installed on the target PC:

- [.NET 8 Runtime (Windows x64)](https://builds.dotnet.microsoft.com/dotnet/Runtime/8.0.19/dotnet-runtime-8.0.19-win-x64.exe) to run the application.

- **.NET 8 SDK** (if you wish to compile the solution directly on the machine).

- A **Telegram bot** created via [@BotFather](https://t.me/BotFather) and your own **Telegram User ID**.



---



## Installation



**Clone the repository:**

```bash

git clone https://github.com/PippoValentini/Moob.git

cd Moob

```



---



## Configuration and Start-up



### 1. Creating the Bot with BotFather

To create the bot, open Telegram, search for **@BotFather** and send the command `/newbot`. Follow the on-screen instructions to choose the bot’s name and username: once you’ve finished, BotFather will provide you with the **HTTP API Token** needed to connect it to the program.



### 2. Entering the Token and User ID

Open the `Program.cs` file within the `Watchdog` project and enter the **Token** obtained from BotFather and your **Telegram User ID** (you can retrieve this by messaging `@userinfobot` on Telegram):



```csharp

static string BotToken = "insert_here_your_bot_token";

static long UserId = 123456789; // Your Telegram User ID

```



### 3. Build and Run in the Background

Compile the solution with Visual Studio (`Ctrl + Shift + B`) or via terminal (`dotnet build`).



Because `Watchdog.csproj` is configured with `<OutputType>WinExe</OutputType>`, running `Watchdog.exe` from `Watchdog\bin\Debug\net8.0\` will launch the bot silently in the background — no console window will appear and you do not need to keep Visual Studio open.



> **Tip:** To close `Watchdog.exe`, press **`Ctrl + Shift + Esc`** to open the **Task Manager**, go to the **Details** tab, find `Watchdog.exe` and click **End task**.



### 4. Auto-start on Windows Boot (Optional)

1. Navigate to `Watchdog\bin\Debug\net8.0\` and right-click on **`Watchdog.exe`** (type: *Application*) → **Show more options** → **Create shortcut**.

2. Press **`Win + R`**, type `shell:startup` and press **Enter** to open the Windows Startup folder.

3. Move the newly created shortcut into the Startup folder.



From now on, `Watchdog.exe` will start automatically in the background whenever you turn on your PC.



---



## Built-in Commands



| Command | Description |

| :--- | :--- |

| `/start` | Displays the dynamic Telegram keyboard with system and custom buttons. |

| `KILL ALL` | Terminates all processes configured in `commands.json`. |

| `UPDATE` | Checks whether each configured process is currently running (✅/❌) without duplicates. |

| `SHUT DOWN` | Shuts down the Windows PC immediately. |

| `/list` | Lists all custom buttons currently saved in `commands.json`. |

| `/add` | Adds (or updates) a custom button and refreshes the keyboard. |

| `/remove` | Removes a custom button and refreshes the keyboard. |



---



## How to Add or Remove Buttons (No Code Required)



On first launch, `Watchdog` automatically generates a **`commands.json`** file in the same folder as `Watchdog.exe` with the default buttons (`KILL FALLGUYS`, `KILL RAINBOW6`, `KILL TELEGRAM`, `KILL DISCORD`, `KILL CHROME`).



You can manage buttons directly from your Telegram chat:



### 1. Find the application’s process name

1. Launch the game or program you want to control.

2. Press **`Ctrl + Shift + Esc`** to open the **Task Manager**.

3. Go to the **Processes** tab, right-click the application and select **Go to details** (or open the **Details** tab directly).

4. Note the name in the **Name** column (e.g. `Discord.exe`, `Spotify.exe`, `RainbowSix.exe`).

5. Remove the `.exe` extension (though the bot also handles it automatically).



### 2. Add a new button with `/add`

Send a message in the Telegram chat using this format:



```text

/add BUTTON_NAME | STATUS_PREFIX | process1, process2

```



**Examples:**

- Single process:

  ```text

  /add KILL SPOTIFY | S | Spotify

  ```

- Multiple processes separated by commas:

  ```text

  /add KILL STEAM | ST | Steam, BongoCat

  ```



The bot will save the button to `commands.json`, automatically include it in `KILL ALL` and `UPDATE`, and immediately update your Telegram keyboard.



*(Note: System commands `KILL ALL`, `UPDATE`, `SHUT DOWN`, and `/start` cannot be overwritten.)*



### 3. Remove a button with `/remove`

To delete an existing button, send:



```text

/remove BUTTON_NAME

```



**Example:**

```text

/remove KILL SPOTIFY

```



The bot removes the entry from `commands.json` and updates the keyboard immediately.



### 4. View all active buttons with `/list`

Send `/list` to see every custom button currently configured along with its status prefix and associated processes.
