using System.Linq;
using System.Threading.Tasks;
using CustomHttpServer.Models;
using MiniHttpServer.ORM;

namespace CustomHttpServer.Services
{
    public static class UserRepository
    {
        private static readonly OrmContext orm = new OrmContext(DbInitializer.ConnectionString);

        public static async Task<User?> Authenticate(string login, string password)
        {
            var users = await orm.GetAllAsync<User>("Users");
            return users.FirstOrDefault(u => u.Login == login && u.Password == password);
        }

        public static async Task<User?> GetById(int id)
        {
            return await orm.GetByIdAsync<User>("Users", id);
        }

        public static async Task<bool> Register(string login, string password)
        {
            try
            {
                await orm.InsertAsync("Users", new User { Login = login, Password = password });
                return true;
            }
            catch { return false; }
        }
    }
}