using Microsoft.VisualStudio.TestTools.UnitTesting;
using MiniHttpServer.ORM;
using System;
using System.Threading.Tasks; 

namespace CustomHttpServer.Tests
{
    [TestClass]
    public class OrmTests
    {
        [TestMethod]
        public async Task OrmContext_ShouldThrowException_OnSqlInjectionInTableName()
        {
            // Arrange
            string connectionString = "Server=localhost;Database=DummyDb;Integrated Security=True;";
            var orm = new OrmContext(connectionString);

            // Act & Assert
            await Assert.ThrowsExceptionAsync<ArgumentException>(async () =>
            {
                await orm.GetAllAsync<object>("Users; DROP TABLE Users;--");
            });
        }

        [TestMethod]
        public void OrmContext_ShouldThrowException_OnEmptyConnectionString()
        {
            // Arrange & Act & Assert
            Assert.ThrowsException<ArgumentException>(() =>
            {
                var orm = new OrmContext("");
            });
        }
    }
}