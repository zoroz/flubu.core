using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using LiteDB;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Hosting;

namespace FlubuCore.WebApi.Tests.ClientTests
{
    using FlubuCore.LiteDb;
    using FlubuCore.LiteDb.Models;
    using FlubuCore.LiteDb.Repository;

    public class ClientFixture : IDisposable
    {
        private IUserRepository _repository;

        private IHashService _hashService;

        private IHost _host;

        public ClientFixture()
        {
            _hashService = new HashService();
            LiteRepository = new LiteRepository("Filename=database.db;Upgrade=true;Connection=Shared");
            _repository = new UserRepository(LiteRepository);
            var hashedPassword = _hashService.Hash("password");
            LiteRepository.Database.DropCollection("users");
            _repository.AddUser(new User
            {
                Username = "User",
                Password = hashedPassword
            });

            _host = new HostBuilder()
                .UseContentRoot(Directory.GetCurrentDirectory())
                .ConfigureWebHost(webBuilder => webBuilder
                    .UseTestServer()
                    .UseStartup<Startup>())
                .Start();

            Server = _host.GetTestServer();
        }

        public TestServer Server { get; }

        public LiteRepository LiteRepository { get; }

        public void Dispose()
        {
            _host?.Dispose();
            LiteRepository?.Dispose();
        }
    }
}
