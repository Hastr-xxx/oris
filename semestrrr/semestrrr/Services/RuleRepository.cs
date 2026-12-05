using System.Threading.Tasks;
using CustomHttpServer.Models;
using MiniHttpServer.ORM;
using System.Collections.Generic;

namespace CustomHttpServer.Services
{
    public static class RuleRepository
    {
        private static readonly OrmContext orm = new OrmContext(DbInitializer.ConnectionString);

        public static async Task<IReadOnlyList<Rule>> GetAll()
        {
            return await orm.GetAllAsync<Rule>("Rules");
        }
    }
}