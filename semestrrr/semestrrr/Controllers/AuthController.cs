using CustomHttpServer.Framework.Attributes;
using CustomHttpServer.Framework.Core;
using CustomHttpServer.Services;
using System;
using System.Net;
using System.Text.RegularExpressions;
using System.Threading.Tasks; 

namespace CustomHttpServer.Controllers
{
    [HttpController("auth")]
    public class AuthController : ControllerBase
    {
        [Get("login")]
        public string Login() => "Используйте форму на странице /login.html для входа.";

        [Post("login")]
        public async Task<ActionResult> Login(string login, string password)
        {
            if (!Regex.IsMatch(login ?? "", @"^[a-zA-Z0-9]{3,20}$"))
                return new ErrorResult(400, "Логин должен содержать от 3 до 20 символов (только латиница и цифры).");

            if (!Regex.IsMatch(password ?? "", @"^(?=.*[A-Za-z])(?=.*\d)[A-Za-z\d]{6,}$"))
                return new ErrorResult(400, "Пароль должен быть не менее 6 символов и содержать хотя бы одну букву и одну цифру.");

            var user = await UserRepository.Authenticate(login, password);
            if (user == null) return new ErrorResult(401, "Неверный логин или пароль!");

            return new CookieResult("UserId", user.Id.ToString(), "/index.html");
        }

        [Get("me")]
        public async Task<string> Me(HttpListenerContext context)
        {
            var cookie = context.Request.Cookies["UserId"];
            if (cookie != null && int.TryParse(cookie.Value, out int userId))
            {
                var user = await UserRepository.GetById(userId);
                if (user != null)
                {
                    return $"{{\"login\":\"{user.Login}\",\"role\":\"{user.Role}\"}}";
                }
            }
            return "{}";
        }

        [Get("logout")]
        public ActionResult Logout()
        {
            return new CookieResult("UserId", "", "/index.html");
        }

        [Post("register")]
        public async Task<ActionResult> Register(string login, string password)
        {
            if (!Regex.IsMatch(login ?? "", @"^[a-zA-Z0-9]{3,20}$"))
                return new ErrorResult(400, "Логин должен содержать от 3 до 20 символов (только латиница и цифры).");

            if (!Regex.IsMatch(password ?? "", @"^(?=.*[A-Za-z])(?=.*\d)[A-Za-z\d]{6,}$"))
                return new ErrorResult(400, "Пароль должен быть не менее 6 символов и содержать хотя бы одну букву и одну цифру.");

            if (await UserRepository.Register(login, password))
            {
                var user = await UserRepository.Authenticate(login, password);
                return new CookieResult("UserId", user.Id.ToString(), "/index.html");
            }

            return new ErrorResult(400, "Пользователь с таким логином уже существует!");
        }
    }
}