using AliasGame.Shared.Models;
using AliasGame.Shared.Protocol;

namespace AliasGame.Server;

public class ClientConnection
{
    public int Id { get; set; }
    public string Nickname { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public int Score { get; set; }
    public EncryptedChannel Channel { get; }

    public ClientConnection(int id, EncryptedChannel channel)
    {
        Id = id;
        Channel = channel;
    }

    public PlayerInfo ToPlayerInfo() => new()
    {
        Id = Id,
        Nickname = Nickname,
        Email = Email,
        Score = Score
    };
}