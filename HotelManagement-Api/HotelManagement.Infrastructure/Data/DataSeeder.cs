
using HotelManagement.Domain.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace HotelManagement.Infrastructure.Data
{
    public static class DataSeeder
    {
        public static void EnsureRefreshTokenIsUnique(this ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<RefreshToken>(entitiy => entitiy.HasIndex(x => x.Token).IsUnique());
        }

        public static void EnsurePhoneNumberIsUnique(this ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<AppUser>(entity => entity.HasIndex(x => x.PhoneNumber).IsUnique());
        }

        public static void EnsurePersonalNumberIsUnique(this ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<AppUser>(entity => entity.HasIndex(x => x.PersonalNumber).IsUnique());
        }
        public static void NormalizeIdentityTableNames(this ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<AppUser>(entity => entity.ToTable(name: "Users"));
            modelBuilder.Entity<IdentityRole>(entity => entity.ToTable(name: "IdentityRoles"));
            modelBuilder.Entity<IdentityUserRole<string>>(entity => entity.ToTable(name: "UserRoles"));
            modelBuilder.Entity<IdentityUserClaim<string>>(entity => entity.ToTable(name: "UserClaims"));
            modelBuilder.Entity<IdentityUserLogin<string>>(entity => entity.ToTable(name: "UserLogins"));
            modelBuilder.Entity<IdentityRoleClaim<string>>(entity => entity.ToTable(name: "RoleClaims"));
            modelBuilder.Entity<IdentityUserToken<string>>(entity => entity.ToTable(name: "UserTokens"));
        }

        public static void SeedData(this ModelBuilder builder)
        {
            SeedHotels(builder);
            SeedRooms(builder);
        }

        private static class SeedIds
        {
            //Hotels
            public static readonly int Hotel1 = 1;
            public static readonly int Hotel2 = 2;
            public static readonly int Hotel3 = 3;

            //Rooms
            public static readonly int Room1 = 1;
            public static readonly int Room2 = 2;
            public static readonly int Room3 = 3;
        }

        private static void SeedHotels(this ModelBuilder builder)
        {
            builder.Entity<Hotel>().HasData(
                new Hotel { Id = SeedIds.Hotel1, Name = "Hotel 1", Description = "A flagship five-star retreat in Tbilisi blending Georgian hospitality with refined modern elegance. Enjoy spacious rooms, attentive service, and a prime base for exploring the city's historic streets, vibrant dining scene, and dramatic surroundings.", Country = "Georgia", City = "Tbilisi", Address = "Hotel1Address", Rating = 5 },
                new Hotel { Id = SeedIds.Hotel2, Name = "Hotel 2", Description = "A dependable, well-kept three-star hotel in Berlin offering clean, comfortable rooms and straightforward amenities for city travelers. Conveniently positioned for getting around town, resting up after sightseeing, and enjoying great everyday value.", Country = "Germany", City = "Berlin", Address = "Hotel2Address", Rating = 3 },
                new Hotel { Id = SeedIds.Hotel3, Name = "Hotel 3", Description = "A polished four-star hotel in Washington, D.C. combining classic comfort with convenient access to the capital's monuments, museums, and business districts. Well-suited for both leisure visitors and working trips looking for quality and ease.", Country = "USA", City = "Washington D.C", Address = "Hotel3Address", Rating = 4 }
            );
        }

        private static void SeedRooms(this ModelBuilder builder)
        {
            builder.Entity<Room>().HasData(
                new Room { Id = SeedIds.Room1, Name = "Room 1", Description = "Spacious and refined suite featuring elevated views, a dedicated lounge area, plush bedding, and generous natural light. Designed for travelers looking for extra comfort, quiet relaxation, and a standout stay.", Price = 299.99m, HotelId = 1 },
                new Room { Id = SeedIds.Room2, Name = "Room 2", Description = "Clean, comfortable, and thoughtfully laid out with everything you need for a restful stay, including a cozy bed, climate control, workspace, and private bathroom. Practical value without sacrificing everyday comfort.", Price = 150.99m, HotelId = 2 },
                new Room { Id = SeedIds.Room3, Name = "Room 3", Description = "A step up from standard accommodations, offering a brighter layout, extra seating or storage space, and a calmer atmosphere ideal for longer stays or unwinding after a busy day. Balanced comfort right between standard and luxury rates.", Price = 160.50m, HotelId = 3 }
            );
        }

        public static async Task SeedAdminAsync(IServiceProvider services)
        {
            var userManager = services.GetRequiredService<UserManager<AppUser>>();
            var roleManager = services.GetRequiredService<RoleManager<IdentityRole>>();

            const string roleName = "Admin";
            const string email = "godogoduna29@gmail.com";
            const string password = "Goduna2009!";

            if (!await roleManager.RoleExistsAsync(roleName))
            {
                var roleResult = await roleManager.CreateAsync(
                    new IdentityRole(roleName));

                if (!roleResult.Succeeded)
                {
                    throw new Exception(
                        string.Join("; ", roleResult.Errors.Select(x => x.Description)));
                }
            }

            var admin = await userManager.FindByEmailAsync(email);

            if (admin == null)
            {
                admin = new AppUser
                {
                    UserName = email,
                    NormalizedUserName = email.ToUpper(),
                    Email = email,
                    NormalizedEmail = email.ToUpper(),
                    EmailConfirmed = true,
                    LockoutEnabled = false,
                    FirstName = "Goderdzi",
                    LastName = "Tsatsishvili",
                    PersonalNumber = "57687402234",
                    PhoneNumber = "568651764"
                };

                var userResult = await userManager.CreateAsync(admin, password);

                if (!userResult.Succeeded)
                {
                    throw new Exception(
                        string.Join("; ", userResult.Errors.Select(x => x.Description)));
                }
            }

            if (!await userManager.IsInRoleAsync(admin, roleName))
            {
                var roleResult = await userManager.AddToRoleAsync(admin, roleName);

                if (!roleResult.Succeeded)
                {
                    throw new Exception(
                        string.Join("; ", roleResult.Errors.Select(x => x.Description)));
                }
            }
        }
    }
}
