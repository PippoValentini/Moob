# Moob



A remote control system for Windows PCs via a Telegram bot, developed in **C# (.NET 8)**. It allows you to monitor the status of specific games or applications, close them remotely, or shut down your computer directly from a Telegram chat.



`Moob` runs silently in the background (`WinExe`), handles configuration externally via `config.json`, and lets you add or remove custom buttons **directly from Telegram** through an interactive wizard — no coding or recompiling required.



---



## Key Features



- **Silent Background Execution:** Runs as a `WinExe` application with no console window and includes single-instance protection (`Mutex`) to prevent duplicate processes and Telegram `409 Conflict` errors.

- **External Configuration (`config.json`):** Stores your `BotToken` and `UserId` outside the source code.

- **Interactive Button Wizard:** Add or remove custom buttons directly from Telegram using the `ADD BUTTON` and `REMOVE BUTTON` keys (or via `/add`, `/remove`, and `/list` commands).

- **Dynamic Storage (`commands.json`):** Saves all custom buttons and associated processes locally so they persist across restarts.

- **Safe Shutdown:** Includes a confirmation step (`CONFIRM SHUTDOWN` / `CANCEL`) before shutting down the PC.

- **Startup Resilience & Logging:** Automatically retries connecting if Windows starts before the network is ready, and logs activity/errors to `watchdog.log`.

- **Windows Installer (`Moob_Setup.exe`):** Self-contained setup wizard built with Inno Setup that asks for your Telegram credentials, creates `config.json`, enables auto-start on boot, and launches the bot.



---



## Project Structure



The solution consists of a single project:



- **Watchdog**: a background Windows application (`<OutputType>WinExe</OutputType>`) that manages the Telegram bot, authorized commands, process monitoring/termination, safe shutdown, and dynamic button management.

- **`moob_setup.iss`**: the Inno Setup script used to build the Windows installer (`Moob_Setup.exe`).



---



## Quick Install (Recommended)



You do **not** need Visual Studio, the .NET SDK, or the .NET Runtime to use Moob:



1. **Create a Telegram Bot & Get Your User ID:**

   - Open Telegram, search for **@BotFather**, and send `/newbot`. Follow the instructions to receive your **HTTP API Token**.

   - Search for **@userinfobot** and start a chat to get your numeric **Telegram User ID**.

2. **Download the Installer:**

   - Go to the **Releases** section of this repository and download **`Moob_Setup.exe`**.

3. **Run the Setup Wizard:**

   - Launch `Moob_Setup.exe`.

   - Choose the installation folder (default: `%LocalAppData%\Moob`).

   - On the **Telegram Configuration** screen, enter your **Bot Token** and numeric **User ID**.

   - Finish the installation (leave *Start Moob Watchdog in the background* checked).



The installer will automatically:

- Copy the self-contained `Watchdog.exe`.

- Generate `config.json` with your credentials.

- Create a startup shortcut in `shell:startup` so Moob starts automatically whenever Windows boots.

- Launch the bot in the background.



> **Tip:** To manually close `Watchdog.exe`, press **`Ctrl + Shift + Esc`** to open the **Task Manager**, go to the **Details** tab, find `Watchdog.exe`, and click **End task**.



---



## Built-in Commands & Buttons



| Button / Command | Description |

| :--- | :--- |

| `/start` | Displays the dynamic Telegram keyboard with system and custom buttons. |

| `KILL ALL` | Terminates all processes configured in `commands.json`. |

| `UPDATE` | Checks whether each configured process is currently running (✅ / ❌) without duplicates. |

| `ADD BUTTON` | Starts the 3-step guided wizard to add a new custom button. |

| `REMOVE BUTTON` | Displays your custom buttons as a temporary keyboard so you can tap the one to remove. |

| `SHUT DOWN` | Asks for confirmation (`CONFIRM SHUTDOWN` / `CANCEL`) before shutting down the PC. |

| `CANCEL` | Aborts any active wizard or confirmation step and restores the main keyboard. |

| `/list` | Lists all custom buttons currently saved in `commands.json`. |

| `/add` | Quick text command to add a button (see below). |

| `/remove` | Quick text command to remove a button (see below). |



---



## How to Add or Remove Buttons (No Code Required)



On first launch, `Watchdog` automatically creates a **`commands.json`** file in the same folder as `Watchdog.exe` with the default buttons (`KILL FALLGUYS`, `KILL RAINBOW6`, `KILL TELEGRAM`, `KILL DISCORD`, `KILL CHROME`).



### 1. Find the application’s process name

1. Launch the game or program you want to control.

2. Press **`Ctrl + Shift + Esc`** to open the **Task Manager**.

3. Go to the **Processes** tab, right-click the application, and select **Go to details** (or open the **Details** tab directly).

4. Note the file name in the **Name** column (e.g., `Discord.exe`, `Spotify.exe`, `RainbowSix.exe`).

5. Remove the `.exe` extension (the bot also strips `.exe` automatically if you include it).



### 2. Add a button with the guided wizard (`ADD BUTTON`)

1. Tap **`ADD BUTTON`** on the Telegram keyboard.

2. **Step 1/3:** Send the name you want for the button (e.g., `KILL SPOTIFY`).

3. **Step 2/3:** Send the short prefix used in `UPDATE` status messages (e.g., `S` or `SP`).

4. **Step 3/3:** Send the process name(s). For multiple processes, separate them with commas (e.g., `Spotify` or `Steam, BongoCat`).



The bot saves the new button to `commands.json`, includes it in `KILL ALL` and `UPDATE`, and immediately refreshes your keyboard. You can tap **`CANCEL`** at any point to abort.



### 3. Remove a button with the guided menu (`REMOVE BUTTON`)

1. Tap **`REMOVE BUTTON`** on the Telegram keyboard.

2. Tap the button you want to delete from the list shown (or tap **`CANCEL`** to abort).



The bot deletes the entry from `commands.json` and updates your keyboard immediately.



### 4. Quick Text Commands (Optional)

If you prefer typing instead of using the wizard:

- **Add:** `/add BUTTON_NAME | STATUS_PREFIX | process1, process2`

  *(Example: `/add KILL SPOTIFY | S | Spotify`)*

- **Remove:** `/remove BUTTON_NAME`

  *(Example: `/remove KILL SPOTIFY`)*

- **List:** `/list`



*(Note: System commands `KILL ALL`, `UPDATE`, `SHUT DOWN`, `ADD BUTTON`, `REMOVE BUTTON`, `CANCEL`, `CONFIRM SHUTDOWN`, and `/start` cannot be overwritten.)*



---



## Building from Source (For Developers)



### Prerequisites

- **.NET 8 SDK**

- **Inno Setup** (optional, only if you want to compile `Moob_Setup.exe`)



### Steps

1. **Clone the repository:**

   ```bash

   git clone https://github.com/PippoValentini/Moob.git

   cd Moob/Watchdog

   ```

2. **Publish as a self-contained single-file executable:**

   ```bash

   dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true

   ```

   The executable will be generated at:

   `Watchdog\bin\Release\net8.0\win-x64\publish\Watchdog.exe`

3. **Configure credentials (if running manually):**

   Create a `config.json` file next to `Watchdog.exe`:

   ```json

   {

     "BotToken": "INSERT_YOUR_BOT_TOKEN",

     "UserId": 123456789

   }

   ```

4. **Build the Installer (Optional):**

   Open `moob_setup.iss` with **Inno Setup Compiler**, verify the `Source:` path in the `[Files]` section points to your published `Watchdog.exe`, and press **F9** to generate `installer_output\Moob_Setup.exe`.



---



## Troubleshooting



- **Bot doesn't respond after installing or restarting:** Check `watchdog.log` inside `%LocalAppData%\Moob` for connection or configuration errors.

- **Configuration error on startup:** Verify that `%LocalAppData%\Moob\config.json` has a valid `BotToken` (in quotes) and a numeric `UserId` (without quotes).

- **Duplicate process error when rebuilding:** Close `Watchdog.exe` from the **Details** tab of the Task Manager before compiling in Visual Studio.
