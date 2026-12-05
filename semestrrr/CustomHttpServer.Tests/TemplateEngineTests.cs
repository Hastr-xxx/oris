using Microsoft.VisualStudio.TestTools.UnitTesting;
using MiniTemplateEngine;

namespace CustomHttpServer.Tests
{
    [TestClass]
    public class TemplateEngineTests
    {
        private readonly HtmlTemplateRenderer _renderer = new();

        [TestMethod]
        public void RenderFromString_ShouldReplaceSimpleVariable()
        {
            // Arrange 
            string template = "Привет, ${Name}!";
            var model = new { Name = "Мир" };

            // Act 
            string result = _renderer.RenderFromString(template, model);

            // Assert 
            Assert.AreEqual("Привет, Мир!", result);
        }

        [TestMethod]
        public void RenderFromString_ShouldHandleLoops()
        {
            // Arrange
            string template = "${for item in Items}${item}, ${endfor}";
            var model = new { Items = new[] { "Семейные", "Взрослые", "Задания" } };

            // Act
            string result = _renderer.RenderFromString(template, model);

            // Assert
            Assert.AreEqual("Семейные, Взрослые, Задания, ", result);
        }

        [TestMethod]
        public void RenderFromString_ShouldHandleConditions()
        {
            // Arrange
            string template = "${if IsAdmin}Доступ разрешен${else}Доступ запрещен${endif}";

            // Act
            string resultTrue = _renderer.RenderFromString(template, new { IsAdmin = true });
            string resultFalse = _renderer.RenderFromString(template, new { IsAdmin = false });

            // Assert
            Assert.AreEqual("Доступ разрешен", resultTrue);
            Assert.AreEqual("Доступ запрещен", resultFalse);
        }
    }
}