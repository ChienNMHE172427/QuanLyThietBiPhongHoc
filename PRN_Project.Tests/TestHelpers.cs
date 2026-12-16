using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Moq;
using PRN_Project.Hubs;
using PRN_Project.Models;

namespace PRN_Project.Tests
{
    internal static class MockHubHelper
    {
        public static (Mock<IHubContext<CemsHub>> HubMock, Mock<IClientProxy> ClientProxyMock) CreateHubMock()
        {
            var clientProxyMock = new Mock<IClientProxy>();
            var clientsMock = new Mock<IHubClients>();
            clientsMock.Setup(c => c.All).Returns(clientProxyMock.Object);

            var hubMock = new Mock<IHubContext<CemsHub>>();
            hubMock.Setup(h => h.Clients).Returns(clientsMock.Object);

            return (hubMock, clientProxyMock);
        }

        public static void VerifyDataChangedSent(Mock<IClientProxy> clientProxyMock, Times times)
        {
            clientProxyMock.Verify(
                p => p.SendCoreAsync(
                    "DataChanged",
                    It.Is<object?[]>(args => args.Length == 0),
                    It.IsAny<CancellationToken>()),
                times);
        }
    }

    internal sealed class ThrowingAppDbContext : AppDbContext
    {
        public Func<Exception>? ExceptionFactory { get; set; }

        public ThrowingAppDbContext(DbContextOptions<AppDbContext> options) : base(options)
        {
        }

        public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            if (ExceptionFactory != null)
            {
                throw ExceptionFactory();
            }

            return base.SaveChangesAsync(cancellationToken);
        }
    }
}
