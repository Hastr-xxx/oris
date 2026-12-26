using System.Collections.ObjectModel;
using AliasGame.Services;
using AliasGame.Shared.Models;

namespace AliasGame;

public partial class MainPage : ContentPage
{
    private readonly TcpGameClient _client = new();
    private readonly ObservableCollection<PlayerInfo> _players = new();

    private bool _isMyTurn;
    private bool _timerRunning;
    private bool _taskDrawnThisTurn;
    private bool _turnReadySent;

    public MainPage()
    {
        InitializeComponent();

        PlayersCollectionView.ItemsSource = _players;
        LobbyPlayersView.ItemsSource = _players;
        FinalPlayersView.ItemsSource = _players;

        SubscribeToClientEvents();
    }

    private void SubscribeToClientEvents()
    {
        _client.PlayerListReceived += OnPlayerListReceived;
        _client.TurnStarted += OnTurnStarted;
        _client.TimerTicked += OnTimerTicked;
        _client.TurnEnded += OnTurnEnded;
        _client.TaskCardReceived += OnTaskCardReceived;
        _client.WordCardDrawn += OnWordCardDrawn;
        _client.ActionResultReceived += OnActionResultReceived;
        _client.GameOverReceived += OnGameOverReceived;
        _client.ErrorReceived += OnErrorReceived;
        _client.Disconnected += OnDisconnected;
        _client.TaskResultRequiredReceived += OnTaskResultRequired;
    }

    private async void ConnectButton_Clicked(object sender, EventArgs e)
    {
        string nickname = NicknameEntry.Text?.Trim() ?? string.Empty;
        string email = EmailEntry.Text?.Trim() ?? string.Empty;

        if (string.IsNullOrWhiteSpace(nickname) || string.IsNullOrWhiteSpace(email))
        {
            await DisplayAlert("Ошибка", "Введите никнейм и почту.", "OK");
            return;
        }

        ConnectButton.IsEnabled = false;
        LoginStatusLabel.Text = "Подключение к серверу 127.0.0.1:8888...";

        try
        {
            string? error = await _client.ConnectAsync("127.0.0.1", 8888, nickname, email);

            if (error is not null)
            {
                LoginStatusLabel.Text = error;
                ConnectButton.IsEnabled = true;
                await DisplayAlert("Ошибка входа", error, "OK");
                return;
            }

            LoginLayout.IsVisible = false;
            LobbyLayout.IsVisible = true;
            LobbyCountLabel.Text = "Подключено: 1 / 4";
        }
        catch (Exception ex)
        {
            LoginStatusLabel.Text = $"Ошибка подключения: {ex.Message}";
            ConnectButton.IsEnabled = true;
        }
    }

    private void OnPlayerListReceived(List<PlayerInfo> players, int maxPlayers)
    {
        MainThread.BeginInvokeOnMainThread(() =>
        {
            _players.Clear();
            foreach (var p in players)
                _players.Add(p);

            LobbyCountLabel.Text = $"Подключено: {players.Count} / {maxPlayers} (нужно от 2)";
            StartGameButton.IsEnabled = players.Count >= 2;

            if (!LoginLayout.IsVisible && !GameLayout.IsVisible && !GameOverLayout.IsVisible)
            {
                LobbyLayout.IsVisible = true;
            }
        });
    }

    private async void StartGameButton_Clicked(object sender, EventArgs e)
    {
        StartGameButton.IsEnabled = false;
        await _client.SendStartGameAsync();
    }

    private void OnTaskResultRequired(int playerId, string taskText)
    {
        MainThread.BeginInvokeOnMainThread(() =>
        {
            WordsGrid.Clear();
            WordResultGrid.IsVisible = false;

            var me = _players.FirstOrDefault(p =>
                p.Nickname == _client.MyNickname && p.Email == _client.MyEmail);
            int myId = _client.MyPlayerId != -1 ? _client.MyPlayerId : (me?.Id ?? -1);
            bool isMe = playerId == myId || playerId == _client.MyPlayerId;

            if (isMe)
            {
                TaskPanel.IsVisible = true;
                TaskButtonsLayout.IsVisible = true;
                CardHintLabel.Text = "Время вышло! Отметьте, выполнено ли задание.";
            }
            else
            {
                CardHintLabel.Text = "Время вышло! Ожидание оценки задания...";
            }
        });
    }

    private void OnTurnStarted(int playerId, string nickname, int wordIndex)
    {
        MainThread.BeginInvokeOnMainThread(() =>
        {
            LobbyLayout.IsVisible = false;
            GameOverLayout.IsVisible = false;
            GameLayout.IsVisible = true;

            var me = _players.FirstOrDefault(p =>
                p.Nickname == _client.MyNickname && p.Email == _client.MyEmail);

            int myId = _client.MyPlayerId != -1 ? _client.MyPlayerId : (me?.Id ?? -1);
            _isMyTurn = playerId == myId
                        || playerId == _client.MyPlayerId
                        || nickname == _client.MyNickname;

            _timerRunning = false;
            _turnReadySent = false;
            _taskDrawnThisTurn = false;

            TurnInfoLabel.Text = _isMyTurn
                ? $"Ваш ход ({nickname})"
                : $"Ход игрока: {nickname}";

            WordIndexLabel.Text = $"Номер слова на карточке: {wordIndex}";

            TimerLabel.Text = "60 сек";
            TimerLabel.TextColor = Color.FromArgb("#60A5FA");
            TimerLabel.Scale = 1;
            TimerProgressBar.Progress = 1;
            TimerProgressBar.ProgressColor = Color.FromArgb("#60A5FA");

            TaskPanel.IsVisible = false;
            TaskButtonsLayout.IsVisible = false;
            WordsGrid.Clear();
            WordResultGrid.IsVisible = false;

            CardHintLabel.Text = _isMyTurn
                ? "Можно взять задание (+3) и нажать «Готов»."
                : $"Игрок {nickname} готовится к объяснению...";

            UpdateControls();
        });
    }

    private void OnTimerTicked(int secondsLeft)
    {
        MainThread.BeginInvokeOnMainThread(async () =>
        {
            _timerRunning = secondsLeft > 0;

            TimerLabel.Text = $"{secondsLeft} сек";
            TimerProgressBar.Progress = secondsLeft / 60.0;

            if (secondsLeft <= 10 && secondsLeft > 0)
            {
                TimerLabel.TextColor = Color.FromArgb("#E06C75");
                TimerProgressBar.ProgressColor = Color.FromArgb("#E06C75");
                await TimerLabel.ScaleTo(1.10, 120);
                await TimerLabel.ScaleTo(1.0, 120);
            }
            else if (secondsLeft > 10)
            {
                TimerLabel.TextColor = Color.FromArgb("#60A5FA");
                TimerProgressBar.ProgressColor = Color.FromArgb("#60A5FA");
            }

            UpdateControls();
        });
    }

    private void OnTurnEnded(int endedPlayerId, int nextPlayerId)
    {
        MainThread.BeginInvokeOnMainThread(() =>
        {
            _timerRunning = false;
            _isMyTurn = false;

            TimerLabel.Text = "0 сек";
            TimerLabel.TextColor = Color.FromArgb("#E06C75");
            TimerProgressBar.Progress = 0;

            CardHintLabel.Text = "Время вышло! Ход переходит следующему игроку.";
            WordsGrid.Clear();
            TaskPanel.IsVisible = false;
            TaskButtonsLayout.IsVisible = false;
            WordResultGrid.IsVisible = false;

            StatusMessageLabel.Text = "Ход завершён.";
            UpdateControls();
        });
    }

    private void OnTaskCardReceived(int id, string text, int playerId)
    {
        MainThread.BeginInvokeOnMainThread(() =>
        {
            TaskTextLabel.Text = text;
            TaskPanel.IsVisible = true;
            TaskButtonsLayout.IsVisible = false;
            _taskDrawnThisTurn = true;

            UpdateControls();
        });
    }

    private void OnWordCardDrawn(int cardId, string deckType, string[] words, int wordIndex, int points, int playerId)
    {
        MainThread.BeginInvokeOnMainThread(async () =>
        {
            WordsGrid.Clear();

            for (int i = 0; i < words.Length && i < 8; i++)
            {
                int row = i / 2;
                int col = i % 2;
                bool isActive = (i + 1) == wordIndex;

                var wordBorder = new Border
                {
                    BackgroundColor = isActive
                        ? Color.FromArgb("#FDE68A")
                        : Color.FromArgb("#FFFFFF"),
                    Stroke = isActive
                        ? Color.FromArgb("#D97706")
                        : Color.FromArgb("#CBD5E1"),
                    StrokeThickness = isActive ? 2 : 1,
                    StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 12 },
                    Padding = new Thickness(10, 14),
                    MinimumHeightRequest = 64,
                    HorizontalOptions = LayoutOptions.Fill
                };

                var label = new Label
                {
                    Text = $"{i + 1}. {words[i]}",
                    FontSize = isActive ? 22 : 17,
                    FontAttributes = isActive ? FontAttributes.Bold : FontAttributes.None,
                    TextColor = isActive
                        ? Color.FromArgb("#1E293B")
                        : Color.FromArgb("#334155"),
                    HorizontalTextAlignment = TextAlignment.Center,
                    VerticalTextAlignment = TextAlignment.Center
                };

                wordBorder.Content = label;

                Grid.SetRow(wordBorder, row);
                Grid.SetColumn(wordBorder, col);
                WordsGrid.Add(wordBorder);
            }

            string deckName = deckType == "Kids" ? "Детская (+1)" : "Взрослая (+2)";
            CardHintLabel.Text = $"Колода: {deckName} • Объясните слово №{wordIndex}";
            WordResultGrid.IsVisible = true;

            WordsGrid.Opacity = 0;
            await WordsGrid.FadeTo(1, 180);

            UpdateControls();
        });
    }

    private void OnActionResultReceived(string message)
    {
        MainThread.BeginInvokeOnMainThread(() =>
        {
            StatusMessageLabel.Text = message;
        });
    }

    private void OnGameOverReceived(List<PlayerInfo> winners, bool isTie, int maxScore)
    {
        MainThread.BeginInvokeOnMainThread(async () =>
        {
            WinnerNameLabel.Text = isTie ? "Ничья!" : winners[0].Nickname;
            WinnerEmailLabel.Text = string.Join("\n", winners.Select(w => $"{w.Nickname}: {w.Email}"));
            WinnerScoreLabel.Text = $"{maxScore} очк.";

            GameLayout.IsVisible = false;
            LobbyLayout.IsVisible = false;
            GameOverLayout.IsVisible = true;

            WinnerNameLabel.Opacity = 0;
            await WinnerNameLabel.FadeTo(1, 350);
        });
    }

    private void OnErrorReceived(string message)
    {
        MainThread.BeginInvokeOnMainThread(async () =>
        {
            await DisplayAlert("Ошибка", message, "OK");
        });
    }

    private void OnDisconnected()
    {
        MainThread.BeginInvokeOnMainThread(async () =>
        {
            StatusMessageLabel.Text = "Соединение с сервером потеряно.";
            await DisplayAlert("Сеть", "Соединение с сервером потеряно.", "OK");
        });
    }

    private async void ReadyButton_Clicked(object sender, EventArgs e)
    {
        _turnReadySent = true;
        _timerRunning = true;
        ReadyButton.IsVisible = false;

        await _client.SendTurnReadyAsync();
        CardHintLabel.Text = "Таймер запущен! Выберите колоду карточек.";
        UpdateControls();
    }

    private async void DrawTaskButton_Clicked(object sender, EventArgs e)
    {
        await _client.SendDrawTaskAsync();
        DrawTaskButton.IsEnabled = false;
    }

    private async void TaskDoneButton_Clicked(object sender, EventArgs e)
    {
        await _client.SendCompleteTaskAsync(true);
        TaskPanel.IsVisible = false;
        TaskButtonsLayout.IsVisible = false;
    }

    private async void TaskFailButton_Clicked(object sender, EventArgs e)
    {
        await _client.SendCompleteTaskAsync(false);
        TaskPanel.IsVisible = false;
        TaskButtonsLayout.IsVisible = false;
    }

    private async void KidsDeckButton_Clicked(object sender, EventArgs e)
    {
        await _client.SendDrawCardAsync("Kids");
    }

    private async void AdultsDeckButton_Clicked(object sender, EventArgs e)
    {
        await _client.SendDrawCardAsync("Adults");
    }

    private async void GuessButton_Clicked(object sender, EventArgs e)
    {
        await _client.SendWordResultAsync(true);
        FinishWordTurnLocally();
    }

    private async void SkipButton_Clicked(object sender, EventArgs e)
    {
        await _client.SendWordResultAsync(false);
        FinishWordTurnLocally();
    }

    private void FinishWordTurnLocally()
    {
        WordsGrid.Clear();
        WordResultGrid.IsVisible = false;
        CardHintLabel.Text = "Выберите следующую колоду или дождитесь конца времени.";
        UpdateControls();
    }

    private async void EndGameButton_Clicked(object sender, EventArgs e)
    {
        bool confirm = await DisplayAlert("Завершение игры", "Завершить игру и подвести итоги?", "Да", "Нет");
        if (!confirm) return;

        await _client.SendEndGameAsync();
    }

    private void RestartButton_Clicked(object sender, EventArgs e)
    {
        _client.Dispose();
        Application.Current?.Quit();
    }

    private void UpdateControls()
    {
        bool canStartTurn = _isMyTurn && !_timerRunning && !_turnReadySent;
        bool canUseDecks = _isMyTurn && _timerRunning && !WordResultGrid.IsVisible;

        ReadyButton.IsVisible = canStartTurn;
        ReadyButton.IsEnabled = canStartTurn;
        DrawTaskButton.IsEnabled = _isMyTurn && !_taskDrawnThisTurn && !_turnReadySent;
        KidsDeckButton.IsEnabled = canUseDecks;
        AdultsDeckButton.IsEnabled = canUseDecks;
    }
}