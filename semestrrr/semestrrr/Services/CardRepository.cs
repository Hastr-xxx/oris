using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using CustomHttpServer.Models;
using MiniHttpServer.ORM;

namespace CustomHttpServer.Services
{
    public static class CardRepository
    {
        private static readonly OrmContext _orm = new OrmContext(DbInitializer.ConnectionString);

        public static async Task<List<Card>> GetByDeckType(string deckType)
        {
            var allCards = await _orm.GetAllAsync<Card>("Cards");
            return allCards.Where(c => c.DeckType == deckType).ToList();
        }

        public static async Task AddCard(Card card)
        {
            var orm = new OrmContext(DbInitializer.ConnectionString);
            await orm.InsertAsync("Cards", card);
        }
    }
}