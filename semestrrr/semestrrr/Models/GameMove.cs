using System;

namespace CustomHttpServer.Models
{
    public class GameMove
    {
        public int Id { get; set; }
        public int UserId { get; set; }
        public int CardId { get; set; }
        public bool IsGuessed { get; set; }
        public DateTime MoveDate { get; set; } = DateTime.Now;
    }
}