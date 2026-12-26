using System.Text.Json;
using AliasGame.Shared.Models;

namespace AliasGame.Shared.Services;

public class CardDeckService
{
    private readonly List<WordCard> _kidsAll = new();
    private readonly List<WordCard> _adultsAll = new();
    private readonly List<TaskCard> _tasksAll = new();

    private readonly List<WordCard> _kidsAvailable = new();
    private readonly List<WordCard> _kidsDiscard = new();
    private readonly List<WordCard> _adultsAvailable = new();
    private readonly List<WordCard> _adultsDiscard = new();
    private readonly List<TaskCard> _tasksAvailable = new();
    private readonly List<TaskCard> _tasksDiscard = new();

    public void LoadFromDirectory(string dataDirectory)
    {
        var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };

        string kidsPath = Path.Combine(dataDirectory, "kids_deck.json");
        string adultsPath = Path.Combine(dataDirectory, "adults_deck.json");
        string tasksPath = Path.Combine(dataDirectory, "tasks_deck.json");

        _kidsAll.Clear();
        _kidsAll.AddRange(JsonSerializer.Deserialize<List<WordCard>>(File.ReadAllText(kidsPath), options) ?? new());
        _adultsAll.Clear();
        _adultsAll.AddRange(JsonSerializer.Deserialize<List<WordCard>>(File.ReadAllText(adultsPath), options) ?? new());
        _tasksAll.Clear();
        _tasksAll.AddRange(JsonSerializer.Deserialize<List<TaskCard>>(File.ReadAllText(tasksPath), options) ?? new());

        ResetDecks();
    }

    public void ResetDecks()
    {
        _kidsDiscard.Clear();
        _adultsDiscard.Clear();
        _tasksDiscard.Clear();

        _kidsAvailable.Clear();
        _kidsAvailable.AddRange(_kidsAll.OrderBy(_ => Random.Shared.Next()));

        _adultsAvailable.Clear();
        _adultsAvailable.AddRange(_adultsAll.OrderBy(_ => Random.Shared.Next()));

        _tasksAvailable.Clear();
        _tasksAvailable.AddRange(_tasksAll.OrderBy(_ => Random.Shared.Next()));
    }

    public WordCard DrawKidsCard() => DrawRandom(_kidsAvailable, _kidsDiscard);
    public WordCard DrawAdultsCard() => DrawRandom(_adultsAvailable, _adultsDiscard);
    public TaskCard DrawTaskCard() => DrawRandomTask();

    public void DiscardKidsCard(WordCard card) => _kidsDiscard.Add(card);
    public void DiscardAdultsCard(WordCard card) => _adultsDiscard.Add(card);
    public void DiscardTaskCard(TaskCard card) => _tasksDiscard.Add(card);

    private WordCard DrawRandom(List<WordCard> available, List<WordCard> discard)
    {
        if (available.Count == 0)
        {
            available.AddRange(discard.OrderBy(_ => Random.Shared.Next()));
            discard.Clear();
        }

        int index = Random.Shared.Next(available.Count);
        var card = available[index];
        available.RemoveAt(index);
        return card;
    }

    private TaskCard DrawRandomTask()
    {
        if (_tasksAvailable.Count == 0)
        {
            _tasksAvailable.AddRange(_tasksDiscard.OrderBy(_ => Random.Shared.Next()));
            _tasksDiscard.Clear();
        }

        int index = Random.Shared.Next(_tasksAvailable.Count);
        var card = _tasksAvailable[index];
        _tasksAvailable.RemoveAt(index);
        return card;
    }
}