using System;

namespace CustomHttpServer.Framework.Authentication 
{
    public class SessionInfo
    {
        public int UserId { get; set; }
        public DateTimeOffset ExpiresAt { get; set; }

        public SessionInfo(int userId, DateTimeOffset expiresAt)
        {
            UserId = userId;
            ExpiresAt = expiresAt;
        }
    }
}