using CustomHttpServer.Core;
using CustomHttpServer.Services;
using System;
using System.Threading.Tasks;

class Program
{
    static void Main(string[] args)
    {
        DbInitializer.Initialize();
        HttpServer server = new HttpServer();
        server.Start();

        Console.WriteLine("Введите 'stop' для завершения работы сервера.");

        while (true)
        {
            string? command = Console.ReadLine();

            if (command?.ToLower().Trim() == "stop")
            {
                server.Stop();
                break;
            }
            else if (!string.IsNullOrWhiteSpace(command))
            {
                Console.WriteLine("Неизвестная команда. Введите 'stop' для выхода.");
            }
        }
    }
}