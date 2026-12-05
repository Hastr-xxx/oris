namespace CustomHttpServer.Framework.Authentication 
{
    public interface IUserSessionService
    {
        string CreateSession(int userId);
        int? GetUserId(string? sessionId);
    }
}