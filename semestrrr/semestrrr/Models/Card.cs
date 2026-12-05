namespace CustomHttpServer.Models
{
    public class Card
    {
        public int Id { get; set; }
        public string Text { get; set; } = string.Empty;
        public string DeckType { get; set; } = string.Empty;
        public int Points { get; set; }
        public string ImageUrl { get; set; } = string.Empty;
    }
}