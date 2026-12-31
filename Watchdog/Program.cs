using System.Diagnostics;
using System.Text.Json;
using Telegram.Bot;
using Telegram.Bot.Polling;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;
using Telegram.Bot.Types.ReplyMarkups;
using File = System.IO.File;

// Requirements and setup on the destination PC:
// 1- Clone the Git repository
// 2- Download the .NET 8 Runtime for console apps --> https://builds.dotnet.microsoft.com/dotnet/Runtime/8.0.19/dotnet-runtime-8.0.19-win-x64.exe
// 3- Compile the solution after each pull (on the destination PC)

// To close WatchdogBot, you can use the Task Manager -->
// Press ‘Ctrl + Shift + Es3c’ to open the Task Manager, click on ‘Details’, search for ‘WatchdogBot.exe’ and end the process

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
        Removing_Button
    }

    static BotState currentState = BotState.None;
    static CommandConfig pendingCommand = new();

    static string green = "✅";
    static string red = "❌";

    static string BotToken = "8902466006:AAFPbYLGJ1hUISo0t3n9aOr4f8a0dMYgVcM"; // Bot's token
    static long UserId = 6341619196;  // Insert your Telegram's User ID

    static readonly string ConfigPath = Path.Combine(AppContext.BaseDirectory, "commands.json");
    static List<CommandConfig> Commands = new();

    static ITelegramBotClient botClient = new TelegramBotClient(BotToken);

    static async Task Main()
    {
        LoadConfig();
        Console.WriteLine($"Bot started with {Commands.Count} custom commands. Wait...");

        var cts = new CancellationTokenSource();

        var receiverOptions = new ReceiverOptions
        {
            AllowedUpdates = null // receives all the updates
        };

        botClient.StartReceiving(
            HandleUpdateAsync,
            HandleErrorAsync,
            receiverOptions,
            cancellationToken: cts.Token
        );

        var me = await botClient.GetMeAsync();
        Console.WriteLine($"Bot connected as {me.Username}");

        await Task.Delay(-1);
    }

    static async Task HandleUpdateAsync(ITelegramBotClient bot, Update update, CancellationToken cancellationToken)
    {
        if (update.Message is not { Type: MessageType.Text } message)
            return;

        var rawText = message.Text!.Trim();
        var text = rawText.ToUpperInvariant();
        var chatId = message.Chat.Id;

        Console.WriteLine($"Text received: '{text}'");
        await bot.SendTextMessageAsync(chatId, $"Text received: '{text}'", cancellationToken: cancellationToken);

        if (chatId != UserId)
        {
            await bot.SendTextMessageAsync(chatId, "WHO ARE YOU?! I WILL TELL MY MASTER", cancellationToken: cancellationToken);
            await bot.SendTextMessageAsync(UserId, $"Someone contacted me! Text: {rawText}", cancellationToken: cancellationToken);
            return;
        }
        // Allows to cancel every time
        if (text == "ANNULLA")
        {
            currentState = BotState.None;
            pendingCommand = new();
            await bot.SendTextMessageAsync(chatId, "Operation cancelled.", replyMarkup: BuildKeyboard(), cancellationToken: cancellationToken);
            return;
        }

        // If the user is in the middle of a wizard
        if (currentState != BotState.None)
        {
            await HandleConversationStep(chatId, rawText, cancellationToken);
            return;
        }

        //Dynamic managment controls (/add, /remove, /list)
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
                    await bot.SendTextMessageAsync(chatId, "There aren't any custom buttons to remove", cancellationToken: cancellationToken);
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
                await bot.SendTextMessageAsync(chatId, "Shutting down. Bye Bye", cancellationToken: cancellationToken);
                ShutdownPc();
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

    // Formato: /add NomeTasto | Sigla | proc1, proc2
    static async Task HandleAddCommand(long chatId, string rawText, CancellationToken ct)
    {
        var args = rawText.Substring(5).Split('|', StringSplitOptions.TrimEntries);
        if (args.Length < 3 || string.IsNullOrWhiteSpace(args[0]) || string.IsNullOrWhiteSpace(args[2]))
        {
            await botClient.SendTextMessageAsync(
                chatId,
                "Formato non valido.\nUsa:\n/add KILL SPOTIFY | S | Spotify",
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

        if (button is "KILL ALL" or "UPDATE" or "SHUT DOWN" or "/START")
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

        SaveConfig();
        await botClient.SendTextMessageAsync(
            chatId,
            $"✅ Button added '{button}' ({string.Join(", ", processes)}).",
            replyMarkup: BuildKeyboard(),
            cancellationToken: ct
        );
    }

    // Formato: /remove NomeTasto
    static async Task HandleRemoveCommand(long chatId, string rawText, CancellationToken ct)
    {
        string button = rawText.Substring(8).Trim().ToUpperInvariant();
        int removed = Commands.RemoveAll(c => c.Button.Equals(button, StringComparison.OrdinalIgnoreCase));

        if (removed == 0)
        {
            await botClient.SendTextMessageAsync(chatId, $"NO buttons found as '{button}'.", cancellationToken: ct);
            return;
        }

        SaveConfig();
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
            new[] { new KeyboardButton("UPDATE") },
            new[] { new KeyboardButton("ADD BUTTON") },
            new[] { new KeyboardButton("REMOVE BUTTON") },
            new[] { new KeyboardButton("SHUT DOWN") }
        };

        foreach (var cmd in Commands)
        {
            rows.Add(new[] { new KeyboardButton(cmd.Button) });
        }

        rows.Add(new[] { new KeyboardButton("SHUT DOWN") });

        return new ReplyKeyboardMarkup(rows) { ResizeKeyboard = true };
    }

    static void LoadConfig()
    {
        if (File.Exists(ConfigPath))
        {
            var json = File.ReadAllText(ConfigPath);
            Commands = JsonSerializer.Deserialize<List<CommandConfig>>(json) ?? new();
            return;
        }

        // Configurazione iniziale basata sui tuoi comandi attuali
        Commands = new List<CommandConfig>
        {
            new() { Button = "KILL FALLGUYS", StatusPrefix = "F",   Processes = new() { "FallGuys_client_game", "EpicGamesLauncher" } },
            new() { Button = "KILL RAINBOW6", StatusPrefix = "R6S", Processes = new() { "RainbowSix", "upc", "EpicGamesLauncher" } },
            new() { Button = "KILL TELEGRAM", StatusPrefix = "T",   Processes = new() { "Telegram" } },
            new() { Button = "KILL DISCORD",  StatusPrefix = "D",   Processes = new() { "Discord" } },
            new() { Button = "KILL CHROME",   StatusPrefix = "C",   Processes = new() { "Chrome" } }
        };
        SaveConfig();
    }

    static void SaveConfig()
    {
        var options = new JsonSerializerOptions { WriteIndented = true };
        File.WriteAllText(ConfigPath, JsonSerializer.Serialize(Commands, options));
    }

    static Task HandleErrorAsync(ITelegramBotClient bot, Exception exception, CancellationToken cancellationToken)
    {
        Console.WriteLine($"Error: {exception.Message}");
        return Task.CompletedTask;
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

    static async Task HandleConversationStep(long chatId, string rawText, CancellationToken ct)
    {
        switch (currentState)
        {
            case BotState.Adding_ButtonName:
                string btnName = rawText.ToUpperInvariant();
                if (btnName is "KILL ALL" or "UPDATE" or "SHUT DOWN" or "/START" or "ADD BUTTON" or "REMOVE BUTTON" or "CANCEL")
                {
                    await botClient.SendTextMessageAsync(chatId, "Name not avaible, choose another one:", cancellationToken: ct);
                    return;
                }
                pendingCommand.Button = btnName;
                currentState = BotState.Adding_StatusPrefix;
                await botClient.SendTextMessageAsync(chatId, "2/3 — What is the code for the UPDATE status? (es. S o DC)", cancellationToken: ct);
                break;

            case BotState.Adding_StatusPrefix:
                pendingCommand.StatusPrefix = rawText.ToUpperInvariant();
                currentState = BotState.Adding_Processes;
                await botClient.SendTextMessageAsync(chatId, "3/3 — Enter the name of the .exe file/process (ex. Spotify or Steam):", cancellationToken: ct);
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
                SaveConfig();

                currentState = BotState.None;
                await botClient.SendTextMessageAsync(
                    chatId,
                    $"✅ Button Added '{pendingCommand.Button}' ({string.Join(", ", procs)}).",
                    replyMarkup: BuildKeyboard(),
                    cancellationToken: ct
                );
                pendingCommand = new();
                break;

            case BotState.Removing_Button:
                string toRemove = rawText.ToUpperInvariant();
                int removed = Commands.RemoveAll(c => c.Button.Equals(toRemove, StringComparison.OrdinalIgnoreCase));
                if (removed > 0) SaveConfig();
                currentState = BotState.None;

                string msg = removed > 0
                    ? $"🗑️ Button removed '{toRemove}'."
                    : $"No buttons found as '{toRemove}'.";

                await botClient.SendTextMessageAsync(chatId, msg, replyMarkup: BuildKeyboard(), cancellationToken: ct);
                break;
        }
    }

    static ReplyKeyboardMarkup BuildCancelKeyboard() =>
        new(new[] { new[] { new KeyboardButton("CANCEL") } }) { ResizeKeyboard = true };

    static ReplyKeyboardMarkup BuildRemoveKeyboard()
    {
        var rows = Commands.Select(c => new[] { new KeyboardButton(c.Button) }).ToList();
        rows.Add(new[] { new KeyboardButton("CANCEL") });
        return new ReplyKeyboardMarkup(rows) { ResizeKeyboard = true };
    }
}