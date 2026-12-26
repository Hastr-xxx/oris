using System.Text.Json;

namespace AliasGame.Shared.Protocol;

public static class MessageTypes
{
    // Клиент -> Сервер
    public const string Join = "Join";               // Вход игрока (Nickname, Email)
    public const string TurnReady = "TurnReady";     // Игрок готов, запуск таймера
    public const string DrawTask = "DrawTask";       // Взять карточку задания
    public const string CompleteTask = "CompleteTask"; // Отчитаться о задании (Success)
    public const string DrawCard = "DrawCard";       // Взять карточку слов (DeckType: Kids/Adults)
    public const string WordResult = "WordResult";   // Результат слова (Success: true/false)
    public const string EndGame = "EndGame";         // Досрочно завершить игру
    public const string TaskResultRequired = "TaskResultRequired"; // Таймер истёк, нужно оценить задание
    public const string StartGame = "StartGame"; // Запрос на старт игры (от 2 до 4 игроков)

    // Сервер -> Клиент
    public const string PlayerList = "PlayerList";   // Список игроков и очков
    public const string TurnStart = "TurnStart";     // Начало хода (кто объясняет, WordIndex 1..8)
    public const string TimerTick = "TimerTick";     // Тик таймера (SecondsLeft)
    public const string TurnEnd = "TurnEnd";         // Конец хода
    public const string TaskCard = "TaskCard";       // Выданная карточка задания
    public const string CardDrawn = "CardDrawn";     // Выданная карточка слов (8 слов)
    public const string ActionResult = "ActionResult"; // Уведомление о результате действия
    public const string GameOver = "GameOver";       // Итоги игры и победитель
    public const string Error = "Error";             // Ошибка
}


public class GameMessage
{
    public string Type { get; set; } = string.Empty;
    public string DataJson { get; set; } = string.Empty;

    public static GameMessage Create(string type, object? data = null)
    {
        return new GameMessage
        {
            Type = type,
            DataJson = data is null ? string.Empty : JsonSerializer.Serialize(data)
        };
    }

    public T? GetData<T>()
    {
        if (string.IsNullOrWhiteSpace(DataJson))
            return default;

        return JsonSerializer.Deserialize<T>(DataJson);
    }

    public string Serialize() => JsonSerializer.Serialize(this);

    public static GameMessage? Deserialize(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<GameMessage>(json);
        }
        catch
        {
            return null;
        }
    }
}