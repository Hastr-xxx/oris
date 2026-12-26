using System.Net.Sockets;
using System.Text;

namespace AliasGame.Shared.Protocol;

public sealed class EncryptedChannel : IDisposable
{
    private readonly TcpClient _tcpClient;
    private readonly NetworkStream _stream;
    private readonly StreamReader _reader;
    private readonly StreamWriter _writer;

    public EncryptedChannel(TcpClient tcpClient)
    {
        _tcpClient = tcpClient;
        _stream = tcpClient.GetStream();
        _reader = new StreamReader(_stream, Encoding.UTF8);
        _writer = new StreamWriter(_stream, Encoding.UTF8)
        {
            AutoFlush = true
        };
    }

    public async Task SendAsync(GameMessage message)
    {
        string json = message.Serialize();
        string encrypted = CryptoHelper.Encrypt(json);
        await _writer.WriteLineAsync(encrypted);
    }

    public async Task<GameMessage?> ReceiveAsync()
    {
        string? line = await _reader.ReadLineAsync();
        if (string.IsNullOrWhiteSpace(line))
            return null;

        try
        {
            string json = CryptoHelper.Decrypt(line);
            return GameMessage.Deserialize(json);
        }
        catch
        {
            return null;
        }
    }

    public void Dispose()
    {
        _reader.Dispose();
        _writer.Dispose();
        _stream.Dispose();
        _tcpClient.Dispose();
    }
}