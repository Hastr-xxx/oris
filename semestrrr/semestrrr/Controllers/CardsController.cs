using CustomHttpServer.Framework.Attributes;
using CustomHttpServer.Framework.Core;
using CustomHttpServer.Models;
using CustomHttpServer.Services;
using MiniTemplateEngine;
using System.IO;
using System.Net;
using System.Threading.Tasks;

namespace CustomHttpServer.Controllers
{
    [HttpController("api/cards")]
    public class CardsController : ControllerBase
    {
        [Get("")]
        public async Task<ActionResult> GetCards([FromQuery] string deck)
        {
            var cards = await CardRepository.GetByDeckType(deck);
            var renderer = new HtmlTemplateRenderer();
            string templatePath = Path.Combine(System.AppContext.BaseDirectory, "Templates", "Cards", "List.html");

            string html = renderer.RenderFromFile(templatePath, new { Items = cards });
            return new HtmlResult(html);
        }


        [Post("add")]
        public async Task<ActionResult> AddCard(HttpListenerContext context, string deckType, string imageUrl, string points, string base64Image)
        {
            var cookie = context.Request.Cookies["UserId"];
            if (cookie == null) return new ErrorResult(401, "Вы не авторизованы!");

            var user = await UserRepository.GetById(int.Parse(cookie.Value));
            if (user == null || user.Role != "Admin")
                return new ErrorResult(403, "Доступ запрещен. Вы не администратор.");

            string finalImageUrl = imageUrl;

            if (!string.IsNullOrEmpty(base64Image))
            {
                try
                {
                    var parts = base64Image.Split(',');
                    if (parts.Length == 2)
                    {
                        byte[] imageBytes = Convert.FromBase64String(parts[1]);
                        string fileName = Guid.NewGuid().ToString().Substring(0, 8) + ".png"; 

                        string staticRoot = Path.Combine(Directory.GetCurrentDirectory(), "static");
                        string savePath = Path.Combine(staticRoot, "assets", "cards", fileName);

                        Directory.CreateDirectory(Path.GetDirectoryName(savePath)); 
                        await File.WriteAllBytesAsync(savePath, imageBytes);

                        finalImageUrl = "/assets/cards/" + fileName;
                    }
                }
                catch (Exception ex)
                {
                    return new ErrorResult(500, "Ошибка сохранения картинки: " + ex.Message);
                }
            }

            int parsedPoints = int.TryParse(points, out int p) ? p : 1;

            var newCard = new Card
            {
                Text = "New Card",
                DeckType = deckType,
                Points = parsedPoints,
                ImageUrl = finalImageUrl
            };

            await CardRepository.AddCard(newCard);
            return new HtmlResult("Успех!");
        }
    }
}