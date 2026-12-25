using System.Diagnostics;
using Telegram.Bot;
using Telegram.Bot.Polling;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;
using Telegram.Bot.Types.ReplyMarkups;

// Requirements and setup on the destination PC:
// 1- Clone the Git repository
// 2- Download the .NET 8 Runtime for console apps --> https://builds.dotnet.microsoft.com/dotnet/Runtime/8.0.19/dotnet-runtime-8.0.19-win-x64.exe
// 3- Compile the solution after each pull (on the destination PC)

// To close WatchdogBot, you can use the Task Manager -->
// Press ‘Ctrl + Shift + Esc’ to open the Task Manager, click on ‘Details’, search for ‘WatchdogBot.exe’ and end the process


internal class Program
{
    static string green = "✅";
    static string red = "❌";

    static string BotToken = "insert_here_your_bot_token"; // Bot's token
    static long UserId = 123456789;  // Insert your Telegram's User ID

    static ITelegramBotClient botClient = new TelegramBotClient(BotToken);

    static async Task Main()
    {
        Console.WriteLine("Bot avviato. Attendere...");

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
        Console.WriteLine($"Bot connesso come {me.Username}");

        await Task.Delay(-1);
    }

    static async Task HandleUpdateAsync(ITelegramBotClient bot, Update update, CancellationToken cancellationToken)
    {
        if (update.Message is not { Type: MessageType.Text } message)
            return;

        var text = message.Text!.ToUpperInvariant().Trim();
        var chatId = message.Chat.Id;
        Console.WriteLine($"Testo ricevuto: '{text}'");
        await bot.SendTextMessageAsync(chatId, $"Testo ricevuto: '{text}'");

        if (chatId != UserId)
        {
            await bot.SendTextMessageAsync(chatId, "WHO ARE YOU?! I WILL TELL MY MASTER");
            await bot.SendTextMessageAsync(UserId, $"Someone contacted me! Text: {message.Text}");
            return;
        }

        switch (text)
        {
            case "/START":
                var keyboard = new ReplyKeyboardMarkup(new[]
{
    new KeyboardButton[] { new KeyboardButton("KILL ALL") },
    new KeyboardButton[] { new KeyboardButton("UPDATE") },
    new KeyboardButton[] { new KeyboardButton("KILL FALLGUYS") },
    new KeyboardButton[] { new KeyboardButton("KILL RAINBOW6") },
    new KeyboardButton[] { new KeyboardButton("KILL TELEGRAM") },
    new KeyboardButton[] { new KeyboardButton("KILL DISCORD") },
    new KeyboardButton[] { new KeyboardButton("KILL CHROME") },
    new KeyboardButton[] { new KeyboardButton("SHUT DOWN") },
})
                {
                    ResizeKeyboard = true
                };

                await bot.SendTextMessageAsync(chatId, "Welcome back Master", replyMarkup: keyboard);
                break;

            case "KILL ALL":
                KillAll();
                await bot.SendTextMessageAsync(chatId, "Killing All");
                break;

            case "UPDATE":
                await UpdateUser();
                break;

            case "KILL FALLGUYS":
                KillFallGuys();
                KillEpicGames();
                await bot.SendTextMessageAsync(chatId, "Killing Fall Guys");
                break;

            case "K R6S":
                KillRainbow();
                KillUbisoft();
                KillEpicGames();
                await bot.SendTextMessageAsync(chatId, "Killing Rainbow 6 Siege");
                break;

            case "KILL TELEGRAM":
                KillTelegram();
                await bot.SendTextMessageAsync(chatId, "Killing Telegram");
                break;

            case "KILL DISCORD":
                KIllDiscord();
                await bot.SendTextMessageAsync(chatId, "Killing Discord");
                break;

            case "KILL CHROME":
                KIllChrome();
                await bot.SendTextMessageAsync(chatId, "Killing Chrome");
                break;

            case "SHUT DOWN":
                await bot.SendTextMessageAsync(chatId, "Shutting down. Bye Bye");
                ShutdownPc();
                break;

            default:
                await bot.SendTextMessageAsync(chatId, "I don't understand...");
                break;
        }
    }

    static Task HandleErrorAsync(ITelegramBotClient bot, Exception exception, CancellationToken cancellationToken)
    {
        Console.WriteLine($"Errore: {exception.Message}");
        return Task.CompletedTask;
    }

    static async Task UpdateUser()
    {
        KillTelegram();
        await SendStatus("EG", "EpicGamesLauncher");
        await SendStatus("F", "FallGuys_client_game");
        await SendStatus("R6S", "RainbowSix");
        await SendStatus("T", "Telegram");
        await SendStatus("D", "Discord");
        await SendStatus("C", "Chrome");
        await SendStatus("UC", "upc");
        await botClient.SendTextMessageAsync(UserId, "Update completed");
    }

    static async Task SendStatus(string prefix, string processName)
    {
        bool running = IsProcessRunning(processName);
        string status = running ? green : red;
        await botClient.SendTextMessageAsync(UserId, prefix + status);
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

    static void KillFallGuys() => KillProcess("FallGuys_client_game");
    static void KillEpicGames() => KillProcess("EpicGamesLauncher");
    static void KillTelegram() => KillProcess("Telegram");
    static void KillRainbow() => KillProcess("RainbowSix");
    static void KillUbisoft() => KillProcess("upc");
    static void KIllDiscord() => KillProcess("Discord");
    static void KIllChrome() => KillProcess("Chrome");

    static void KillAll()
    {
        KillFallGuys();
        KillEpicGames();
        KillTelegram();
        KillRainbow();
        KillUbisoft();
        KIllDiscord();
        KIllChrome();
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