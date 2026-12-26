using System.Net.Sockets;
using AliasGame.Shared.Models;
using AliasGame.Shared.Protocol;

Console.WriteLine("=== Alias: Консольный TCP-клиент ===");

Console.Write("Введите никнейм: ");
string nickname = Console.ReadLine()?.Trim() ?? string.Empty;

Console.Write("Введите email: ");
string email = Console.ReadLine()?.Trim() ?? string.Empty;

if (string.IsNullOrWhiteSpace(nickname) || string.IsNullOrWhiteSpace(email))
{
    Console.WriteLine("Ошибка: никнейм и email не могут быть пустыми.");
    return;
}

const string host = "127.0.0.1";
const int port = 8888;

var tcpClient = new TcpClient();
try
{
    await tcpClient.ConnectAsync(host, port);
}
catch (Exception ex)
{
    Console.WriteLine($"Не удалось подключиться к серверу {host}:{port}. {ex.Message}");
    return;
}

var channel = new EncryptedChannel(tcpClient);

await channel.SendAsync(GameMessage.Create(MessageTypes.Join, new
{
    Nickname = nickname,
    Email = email
}));

Console.WriteLine("Подключение успешно. Ожидание других игроков (всего нужно 4)...");
Console.WriteLine("Команды: start | ready | task | task_ok | task_fail | kids | adults | yes | no | end | exit");
Console.WriteLine("----------------------------------------------------------------------");

_ = Task.Run(async () =>
{
    try
    {
        while (true)
        {
            GameMessage? msg = await channel.ReceiveAsync();
            if (msg is null)
            {
                Console.WriteLine("\n[СЕТЬ] Соединение с сервером закрыто.");
                break;
            }

            HandleServerMessage(msg);
        }
    }
    catch (Exception ex)
    {
        Console.WriteLine($"\n[СЕТЬ] Ошибка приёма: {ex.Message}");
    }
});

while (true)
{
    string? input = Console.ReadLine()?.Trim().ToLowerInvariant();
    if (string.IsNullOrEmpty(input)) continue;

    switch (input)
    {
        case "ready":
            await channel.SendAsync(GameMessage.Create(MessageTypes.TurnReady));
            break;
        case "start":
            await channel.SendAsync(GameMessage.Create(MessageTypes.StartGame));
            break;
        case "task":
            await channel.SendAsync(GameMessage.Create(MessageTypes.DrawTask));
            break;
        case "task_ok":
            await channel.SendAsync(GameMessage.Create(MessageTypes.CompleteTask, new { Success = true }));
            break;
        case "task_fail":
            await channel.SendAsync(GameMessage.Create(MessageTypes.CompleteTask, new { Success = false }));
            break;
        case "kids":
            await channel.SendAsync(GameMessage.Create(MessageTypes.DrawCard, new { DeckType = "Kids" }));
            break;
        case "adults":
            await channel.SendAsync(GameMessage.Create(MessageTypes.DrawCard, new { DeckType = "Adults" }));
            break;
        case "yes":
            await channel.SendAsync(GameMessage.Create(MessageTypes.WordResult, new { Success = true }));
            break;
        case "no":
            await channel.SendAsync(GameMessage.Create(MessageTypes.WordResult, new { Success = false }));
            break;
        case "end":
            await channel.SendAsync(GameMessage.Create(MessageTypes.EndGame));
            break;
        case "exit":
            channel.Dispose();
            return;
        default:
            Console.WriteLine("Неизвестная команда. Доступно: ready | task | task_ok | task_fail | kids | adults | yes | no | end | exit");
            break;
    }
}

static void HandleServerMessage(GameMessage msg)
{
    switch (msg.Type)
    {
        case MessageTypes.PlayerList:
            {
                var data = msg.GetData<PlayerListPayload>();
                if (data?.Players is null) break;
                Console.WriteLine($"\n[ИГРОКИ] Подключено: {data.Players.Count}/{data.MaxPlayers}");
                foreach (var p in data.Players)
                    Console.WriteLine($"  ID={p.Id} | {p.Nickname} ({p.Email}) — {p.Score} очк.");
                break;
            }
        case MessageTypes.TurnStart:
            {
                var data = msg.GetData<TurnStartPayload>();
                if (data is null) break;
                Console.WriteLine($"\n[ХОД] Объясняет: {data.Nickname} (ID={data.PlayerId}). Номер слова: {data.WordIndex}");
                break;
            }
        case MessageTypes.TimerTick:
            {
                var data = msg.GetData<TimerTickPayload>();
                if (data is not null)
                    Console.WriteLine($"[ТАЙМЕР] Осталось секунд: {data.SecondsLeft}");
                break;
            }
        case MessageTypes.TurnEnd:
            Console.WriteLine("\n[ХОД ЗАВЕРШЁН] Ход переходит следующему игроку.");
            break;
        case MessageTypes.TaskCard:
            {
                var data = msg.GetData<TaskCardPayload>();
                if (data is not null)
                    Console.WriteLine($"\n[ЗАДАНИЕ #{data.Id}] {data.Text}");
                break;
            }
        case MessageTypes.CardDrawn:
            {
                var data = msg.GetData<CardDrawnPayload>();
                if (data is null) break;
                Console.WriteLine($"\n[КАРТОЧКА #{data.CardId} | {data.DeckType} | +{data.Points} балл(ов)]");
                Console.WriteLine($"Слова: {string.Join(", ", data.Words)}");
                Console.WriteLine($"Объясняемое слово №{data.WordIndex}: {data.Words[data.WordIndex - 1]}");
                break;
            }
        case MessageTypes.ActionResult:
            {
                var data = msg.GetData<ActionResultPayload>();
                if (data is not null)
                    Console.WriteLine($"[СООБЩЕНИЕ] {data.Message}");
                break;
            }
        case MessageTypes.GameOver:
            {
                var data = msg.GetData<GameOverPayload>();
                if (data is null) break;
                Console.WriteLine("\n================ ИГРА ЗАВЕРШЕНА ================");
                if (data.IsTie)
                {
                    Console.WriteLine($"НИЧЬЯ! Победители: {string.Join(", ", data.Winners.Select(w => $"{w.Nickname} ({w.Email})"))} — {data.MaxScore} очк.");
                }
                else
                {
                    var w = data.Winners.First();
                    Console.WriteLine($"Победитель: {w.Nickname} ({w.Email}) — {data.MaxScore} очк.");
                }
                foreach (var p in data.Players.OrderByDescending(x => x.Score))
                    Console.WriteLine($"  {p.Nickname} ({p.Email}): {p.Score} очк.");
                Console.WriteLine("================================================");
                break;
            }
        case MessageTypes.TaskResultRequired:
            {
                var data = msg.GetData<TaskResultRequiredPayload>();
                if (data is not null)
                {
                    Console.WriteLine($"\n[ТАЙМЕР ИСТЁК] Задание: {data.TaskText}");
                    Console.WriteLine("Введите task_ok или task_fail для оценки задания.");
                }
                break;
            }
        case MessageTypes.Error:
            {
                var data = msg.GetData<ErrorPayload>();
                if (data is not null)
                    Console.WriteLine($"[ОШИБКА] {data.Message}");
                break;
            }
    }
}

public class PlayerListPayload
{
    public List<PlayerInfo> Players { get; set; } = new();
    public int MaxPlayers { get; set; }
}

public class TurnStartPayload
{
    public int PlayerId { get; set; }
    public string Nickname { get; set; } = string.Empty;
    public int WordIndex { get; set; }
}

public class TimerTickPayload
{
    public int SecondsLeft { get; set; }
}

public class TaskCardPayload
{
    public int Id { get; set; }
    public string Text { get; set; } = string.Empty;
    public int PlayerId { get; set; }
}

public class CardDrawnPayload
{
    public int CardId { get; set; }
    public string DeckType { get; set; } = string.Empty;
    public string[] Words { get; set; } = Array.Empty<string>();
    public int WordIndex { get; set; }
    public int Points { get; set; }
    public int PlayerId { get; set; }
}

public class ActionResultPayload
{
    public string Message { get; set; } = string.Empty;
}

public class TaskResultRequiredPayload
{
    public int PlayerId { get; set; }
    public string TaskText { get; set; } = string.Empty;
}

public class GameOverPayload
{
    public List<PlayerInfo> Winners { get; set; } = new();
    public bool IsTie { get; set; }
    public int MaxScore { get; set; }
    public List<PlayerInfo> Players { get; set; } = new();
}

public class ErrorPayload
{
    public string Message { get; set; } = string.Empty;
}