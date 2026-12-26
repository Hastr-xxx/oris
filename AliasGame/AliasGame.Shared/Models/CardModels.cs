namespace AliasGame.Shared.Models;

public class WordCard
{
    public int Id { get; set; }
    public string[] Words { get; set; } = Array.Empty<string>();
}

public class TaskCard
{
    public int Id { get; set; }
    public string Text { get; set; } = string.Empty;
}