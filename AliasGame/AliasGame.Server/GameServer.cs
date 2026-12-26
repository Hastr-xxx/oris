using System.Net;
using System.Net.Sockets;
using AliasGame.Shared.Models;
using AliasGame.Shared.Protocol;
using AliasGame.Shared.Services;

namespace AliasGame.Server;

public class GameServer
{
    private const int Port = 8888;
    private const int MinPlayers = 2;
    private const int MaxPlayers = 4;
    private const int TurnDurationSeconds = 60;

    private readonly TcpListener _listener = new(IPAddress.Any, Port);
    private readonly CardDeckService _deckService;
    private readonly object _stateLock = new();

    private readonly List<ClientConnection> _clients = new();
    private int _nextPlayerId = 1;

    private bool _gameStarted;
    private bool _gameOver;
    private int _currentTurnIndex;
    private int _currentWordIndex = 1;

    private WordCard? _currentWordCard;
    private string _currentDeckType = string.Empty;
    private int _currentCardPoints;
    private TaskCard? _currentTaskCard;
    private bool _taskDrawnThisTurn;

    private CancellationTokenSource? _timerCts;

    public GameServer(CardDeckService deckService)
    {
        _deckService = deckService;
    }

    public async Task StartAsync()
    {
        _listener.Start();
        Console.WriteLine($"[СЕРВЕР] Запущен на порту {Port}. Ожидание игроков ({MinPlayers}-{MaxPlayers})...");

        while (true)
        {
            TcpClient tcpClient = await _listener.AcceptTcpClientAsync();
            _ = Task.Run(() => HandleClientAsync(tcpClient));
        }
    }

    private async Task HandleClientAsync(TcpClient tcpClient)
    {
        var channel = new EncryptedChannel(tcpClient);
        ClientConnection? client = null;

        try
        {
            GameMessage? firstMsg = await channel.ReceiveAsync();
            if (firstMsg is null || firstMsg.Type != MessageTypes.Join)
            {
                await channel.SendAsync(GameMessage.Create(MessageTypes.Error,
                    new { Message = "Первое сообщение должно быть Join." }));
                channel.Dispose();
                return;
            }

            var joinData = firstMsg.GetData<JoinRequest>();
            if (joinData is null || string.IsNullOrWhiteSpace(joinData.Nickname) || string.IsNullOrWhiteSpace(joinData.Email))
            {
                await channel.SendAsync(GameMessage.Create(MessageTypes.Error,
                    new { Message = "Укажите никнейм и почту." }));
                channel.Dispose();
                return;
            }

            string trimmedNick = joinData.Nickname.Trim();
            string trimmedEmail = joinData.Email.Trim();
            string? rejectReason = null;

            lock (_stateLock)
            {
                if (_clients.Any(c => string.Equals(c.Nickname, trimmedNick, StringComparison.OrdinalIgnoreCase)))
                {
                    rejectReason = $"Никнейм «{trimmedNick}» уже занят. Выберите другой.";
                }
                else if (_clients.Count >= MaxPlayers)
                {
                    rejectReason = $"Сервер заполнен (максимум {MaxPlayers} игрока).";
                }
                else
                {
                    client = new ClientConnection(_nextPlayerId++, channel)
                    {
                        Nickname = trimmedNick,
                        Email = trimmedEmail
                    };
                    _clients.Add(client);
                }
            }

            if (client is null)
            {
                await channel.SendAsync(GameMessage.Create(MessageTypes.Error,
                    new { Message = rejectReason ?? "Не удалось подключиться." }));
                channel.Dispose();
                return;
            }

            Console.WriteLine($"[+] Игрок подключился: {client.Nickname} ({client.Email}) [ID={client.Id}]");
            await BroadcastPlayerListAsync();

            bool inProgress;
            lock (_stateLock) inProgress = _gameStarted && !_gameOver;
            if (inProgress)
            {
                await BroadcastAsync(GameMessage.Create(MessageTypes.ActionResult,
                    new { Message = $"{client.Nickname} присоединился к игре!" }));
            }

            while (true)
            {
                GameMessage? message = await channel.ReceiveAsync();
                if (message is null) break;

                await ProcessMessageAsync(client, message);
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[ОШИБКА КЛИЕНТА] {ex.Message}");
        }
        finally
        {
            if (client is not null)
            {
                await HandleClientDisconnectAsync(client, channel);
            }
        }
    }

    private async Task HandleClientDisconnectAsync(ClientConnection client, EncryptedChannel channel)
    {
        bool needStartNextTurn = false;
        bool shouldBroadcastGameOver = false;
        bool wasInGame = false;
        List<PlayerInfo>? finalPlayers = null;
        List<PlayerInfo>? winners = null;
        int maxScore = 0;
        CancellationTokenSource? ctsToCancel = null;

        lock (_stateLock)
        {
            int removedIndex = _clients.IndexOf(client);
            if (removedIndex >= 0)
                _clients.RemoveAt(removedIndex);

            if (_gameStarted && !_gameOver && removedIndex >= 0)
            {
                wasInGame = true;
                bool currentLeft = removedIndex == _currentTurnIndex;

                if (currentLeft)
                {
                    ctsToCancel = _timerCts;
                    _timerCts = null;
                    DiscardActiveCardsLocked();

                    if (_clients.Count < MinPlayers)
                    {
                        _gameStarted = false;
                        _gameOver = true;
                        finalPlayers = _clients.Select(c => c.ToPlayerInfo()).ToList();
                        if (finalPlayers.Count > 0)
                        {
                            maxScore = finalPlayers.Max(p => p.Score);
                            winners = finalPlayers.Where(p => p.Score == maxScore).ToList();
                            shouldBroadcastGameOver = true;
                        }
                    }
                    else
                    {
                        _currentTurnIndex = removedIndex % _clients.Count;
                        needStartNextTurn = true;
                    }
                }
                else
                {
                    if (removedIndex < _currentTurnIndex)
                        _currentTurnIndex--;

                    if (_clients.Count < MinPlayers)
                    {
                        ctsToCancel = _timerCts;
                        _timerCts = null;
                        DiscardActiveCardsLocked();
                        _gameStarted = false;
                        _gameOver = true;
                        finalPlayers = _clients.Select(c => c.ToPlayerInfo()).ToList();
                        if (finalPlayers.Count > 0)
                        {
                            maxScore = finalPlayers.Max(p => p.Score);
                            winners = finalPlayers.Where(p => p.Score == maxScore).ToList();
                            shouldBroadcastGameOver = true;
                        }
                    }
                }
            }
            else if (_clients.Count == 0)
            {
                _gameStarted = false;
                _gameOver = false;
                ctsToCancel = _timerCts;
                _timerCts = null;
            }
        }

        ctsToCancel?.Cancel();
        Console.WriteLine($"[-] Игрок отключился: {client.Nickname}");
        channel.Dispose();

        await BroadcastPlayerListAsync();

        if (shouldBroadcastGameOver && winners is not null && finalPlayers is not null)
        {
            bool isTie = winners.Count > 1;
            await BroadcastAsync(GameMessage.Create(MessageTypes.GameOver, new
            {
                Winners = winners,
                IsTie = isTie,
                MaxScore = maxScore,
                Players = finalPlayers
            }));
        }
        else if (needStartNextTurn)
        {
            await BroadcastAsync(GameMessage.Create(MessageTypes.ActionResult,
                new { Message = $"Игрок {client.Nickname} покинул игру. Ход переходит следующему." }));
            await StartTurnAsync();
        }
        else if (wasInGame)
        {
            await BroadcastAsync(GameMessage.Create(MessageTypes.ActionResult,
                new { Message = $"Игрок {client.Nickname} покинул игру. Игра продолжается." }));
        }
    }

    private void DiscardActiveCardsLocked()
    {
        if (_currentWordCard is not null)
        {
            if (_currentDeckType == "Kids")
                _deckService.DiscardKidsCard(_currentWordCard);
            else if (_currentDeckType == "Adults")
                _deckService.DiscardAdultsCard(_currentWordCard);

            _currentWordCard = null;
            _currentDeckType = string.Empty;
            _currentCardPoints = 0;
        }

        if (_currentTaskCard is not null)
        {
            _deckService.DiscardTaskCard(_currentTaskCard);
            _currentTaskCard = null;
        }
    }

    private async Task ProcessMessageAsync(ClientConnection sender, GameMessage message)
    {
        switch (message.Type)
        {
            case MessageTypes.StartGame:
                await HandleStartGameAsync(sender);
                break;
            case MessageTypes.DrawTask:
                await HandleDrawTaskAsync(sender);
                break;
            case MessageTypes.CompleteTask:
                await HandleCompleteTaskAsync(sender, message);
                break;
            case MessageTypes.TurnReady:
                await HandleTurnReadyAsync(sender);
                break;
            case MessageTypes.DrawCard:
                await HandleDrawCardAsync(sender, message);
                break;
            case MessageTypes.WordResult:
                await HandleWordResultAsync(sender, message);
                break;
            case MessageTypes.EndGame:
                await HandleEndGameAsync(sender);
                break;
        }
    }

    private async Task HandleStartGameAsync(ClientConnection sender)
    {
        bool started = false;
        int count = 0;

        lock (_stateLock)
        {
            if (!_gameStarted && _clients.Count >= MinPlayers && _clients.Count <= MaxPlayers)
            {
                _deckService.ResetDecks();
                foreach (var c in _clients)
                    c.Score = 0;

                _gameStarted = true;
                _gameOver = false;
                _currentTurnIndex = 0;
                _currentWordCard = null;
                _currentTaskCard = null;
                _currentDeckType = string.Empty;
                _currentCardPoints = 0;
                _taskDrawnThisTurn = false;
                _timerCts = null;
                count = _clients.Count;
                started = true;
            }
        }

        if (!started)
        {
            await sender.Channel.SendAsync(GameMessage.Create(MessageTypes.Error,
                new { Message = $"Для старта нужно от {MinPlayers} до {MaxPlayers} игроков, либо игра уже идёт." }));
            return;
        }

        Console.WriteLine($"[ИГРА] Старт игры по команде {sender.Nickname}. Игроков: {count}");
        await BroadcastPlayerListAsync();
        await BroadcastAsync(GameMessage.Create(MessageTypes.ActionResult,
            new { Message = $"Игра началась! Участников: {count}." }));
        await StartTurnAsync();
    }

    private async Task StartTurnAsync()
    {
        ClientConnection? current;
        int wordIndex;

        lock (_stateLock)
        {
            if (_clients.Count < MinPlayers || _gameOver || !_gameStarted) return;

            _currentTurnIndex %= _clients.Count;
            current = _clients[_currentTurnIndex];
            _currentWordIndex = Random.Shared.Next(1, 9);
            _currentWordCard = null;
            _currentDeckType = string.Empty;
            _currentCardPoints = 0;
            _currentTaskCard = null;
            _taskDrawnThisTurn = false;
            _timerCts = null;
            wordIndex = _currentWordIndex;
        }

        Console.WriteLine($"[ХОД] Объясняет {current.Nickname}. Номер слова: {wordIndex}");

        await BroadcastAsync(GameMessage.Create(MessageTypes.TurnStart, new
        {
            PlayerId = current.Id,
            current.Nickname,
            WordIndex = wordIndex
        }));
    }

    private async Task HandleDrawTaskAsync(ClientConnection sender)
    {
        bool allowed;
        lock (_stateLock)
        {
            allowed = _gameStarted && !_gameOver
                      && _clients[_currentTurnIndex].Id == sender.Id
                      && !_taskDrawnThisTurn;
            if (allowed) _taskDrawnThisTurn = true;
        }

        if (!allowed)
        {
            await sender.Channel.SendAsync(GameMessage.Create(MessageTypes.Error,
                new { Message = "Карточку задания сейчас взять нельзя." }));
            return;
        }

        TaskCard task = _deckService.DrawTaskCard();
        lock (_stateLock)
        {
            _currentTaskCard = task;
        }

        Console.WriteLine($"[ЗАДАНИЕ] Игроку {sender.Nickname}: {task.Text}");

        await BroadcastAsync(GameMessage.Create(MessageTypes.TaskCard, new
        {
            task.Id,
            task.Text,
            PlayerId = sender.Id
        }));
    }

    private async Task HandleTurnReadyAsync(ClientConnection sender)
    {
        bool allowed;
        int wordIndex;

        lock (_stateLock)
        {
            allowed = _gameStarted && !_gameOver
                      && _clients[_currentTurnIndex].Id == sender.Id
                      && _timerCts is null;
            wordIndex = _currentWordIndex;
        }

        if (!allowed)
        {
            await sender.Channel.SendAsync(GameMessage.Create(MessageTypes.Error,
                new { Message = "Таймер уже запущен или сейчас не ваш ход." }));
            return;
        }

        var cts = new CancellationTokenSource();
        lock (_stateLock) _timerCts = cts;

        Console.WriteLine($"[ТАЙМЕР] {sender.Nickname} начал объяснение (60 сек), слово #{wordIndex}.");

        await BroadcastAsync(GameMessage.Create(MessageTypes.ActionResult, new
        {
            Message = $"{sender.Nickname} готов объяснять! Таймер пошёл (60 сек)."
        }));

        _ = RunTimerAsync(cts);
        await Task.CompletedTask;
    }

    private async Task RunTimerAsync(CancellationTokenSource cts)
    {
        try
        {
            for (int sec = TurnDurationSeconds; sec >= 0; sec--)
            {
                if (cts.Token.IsCancellationRequested) return;

                await BroadcastAsync(GameMessage.Create(MessageTypes.TimerTick, new
                {
                    SecondsLeft = sec
                }));

                if (sec == 0) break;
                await Task.Delay(1000, cts.Token);
            }

            await OnTimerExpiredAsync();
        }
        catch (TaskCanceledException)
        {
        }
    }

    private async Task OnTimerExpiredAsync()
    {
        TaskCard? pendingTask = null;
        ClientConnection? currentPlayer;

        lock (_stateLock)
        {
            if (_gameOver || !_gameStarted || _clients.Count < MinPlayers) return;
            _timerCts = null;

            if (_currentWordCard is not null)
            {
                if (_currentDeckType == "Kids")
                    _deckService.DiscardKidsCard(_currentWordCard);
                else if (_currentDeckType == "Adults")
                    _deckService.DiscardAdultsCard(_currentWordCard);

                _currentWordCard = null;
                _currentDeckType = string.Empty;
                _currentCardPoints = 0;
            }

            _currentTurnIndex %= _clients.Count;
            currentPlayer = _clients[_currentTurnIndex];
            pendingTask = _currentTaskCard;
        }

        if (pendingTask is not null)
        {
            Console.WriteLine($"[ТАЙМЕР] Время вышло. Ожидание оценки задания от {currentPlayer.Nickname}...");

            await BroadcastAsync(GameMessage.Create(MessageTypes.TaskResultRequired, new
            {
                PlayerId = currentPlayer.Id,
                TaskText = pendingTask.Text
            }));
            return;
        }

        await EndTurnAsync();
    }

    private async Task HandleCompleteTaskAsync(ClientConnection sender, GameMessage message)
    {
        var data = message.GetData<CompleteTaskRequest>();
        bool allowed;
        TaskCard? taskToDiscard = null;
        int newScore = 0;

        lock (_stateLock)
        {
            allowed = _gameStarted && !_gameOver
                      && _timerCts is null
                      && _currentTaskCard is not null
                      && _clients[_currentTurnIndex].Id == sender.Id;

            if (allowed)
            {
                taskToDiscard = _currentTaskCard;
                _currentTaskCard = null;

                if (data is { Success: true })
                {
                    sender.Score += 3;
                    newScore = sender.Score;
                }
            }
        }

        if (!allowed) return;

        if (taskToDiscard is not null)
            _deckService.DiscardTaskCard(taskToDiscard);

        if (data is { Success: true })
        {
            Console.WriteLine($"[+3 БАЛЛА] {sender.Nickname} выполнил задание! Очки: {newScore}");
            await BroadcastAsync(GameMessage.Create(MessageTypes.ActionResult,
                new { Message = $"{sender.Nickname} выполнил задание! +3 балла." }));
            await BroadcastPlayerListAsync();
        }
        else
        {
            await BroadcastAsync(GameMessage.Create(MessageTypes.ActionResult,
                new { Message = $"{sender.Nickname} не выполнил задание." }));
        }

        await EndTurnAsync();
    }

    private async Task EndTurnAsync()
    {
        int endedPlayerId;
        string endedName;
        bool needFinish = false;

        lock (_stateLock)
        {
            if (_gameOver || !_gameStarted) return;

            if (_clients.Count < MinPlayers)
            {
                needFinish = true;
                endedPlayerId = -1;
                endedName = string.Empty;
            }
            else
            {
                _currentTurnIndex %= _clients.Count;
                var ended = _clients[_currentTurnIndex];
                endedPlayerId = ended.Id;
                endedName = ended.Nickname;

                _currentTurnIndex = (_currentTurnIndex + 1) % _clients.Count;
            }
        }

        if (needFinish)
        {
            await FinishGameBecauseOfDisconnectAsync();
            return;
        }

        Console.WriteLine($"[ХОД] Время вышло у {endedName}. Передача хода.");

        await BroadcastAsync(GameMessage.Create(MessageTypes.TurnEnd, new
        {
            EndedPlayerId = endedPlayerId
        }));

        await StartTurnAsync();
    }

    private async Task FinishGameBecauseOfDisconnectAsync()
    {
        List<PlayerInfo> finalPlayers;
        List<PlayerInfo> winners;
        int maxScore;

        lock (_stateLock)
        {
            if (_gameOver) return;
            _gameStarted = false;
            _gameOver = true;
            DiscardActiveCardsLocked();

            finalPlayers = _clients.Select(c => c.ToPlayerInfo()).ToList();
            if (finalPlayers.Count == 0) return;

            maxScore = finalPlayers.Max(p => p.Score);
            winners = finalPlayers.Where(p => p.Score == maxScore).ToList();
        }

        bool isTie = winners.Count > 1;
        await BroadcastAsync(GameMessage.Create(MessageTypes.GameOver, new
        {
            Winners = winners,
            IsTie = isTie,
            MaxScore = maxScore,
            Players = finalPlayers
        }));
    }

    private async Task HandleDrawCardAsync(ClientConnection sender, GameMessage message)
    {
        var req = message.GetData<DrawCardRequest>();
        bool allowed;

        lock (_stateLock)
        {
            allowed = _gameStarted && !_gameOver
                      && _clients[_currentTurnIndex].Id == sender.Id
                      && _timerCts is not null
                      && _currentWordCard is null;
        }

        if (!allowed || req is null)
        {
            await sender.Channel.SendAsync(GameMessage.Create(MessageTypes.Error,
                new { Message = "Взять карточку можно только во время своего хода после старта таймера (и когда предыдущая закрыта)." }));
            return;
        }

        bool isKids = string.Equals(req.DeckType, "Kids", StringComparison.OrdinalIgnoreCase);
        WordCard card = isKids ? _deckService.DrawKidsCard() : _deckService.DrawAdultsCard();
        int points = isKids ? 1 : 2;

        lock (_stateLock)
        {
            _currentWordCard = card;
            _currentDeckType = isKids ? "Kids" : "Adults";
            _currentCardPoints = points;
        }

        await BroadcastAsync(GameMessage.Create(MessageTypes.CardDrawn, new
        {
            CardId = card.Id,
            DeckType = _currentDeckType,
            Words = card.Words,
            WordIndex = _currentWordIndex,
            Points = points,
            PlayerId = sender.Id
        }));
    }

    private async Task HandleWordResultAsync(ClientConnection sender, GameMessage message)
    {
        var req = message.GetData<WordResultRequest>();
        if (req is null) return;

        bool allowed;
        int points = 0;
        int newScore = 0;
        WordCard? cardToDiscard = null;
        string deckType = string.Empty;

        lock (_stateLock)
        {
            allowed = _gameStarted && !_gameOver
                      && _clients[_currentTurnIndex].Id == sender.Id
                      && _currentWordCard is not null;

            if (allowed)
            {
                points = _currentCardPoints;
                cardToDiscard = _currentWordCard;
                deckType = _currentDeckType;

                _currentWordCard = null;
                _currentDeckType = string.Empty;
                _currentCardPoints = 0;

                if (req.Success)
                {
                    sender.Score += points;
                    newScore = sender.Score;
                }
            }
        }

        if (!allowed) return;

        if (cardToDiscard is not null)
        {
            if (deckType == "Kids")
                _deckService.DiscardKidsCard(cardToDiscard);
            else
                _deckService.DiscardAdultsCard(cardToDiscard);
        }

        string text = req.Success
            ? $"{sender.Nickname} угадал слово! +{points} балл(ов)."
            : $"{sender.Nickname} пропустил слово.";

        await BroadcastAsync(GameMessage.Create(MessageTypes.ActionResult,
            new { Message = text }));
        await BroadcastPlayerListAsync();
    }

    private async Task HandleEndGameAsync(ClientConnection sender)
    {
        CancellationTokenSource? cts = null;
        List<PlayerInfo> finalPlayers;
        List<PlayerInfo> winners;
        int maxScore;

        lock (_stateLock)
        {
            if (_gameOver || !_gameStarted) return;
            _gameOver = true;
            _gameStarted = false;
            cts = _timerCts;
            _timerCts = null;
            DiscardActiveCardsLocked();

            finalPlayers = _clients.Select(c => c.ToPlayerInfo()).ToList();
            maxScore = finalPlayers.Max(p => p.Score);
            winners = finalPlayers.Where(p => p.Score == maxScore).ToList();
        }

        cts?.Cancel();

        bool isTie = winners.Count > 1;
        string winnersText = string.Join(", ", winners.Select(w => $"{w.Nickname} ({w.Email})"));
        Console.WriteLine($"[ИГРА ОКОНЧЕНА] Инициатор: {sender.Nickname}. Победитель(и): {winnersText} — {maxScore} очк.");

        await BroadcastAsync(GameMessage.Create(MessageTypes.GameOver, new
        {
            Winners = winners,
            IsTie = isTie,
            MaxScore = maxScore,
            Players = finalPlayers
        }));
    }

    private async Task BroadcastPlayerListAsync()
    {
        List<PlayerInfo> list;
        lock (_stateLock)
        {
            list = _clients.Select(c => c.ToPlayerInfo()).ToList();
        }

        await BroadcastAsync(GameMessage.Create(MessageTypes.PlayerList, new
        {
            Players = list,
            MaxPlayers = MaxPlayers
        }));
    }

    private async Task BroadcastAsync(GameMessage message)
    {
        List<ClientConnection> snapshot;
        lock (_stateLock)
        {
            snapshot = _clients.ToList();
        }

        foreach (var c in snapshot)
        {
            try
            {
                await c.Channel.SendAsync(message);
            }
            catch
            {
            }
        }
    }
}

public class JoinRequest
{
    public string Nickname { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
}

public class DrawCardRequest
{
    public string DeckType { get; set; } = "Kids";
}

public class WordResultRequest
{
    public bool Success { get; set; }
}

public class CompleteTaskRequest
{
    public bool Success { get; set; }
}