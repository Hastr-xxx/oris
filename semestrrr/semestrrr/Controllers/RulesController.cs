using System.IO;
using System.Threading.Tasks;
using CustomHttpServer.Framework.Attributes;
using CustomHttpServer.Framework.Core;
using CustomHttpServer.Services;
using MiniTemplateEngine;

namespace CustomHttpServer.Controllers
{
    [HttpController("api/rules")]
    public class RulesController : ControllerBase
    {
        [Get("toc")]
        public async Task<ActionResult> GetToc()
        {
            var rules = await RuleRepository.GetAll();
            var renderer = new HtmlTemplateRenderer();
            string templatePath = Path.Combine(System.AppContext.BaseDirectory, "Templates", "Rules", "Toc.html");

            return new HtmlResult(renderer.RenderFromFile(templatePath, new { Items = rules }));
        }

        [Get("content")]
        public async Task<ActionResult> GetContent()
        {
            var rules = await RuleRepository.GetAll();
            var renderer = new HtmlTemplateRenderer();
            string templatePath = Path.Combine(System.AppContext.BaseDirectory, "Templates", "Rules", "Content.html");

            return new HtmlResult(renderer.RenderFromFile(templatePath, new { Items = rules }));
        }
    }
}