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
        public void Seed_SeedsCategoryCodes_DashedRoomCodes_NoWC_AndNoUnderMaintenanceEquipments()
        {
            using var context = CreateInMemoryContext();

            DbSeeder.Seed(context);

            var categories = context.EquipmentCategories.ToList();
            Assert.NotEmpty(categories);
            Assert.All(categories, c => Assert.False(string.IsNullOrWhiteSpace(c.CategoryCode)));
            Assert.Equal(categories.Count, categories.Select(c => c.CategoryCode).Distinct(StringComparer.OrdinalIgnoreCase).Count());

            var rooms = context.Rooms.ToList();
            Assert.Contains(rooms, r => r.RoomCode == "AL-101");
            Assert.Contains(rooms, r => r.RoomCode == "AL-202");
            Assert.Contains(rooms, r => r.RoomCode == "BE-301");
            Assert.Contains(rooms, r => r.RoomCode == "GA-101");
            Assert.Contains(rooms, r => r.RoomCode == "DE-404" && r.RoomType == "Phòng học (P)" && !r.IsActive);
            Assert.DoesNotContain(rooms, r => r.RoomType == "Nhà vệ sinh (WC)");

            var equipments = context.Equipments.ToList();
            Assert.NotEmpty(equipments);
            Assert.DoesNotContain(equipments, e => e.Status == "UnderMaintenance");
        }

        [Fact]
        public void Seed_ResetsLegacyInProgressRequests_AndNormalizesLegacyRooms()
        {
            using var context = CreateInMemoryContext();
            var now = DateTime.Now;

            context.Users.AddRange(
                new User { UserId = 1, UserCode = "ADMIN001", FullName = "Admin", Email = "admin@cems.com", PasswordHash = "x", Role = "Admin", IsActive = true, CreatedAt = now },
                new User { UserId = 2, UserCode = "TECH001", FullName = "Tech", Email = "tech@cems.com", PasswordHash = "x", Role = "Technician", IsActive = true, CreatedAt = now },
                new User { UserId = 3, UserCode = "LEC001", FullName = "Lec", Email = "lecturer@cems.com", PasswordHash = "x", Role = "Lecturer", IsActive = true, CreatedAt = now }
            );
            context.EquipmentCategories.Add(new EquipmentCategory { CategoryId = 1, CategoryCode = "MC", CategoryName = "Máy chiếu", CreatedAt = now });
            context.Rooms.AddRange(
                new Room { RoomId = 1, RoomCode = "AL101", RoomName = "AL101", Location = "Alpha", RoomType = "Phòng học (P)", Capacity = 35, IsActive = true, CreatedAt = now },
                new Room { RoomId = 2, RoomCode = "DE404", RoomName = "DE404", Location = "Delta", RoomType = "Nhà vệ sinh (WC)", Capacity = 20, IsActive = false, CreatedAt = now }
            );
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

            var room1 = context.Rooms.Find(1);
            var room2 = context.Rooms.Find(2);
            Assert.Equal("AL-101", room1!.RoomCode);
            Assert.Equal("DE-404", room2!.RoomCode);
            Assert.Equal("Phòng học (P)", room2.RoomType);
        }
    }
}
