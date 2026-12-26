using System.Net.Sockets;
using AliasGame.Shared.Models;
using AliasGame.Shared.Protocol;

namespace AliasGame.Services;


public sealed class TcpGameClient : IDisposable
{
    private TcpClient? _tcpClient;
    private EncryptedChannel? _channel;
    private CancellationTokenSource? _receiveCts;

    private TaskCompletionSource<string?>? _joinTcs;
    private bool _isJoined;

    public string MyNickname { get; private set; } = string.Empty;
    public string MyEmail { get; private set; } = string.Empty;
    public int MyPlayerId { get; private set; } = -1;

    public event Action<List<PlayerInfo>, int>? PlayerListReceived;
    public event Action<int, string, int>? TurnStarted;
    public event Action<int>? TimerTicked;
    public event Action<int, int>? TurnEnded;
    public event Action<int, string, int>? TaskCardReceived;
    public event Action<int, string, string[], int, int, int>? WordCardDrawn;
    public event Action<string>? ActionResultReceived;
    public event Action<string>? ErrorReceived;
    public event Action? Disconnected;
    public event Action<int, string>? TaskResultRequiredReceived;
    public event Action<List<PlayerInfo>, bool, int>? GameOverReceived;

    public Task SendStartGameAsync() => SendAsync(MessageTypes.StartGame);

    public async Task<string?> ConnectAsync(string host, int port, string nickname, string email)
    {
        MyNickname = nickname;
        MyEmail = email;
        MyPlayerId = -1;
        _isJoined = false;
        _joinTcs = new TaskCompletionSource<string?>();

        _tcpClient = new TcpClient();
        await _tcpClient.ConnectAsync(host, port);

        _channel = new EncryptedChannel(_tcpClient);
        _receiveCts = new CancellationTokenSource();

        await _channel.SendAsync(GameMessage.Create(MessageTypes.Join, new
        {
            Nickname = nickname,
            Email = email
        }));

        _ = Task.Run(() => ReceiveLoopAsync(_receiveCts.Token));

        try
        {
            string? error = await _joinTcs.Task.WaitAsync(TimeSpan.FromSeconds(5));
            if (error is not null)
            {
                Dispose();
                return error;
            }
            return null;
        }
        catch (TimeoutException)
        {
            Dispose();
            return "Сервер не ответил на подключение.";
        }
    }

    private async Task ReceiveLoopAsync(CancellationToken token)
    {
        try
        {
            while (!token.IsCancellationRequested && _channel is not null)
            {
                GameMessage? msg = await _channel.ReceiveAsync();
                if (msg is null)
                {
                    _joinTcs?.TrySetResult("Соединение закрыто сервером при входе.");
                    Disconnected?.Invoke();
                    break;
                }

                ProcessMessage(msg);
            }
        }
        catch
        {
            if (!token.IsCancellationRequested)
            {
                _joinTcs?.TrySetResult("Ошибка сети при подключении.");
                Disconnected?.Invoke();
            }
        }
    }

    private void ProcessMessage(GameMessage msg)
    {
        switch (msg.Type)
        {
            case MessageTypes.PlayerList:
                {
                    var data = msg.GetData<PlayerListPayload>();
                    if (data?.Players is not null)
                    {
                        var me = data.Players.FirstOrDefault(p =>
                            p.Nickname == MyNickname && p.Email == MyEmail);
                        if (me is not null)
                            MyPlayerId = me.Id;

                        if (!_isJoined)
                        {
                            _isJoined = true;
                            _joinTcs?.TrySetResult(null);
                        }

                        PlayerListReceived?.Invoke(data.Players, data.MaxPlayers);
                    }
                    break;
                }
            case MessageTypes.TurnStart:
                {
                    var d = msg.GetData<TurnStartPayload>();
                    if (d is not null)
                        TurnStarted?.Invoke(d.PlayerId, d.Nickname, d.WordIndex);
                    break;
                }
            case MessageTypes.TimerTick:
                {
                    var d = msg.GetData<TimerTickPayload>();
                    if (d is not null)
                        TimerTicked?.Invoke(d.SecondsLeft);
                    break;
                }
            case MessageTypes.TurnEnd:
                {
                    var d = msg.GetData<TurnEndPayload>();
                    if (d is not null)
                        TurnEnded?.Invoke(d.EndedPlayerId, d.NextPlayerId);
                    break;
                }
            case MessageTypes.TaskCard:
                {
                    var d = msg.GetData<TaskCardPayload>();
                    if (d is not null)
                        TaskCardReceived?.Invoke(d.Id, d.Text, d.PlayerId);
                    break;
                }
            case MessageTypes.CardDrawn:
                {
                    var d = msg.GetData<CardDrawnPayload>();
                    if (d is not null)
                        WordCardDrawn?.Invoke(d.CardId, d.DeckType, d.Words, d.WordIndex, d.Points, d.PlayerId);
                    break;
                }
            case MessageTypes.ActionResult:
                {
                    var d = msg.GetData<ActionResultPayload>();
                    if (d is not null)
                        ActionResultReceived?.Invoke(d.Message);
                    break;
                }
            case MessageTypes.TaskResultRequired:
                {
                    var d = msg.GetData<TaskResultRequiredPayload>();
                    if (d is not null)
                        TaskResultRequiredReceived?.Invoke(d.PlayerId, d.TaskText);
                    break;
                }
            case MessageTypes.GameOver:
                {
                    var d = msg.GetData<GameOverPayload>();
                    if (d is not null)
                        GameOverReceived?.Invoke(d.Winners, d.IsTie, d.MaxScore);
                    break;
                }
            case MessageTypes.Error:
                {
                    var d = msg.GetData<ErrorPayload>();
                    if (d is not null)
                    {
                        if (!_isJoined)
                            _joinTcs?.TrySetResult(d.Message);
                        else
                            ErrorReceived?.Invoke(d.Message);
                    }
                    break;
                }
        }
    }

    public Task SendTurnReadyAsync() => SendAsync(MessageTypes.TurnReady);
    public Task SendDrawTaskAsync() => SendAsync(MessageTypes.DrawTask);
    public Task SendCompleteTaskAsync(bool success) =>
        SendAsync(MessageTypes.CompleteTask, new { Success = success });
    public Task SendDrawCardAsync(string deckType) =>
        SendAsync(MessageTypes.DrawCard, new { DeckType = deckType });
    public Task SendWordResultAsync(bool success) =>
        SendAsync(MessageTypes.WordResult, new { Success = success });
    public Task SendEndGameAsync() => SendAsync(MessageTypes.EndGame);

    private async Task SendAsync(string type, object? data = null)
    {
        if (_channel is null) return;
        await _channel.SendAsync(GameMessage.Create(type, data));
    }

    public void Dispose()
    {
        _joinTcs?.TrySetResult("Подключение отменено.");
        _receiveCts?.Cancel();
        _channel?.Dispose();
        _tcpClient?.Dispose();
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

public class TurnEndPayload
{
    public int EndedPlayerId { get; set; }
    public int NextPlayerId { get; set; }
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

public class ErrorPayload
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