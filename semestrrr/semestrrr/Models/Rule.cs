namespace CustomHttpServer.Models
{
    public class Rule
    {
        public int Id { get; set; }
        public string AnchorId { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public string Content { get; set; } = string.Empty;
    }
}