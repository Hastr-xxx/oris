using AliasGame.Server;
using AliasGame.Shared.Services;

string dataPath = Path.Combine(AppContext.BaseDirectory, "Data");

var deckService = new CardDeckService();
deckService.LoadFromDirectory(dataPath);

var server = new GameServer(deckService);
await server.StartAsync();