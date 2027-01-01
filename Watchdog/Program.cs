using System.Diagnostics;
using System.Text.Json;
using Telegram.Bot;
using Telegram.Bot.Polling;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;
using Telegram.Bot.Types.ReplyMarkups;
using File = System.IO.File;

internal class BotConfig
{
    public string BotToken { get; set; } = "";
    public long UserId { get; set; }
}

internal class CommandConfig
{
    public string Button { get; set; } = "";
    public string StatusPrefix { get; set; } = "";
    public List<string> Processes { get; set; } = new();
}

internal class Program
{
    enum BotState
    {
        None,
        Adding_ButtonName,
        Adding_StatusPrefix,
        Adding_Processes,
        Removing_Button,
        Confirming_Shutdown
    }

    static BotState currentState = BotState.None;
    static CommandConfig pendingCommand = new();

    static readonly string green = "✅";
    static readonly string red = "❌";

    static readonly string BotConfigPath = Path.Combine(AppContext.BaseDirectory, "config.json");
    static readonly string CommandsConfigPath = Path.Combine(AppContext.BaseDirectory, "commands.json");
    static readonly string LogPath = Path.Combine(AppContext.BaseDirectory, "watchdog.log");

    static long UserId;
    static List<CommandConfig> Commands = new();
    static ITelegramBotClient botClient = null!;

    static Mutex? appMutex;

    static async Task Main()
    {
        // Prevent duplicate instances running at the same time
        appMutex = new Mutex(true, "MoobWatchdogSingleInstanceMutex", out bool isNewInstance);
        if (!isNewInstance)
        {
            return;
        }

        var botConfig = LoadBotConfig();
        if (string.IsNullOrWhiteSpace(botConfig.BotToken) || botConfig.UserId == 0)
        {
            Log("config.json missing or incomplete. Please fill in BotToken and UserId.");
            return;
        }

        UserId = botConfig.UserId;
        botClient = new TelegramBotClient(botConfig.BotToken);

        LoadCommandsConfig();
        Log($"Bot starting with {Commands.Count} custom commands...");

        var cts = new CancellationTokenSource();
        var receiverOptions = new ReceiverOptions
        {
            AllowedUpdates = null // receives all updates
        };

        // Retry connection loop (useful on Windows startup before Wi-Fi connects)
        while (true)
        {
            try
            {
                var me = await botClient.GetMeAsync(cts.Token);
                Log($"Bot connected as @{me.Username}");
                break;
            }
            catch (Exception ex)
            {
                Log($"Connection failed: {ex.Message}. Retrying in 5 seconds...");
                await Task.Delay(5000, cts.Token);
            }
        }

        botClient.StartReceiving(
            HandleUpdateAsync,
            HandleErrorAsync,
            receiverOptions,
            cancellationToken: cts.Token
        );

        await Task.Delay(-1);
    }

    static async Task HandleUpdateAsync(ITelegramBotClient bot, Update update, CancellationToken cancellationToken)
    {
        if (update.Message is not { Type: MessageType.Text } message)
            return;

        var rawText = message.Text!.Trim();
        var text = rawText.ToUpperInvariant();
        var chatId = message.Chat.Id;

        Log($"Text received from {chatId}: '{text}'");

        if (chatId != UserId)
        {
            await bot.SendTextMessageAsync(chatId, "WHO ARE YOU?! I WILL TELL MY MASTER", cancellationToken: cancellationToken);
            await bot.SendTextMessageAsync(UserId, $"Someone contacted me! ID: {chatId} | Text: {rawText}", cancellationToken: cancellationToken);
            return;
        }

        // Allows cancelling any active wizard step
        if (text == "CANCEL")
        {
            currentState = BotState.None;
            pendingCommand = new();
            await bot.SendTextMessageAsync(chatId, "Operation cancelled.", replyMarkup: BuildKeyboard(), cancellationToken: cancellationToken);
            return;
        }

        // If the user is in the middle of a wizard or confirmation step
        if (currentState != BotState.None)
        {
            await HandleConversationStep(chatId, rawText, cancellationToken);
            return;
        }

        // Dynamic management commands (/add, /remove, /list)
        if (text.StartsWith("/ADD "))
        {
            await HandleAddCommand(chatId, rawText, cancellationToken);
            return;
        }

        if (text.StartsWith("/REMOVE "))
        {
            await HandleRemoveCommand(chatId, rawText, cancellationToken);
            return;
        }

        if (text == "/LIST")
        {
            await HandleListCommand(chatId, cancellationToken);
            return;
        }

        switch (text)
        {
            case "/START":
                await bot.SendTextMessageAsync(
                    chatId,
                    "Welcome back Master",
                    replyMarkup: BuildKeyboard(),
                    cancellationToken: cancellationToken
                );
                break;

            case "KILL ALL":
                KillAll();
                await bot.SendTextMessageAsync(chatId, "Killing All", cancellationToken: cancellationToken);
                break;

            case "UPDATE":
                await UpdateUser(cancellationToken);
                break;

            case "ADD BUTTON":
                currentState = BotState.Adding_ButtonName;
                pendingCommand = new CommandConfig();
                await bot.SendTextMessageAsync(
                    chatId,
                    "1/3 — What would you like to call the new button? (ex. KILL SPOTIFY)",
                    replyMarkup: BuildCancelKeyboard(),
                    cancellationToken: cancellationToken
                );
                break;

            case "REMOVE BUTTON":
                if (Commands.Count == 0)
                {
                    await bot.SendTextMessageAsync(chatId, "There aren't any custom buttons to remove.", cancellationToken: cancellationToken);
                    break;
                }
                currentState = BotState.Removing_Button;
                await bot.SendTextMessageAsync(
                    chatId,
                    "Which button would you like to remove? Press it below:",
                    replyMarkup: BuildRemoveKeyboard(),
                    cancellationToken: cancellationToken
                );
                break;

            case "SHUT DOWN":
                currentState = BotState.Confirming_Shutdown;
                await bot.SendTextMessageAsync(
                    chatId,
                    "Are you sure you want to shut down the PC?",
                    replyMarkup: BuildConfirmShutdownKeyboard(),
                    cancellationToken: cancellationToken
                );
                break;

            default:
                var customCmd = Commands.FirstOrDefault(c => c.Button.Equals(text, StringComparison.OrdinalIgnoreCase));
                if (customCmd != null)
                {
                    foreach (var proc in customCmd.Processes)
                        KillProcess(proc);

                    await bot.SendTextMessageAsync(chatId, $"Killing {customCmd.Button.Replace("KILL ", "")}", cancellationToken: cancellationToken);
                }
                else
                {
                    await bot.SendTextMessageAsync(chatId, "I don't understand...", cancellationToken: cancellationToken);
                }
                break;
        }
    }

    static async Task HandleConversationStep(long chatId, string rawText, CancellationToken ct)
    {
        switch (currentState)
        {
            case BotState.Adding_ButtonName:
                string btnName = rawText.ToUpperInvariant();
                if (btnName is "KILL ALL" or "UPDATE" or "SHUT DOWN" or "/START" or "ADD BUTTON" or "REMOVE BUTTON" or "CANCEL" or "CONFIRM SHUTDOWN")
                {
                    await botClient.SendTextMessageAsync(chatId, "Name not available, choose another one:", cancellationToken: ct);
                    return;
                }
                pendingCommand.Button = btnName;
                currentState = BotState.Adding_StatusPrefix;
                await botClient.SendTextMessageAsync(chatId, "2/3 — What is the code for the UPDATE status? (ex. S or DC)", cancellationToken: ct);
                break;

            case BotState.Adding_StatusPrefix:
                pendingCommand.StatusPrefix = rawText.ToUpperInvariant();
                currentState = BotState.Adding_Processes;
                await botClient.SendTextMessageAsync(chatId, "3/3 — Enter the name of the .exe file/process (ex. Spotify or Steam, Discord):", cancellationToken: ct);
                break;

            case BotState.Adding_Processes:
                var procs = rawText
                    .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                    .Select(p => Path.GetFileNameWithoutExtension(p))
                    .ToList();

                if (procs.Count == 0)
                {
                    await botClient.SendTextMessageAsync(chatId, "Enter a valid process name:", cancellationToken: ct);
                    return;
                }

                pendingCommand.Processes = procs;
                Commands.RemoveAll(c => c.Button.Equals(pendingCommand.Button, StringComparison.OrdinalIgnoreCase));
                Commands.Add(pendingCommand);
                SaveCommandsConfig();

                currentState = BotState.None;
                await botClient.SendTextMessageAsync(
                    chatId,
                    $"✅ Button added '{pendingCommand.Button}' ({string.Join(", ", procs)}).",
                    replyMarkup: BuildKeyboard(),
                    cancellationToken: ct
                );
                pendingCommand = new();
                break;

            case BotState.Removing_Button:
                string toRemove = rawText.ToUpperInvariant();
                int removed = Commands.RemoveAll(c => c.Button.Equals(toRemove, StringComparison.OrdinalIgnoreCase));
                if (removed > 0) SaveCommandsConfig();
                currentState = BotState.None;

                string msg = removed > 0
                    ? $"🗑️ Button removed '{toRemove}'."
                    : $"No buttons found as '{toRemove}'.";

                await botClient.SendTextMessageAsync(chatId, msg, replyMarkup: BuildKeyboard(), cancellationToken: ct);
                break;

            case BotState.Confirming_Shutdown:
                if (rawText.Equals("CONFIRM SHUTDOWN", StringComparison.OrdinalIgnoreCase))
                {
                    currentState = BotState.None;
                    await botClient.SendTextMessageAsync(chatId, "Shutting down. Bye Bye", replyMarkup: BuildKeyboard(), cancellationToken: ct);
                    ShutdownPc();
                }
                else
                {
                    await botClient.SendTextMessageAsync(chatId, "Press 'CONFIRM SHUTDOWN' to proceed or 'CANCEL' to abort.", cancellationToken: ct);
                }
                break;
        }
    }

    // Format: /add NameButton | Code | proc1, proc2
    static async Task HandleAddCommand(long chatId, string rawText, CancellationToken ct)
    {
        var args = rawText.Substring(5).Split('|', StringSplitOptions.TrimEntries);
        if (args.Length < 3 || string.IsNullOrWhiteSpace(args[0]) || string.IsNullOrWhiteSpace(args[2]))
        {
            await botClient.SendTextMessageAsync(
                chatId,
                "Invalid format.\nUse:\n/add KILL SPOTIFY | S | Spotify",
                cancellationToken: ct
            );
            return;
        }

        string button = args[0].ToUpperInvariant();
        string prefix = args[1].ToUpperInvariant();
        var processes = args[2]
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(p => Path.GetFileNameWithoutExtension(p))
            .ToList();

        if (button is "KILL ALL" or "UPDATE" or "SHUT DOWN" or "/START" or "ADD BUTTON" or "REMOVE BUTTON" or "CANCEL" or "CONFIRM SHUTDOWN")
        {
            await botClient.SendTextMessageAsync(chatId, "You cannot overwrite a system command.", cancellationToken: ct);
            return;
        }

        Commands.RemoveAll(c => c.Button.Equals(button, StringComparison.OrdinalIgnoreCase));
        Commands.Add(new CommandConfig
        {
            Button = button,
            StatusPrefix = prefix,
            Processes = processes
        });

        SaveCommandsConfig();
        await botClient.SendTextMessageAsync(
            chatId,
            $"✅ Button added '{button}' ({string.Join(", ", processes)}).",
            replyMarkup: BuildKeyboard(),
            cancellationToken: ct
        );
    }

    // Format: /remove NameButton
    static async Task HandleRemoveCommand(long chatId, string rawText, CancellationToken ct)
    {
        string button = rawText.Substring(8).Trim().ToUpperInvariant();
        int removed = Commands.RemoveAll(c => c.Button.Equals(button, StringComparison.OrdinalIgnoreCase));

        if (removed == 0)
        {
            await botClient.SendTextMessageAsync(chatId, $"No buttons found as '{button}'.", cancellationToken: ct);
            return;
        }

        SaveCommandsConfig();
        await botClient.SendTextMessageAsync(
            chatId,
            $"🗑️ Button removed '{button}'.",
            replyMarkup: BuildKeyboard(),
            cancellationToken: ct
        );
    }

    static async Task HandleListCommand(long chatId, CancellationToken ct)
    {
        if (Commands.Count == 0)
        {
            await botClient.SendTextMessageAsync(chatId, "No custom commands have been configured.", cancellationToken: ct);
            return;
        }

        var lines = Commands.Select(c => $"• {c.Button} [{c.StatusPrefix}] → {string.Join(", ", c.Processes)}");
        await botClient.SendTextMessageAsync(chatId, "Commands configured:\n" + string.Join("\n", lines), cancellationToken: ct);
    }

    static ReplyKeyboardMarkup BuildKeyboard()
    {
        var rows = new List<KeyboardButton[]>
        {
            new[] { new KeyboardButton("KILL ALL") },
            new[] { new KeyboardButton("UPDATE") }
        };

        foreach (var cmd in Commands)
        {
            rows.Add(new[] { new KeyboardButton(cmd.Button) });
        }

        rows.Add(new[] { new KeyboardButton("ADD BUTTON"), new KeyboardButton("REMOVE BUTTON") });
        rows.Add(new[] { new KeyboardButton("SHUT DOWN") });

        return new ReplyKeyboardMarkup(rows) { ResizeKeyboard = true };
    }

    static ReplyKeyboardMarkup BuildCancelKeyboard() =>
        new(new[] { new[] { new KeyboardButton("CANCEL") } }) { ResizeKeyboard = true };

    static ReplyKeyboardMarkup BuildConfirmShutdownKeyboard() =>
        new(new[]
        {
            new[] { new KeyboardButton("CONFIRM SHUTDOWN") },
            new[] { new KeyboardButton("CANCEL") }
        })
        { ResizeKeyboard = true };

    static ReplyKeyboardMarkup BuildRemoveKeyboard()
    {
        var rows = Commands.Select(c => new[] { new KeyboardButton(c.Button) }).ToList();
        rows.Add(new[] { new KeyboardButton("CANCEL") });
        return new ReplyKeyboardMarkup(rows) { ResizeKeyboard = true };
    }

    static BotConfig LoadBotConfig()
    {
        if (!File.Exists(BotConfigPath))
        {
            var empty = new BotConfig { BotToken = "", UserId = 0 };
            File.WriteAllText(BotConfigPath, JsonSerializer.Serialize(empty, new JsonSerializerOptions { WriteIndented = true }));
            return empty;
        }

        var json = File.ReadAllText(BotConfigPath);
        return JsonSerializer.Deserialize<BotConfig>(json) ?? new BotConfig();
    }

    static void LoadCommandsConfig()
    {
        if (File.Exists(CommandsConfigPath))
        {
            var json = File.ReadAllText(CommandsConfigPath);
            Commands = JsonSerializer.Deserialize<List<CommandConfig>>(json) ?? new();
            return;
        }

        // Default configuration
        Commands = new List<CommandConfig>
        {
            new() { Button = "KILL FALLGUYS", StatusPrefix = "F",   Processes = new() { "FallGuys_client_game", "EpicGamesLauncher" } },
            new() { Button = "KILL RAINBOW6", StatusPrefix = "R6S", Processes = new() { "RainbowSix", "upc", "EpicGamesLauncher" } },
            new() { Button = "KILL TELEGRAM", StatusPrefix = "T",   Processes = new() { "Telegram" } },
            new() { Button = "KILL DISCORD",  StatusPrefix = "D",   Processes = new() { "Discord" } },
            new() { Button = "KILL CHROME",   StatusPrefix = "C",   Processes = new() { "Chrome" } }
        };
        SaveCommandsConfig();
    }

    static void SaveCommandsConfig()
    {
        var options = new JsonSerializerOptions { WriteIndented = true };
        File.WriteAllText(CommandsConfigPath, JsonSerializer.Serialize(Commands, options));
    }

    static Task HandleErrorAsync(ITelegramBotClient bot, Exception exception, CancellationToken cancellationToken)
    {
        Log($"Telegram error: {exception.Message}");
        return Task.CompletedTask;
    }

    static void Log(string message)
    {
        try
        {
            string line = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {message}{Environment.NewLine}";
            File.AppendAllText(LogPath, line);
        }
        catch { }
    }

    static async Task UpdateUser(CancellationToken ct)
    {
        var checkedProcs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var cmd in Commands)
        {
            foreach (var proc in cmd.Processes)
            {
                if (!checkedProcs.Add(proc)) continue;
                bool running = IsProcessRunning(proc);
                string status = running ? green : red;
                await botClient.SendTextMessageAsync(UserId, $"{cmd.StatusPrefix} ({proc}) {status}", cancellationToken: ct);
            }
        }

        await botClient.SendTextMessageAsync(UserId, "Update completed", cancellationToken: ct);
    }

    static bool IsProcessRunning(string name)
    {
        return Process.GetProcessesByName(Path.GetFileNameWithoutExtension(name)).Any();
    }

    static void KillProcess(string name)
    {
        foreach (var proc in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(name)))
        {
            try { proc.Kill(); } catch { }
        }
    }

    static void KillAll()
    {
        foreach (var cmd in Commands)
        {
            foreach (var proc in cmd.Processes)
                KillProcess(proc);
        }
    }

    static void ShutdownPc()
    {
        var psi = new ProcessStartInfo("shutdown", "/s /t 0")
        {
            CreateNoWindow = true,
            UseShellExecute = false
        };
        Process.Start(psi);
    }
}