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
// Press ‘Ctrl + Shift + Esc’ to open the Task Manager, click on ‘Details’, search for ‘WatchdogBot.exe’ and end the process

internal class CommandConfig
{
    public string Button { get; set; } = "";
    public string StatusPrefix { get; set; } = "";
    public List<string> Processes { get; set; } = new();
}

internal class Program
{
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

        // Comandi di gestione dinamica (/add, /remove, /list)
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
            await botClient.SendTextMessageAsync(chatId, $"NO buttons founded as '{button}'.", cancellationToken: ct);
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
            new[] { new KeyboardButton("UPDATE") }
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
}