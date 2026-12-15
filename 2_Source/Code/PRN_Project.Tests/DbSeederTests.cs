using System;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using PRN_Project.Models;
using Xunit;

namespace PRN_Project.Tests
{
    public class DbSeederTests
    {
        private static AppDbContext CreateInMemoryContext()
        {
            var options = new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .Options;

            return new AppDbContext(options);
        }

        [Fact]
        public void Seed_DoesNotCreateEquipmentRequestWithInProgressStatus()
        {
            using var context = CreateInMemoryContext();

            DbSeeder.Seed(context);

            var requests = context.EquipmentRequests.ToList();
            Assert.NotEmpty(requests);
            Assert.DoesNotContain(requests, r => r.Status == "InProgress");
        }

        [Fact]
        public void Seed_ResetsLegacyInProgressEquipmentRequestsToPending()
        {
            using var context = CreateInMemoryContext();
            var now = DateTime.Now;

            context.Users.AddRange(
                new User { UserId = 1, UserCode = "ADMIN001", FullName = "Admin", Email = "admin@cems.com", PasswordHash = "x", Role = "Admin", IsActive = true, CreatedAt = now },
                new User { UserId = 2, UserCode = "TECH001", FullName = "Tech", Email = "tech@cems.com", PasswordHash = "x", Role = "Technician", IsActive = true, CreatedAt = now },
                new User { UserId = 3, UserCode = "LEC001", FullName = "Lec", Email = "lecturer@cems.com", PasswordHash = "x", Role = "Lecturer", IsActive = true, CreatedAt = now }
            );
            context.EquipmentCategories.Add(new EquipmentCategory { CategoryId = 1, CategoryName = "Máy chiếu", CreatedAt = now });
            context.Rooms.Add(new Room { RoomId = 1, RoomCode = "AL101", RoomName = "AL101", Location = "Alpha", RoomType = "Phòng học (P)", Capacity = 35, IsActive = true, CreatedAt = now });
            context.EquipmentRequests.Add(new EquipmentRequest
            {
                RequestId = 99,
                RoomId = 1,
                CategoryId = 1,
                RequestedBy = 3,
                ApprovedBy = 1,
                AssignedTo = 2,
                Quantity = 1,
                Reason = "Legacy InProgress request",
                Status = "InProgress",
                RequestedAt = now.AddDays(-2),
                DecidedAt = now.AddDays(-1)
            });
            context.SaveChanges();

            DbSeeder.Seed(context);

            var legacyReq = context.EquipmentRequests.Find(99);
            Assert.NotNull(legacyReq);
            Assert.Equal("Pending", legacyReq!.Status);
            Assert.Null(legacyReq.AssignedTo);
            Assert.Null(legacyReq.ApprovedBy);
            Assert.Null(legacyReq.DecidedAt);
            Assert.DoesNotContain(context.EquipmentRequests.ToList(), r => r.Status == "InProgress");
        }
    }
}
