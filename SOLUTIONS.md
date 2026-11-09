# HMS Backend Remediation & Architectural Solutions Guide

> Scope: read-only review of `HotelManagement.API`, `HotelManagement.Application`, `HotelManagement.Domain` and `HotelManagement.Infrastructure` (net10.0, EF Core 10, SQL Server, ASP.NET Core Identity + JWT).
> Nothing in the repository was changed while writing this guide. Every snippet below is a proposed replacement or addition and follows the project's existing conventions: primary constructors, `CommonResponse` envelopes, the exceptions in `Application/Exceptions` mapped by `ErrorHandlingMiddleware`, and the repository pattern.

---

## Executive Summary

The audit found **17 issues**. Four are high severity and allow cross-tenant data access, double bookings, or credential compromise. Six medium-severity defects break business rules or the authentication flow. Six low-severity defects are logic and robustness bugs. One item (17) is a feature gap in the domain model.

| # | Sev | Location | Problem | Fix (short) |
|---|-----|----------|---------|-------------|
| 1 | 🔴 | `ReservationController.cs:33,48,87,104,119` | Read/Update/Delete endpoints have no `[Authorize]` and no ownership check (IDOR) | Controller-level `[Authorize]` + `ICurrentUserService` ownership checks in `ReservationService` |
| 2 | 🔴 | `ReservationService.cs:25-48` | Check-then-insert race causes double booking; two separate `SaveChanges` calls | `IUnitOfWork` transaction, `UPDLOCK/HOLDLOCK` on the room row, single `SaveChanges` |
| 3 | 🔴 | `DataSeeder.cs:78-80` | Admin e-mail and password are hard-coded and committed to git | `AdminSeedOptions` bound from configuration/env vars; **rotate the leaked password** |
| 4 | 🔴 | `HotelController.cs:90`, `RoomController.cs:77,93,109` | Any `Manager` can modify any hotel or room | `hotel_id` JWT claim + `HotelScope` authorization policy/handler |
| 5 | 🟡 | `AuthService.cs:249-253` | Guard is inverted, and the guest is never actually deleted | Throw if active/upcoming reservations exist, then `userManager.DeleteAsync` |
| 6 | 🟡 | `ReservationController.cs:74` | `roomId`/`hotelId` passed positionally into the wrong parameters | Use named arguments |
| 7 | 🟡 | `ReservationService.cs:129-142` | Updates skip date validation and the overlap check | Shared `ValidateStayDates` + overlap check excluding self, inside a transaction |
| 8 | 🟡 | `RoomService.cs:138-161`, `AppDbContext.cs:28-32` | Deleting a room with past reservations violates the `NO ACTION` FK | Soft delete (`ISoftDeletable` + global query filter) |
| 9 | 🟡 | `AuthController.cs:109-110` | Refresh token read from the request body instead of the HttpOnly cookie | Read `Request.Cookies["refreshToken"]` |
| 10 | 🟡 | `AuthService.cs:76`, `AuthService.cs:310` | Lockout is never enforced (`CheckPasswordAsync`, `LockoutEnabled = false`) | `SignInManager.CheckPasswordSignInAsync(..., lockoutOnFailure: true)` + lockout options |
| 11 | 🟢 | `AuthService.cs:52,177,218,243`, `ReservationService.cs:137`, `AuthController.cs:79,157` | `NotFoundException` messages dereference the null object, causing a 500 instead of a 404 | Build messages from the input id; add `[Authorize]` to `me`/`logout` |
| 12 | 🟢 | `HotelService.cs:85-89` | The `Rooms.Count != 0` guard makes the reservation guard unreachable | Check reservations first, then soft-delete the hotel and its rooms |
| 13 | 🟢 | `RoomService.cs:90-91` | `Date == null` means `CheckInDate <= NULL`, so no availability filtering happens | Default the search window to today (UTC) |
| 14 | 🟢 | `ReservationService.cs:162`, `HotelService.cs:159-167` | `"checjin"` typo; the default `"name"` sort is unsupported for hotels | Fix the key; add the `"name"` case |
| 15 | 🟢 | `HotelService.cs:72-93`, `RoomService.cs:138-161` | Cloudinary assets are orphaned when a hotel or room is deleted | `DeleteImagesByPublicIdsAsync` called after the DB commit |
| 16 | 🟢 | `HotelService.cs:127` | Rating update only checks `< 0` | Enforce 1–5 in service, DTO and DB check constraint |
| 17 | ℹ️ | `Domain/Entities`, `AppDbContext.cs` | `UserPhoto`, `Review`, `Amenity`/`HotelAmenity` and `AuditLog` are missing | Entities + `IEntityTypeConfiguration` classes + audit interceptor |

### Structural recommendations

1. **Introduce an `ICurrentUserService` abstraction** (Application contract, API implementation). Services can then enforce ownership without depending on `HttpContext`. Items 1, 4 and 17 (audit) reuse it.
2. **Introduce `IUnitOfWork.ExecuteInTransactionAsync`.** It wraps `CreateExecutionStrategy()` and is required because `EnableRetryOnFailure` is on (`Program.cs:69`). Without it, any user-initiated transaction throws `InvalidOperationException`.
3. **Adopt soft deletion for `Hotel` and `Room`.** The `ReservationRoom` composite key cannot be nulled, so history-preserving hard deletes are impossible (items 8, 12, 15).
4. **Centralize role, claim and policy names** in constants (`AppRoles`, `AppClaimTypes`, `AppPolicies`) instead of string literals spread across controllers.
5. **Suggested rollout order:** 3 (rotate credentials) → 1, 4 → 2, 7 → 9, 10 → 5, 6, 11 → 8, 12, 15 → 13, 14, 16 → 17. Items 8, 10, 16 and 17 need EF migrations (see the [Appendix](#appendix-b--migrations--rollout-checklist)).

---

## 1. High Severity Solutions

### Shared building blocks (used by items 1, 2, 4, 7 and 17)

**`HotelManagement.Application/Common/AppSecurity.cs`** (new)

```csharp
namespace HotelManagement.Application.Common
{
    public static class AppRoles
    {
        public const string Admin = "Admin";
        public const string Manager = "Manager";
        public const string Guest = "Guest";
    }

    public static class AppClaimTypes
    {
        public const string HotelId = "hotel_id";
    }

    public static class AppPolicies
    {
        public const string HotelScope = "HotelScope";
    }
}
```

**`HotelManagement.Application/Contracts/Service/ICurrentUserService.cs`** (new)

```csharp
namespace HotelManagement.Application.Contracts.Service
{
    public interface ICurrentUserService
    {
        string? UserId { get; }
        int? ManagedHotelId { get; }
        bool IsInRole(string role);
        string? IpAddress { get; }
    }
}
```

**`HotelManagement.API/Services/CurrentUserService.cs`** (new)

```csharp
using HotelManagement.Application.Common;
using HotelManagement.Application.Contracts.Service;
using System.Security.Claims;

namespace HotelManagement.API.Services
{
    public class CurrentUserService(IHttpContextAccessor accessor) : ICurrentUserService
    {
        private ClaimsPrincipal? User => accessor.HttpContext?.User;

        public string? UserId => User?.FindFirstValue(ClaimTypes.NameIdentifier);

        public int? ManagedHotelId =>
            int.TryParse(User?.FindFirstValue(AppClaimTypes.HotelId), out var id) ? id : null;

        public bool IsInRole(string role) => User?.IsInRole(role) ?? false;

        public string? IpAddress => accessor.HttpContext?.Connection.RemoteIpAddress?.ToString();
    }
}
```

**`HotelManagement.Application/Contracts/Persistence/IUnitOfWork.cs`** (new)

```csharp
using System.Data;

namespace HotelManagement.Application.Contracts.Persistence
{
    public interface IUnitOfWork
    {
        Task<T> ExecuteInTransactionAsync<T>(
            Func<CancellationToken, Task<T>> operation,
            IsolationLevel isolationLevel = IsolationLevel.ReadCommitted,
            CancellationToken cancellationToken = default);
    }
}
```

**`HotelManagement.Infrastructure/Persistence/UnitOfWork.cs`** (new)

```csharp
using HotelManagement.Application.Contracts.Persistence;
using HotelManagement.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using System.Data;

namespace HotelManagement.Infrastructure.Persistence
{
    public class UnitOfWork(AppDbContext context) : IUnitOfWork
    {
        public Task<T> ExecuteInTransactionAsync<T>(
            Func<CancellationToken, Task<T>> operation,
            IsolationLevel isolationLevel = IsolationLevel.ReadCommitted,
            CancellationToken cancellationToken = default)
        {
            // EnableRetryOnFailure is on, so user-initiated transactions must run through the execution strategy.
            var strategy = context.Database.CreateExecutionStrategy();
            var attempt = 0;

            return strategy.ExecuteAsync(async ct =>
            {
                // On a transient-failure retry, discard entities tracked by the failed attempt.
                if (attempt++ > 0) context.ChangeTracker.Clear();

                await using var transaction = await context.Database.BeginTransactionAsync(isolationLevel, ct);
                var result = await operation(ct);
                await transaction.CommitAsync(ct);
                return result;
            }, cancellationToken);
        }
    }
}
```

> Any exception thrown inside `operation` (e.g. `NotAllowedException`) disposes the transaction without committing, so EF rolls it back. Business exceptions are not transient and are never retried.

---

### Item 1 — Missing Authorization & Ownership Checks (`ReservationController`)

**Root cause.** `ReservationController` has no class-level `[Authorize]`. Five actions are anonymous: `GetReservation` (l.33), `GetReservationsOfHotel` (l.48), `GetAllReservationsOfGuest` (l.87), `UpdateReservation` (l.104) and `DeleteReservation` (l.119).

- An unauthenticated caller can read, modify or cancel **any** reservation by iterating `reservationId`. This is a classic IDOR.
- `GetAllReservationsOfGuest` runs with `guestId == null`, so `rs.GuestId == null` matches nothing. That hides the problem but is still wrong.
- `ReservationService` never compares `Reservation.GuestId` with the caller.

**Fix strategy.**
1. Put `[Authorize]` at the controller level so no endpoint is anonymous by default.
2. Keep role gates on the attributes.
3. Enforce **ownership inside the service**. The route does not carry `hotelId` for single-reservation endpoints, so a route-based policy cannot decide. The service loads the reservation together with its rooms' `HotelId` and checks:
   - **Admin:** any reservation.
   - **Manager:** reservations whose room belongs to their `hotel_id`.
   - **Guest:** only reservations where `GuestId == currentUser.UserId`.
4. Return **404** (not 403) when the caller doesn't own the resource, so attackers cannot probe which ids exist.

**`ReservationController.cs`** (replacement)

```csharp
using HotelManagement.Application.Common;
using HotelManagement.Application.Contracts.Service;
using HotelManagement.Application.Models.Common;
using HotelManagement.Application.Models.Reservation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Net;
using System.Security.Claims;

namespace HotelManagement.API.Controllers
{
    [ApiController]
    [Authorize]
    [Route("api/hotels")]
    public class ReservationController(IReservationService reservationService) : ControllerBase
    {
        [Authorize(Roles = AppRoles.Guest)]
        [HttpPost("{hotelId}/reservations")]
        public async Task<IActionResult> CreateReservation([FromRoute] int hotelId, [FromBody] ReservationForCreatingDto model)
        {
            var guestId = User.FindFirstValue(ClaimTypes.NameIdentifier);

            var newReservation = await reservationService.CreateReservationAsync(hotelId, model, guestId);
            var resp = new CommonResponse()
            {
                Message = CommonResponseMessage.SuccessMessage,
                IsSuccess = true,
                HttpStatusCode = Convert.ToInt32(HttpStatusCode.Created),
                Result = newReservation
            };

            return StatusCode(resp.HttpStatusCode, resp);
        }

        // Any authenticated role; ownership is enforced in ReservationService.
        [HttpGet("reservations/{reservationId}")]
        public async Task<IActionResult> GetReservation([FromRoute] int reservationId)
        {
            var reservation = await reservationService.GetReservationAsync(reservationId);
            var resp = new CommonResponse()
            {
                Message = CommonResponseMessage.SuccessMessage,
                IsSuccess = true,
                HttpStatusCode = Convert.ToInt32(HttpStatusCode.OK),
                Result = reservation
            };

            return StatusCode(resp.HttpStatusCode, resp);
        }

        // Admin: any hotel. Manager: only the hotel in their hotel_id claim (see Item 4).
        [Authorize(Policy = AppPolicies.HotelScope)]
        [HttpGet("{hotelId}/reservations/get")]
        public async Task<IActionResult> GetReservationsOfHotel([FromRoute] int hotelId, [FromQuery] PagedRequestDto parameters)
        {
            var reservations = await reservationService.GetReservationsOfHotelAsync(hotelId, parameters);
            var resp = new CommonResponse()
            {
                Message = CommonResponseMessage.SuccessMessage,
                IsSuccess = true,
                HttpStatusCode = Convert.ToInt32(HttpStatusCode.OK),
                Result = reservations
            };

            return StatusCode(resp.HttpStatusCode, resp);
        }

        [Authorize(Roles = AppRoles.Guest)]
        [HttpGet("reservations/search")]
        public async Task<IActionResult> GetReservationsBySearch(
            [FromQuery] PagedRequestDto parameters,
            [FromQuery] int? roomId,
            [FromQuery] int? hotelId,
            [FromQuery] bool? active,
            [FromQuery] DateTime? date)
        {
            var guestId = User.FindFirstValue(ClaimTypes.NameIdentifier);

            // Item 6: named arguments — the service signature is (parameters, hotelId, guestId, roomId, active, date).
            var reservations = await reservationService.GetReservationsBySearchParamsAsync(
                parameters,
                hotelId: hotelId,
                guestId: guestId,
                roomId: roomId,
                active: active,
                date: date);

            var resp = new CommonResponse()
            {
                Message = CommonResponseMessage.SuccessMessage,
                IsSuccess = true,
                HttpStatusCode = Convert.ToInt32(HttpStatusCode.OK),
                Result = reservations
            };

            return StatusCode(resp.HttpStatusCode, resp);
        }

        [Authorize(Roles = AppRoles.Guest)]
        [HttpGet("reservations/get-all-of-guest")]
        public async Task<IActionResult> GetAllReservationsOfGuest([FromQuery] PagedRequestDto parameters)
        {
            var guestId = User.FindFirstValue(ClaimTypes.NameIdentifier);

            var reservations = await reservationService.GetAllReservationsOfGuestAsync(guestId, parameters);
            var resp = new CommonResponse()
            {
                Message = CommonResponseMessage.SuccessMessage,
                IsSuccess = true,
                HttpStatusCode = Convert.ToInt32(HttpStatusCode.OK),
                Result = reservations
            };

            return StatusCode(resp.HttpStatusCode, resp);
        }

        [HttpPatch("reservations/{reservationId}/update")]
        public async Task<IActionResult> UpdateReservation([FromRoute] int reservationId, [FromBody] ReservationForUpdatingDto model)
        {
            var res = await reservationService.UpdateReservationAsync(reservationId, model);
            var resp = new CommonResponse()
            {
                Message = CommonResponseMessage.SuccessMessage,
                IsSuccess = true,
                HttpStatusCode = Convert.ToInt32(HttpStatusCode.OK),
                Result = res
            };

            return StatusCode(resp.HttpStatusCode, resp);
        }

        [HttpDelete("reservations/{reservationId}/remove")]
        public async Task<IActionResult> DeleteReservation([FromRoute] int reservationId)
        {
            var res = await reservationService.DeleteReservationAsync(reservationId);
            var resp = new CommonResponse()
            {
                Message = CommonResponseMessage.SuccessMessage,
                IsSuccess = true,
                HttpStatusCode = Convert.ToInt32(HttpStatusCode.OK),
                Result = res
            };

            return StatusCode(resp.HttpStatusCode, resp);
        }
    }
}
```

**`ReservationService.cs`** (ownership parts; the full class with items 2, 7, 11 and 14 merged is in [Appendix A](#appendix-a--full-reservationservicecs-items-1-2-7-11-14))

```csharp
public async Task<ReservationForGettingDto> GetReservationAsync(int reservationId)
{
    if (reservationId <= 0) throw new BadRequestException("Reservation Id cannot be less than or equal to 0");

    var reservation = await GetReservationWithRoomsAsync(reservationId);
    EnsureCanAccess(reservation);

    return mapper.Map<ReservationForGettingDto>(reservation);
}

public async Task<int> DeleteReservationAsync(int reservationId)
{
    if (reservationId <= 0) throw new BadRequestException("ReservationId cannot be less than or equal to 0");

    var reservation = await GetReservationWithRoomsAsync(reservationId);
    EnsureCanAccess(reservation);

    if (currentUser.IsInRole(AppRoles.Guest) && reservation.CheckInDate <= DateTime.UtcNow)
        throw new NotAllowedException("A reservation that has already started cannot be cancelled");

    reservationRepo.Remove(reservation);
    return await reservationRepo.SaveAsync();
}

//Private Helpers
private async Task<Reservation> GetReservationWithRoomsAsync(int reservationId)
{
    var reservation = await reservationRepo.GetAsync(
        filter: rs => rs.Id == reservationId,
        include: q => q.Include(rs => rs.ReservationRooms).ThenInclude(rr => rr.Room));

    return reservation ?? throw new NotFoundException($"Reservation with the Id {reservationId} not found");
}

private void EnsureCanAccess(Reservation reservation)
{
    if (currentUser.IsInRole(AppRoles.Admin)) return;

    if (currentUser.IsInRole(AppRoles.Manager) &&
        currentUser.ManagedHotelId is int hotelId &&
        reservation.ReservationRooms.Any(rr => rr.Room.HotelId == hotelId))
        return;

    if (currentUser.IsInRole(AppRoles.Guest) &&
        currentUser.UserId is not null &&
        reservation.GuestId == currentUser.UserId)
        return;

    // 404 instead of 403 so callers cannot probe which reservation ids exist.
    throw new NotFoundException($"Reservation with the Id {reservation.Id} not found");
}
```

**`Program.cs`** registrations:

```csharp
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUserService, CurrentUserService>();
builder.Services.AddScoped<IUnitOfWork, UnitOfWork>();
```

---

### Item 2 — Double-Booking Race Condition (`ReservationService.CreateReservationAsync`)

**Root cause.** Lines 25–48 follow a *check-then-act* pattern under SQL Server's default READ COMMITTED isolation:

1. `GetAsync(...)` reads conflicting reservations. Shared locks are released immediately.
2. `AddAsync(reservation)` + `SaveAsync()` runs as transaction #1.
3. `AddAsync(reservationRoom)` + `SaveAsync()` runs as transaction #2.

Two concurrent requests can both pass step 1 before either reaches step 2, which creates two overlapping reservations for the same room. In addition, if step 3 fails, an orphan `Reservation` without any room remains, and that row blocks nothing in later overlap checks.

SQL Server cannot express "no overlapping date ranges per room" as a unique constraint, so the invariant has to be protected by **locking**.

**Fix strategy (pessimistic lock, smallest blast radius).**
- Open a transaction through `IUnitOfWork`, which respects the retry execution strategy.
- Take an **update + range lock on the single `Rooms` row** (`UPDLOCK, ROWLOCK, HOLDLOCK`). Every booking or update attempt for the same room now serializes on that row until commit. Bookings for other rooms are unaffected.
- Run the overlap check and the insert inside the lock, and insert `Reservation` + `ReservationRoom` as **one graph with one `SaveChanges`**.
- `UPDLOCK` is compatible with plain readers, so room listing and search queries are not blocked.

Alternatives considered:
- *SERIALIZABLE on the overlap query* also works, but it takes key-range locks on `ReservationRooms` and produces deadlocks (error 1205) under load.
- *A rowversion concurrency token on `Room`* requires touching the row on every booking. The lock achieves the same thing without a schema change.

**`IRoomRepository.cs`**

```csharp
using HotelManagement.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace HotelManagement.Application.Contracts.Persistence
{
    public interface IRoomRepository : IRepositoryBase<Room, DbContext>
    {
        /// <summary>
        /// Takes an update lock on the room row for the remainder of the current transaction.
        /// Returns false when the room does not exist in the given hotel.
        /// </summary>
        Task<bool> LockForBookingAsync(int hotelId, int roomId, CancellationToken cancellationToken = default);
    }
}
```

**`RoomRepository.cs`**

```csharp
using HotelManagement.Application.Contracts.Persistence;
using HotelManagement.Domain.Entities;
using HotelManagement.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace HotelManagement.Infrastructure.Persistence
{
    public class RoomRepository : RepositoryBase<Room, AppDbContext>, IRoomRepository
    {
        private readonly AppDbContext _context;

        public RoomRepository(AppDbContext options) : base(options)
        {
            _context = options;
        }

        public async Task<bool> LockForBookingAsync(int hotelId, int roomId, CancellationToken cancellationToken = default)
        {
            if (_context.Database.CurrentTransaction is null)
                throw new InvalidOperationException("LockForBookingAsync must be called inside a transaction");

            // Interpolated values are sent as SQL parameters (FormattableString), not concatenated.
            // Drop "AND [IsDeleted] = 0" if soft deletes (Item 8) are not adopted.
            var ids = await _context.Database
                .SqlQuery<int>($"""
                    SELECT [Id] AS [Value]
                    FROM [Rooms] WITH (UPDLOCK, ROWLOCK, HOLDLOCK)
                    WHERE [Id] = {roomId} AND [HotelId] = {hotelId} AND [IsDeleted] = 0
                    """)
                .ToListAsync(cancellationToken);

            return ids.Count == 1;
        }
    }
}
```

**`ReservationService.CreateReservationAsync`** (replacement)

```csharp
public async Task<int> CreateReservationAsync(int hotelId, ReservationForCreatingDto model, string guestId)
{
    if (hotelId <= 0) throw new BadRequestException("HotelId cannot be less than or equal to 0");
    if (model is null) throw new BadRequestException("Request model cannot be null");
    if (model.RoomId <= 0) throw new BadRequestException("RoomId cannot be less than or equal to 0");
    if (string.IsNullOrWhiteSpace(guestId)) throw new UnauthorizedException("Guest identity is missing");
    ValidateStayDates(model.CheckInDate, model.CheckOutDate);

    return await unitOfWork.ExecuteInTransactionAsync(async ct =>
    {
        // Serializes all booking attempts for this room until commit/rollback.
        if (!await roomRepo.LockForBookingAsync(hotelId, model.RoomId, ct))
            throw new NotFoundException($"Room with the Id {model.RoomId} not found");

        if (await HasOverlappingReservationAsync(model.RoomId, model.CheckInDate, model.CheckOutDate))
            throw new NotAllowedException("The room is already reserved for the requested dates");

        var reservation = mapper.Map<Reservation>(model);
        reservation.GuestId = guestId;
        reservation.ReservationRooms = [new ReservationRoom { RoomId = model.RoomId }];

        // One SaveChanges: Reservation + ReservationRoom are inserted atomically.
        await reservationRepo.AddAsync(reservation);
        await reservationRepo.SaveAsync(ct);

        return reservation.Id;
    });
}

private Task<bool> HasOverlappingReservationAsync(int roomId, DateTime checkIn, DateTime checkOut, int? excludeReservationId = null) =>
    reservationRepo.ExistsAsync(rs =>
        (excludeReservationId == null || rs.Id != excludeReservationId) &&
        rs.ReservationRooms.Any(rr => rr.RoomId == roomId) &&
        rs.CheckInDate < checkOut &&
        rs.CheckOutDate > checkIn);
```

> **Behavior change:** the method now returns the new **reservation id**. Previously it returned the affected-row count of the second `SaveChanges`, which was always `1`. The controller already puts the value in `Result`, so the frontend gets a usable id.
>
> **Recommended index** to keep the overlap check and the lock cheap:
> `builder.Entity<ReservationRoom>().HasIndex(rr => rr.RoomId);`. The composite PK is `(ReservationId, RoomId)`, so lookups by `RoomId` alone currently scan.

**Verification:** an integration test that fires 20 parallel `POST /api/hotels/1/reservations` requests with identical dates must yield exactly **one** `201` and nineteen `403` responses.

---

### Item 3 — Hard-Coded Admin Password (`DataSeeder.SeedAdminAsync`)

**Root cause.** `DataSeeder.cs:78-80` declares the admin e-mail and **plain-text password** as `const string`. The method also embeds personal data (name, personal number, phone) at lines 101–109. Because this file is committed and pushed to GHCR-built images, anyone with repository or image access can log in as **Admin** on every environment the seeder ran in.

> ⚠️ **Immediate action, independent of the code fix.**
> 1. **Rotate the admin password now** on every deployed database. The seeder only *creates* the user when it is missing, so a code change alone will not replace the leaked password.
> 2. Treat the value as compromised forever: it remains in git history. If the repository is or was public, rewrite history (`git filter-repo`) *in addition to* rotating, never instead of it.
> 3. Review `RefreshTokens` for the admin user and revoke them all.

**`HotelManagement.Infrastructure/Data/AdminSeedOptions.cs`** (new)

```csharp
namespace HotelManagement.Infrastructure.Data
{
    public sealed class AdminSeedOptions
    {
        public const string SectionName = "AdminSeed";

        public string? Email { get; init; }
        public string? Password { get; init; }
        public string FirstName { get; init; } = "System";
        public string? LastName { get; init; } = "Administrator";
        public string? PersonalNumber { get; init; }
        public string? PhoneNumber { get; init; }

        public bool IsConfigured =>
            !string.IsNullOrWhiteSpace(Email) &&
            !string.IsNullOrWhiteSpace(Password) &&
            !string.IsNullOrWhiteSpace(PersonalNumber);
    }
}
```

**`DataSeeder.SeedAdminAsync`** (replacement). Configuration binding happens in `Program.cs` (Web SDK), so `Infrastructure` takes no new package dependency.

```csharp
public static async Task SeedAdminAsync(IServiceProvider services, AdminSeedOptions? options)
{
    var logger = services.GetRequiredService<ILoggerFactory>().CreateLogger(nameof(DataSeeder));

    if (options is null || !options.IsConfigured)
    {
        logger.LogWarning("Admin seeding skipped: '{Section}' configuration is missing or incomplete", AdminSeedOptions.SectionName);
        return;
    }

    var userManager = services.GetRequiredService<UserManager<AppUser>>();
    var roleManager = services.GetRequiredService<RoleManager<IdentityRole>>();

    const string roleName = "Admin";

    if (!await roleManager.RoleExistsAsync(roleName))
    {
        var roleResult = await roleManager.CreateAsync(new IdentityRole(roleName));

        if (!roleResult.Succeeded)
            throw new Exception(string.Join("; ", roleResult.Errors.Select(x => x.Description)));
    }

    var admin = await userManager.FindByEmailAsync(options.Email!);

    if (admin == null)
    {
        admin = new AppUser
        {
            UserName = options.Email,
            Email = options.Email,
            EmailConfirmed = true,
            LockoutEnabled = true, // Item 10: admins are the most valuable brute-force target.
            FirstName = options.FirstName,
            LastName = options.LastName,
            PersonalNumber = options.PersonalNumber!,
            PhoneNumber = options.PhoneNumber
        };

        // UserManager normalizes UserName/Email itself and validates the password against the Identity policy.
        var userResult = await userManager.CreateAsync(admin, options.Password!);

        if (!userResult.Succeeded)
            throw new Exception(string.Join("; ", userResult.Errors.Select(x => x.Description)));

        logger.LogInformation("Seeded admin user {Email}", options.Email);
    }

    if (!await userManager.IsInRoleAsync(admin, roleName))
    {
        var roleResult = await userManager.AddToRoleAsync(admin, roleName);

        if (!roleResult.Succeeded)
            throw new Exception(string.Join("; ", roleResult.Errors.Select(x => x.Description)));
    }
}
```

Add `using Microsoft.Extensions.Logging;` to `DataSeeder.cs`.

**`Program.cs`**

```csharp
var adminSeed = builder.Configuration.GetSection(AdminSeedOptions.SectionName).Get<AdminSeedOptions>();
// ...
await DataSeeder.SeedAdminAsync(scope.ServiceProvider, adminSeed);
```

**Configuration sources (never commit values):**

- `appsettings.json`: add an empty placeholder section only.
  ```json
  "AdminSeed": { "Email": "", "Password": "", "FirstName": "", "LastName": "", "PersonalNumber": "", "PhoneNumber": "" }
  ```
- **Development:** User Secrets. The API project already has a `UserSecretsId`.
  ```bash
  dotnet user-secrets set "AdminSeed:Email" "admin@example.com" --project HotelManagement.API
  dotnet user-secrets set "AdminSeed:Password" "<strong-unique-password>" --project HotelManagement.API
  dotnet user-secrets set "AdminSeed:PersonalNumber" "<value>" --project HotelManagement.API
  ```
- **Production:** environment variables through `docker-compose.yml` → `.env` → GitHub Actions secrets, using the same mechanism already used for `JWT__Secret`:
  ```yaml
  # docker-compose.yml → hotelmanagement-api.environment
  - AdminSeed__Email=${ADMIN_EMAIL}
  - AdminSeed__Password=${ADMIN_PASSWORD}
  - AdminSeed__PersonalNumber=${ADMIN_PERSONAL_NUMBER}
  ```
  ```yaml
  # .github/workflows/deploy.yml → the heredoc that writes .env
  ADMIN_EMAIL=${{ secrets.ADMIN_EMAIL }}
  ADMIN_PASSWORD=${{ secrets.ADMIN_PASSWORD }}
  ADMIN_PERSONAL_NUMBER=${{ secrets.ADMIN_PERSONAL_NUMBER }}
  ```
  After first boot, remove `ADMIN_PASSWORD` from the environment. The seeder is idempotent and does not need it again.

---

### Item 4 — Unrestricted Manager Access Across Hotels (`HotelController`, `RoomController`)

**Root cause.** The authorization attributes only check the **role** (`[Authorize(Roles = "Manager, Admin")]`).

- A manager assigned to hotel 1 can call `PATCH /api/hotels/update-hotel/2`, or create, update and delete rooms in any hotel.
- The JWT carries no hotel identifier (`JwtTokenGenerator.GenerateAccessToken` emits only `sub`, `email`, `jti` and roles), so nothing can compare the caller's hotel with the route.
- `GET {hotelId}/get-with-manager` is fully anonymous and returns manager PII.

**Fix strategy.**
1. Emit a `hotel_id` claim for managers when issuing tokens.
2. Add a **`HotelScope` authorization policy**. Admins always pass. Managers pass only if the `{hotelId}` route value equals their `hotel_id` claim. Everyone else fails.
3. Apply the policy to every hotel-scoped write endpoint and to manager-only reads.

**`JwtTokenGenerator.GenerateAccessToken`** (add after the roles line)

```csharp
claims.AddRange(roles.Select(r => new Claim(ClaimTypes.Role, r)));

if (roles.Contains(AppRoles.Manager) && user.HotelId.HasValue)
    claims.Add(new Claim(AppClaimTypes.HotelId, user.HotelId.Value.ToString()));
```

> Access tokens live 15 minutes (`JWT:AccessTokenExpiryMinutes`). If a manager is reassigned or deleted, the old claim stays valid for at most that window. To make reassignment immediate, revoke the manager's refresh tokens in `DeleteManagerAsync` and on reassignment.

**`HotelManagement.API/Authorization/HotelScopeRequirement.cs`** (new)

```csharp
using HotelManagement.Application.Common;
using Microsoft.AspNetCore.Authorization;
using System.Globalization;

namespace HotelManagement.API.Authorization
{
    public sealed class HotelScopeRequirement : IAuthorizationRequirement
    {
    }

    public sealed class HotelScopeHandler : AuthorizationHandler<HotelScopeRequirement>
    {
        private const string HotelIdRouteKey = "hotelId";

        protected override Task HandleRequirementAsync(AuthorizationHandlerContext context, HotelScopeRequirement requirement)
        {
            if (context.User.IsInRole(AppRoles.Admin))
            {
                context.Succeed(requirement);
                return Task.CompletedTask;
            }

            if (!context.User.IsInRole(AppRoles.Manager) || context.Resource is not HttpContext httpContext)
                return Task.CompletedTask;

            var routeValue = httpContext.GetRouteValue(HotelIdRouteKey)?.ToString();
            var claimValue = context.User.FindFirst(AppClaimTypes.HotelId)?.Value;

            if (int.TryParse(routeValue, NumberStyles.None, CultureInfo.InvariantCulture, out var routeHotelId) &&
                int.TryParse(claimValue, NumberStyles.None, CultureInfo.InvariantCulture, out var managerHotelId) &&
                routeHotelId == managerHotelId)
            {
                context.Succeed(requirement);
            }

            return Task.CompletedTask;
        }
    }
}
```

**`Program.cs`**

```csharp
builder.Services.AddSingleton<IAuthorizationHandler, HotelScopeHandler>();
builder.Services.AddAuthorizationBuilder()
    .AddPolicy(AppPolicies.HotelScope, policy => policy
        .RequireAuthenticatedUser()
        .RequireRole(AppRoles.Admin, AppRoles.Manager)
        .AddRequirements(new HotelScopeRequirement()));
```

**Controller changes.** All affected routes already use the `{hotelId}` token, so no route changes are needed.

```csharp
// HotelController
[Authorize(Policy = AppPolicies.HotelScope)]
[HttpGet("{hotelId}/get-with-manager")]
public async Task<IActionResult> GetHotelWithManager([FromRoute] int hotelId) { /* unchanged body */ }

[Authorize(Policy = AppPolicies.HotelScope)]
[HttpPatch("update-hotel/{hotelId}")]
public async Task<IActionResult> UpdateHotel([FromRoute] int hotelId, [FromForm] HotelForUpdatingDto model, [FromQuery] int? imageId) { /* unchanged body */ }

// RoomController
[Authorize(Policy = AppPolicies.HotelScope)]
[HttpPost("{hotelId}/rooms/create-new-room")]
public async Task<IActionResult> CreateRoom([FromRoute] int hotelId, [FromForm] RoomForCreatingDto model) { /* unchanged body */ }

[Authorize(Policy = AppPolicies.HotelScope)]
[HttpPatch("{hotelId}/rooms/{roomId}/update")]
public async Task<IActionResult> UpdateRoom([FromRoute] int hotelId, [FromRoute] int roomId, [FromForm] RoomForUpdatingDto model, [FromQuery] int? imageId) { /* unchanged body */ }

[Authorize(Policy = AppPolicies.HotelScope)]
[HttpDelete("{hotelId}/rooms/{roomId}/remove")]
public async Task<IActionResult> DeleteRoom([FromRoute] int hotelId, [FromRoute] int roomId) { /* unchanged body */ }
```

> `RoomService.UpdateRoomAsync` and `DeleteRoomAsync` already filter on `r.Id == roomId && r.HotelId == hotelId`, so a manager cannot reach another hotel's room by pairing their own `hotelId` with a foreign `roomId`.
>
> `RoomService.CreateNewRoomAsync` does **not** verify that the hotel exists. With the policy in place, a manager can only target their own hotel, but an admin can still create rooms for a non-existent `hotelId` and get an FK error (500). Add `if (!await hotelRepo.ExistsAsync(h => h.Id == hotelId)) throw new NotFoundException(...)`.
>
> Policy failures return an empty `403` body rather than a `CommonResponse`. For consistent envelopes, implement `IAuthorizationMiddlewareResultHandler` and write a `CommonResponse` for `Forbidden`/`Challenged` results.

---

## 2. Medium Severity Solutions

### Item 5 — Inverted Guest Deletion Guard (`AuthService.DeleteGuestAsync`)

**Root cause.** Lines 249–253 have two problems:

```csharp
var result = await reservationService.HasActiveOrUpcomingReservations(guestId);
if (result == false) throw new NotFoundException($"... doesnt have any reservations");
return 1;
```

1. The guard is inverted. It **blocks** guests with *no* active reservations, which are exactly the ones that should be deletable, and lets through guests with active bookings.
2. When the guard passes, the method returns `1` **without deleting anything**. `userManager.DeleteAsync` is never called.

Line 243 also dereferences `guest` inside the `null` branch (see Item 11).

**Fix**

```csharp
public async Task<int> DeleteGuestAsync(string guestId)
{
    if (string.IsNullOrWhiteSpace(guestId)) throw new BadRequestException("GuestId cannot be null");

    var guest = await userManager.FindByIdAsync(guestId);

    if (guest is null) throw new NotFoundException($"Guest with the Id {guestId} not found");

    var roles = await userManager.GetRolesAsync(guest);

    if (!roles.Contains(_guestRole)) throw new NotAllowedException("The specified user is not a Guest");

    if (await reservationService.HasActiveOrUpcomingReservations(guestId))
        throw new NotAllowedException($"The guest '{guest.FirstName} {guest.LastName}' has active or upcoming reservations and cannot be deleted");

    var result = await userManager.DeleteAsync(guest);

    if (!result.Succeeded) throw new BadRequestException(result.Errors.First().Description);

    return 1;
}
```

> **Data retention note.** `Reservation.Guest` is configured with `OnDelete(Cascade)` (see `AppDbContextModelSnapshot.cs:514-517`), so deleting a guest also deletes their **past** reservations and their `ReservationRooms`. If booking history must be kept for accounting or audit, choose one of these instead of hard deleting:
> - anonymize the user (`FirstName = "Deleted"`, scrub `Email`/`PhoneNumber`/`PersonalNumber`, `LockoutEnd = DateTimeOffset.MaxValue`), or
> - change the FK to `DeleteBehavior.Restrict` and soft-delete users.

### Item 6 — Swapped Parameter Arguments (`ReservationController.GetReservationsBySearch`)

**Root cause.** `ReservationController.cs:74` calls:

```csharp
reservationService.GetReservationsBySearchParamsAsync(parameters, roomId, guestId, hotelId, active, date);
```

The interface signature is `(PagedRequestDto parameters, int? hotelId, string? guestId, int? roomId, bool? active, DateTime? date)`. Because `roomId` and `hotelId` are both `int?`, the compiler cannot catch the swap. `?roomId=5` therefore filters by *hotel* 5, and `?hotelId=2` filters by *room* 2.

**Fix.** Use named arguments, which are immune to future reordering. This is already included in the Item 1 controller listing.

```csharp
var reservations = await reservationService.GetReservationsBySearchParamsAsync(
    parameters,
    hotelId: hotelId,
    guestId: guestId,
    roomId: roomId,
    active: active,
    date: date);
```

> Regression test: seed reservation R in room 3 of hotel 1. `GET reservations/search?roomId=3` must return R, and `?hotelId=3` must not.

### Item 7 — Bypassed Validation on Reservation Updates (`ReservationService.UpdateReservationAsync`)

**Root cause.** Lines 129–142 map the DTO straight onto the entity. As a result, a caller can:
- set `CheckOutDate <= CheckInDate`,
- move a booking into the past,
- move it onto dates already booked by another guest, because there is no overlap check. That is a second path to double booking.
- edit a reservation that already started or finished.

`CreateReservationAsync` also never checks `CheckInDate >= today`.

**Fix.** Share one date validator between create and update. Run the overlap check, *excluding the reservation itself*, under the same room lock as Item 2.

```csharp
public async Task<int> UpdateReservationAsync(int reservationId, ReservationForUpdatingDto model)
{
    if (reservationId <= 0) throw new BadRequestException("ReservationId cannot be less than or equal to 0");
    if (model is null) throw new BadRequestException("Request model cannot be null");
    ValidateStayDates(model.CheckInDate, model.CheckOutDate);

    return await unitOfWork.ExecuteInTransactionAsync(async ct =>
    {
        var reservation = await GetReservationWithRoomsAsync(reservationId);
        EnsureCanAccess(reservation);

        if (reservation.CheckInDate <= DateTime.UtcNow)
            throw new NotAllowedException("A reservation that has already started cannot be modified");

        foreach (var reservationRoom in reservation.ReservationRooms)
        {
            await roomRepo.LockForBookingAsync(reservationRoom.Room.HotelId, reservationRoom.RoomId, ct);

            if (await HasOverlappingReservationAsync(reservationRoom.RoomId, model.CheckInDate, model.CheckOutDate, reservation.Id))
                throw new NotAllowedException("The room is already reserved for the requested dates");
        }

        mapper.Map(model, reservation);

        // The entity is already tracked; calling Update() here would also mark the included Room graph as Modified.
        return await reservationRepo.SaveAsync(ct);
    });
}

//Private Helpers
private static void ValidateStayDates(DateTime checkIn, DateTime checkOut)
{
    if (checkIn == default || checkOut == default)
        throw new BadRequestException("Check-in and check-out dates are required");

    if (checkIn >= checkOut)
        throw new BadRequestException("Check-in date must be before check-out date");

    if (checkIn.Date < DateTime.UtcNow.Date)
        throw new BadRequestException("Check-in date cannot be in the past");

    if ((checkOut - checkIn).TotalDays > 90)
        throw new BadRequestException("A reservation cannot exceed 90 nights");
}
```

> The 90-night cap is a sensible default for an unbounded input; adjust or remove it to match business rules. `ReservationForUpdatingDto` uses non-nullable `DateTime`, so omitted fields bind to `default(DateTime)`. The first guard rejects that explicitly instead of silently writing `0001-01-01`.

### Item 8 — FK Violation on Room Deletion (`RoomService.DeleteRoomAsync`)

**Root cause.** `AppDbContext.cs:28-32` configures `ReservationRoom → Room` with `DeleteBehavior.NoAction`.

- `DeleteRoomAsync` blocks deletion only for active or upcoming reservations, then calls `roomRepo.Remove(room)`.
- If the room has **any past** reservation, SQL Server rejects the `DELETE` with error 547 (FK conflict). That surfaces as an unhandled `DbUpdateException`, i.e. a 500.
- Switching to `Cascade` would silently destroy booking history.
- Switching to `SetNull` is impossible, because `RoomId` is part of the composite PK `(ReservationId, RoomId)`.

**Fix: soft deletion.** Rooms (and hotels, see Item 12) are flagged as deleted and hidden by a global query filter. History keeps its FK target.

**`HotelManagement.Domain/Common/ISoftDeletable.cs`** (new)

```csharp
namespace HotelManagement.Domain.Common
{
    public interface ISoftDeletable
    {
        bool IsDeleted { get; set; }
        DateTimeOffset? DeletedAt { get; set; }
    }
}
```

**`Room.cs` / `Hotel.cs`** (add)

```csharp
public class Room : ISoftDeletable
{
    // ...existing members...
    public bool IsDeleted { get; set; }
    public DateTimeOffset? DeletedAt { get; set; }
}

public class Hotel : ISoftDeletable
{
    // ...existing members...
    public bool IsDeleted { get; set; }
    public DateTimeOffset? DeletedAt { get; set; }
}
```

**`AppDbContext.OnModelCreating`** (add)

```csharp
builder.Entity<Hotel>().HasQueryFilter(h => !h.IsDeleted);
builder.Entity<Room>().HasQueryFilter(r => !r.IsDeleted);

builder.Entity<ReservationRoom>().HasIndex(rr => rr.RoomId); // Item 2 index
```

**`RoomService.DeleteRoomAsync`** (replacement; includes Item 15 cleanup)

```csharp
public async Task<int> DeleteRoomAsync(int hotelId, int roomId)
{
    if (hotelId <= 0) throw new BadRequestException("Hotel Id cannot be less than or equal to 0");
    if (roomId <= 0) throw new BadRequestException("Room Id cannot be less than or equal to 0");

    var room = await roomRepo.GetAsync(
        filter: r => r.Id == roomId && r.HotelId == hotelId,
        include: r => r
            .Include(r => r.RoomImages)
            .Include(r => r.ReservationRooms)
                .ThenInclude(rr => rr.Reservation));

    if (room is null) throw new NotFoundException($"Room with the Id {roomId} not found");

    // Covers both "active" (check-in <= now < check-out) and "upcoming" (check-in > now).
    if (room.ReservationRooms.Any(rr => rr.Reservation.CheckOutDate > DateTime.UtcNow))
        throw new NotAllowedException("Room cannot be deleted because it has an active or upcoming reservation");

    var publicIds = room.RoomImages.Select(i => i.PublicId).ToList();

    room.IsDeleted = true;
    room.DeletedAt = DateTimeOffset.UtcNow;
    roomImageRepo.RemoveRange(room.RoomImages);

    var result = await roomRepo.SaveAsync();

    // Item 15: remote cleanup only after the DB commit succeeded.
    await cloudinaryService.DeleteImagesByPublicIdsAsync(publicIds);

    return result;
}
```

> **Side effects to be aware of:**
> - Queries automatically exclude deleted rooms: availability search, `GetRoomAsync`, booking (`LockForBookingAsync` checks `IsDeleted = 0` explicitly because raw SQL bypasses filters).
> - EF logs warning `10622` for required navigations to filtered entities (`ReservationRoom.Room`, `RoomImage.Room`, `Room.RoomHotel`). Includes through those navigations use INNER JOINs, so reservation history rows for a deleted room disappear from `Include`-based queries. When admins need full history, use `.IgnoreQueryFilters()`.
> - EF Core 10 supports **named** filters (`HasQueryFilter("SoftDelete", ...)`), which let you ignore only the soft-delete filter later.

### Item 9 — Refresh Token Transport Flaw (`AuthController.RefreshToken`)

**Root cause.** `LoginUser` correctly writes the refresh token into an `HttpOnly; Secure; SameSite=Strict` cookie scoped to `/api/auth`. However, `RefreshToken` (l.110) expects the token as `[FromBody] string`. As a result:

- The SPA can never call it, because JavaScript cannot read an HttpOnly cookie.
- Any client that *can* call it must keep the refresh token in JS-accessible storage, which defeats the HttpOnly protection and exposes the long-lived credential to XSS.

**Fix**

```csharp
private const string RefreshTokenCookieName = "refreshToken";

[HttpPost("refresh-token")]
public async Task<IActionResult> RefreshToken()
{
    if (!Request.Cookies.TryGetValue(RefreshTokenCookieName, out var refreshToken) ||
        string.IsNullOrWhiteSpace(refreshToken))
        throw new UnauthorizedException("Refresh token is missing");

    var res = await authService.RefreshTokenAsync(refreshToken);

    // Rotation: the old token was revoked inside RefreshTokenAsync; the new one replaces the cookie.
    SetRefreshTokenCookie(res.RefreshToken);

    var resp = new CommonResponse()
    {
        Message = CommonResponseMessage.SuccessMessage,
        IsSuccess = true,
        HttpStatusCode = Convert.ToInt32(HttpStatusCode.OK),
        Result = res.AccessToken
    };

    return StatusCode(resp.HttpStatusCode, resp);
}
```

Use `RefreshTokenCookieName` in `LogoutUser` and `SetRefreshTokenCookie` as well. Add `using HotelManagement.Application.Exceptions;`.

**Recommended hardening in `AuthService.RefreshTokenAsync`: reuse detection.** Presenting an already-revoked token means the token was stolen or replayed, so all of the user's sessions are revoked.

```csharp
if (existing.IsRevoked)
{
    var (activeTokens, _) = await refreshTokenRepo.GetAllAsync(
        filter: rt => rt.UserId == existing.UserId && rt.RevokedAt == null);

    foreach (var token in activeTokens) token.RevokedAt = DateTimeOffset.UtcNow;
    await refreshTokenRepo.SaveAsync();

    throw new UnauthorizedException("Refresh token reuse detected; all sessions were revoked");
}
```

**Client and deployment notes** (no frontend files were changed):
- The SPA must send credentials: `fetch(url, { method: 'POST', credentials: 'include' })` or axios `withCredentials: true`. CORS already has `AllowCredentials()` for `http://localhost:5173`.
- `SameSite=Strict` works while the SPA and API are on the **same site** (localhost ports count as the same site). If production serves them from different registrable domains, switch to `SameSite=None; Secure` and add a CSRF defense, such as requiring a custom header like `X-Requested-With`, which forces a CORS preflight.
- Add the production frontend origin to the CORS policy through configuration.

### Item 10 — Ignored Identity Lockout (`AuthService.LoginAsync`)

**Root cause.**
- `LoginAsync` uses `userManager.CheckPasswordAsync` (l.76). It neither checks `IsLockedOutAsync` nor increments `AccessFailedCount`, so unlimited online password guessing is possible.
- `RegisterUserAsync` sets `LockoutEnabled = false` (l.310), and the seeded admin is created with `LockoutEnabled = false`.
- No `options.Lockout` thresholds are configured in `Program.cs`.
- The two error messages ("User ... not found" vs. "Username or Password is incorrect") also allow **account enumeration**.

**`Program.cs`** (inside `AddIdentity` options)

```csharp
options.Lockout.AllowedForNewUsers = true;
options.Lockout.MaxFailedAccessAttempts = 5;
options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
```

**`AuthService`**: inject `SignInManager<AppUser> signInManager`. `AddIdentity` already registers it; `CheckPasswordSignInAsync` issues no cookie, it only validates and updates lockout counters.

```csharp
private const string _invalidCredentials = "Username or Password is incorrect";

public async Task<LoginResponseDto> LoginAsync(LoginRequestDto loginRequestDto)
{
    if (loginRequestDto is null ||
        string.IsNullOrWhiteSpace(loginRequestDto.Email) ||
        string.IsNullOrWhiteSpace(loginRequestDto.Password))
        throw new BadRequestException("Email and password are required");

    var user = await userManager.FindByEmailAsync(loginRequestDto.Email.Trim());

    // Same message for unknown user and wrong password, to prevent account enumeration.
    if (user is null) throw new BadRequestException(_invalidCredentials);

    var result = await signInManager.CheckPasswordSignInAsync(user, loginRequestDto.Password, lockoutOnFailure: true);

    if (result.IsLockedOut)
        throw new UnauthorizedException("Account is temporarily locked due to multiple failed login attempts. Try again later");

    if (!result.Succeeded) throw new BadRequestException(_invalidCredentials);

    // Checked after the password so unconfirmed status isn't revealed to someone without the password.
    if (!user.EmailConfirmed)
        throw new UnauthorizedException("Unable to sign in with locked account. Check your email and activate account first");

    var roles = await userManager.GetRolesAsync(user);

    return await GenerateTokenPairAsync(user, roles);
}
```

**`RegisterUserAsync`**: change `user.LockoutEnabled = false;` to `user.LockoutEnabled = true;`. `ConfirmEmailAsync` already calls `SetLockoutEnabledAsync(user, true)`, which becomes a harmless no-op.

**Existing rows:** users created before the fix still have `LockoutEnabled = 0`. Add this to a migration:

```csharp
migrationBuilder.Sql("UPDATE [Users] SET [LockoutEnabled] = 1 WHERE [LockoutEnabled] = 0;");
```

> `Application.csproj` references `Microsoft.AspNetCore.Authentication.JwtBearer`, which brings in the `Microsoft.AspNetCore.App` framework, so `SignInManager<T>` resolves. If it ever stops resolving, add `<FrameworkReference Include="Microsoft.AspNetCore.App" />`.
>
> Also consider ASP.NET Core rate limiting (`AddRateLimiter` with a fixed-window policy on `login`, `forgot-password` and `confirm-email`). Lockout protects single accounts; rate limiting also protects against password spraying across many accounts.

---

## 3. Low Severity & Logic Fixes

### Item 11 — Null Dereferences in Not-Found Paths (`AuthService`, `ReservationService`)

**Root cause.** Several guards build the `NotFoundException` message from the object that was just found to be `null`. The `NullReferenceException` escapes the guard and `ErrorHandlingMiddleware` maps it to **500** instead of **404**.

| Location | Faulty line |
|----------|-------------|
| `AuthService.cs:52` | `throw new NotFoundException($"Manager '{manager.FirstName} {manager.LastName}' not found")` |
| `AuthService.cs:177` | `throw new NotFoundException($"User '{user.FirstName} {user.LastName}' Not Fount")` |
| `AuthService.cs:218` | `throw new NotFoundException($"Manager '{manager.FirstName} {manager.LastName}' Not Found")` |
| `AuthService.cs:243` | `throw new NotFoundException($"Guest '{guest.FirstName} {guest.LastName}' Not Found")` |
| `ReservationService.cs:137` | `throw new NotFoundException($"Reservation with the Id {reservation.Id} not found")` |

**Fix.** Build messages from the *input* identifier. The middleware already maps `NotFoundException` to a 404 `CommonResponse` envelope.

```csharp
// AuthService.RegisterManagerAsync
if (manager is null) throw new NotFoundException($"Manager with the Id {userId} not found");

// AuthService.ResetPasswordAsync
if (user is null) throw new NotFoundException("User not found");

// AuthService.DeleteManagerAsync
if (manager is null) throw new NotFoundException($"Manager with the Id {managerId} not found");

// AuthService.DeleteGuestAsync (see Item 5)
if (guest is null) throw new NotFoundException($"Guest with the Id {guestId} not found");

// ReservationService.UpdateReservationAsync — superseded by GetReservationWithRoomsAsync (Item 1), which uses reservationId
return reservation ?? throw new NotFoundException($"Reservation with the Id {reservationId} not found");
```

**Related null paths (same symptom, 500 instead of 401/404):**

- `AuthController.LogoutUser` (l.79) and `GetUser` (`GET api/auth/me`, l.157) have **no `[Authorize]`**. For anonymous callers `userId` is `null`, and `userManager.FindByIdAsync(null)` throws `ArgumentNullException`. Fix:
  ```csharp
  [Authorize]
  [HttpPost("logout")]
  public async Task<IActionResult> LogoutUser() { /* unchanged */ }

  [Authorize]
  [HttpGet("me")]
  public async Task<IActionResult> GetUser() { /* unchanged */ }
  ```
- `AuthService.ResetPasswordAsync` and `PasswordResetRequestAsync` return 404 for unknown e-mails, which enables account enumeration. Prefer a uniform `200` ("If the account exists, a code was sent").
- `RefreshTokenAsync`/`RevokeRefreshTokenAsync` with a `null` token: add `if (string.IsNullOrWhiteSpace(refreshToken)) throw new BadRequestException("Refresh token is required");`.

### Item 12 — Unreachable Hotel Deletion Guard (`HotelService.DeleteHotelAsync`)

**Root cause.** Lines 85–89:

```csharp
if (hotel.Rooms.Count != 0) throw ...;                       // (a)
if (hotel.Rooms.SelectMany(...).Any(rr => ... > UtcNow)) ... // (b)
```

If (a) passes, `Rooms` is empty, so (b) iterates an empty sequence and can never throw: it is dead code. If (a) fails, (b) is never reached. The intended "no active reservations" rule is never what blocks deletion. The method also eagerly loads **every reservation of every room** just to evaluate a predicate.

**Fix.** Evaluate the reservation rule first, as a single `EXISTS` query. Then soft-delete the hotel, cascading the soft delete to its rooms (Item 8), unassign its managers, and clean up images (Item 15).

`HotelService` gains `IReservationRepository reservationRepo` in its constructor.

```csharp
public async Task<int> DeleteHotelAsync(int hotelId)
{
    if (hotelId <= 0) throw new BadRequestException("HotelId cannot be less or equal to 0");

    var hotel = await hotelRepo.GetAsync(
        filter: h => h.Id == hotelId,
        include: h => h
            .Include(h => h.HotelImages)
            .Include(h => h.Managers)
            .Include(h => h.Rooms)
                .ThenInclude(r => r.RoomImages));

    if (hotel is null) throw new NotFoundException($"Hotel With the Id {hotelId} not found");

    var now = DateTime.UtcNow;
    var hasActiveOrUpcoming = await reservationRepo.ExistsAsync(rs =>
        rs.CheckOutDate > now &&
        rs.ReservationRooms.Any(rr => rr.Room.HotelId == hotelId));

    if (hasActiveOrUpcoming)
        throw new NotAllowedException("Hotel cannot be deleted while it has active or upcoming reservations");

    var deletedAt = DateTimeOffset.UtcNow;
    var publicIds = hotel.HotelImages.Select(i => i.PublicId)
        .Concat(hotel.Rooms.SelectMany(r => r.RoomImages).Select(i => i.PublicId))
        .ToList();

    foreach (var room in hotel.Rooms)
    {
        room.IsDeleted = true;
        room.DeletedAt = deletedAt;
        room.RoomImages.Clear();   // RoomImage → Room is a required relationship; orphans are deleted on save.
    }

    hotel.HotelImages.Clear();     // HotelImage → Hotel is required; orphans are deleted on save.
    foreach (var manager in hotel.Managers) manager.HotelId = null;

    hotel.IsDeleted = true;
    hotel.DeletedAt = deletedAt;

    var result = await hotelRepo.SaveAsync();

    await cloudinaryService.DeleteImagesByPublicIdsAsync(publicIds);

    return result;
}
```

> If the business rule really is "a hotel must have zero rooms before it can be deleted", keep that guard, but place it **after** the reservation check so both messages are reachable. The soft-delete version above is recommended because a hard `DELETE` on `Hotels` cascades to `Rooms` (`OnDelete(Cascade)`), and that would hit the same FK 547 error as Item 8 for rooms with past reservations.
>
> Unassigned managers keep a `hotel_id` claim until their access token expires (≤ 15 min). Every hotel query is filtered by `!IsDeleted`, so they can no longer affect anything.

### Item 13 — Unfiltered Availability Search (`RoomService.GetRoomsByPriceAndAvailabilityAsync`)

**Root cause.** `RoomForGettingBySearchDto.Date` is `DateTime?`. When it is omitted, the predicate becomes `CheckInDate <= NULL AND CheckOutDate > NULL`. In SQL that is `UNKNOWN`, so `NOT EXISTS(...)` is always true and every room is returned as "available", including rooms that are occupied right now. Also, `MinPrice > MaxPrice` is not validated.

**Fix.** Always evaluate occupancy against a concrete day window. If no date is given, use **today (UTC)**. The `[from, to)` window means a guest checking out on that day does not block the room, while a guest checking in on that day does.

```csharp
public async Task<PagedResponseDto<RoomListForGettingDto>> GetRoomsByPriceAndAvailabilityAsync(int hotelId, PagedRequestDto parameters, RoomForGettingBySearchDto searchParams)
{
    if (hotelId <= 0) throw new BadRequestException("HotelId cannot be less than or equal to 0");
    searchParams ??= new RoomForGettingBySearchDto();
    if (searchParams.MinPrice <= 0) throw new BadRequestException("MinPrice cannot be less than or equal to 0");
    if (searchParams.MaxPrice <= 0) throw new BadRequestException("MaxPrice cannot be less than or equal to 0");
    if (searchParams.MinPrice > searchParams.MaxPrice) throw new BadRequestException("MinPrice cannot be greater than MaxPrice");

    var from = (searchParams.Date ?? DateTime.UtcNow).Date;
    var to = from.AddDays(1);

    var rooms = await roomRepo.GetAllAsync(
        filter: r => r.HotelId == hotelId &&
                     (!searchParams.MinPrice.HasValue || r.Price >= searchParams.MinPrice.Value) &&
                     (!searchParams.MaxPrice.HasValue || r.Price <= searchParams.MaxPrice.Value) &&
                     !r.ReservationRooms.Any(rr => rr.Reservation.CheckInDate < to &&
                                                   rr.Reservation.CheckOutDate > from),
        orderBy: BuildOrderBy(parameters.SortBy),
        ascending: parameters.Ascending,
        pageNumber: parameters.PageNumber,
        pageSize: parameters.PageSize,
        includes: r => r.RoomImages);

    return MapToPagedResponse(rooms, parameters);
}
```

> **Optional extension:** add `DateTime? CheckOut` to the DTO and use `to = searchParams.CheckOut?.Date ?? from.AddDays(1)` to support multi-night availability searches with the same overlap predicate used for booking (Item 2).

### Item 14 — Sorting Key Typo & Unsupported Sort Keys (`ReservationService`, `HotelService`)

**Root cause.**
- `ReservationService.BuildOrderBy` (l.162) matches `"checjin"`, so `sortBy=checkin` silently falls back to ordering by `Id`.
- `PagedRequestDto.SortBy` defaults to `"name"`, but `HotelService.BuildOrderBy` has no `"name"` case. Every hotel list that uses the default is therefore ordered by `Id` instead of by name.

**Fix**

```csharp
// ReservationService
private static Expression<Func<Reservation, object>> BuildOrderBy(string sortBy)
{
    return sortBy?.ToLower() switch
    {
        "checkin" => rs => rs.CheckInDate,
        "checkout" => rs => rs.CheckOutDate,
        _ => rs => rs.Id
    };
}

// HotelService
private static Expression<Func<Hotel, object>> BuildOrderBy(string sortBy)
{
    return sortBy?.ToLower() switch
    {
        "name" => h => h.Name,
        "country" => h => h.Country,
        "city" => h => h.City,
        "rating" => h => h.Rating,
        _ => h => h.Id
    };
}
```

> Pagination with `Skip/Take` needs a deterministic order. When sorting by a non-unique column (`name`, `city`, `rating`), add `.ThenBy(x => x.Id)` in `RepositoryBase.GetAllAsync`. Otherwise rows with equal keys can repeat or vanish between pages.

### Item 15 — Orphaned Cloudinary Assets on Deletion (`HotelService`, `RoomService`)

**Root cause.**
- `DeleteHotelAsync` and `DeleteRoomAsync` remove database rows, and DB cascade deletes `HotelImages`/`RoomImages`, but they never call Cloudinary. The remote files stay forever: storage cost, plus publicly reachable URLs for content that was "deleted".
- The existing `DeleteHotelImageAsync(int imageId)` looks images up by DB id and removes them from the repo itself, so it can't be used once rows are cascade-deleted. It also runs *before* `SaveChanges`. If the save fails, the DB still references an asset that no longer exists.

**Fix.** Add a batch delete by `PublicId` and call it **after** the DB commit as best effort, logging failures. An orphaned remote file is a cheap, recoverable failure. A DB row pointing at a deleted file is a user-visible broken image.

**`ICloudinaryService.cs`** (add)

```csharp
Task DeleteImagesByPublicIdsAsync(IEnumerable<string> publicIds);
```

**`CloudinaryService.cs`** (add; inject `ILogger<CloudinaryService> logger` in the primary constructor)

```csharp
public async Task DeleteImagesByPublicIdsAsync(IEnumerable<string> publicIds)
{
    var ids = publicIds?
        .Where(id => !string.IsNullOrWhiteSpace(id))
        .Distinct()
        .ToList() ?? [];

    // The Cloudinary Admin API accepts at most 100 public ids per delete_resources call.
    foreach (var batch in ids.Chunk(100))
    {
        try
        {
            var result = await cloudinary.DeleteResourcesAsync(new DelResParams
            {
                PublicIds = batch.ToList(),
                ResourceType = ResourceType.Image
            });

            if (result.Error is not null)
                logger.LogWarning("Cloudinary cleanup failed for {Count} assets: {Error}", batch.Length, result.Error.Message);
        }
        catch (Exception ex)
        {
            // Best effort: the DB is already committed; never fail the request because of remote cleanup.
            logger.LogWarning(ex, "Cloudinary cleanup threw for public ids {PublicIds}", string.Join(",", batch));
        }
    }
}
```

The call sites are shown in Item 8 (`DeleteRoomAsync`) and Item 12 (`DeleteHotelAsync`).

> For guaranteed cleanup, write the `PublicId`s to an outbox table in the same transaction and let a `BackgroundService` drain it. The project already uses this hosted-job pattern in `RefreshTokenCleanupJob`.
>
> In `UpdateHotelAsync`/`UpdateRoomAsync`, `DeleteHotelImageAsync` already calls `hotelImageRepo.Remove(image)`, so the following `hotelImageRepo.Remove(image)` is redundant. Its `bool` result is also ignored.

### Item 16 — Unbounded Hotel Rating Updates (`HotelService.UpdateHotelAsync`)

**Root cause.**
- `HotelService.cs:127` only rejects `Rating < 0`, so ratings of `0` or `57` are persisted.
- `CreateNewHotelAsync` (l.21) accepts `0` and returns `NotAllowedException` (403) for what is a validation error (400).
- The database has no check constraint.

**Fix (defense in depth).**

```csharp
// HotelService — shared constants and guard
private const int MinRating = 1;
private const int MaxRating = 5;

private static void ValidateRating(int? rating)
{
    if (rating is < MinRating or > MaxRating)
        throw new BadRequestException($"Hotel rating must be between {MinRating} and {MaxRating}");
}

// CreateNewHotelAsync
ValidateRating(model.Rating);

// UpdateHotelAsync — replaces the "< 0" check
ValidateRating(model.Rating); // null (not provided) passes; IgnoreNullValues keeps the stored rating
```

**DTOs** (`HotelForCreatingDto.Rating`, `HotelForUpdatingDto.Rating`), for Swagger/OpenAPI documentation and early `[ApiController]` validation:

```csharp
[Range(1, 5)]
public int? Rating { get; set; }
```

**Database** (`AppDbContext.OnModelCreating`):

```csharp
builder.Entity<Hotel>().ToTable(t => t.HasCheckConstraint("CK_Hotels_Rating", "[Rating] BETWEEN 1 AND 5"));
```

> Before applying the migration, fix any existing out-of-range rows, e.g. `UPDATE Hotels SET Rating = 1 WHERE Rating < 1; UPDATE Hotels SET Rating = 5 WHERE Rating > 5;`. Otherwise the `ALTER TABLE ... ADD CONSTRAINT` fails.

---

## 4. New Domain Entities & EF Core Configurations

### Design decisions

| Entity | Relationship | Key choices |
|--------|--------------|-------------|
| `UserPhoto` | 1 : 0..1 with `AppUser` | Unique `UserId`; Cloudinary `Url` + `PublicId`, like `HotelImage`/`RoomImage`; cascade on user delete |
| `Review` | N : 1 `Hotel`, 1 : 0..1 `Reservation` | One review per reservation (unique `ReservationId`). The reviewer is `Reservation.Guest`, with no direct FK to `Users` (see the cascade note below). Rating 1–5 enforced by a check constraint |
| `Amenity` / `HotelAmenity` | N : M `Hotel` ↔ `Amenity` via an explicit join entity | Composite PK `(HotelId, AmenityId)`; payload column `AdditionalCharge`; unique `Amenity.Name` |
| `AuditLog` | none (no FK) | Must outlive the users and entities it records; JSON `OldValues`/`NewValues`; written by a `SaveChangesInterceptor` |

> **SQL Server "multiple cascade paths" (error 1785).** `Users → Reservations` is already `Cascade`. A `Review` with *both* `GuestId → Users (Cascade)` and `ReservationId → Reservations (Cascade)` would give SQL Server two cascade paths from `Users`, and the migration would fail. Deriving the reviewer from `Reservation.GuestId` avoids the problem. It also guarantees the reviewer actually stayed at the hotel. `Hotels → Reviews` is a separate root, so `Cascade` is safe there.

### Entity classes (`HotelManagement.Domain/Entities`)

**`UserPhoto.cs`**

```csharp
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace HotelManagement.Domain.Entities
{
    public class UserPhoto
    {
        [Key]
        [Required]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int Id { get; set; }
        public string Url { get; set; } = null!;
        public string PublicId { get; set; } = null!;
        public DateTimeOffset UploadedAt { get; set; }

        [ForeignKey(nameof(User))]
        public string UserId { get; set; } = null!;

        //Navigation
        public AppUser User { get; set; } = null!;
    }
}
```

**`Review.cs`**

```csharp
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace HotelManagement.Domain.Entities
{
    public class Review
    {
        [Key]
        [Required]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int Id { get; set; }

        [Range(1, 5)]
        public int Rating { get; set; }
        public string? Title { get; set; }
        public string? Comment { get; set; }
        public DateTimeOffset CreatedAt { get; set; }
        public DateTimeOffset? UpdatedAt { get; set; }

        [ForeignKey(nameof(Hotel))]
        public int HotelId { get; set; }

        [ForeignKey(nameof(Reservation))]
        public int ReservationId { get; set; }

        //Navigation
        public Hotel Hotel { get; set; } = null!;
        public Reservation Reservation { get; set; } = null!;
    }
}
```

**`Amenity.cs`**

```csharp
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace HotelManagement.Domain.Entities
{
    public class Amenity
    {
        [Key]
        [Required]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int Id { get; set; }
        public string Name { get; set; } = null!;
        public string? Description { get; set; }
        public string? Icon { get; set; }

        //Navigation
        public ICollection<HotelAmenity> HotelAmenities { get; set; } = new List<HotelAmenity>();
    }
}
```

**`HotelAmenity.cs`**

```csharp
using System.ComponentModel.DataAnnotations.Schema;

namespace HotelManagement.Domain.Entities
{
    public class HotelAmenity
    {
        public int HotelId { get; set; }
        public int AmenityId { get; set; }

        /// <summary>Null means the amenity is included in the room price.</summary>
        [Column(TypeName = "decimal(18,2)")]
        public decimal? AdditionalCharge { get; set; }

        //Navigation
        public Hotel Hotel { get; set; } = null!;
        public Amenity Amenity { get; set; } = null!;
    }
}
```

**`AuditLog.cs`**

```csharp
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace HotelManagement.Domain.Entities
{
    public class AuditLog
    {
        [Key]
        [Required]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public long Id { get; set; }

        /// <summary>Acting user; intentionally not a FK so logs survive user deletion.</summary>
        public string? UserId { get; set; }
        public string Action { get; set; } = null!;      // Created | Updated | Deleted
        public string EntityName { get; set; } = null!;
        public string EntityId { get; set; } = null!;
        public string? OldValues { get; set; }            // JSON
        public string? NewValues { get; set; }            // JSON
        public string? ChangedColumns { get; set; }       // JSON array
        public string? IpAddress { get; set; }
        public DateTimeOffset Timestamp { get; set; }
    }
}
```

**Navigation additions to existing entities**

```csharp
// AppUser
public UserPhoto? Photo { get; set; }

// Hotel
public ICollection<Review> Reviews { get; set; } = new List<Review>();
public ICollection<HotelAmenity> HotelAmenities { get; set; } = new List<HotelAmenity>();

// Reservation
public Review? Review { get; set; }
```

### Fluent API configurations (`HotelManagement.Infrastructure/Data/Configurations`)

**`UserPhotoConfiguration.cs`**

```csharp
using HotelManagement.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HotelManagement.Infrastructure.Data.Configurations
{
    public class UserPhotoConfiguration : IEntityTypeConfiguration<UserPhoto>
    {
        public void Configure(EntityTypeBuilder<UserPhoto> builder)
        {
            builder.ToTable("UserPhotos");

            builder.Property(p => p.Url).HasMaxLength(2048).IsRequired();
            builder.Property(p => p.PublicId).HasMaxLength(255).IsRequired();
            builder.Property(p => p.UploadedAt).HasDefaultValueSql("SYSDATETIMEOFFSET()");

            builder.HasIndex(p => p.UserId).IsUnique();

            builder.HasOne(p => p.User)
                .WithOne(u => u.Photo)
                .HasForeignKey<UserPhoto>(p => p.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        }
    }
}
```

**`ReviewConfiguration.cs`**

```csharp
using HotelManagement.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HotelManagement.Infrastructure.Data.Configurations
{
    public class ReviewConfiguration : IEntityTypeConfiguration<Review>
    {
        public void Configure(EntityTypeBuilder<Review> builder)
        {
            builder.ToTable("Reviews", t =>
                t.HasCheckConstraint("CK_Reviews_Rating", "[Rating] BETWEEN 1 AND 5"));

            builder.Property(r => r.Title).HasMaxLength(150);
            builder.Property(r => r.Comment).HasMaxLength(2000);
            builder.Property(r => r.CreatedAt).HasDefaultValueSql("SYSDATETIMEOFFSET()");

            // One review per stay.
            builder.HasIndex(r => r.ReservationId).IsUnique();
            builder.HasIndex(r => new { r.HotelId, r.CreatedAt });

            builder.HasOne(r => r.Reservation)
                .WithOne(rs => rs.Review)
                .HasForeignKey<Review>(r => r.ReservationId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.HasOne(r => r.Hotel)
                .WithMany(h => h.Reviews)
                .HasForeignKey(r => r.HotelId)
                .OnDelete(DeleteBehavior.Cascade);
        }
    }
}
```

**`AmenityConfiguration.cs`** (both entities)

```csharp
using HotelManagement.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HotelManagement.Infrastructure.Data.Configurations
{
    public class AmenityConfiguration : IEntityTypeConfiguration<Amenity>
    {
        public void Configure(EntityTypeBuilder<Amenity> builder)
        {
            builder.ToTable("Amenities");

            builder.Property(a => a.Name).HasMaxLength(100).IsRequired();
            builder.Property(a => a.Description).HasMaxLength(500);
            builder.Property(a => a.Icon).HasMaxLength(100);

            builder.HasIndex(a => a.Name).IsUnique();

            builder.HasData(
                new Amenity { Id = 1, Name = "Free Wi-Fi", Icon = "wifi" },
                new Amenity { Id = 2, Name = "Parking", Icon = "parking" },
                new Amenity { Id = 3, Name = "Swimming Pool", Icon = "pool" },
                new Amenity { Id = 4, Name = "Fitness Center", Icon = "gym" },
                new Amenity { Id = 5, Name = "Breakfast", Icon = "breakfast" });
        }
    }

    public class HotelAmenityConfiguration : IEntityTypeConfiguration<HotelAmenity>
    {
        public void Configure(EntityTypeBuilder<HotelAmenity> builder)
        {
            builder.ToTable("HotelAmenities", t =>
                t.HasCheckConstraint("CK_HotelAmenities_AdditionalCharge", "[AdditionalCharge] IS NULL OR [AdditionalCharge] >= 0"));

            builder.HasKey(ha => new { ha.HotelId, ha.AmenityId });
            builder.HasIndex(ha => ha.AmenityId);

            builder.HasOne(ha => ha.Hotel)
                .WithMany(h => h.HotelAmenities)
                .HasForeignKey(ha => ha.HotelId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.HasOne(ha => ha.Amenity)
                .WithMany(a => a.HotelAmenities)
                .HasForeignKey(ha => ha.AmenityId)
                .OnDelete(DeleteBehavior.Cascade);
        }
    }
}
```

**`AuditLogConfiguration.cs`**

```csharp
using HotelManagement.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HotelManagement.Infrastructure.Data.Configurations
{
    public class AuditLogConfiguration : IEntityTypeConfiguration<AuditLog>
    {
        public void Configure(EntityTypeBuilder<AuditLog> builder)
        {
            builder.ToTable("AuditLogs");

            builder.Property(a => a.UserId).HasMaxLength(450);
            builder.Property(a => a.Action).HasMaxLength(20).IsRequired();
            builder.Property(a => a.EntityName).HasMaxLength(100).IsRequired();
            builder.Property(a => a.EntityId).HasMaxLength(100).IsRequired();
            builder.Property(a => a.IpAddress).HasMaxLength(45);
            builder.Property(a => a.Timestamp).HasDefaultValueSql("SYSDATETIMEOFFSET()");
            // OldValues / NewValues / ChangedColumns stay nvarchar(max) (JSON).

            builder.HasIndex(a => new { a.EntityName, a.EntityId });
            builder.HasIndex(a => a.UserId);
            builder.HasIndex(a => a.Timestamp);
        }
    }
}
```

**`AppDbContext.cs`** (additions)

```csharp
protected override void OnModelCreating(ModelBuilder builder)
{
    base.OnModelCreating(builder);
    // ...existing calls...

    builder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
}

public DbSet<UserPhoto> UserPhotos { get; set; }
public DbSet<Review> Reviews { get; set; }
public DbSet<Amenity> Amenities { get; set; }
public DbSet<HotelAmenity> HotelAmenities { get; set; }
public DbSet<AuditLog> AuditLogs { get; set; }
```

### Populating `AuditLog`: `SaveChangesInterceptor`

The interceptor uses an **allow-list** of audited types. It deliberately never audits `AppUser`, `RefreshToken` or Identity tables, because those contain `PasswordHash`, `SecurityStamp` and token values that must never be copied into a log table.

**`HotelManagement.Infrastructure/Data/Interceptors/AuditSaveChangesInterceptor.cs`**

```csharp
using HotelManagement.Application.Contracts.Service;
using HotelManagement.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;
using System.Text.Json;

namespace HotelManagement.Infrastructure.Data.Interceptors
{
    public class AuditSaveChangesInterceptor(ICurrentUserService currentUser) : SaveChangesInterceptor
    {
        private static readonly HashSet<Type> AuditedTypes =
        [
            typeof(Hotel), typeof(Room), typeof(Reservation), typeof(ReservationRoom),
            typeof(Review), typeof(Amenity), typeof(HotelAmenity), typeof(UserPhoto)
        ];

        private readonly List<(EntityEntry Entry, AuditLog Log)> _pending = [];
        private bool _isWritingAudit;

        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (!_isWritingAudit && eventData.Context is not null)
                CaptureChanges(eventData.Context);

            return base.SavingChangesAsync(eventData, result, cancellationToken);
        }

        public override async ValueTask<int> SavedChangesAsync(
            SaveChangesCompletedEventData eventData, int result, CancellationToken cancellationToken = default)
        {
            if (_isWritingAudit || eventData.Context is null || _pending.Count == 0)
                return await base.SavedChangesAsync(eventData, result, cancellationToken);

            // Keys generated by the database (identity columns) are only known after the first save.
            foreach (var (entry, log) in _pending)
                log.EntityId = SerializeKey(entry);

            eventData.Context.Set<AuditLog>().AddRange(_pending.Select(p => p.Log));
            _pending.Clear();

            try
            {
                _isWritingAudit = true;
                await eventData.Context.SaveChangesAsync(cancellationToken); // joins the ambient transaction, if any
            }
            finally
            {
                _isWritingAudit = false;
            }

            return await base.SavedChangesAsync(eventData, result, cancellationToken);
        }

        public override Task SaveChangesFailedAsync(DbContextErrorEventData eventData, CancellationToken cancellationToken = default)
        {
            _pending.Clear();
            return base.SaveChangesFailedAsync(eventData, cancellationToken);
        }

        private void CaptureChanges(DbContext context)
        {
            var now = DateTimeOffset.UtcNow;

            foreach (var entry in context.ChangeTracker.Entries())
            {
                if (!AuditedTypes.Contains(entry.Metadata.ClrType)) continue;
                if (entry.State is not (EntityState.Added or EntityState.Modified or EntityState.Deleted)) continue;

                var oldValues = new Dictionary<string, object?>();
                var newValues = new Dictionary<string, object?>();
                var changed = new List<string>();

                foreach (var property in entry.Properties)
                {
                    var name = property.Metadata.Name;

                    switch (entry.State)
                    {
                        case EntityState.Added:
                            newValues[name] = property.CurrentValue;
                            break;
                        case EntityState.Deleted:
                            oldValues[name] = property.OriginalValue;
                            break;
                        case EntityState.Modified when property.IsModified &&
                                                       !Equals(property.OriginalValue, property.CurrentValue):
                            oldValues[name] = property.OriginalValue;
                            newValues[name] = property.CurrentValue;
                            changed.Add(name);
                            break;
                    }
                }

                if (entry.State == EntityState.Modified && changed.Count == 0) continue;

                _pending.Add((entry, new AuditLog
                {
                    UserId = currentUser.UserId,
                    IpAddress = currentUser.IpAddress,
                    Action = entry.State switch
                    {
                        EntityState.Added => "Created",
                        EntityState.Deleted => "Deleted",
                        _ => "Updated"
                    },
                    EntityName = entry.Metadata.ClrType.Name,
                    EntityId = string.Empty, // filled in after save
                    OldValues = oldValues.Count == 0 ? null : JsonSerializer.Serialize(oldValues),
                    NewValues = newValues.Count == 0 ? null : JsonSerializer.Serialize(newValues),
                    ChangedColumns = changed.Count == 0 ? null : JsonSerializer.Serialize(changed),
                    Timestamp = now
                }));
            }
        }

        private static string SerializeKey(EntityEntry entry)
        {
            var key = entry.Metadata.FindPrimaryKey()!;
            return string.Join("|", key.Properties.Select(p => entry.Property(p.Name).CurrentValue?.ToString()));
        }
    }
}
```

**`Program.cs`** (replace the existing `AddDbContext` call)

```csharp
builder.Services.AddScoped<AuditSaveChangesInterceptor>();

builder.Services.AddDbContext<AppDbContext>((sp, options) => options
    .UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection"),
        sqlOptions => sqlOptions.EnableRetryOnFailure(
            maxRetryCount: 5,
            maxRetryDelay: TimeSpan.FromSeconds(10),
            errorNumbersToAdd: null))
    .AddInterceptors(sp.GetRequiredService<AuditSaveChangesInterceptor>()));
```

> The interceptor is **scoped**, matching the `DbContext` lifetime, because it holds per-request state (`_pending`) and the current user. Soft deletes (Items 8/12) appear as `Updated` entries with `IsDeleted: false → true`, which is the desired audit trail.
>
> At startup (migrations and seeding) there is no `HttpContext`, so `ICurrentUserService` returns `null` for `UserId`/`IpAddress`, and logs are written with a null actor. `AddHttpContextAccessor()` (Item 1) must be registered.

### Service-layer rules to implement alongside the new entities

- **Review creation:** the caller must be a `Guest` and own the reservation (`Reservation.GuestId == currentUser.UserId`); `Reservation.CheckOutDate <= DateTime.UtcNow`; `HotelId` is set from the reservation's room, never from the request body. The unique index on `ReservationId` turns a duplicate into a `DbUpdateException`. Pre-check with `ExistsAsync` and return a 400.
- **UserPhoto:** upload through a new `CloudinaryService.UploadUserPhotoAsync` (folder `HotelManagement/User_Photos`). When replacing, delete the previous `PublicId` after commit (Item 15 pattern).
- **Amenities:** the catalog is managed by Admin; hotel assignment uses the `HotelScope` policy (`PUT api/hotels/{hotelId}/amenities`).
- **AuditLogs:** read-only `GET api/audit-logs` for `Admin`, paged and filtered by `entityName`/`entityId`/`userId`.
- Add the matching repositories (`IReviewRepository`, `IAmenityRepository`, `IUserPhotoRepository`, `IAuditLogRepository`) following the existing `RepositoryBase<T, AppDbContext>` pattern, and register them in `Program.cs`.

---

## Appendix A — Full `ReservationService.cs` (items 1, 2, 7, 11, 14)

```csharp
using HotelManagement.Application.Common;
using HotelManagement.Application.Contracts.Persistence;
using HotelManagement.Application.Contracts.Service;
using HotelManagement.Application.Exceptions;
using HotelManagement.Application.Models.Common;
using HotelManagement.Application.Models.Reservation;
using HotelManagement.Domain.Entities;
using MapsterMapper;
using Microsoft.EntityFrameworkCore;
using System.Linq.Expressions;

namespace HotelManagement.Application.Services
{
    public class ReservationService(
        IReservationRepository reservationRepo,
        IRoomRepository roomRepo,
        IUnitOfWork unitOfWork,
        ICurrentUserService currentUser,
        IMapper mapper) : IReservationService
    {
        public async Task<int> CreateReservationAsync(int hotelId, ReservationForCreatingDto model, string guestId)
        {
            if (hotelId <= 0) throw new BadRequestException("HotelId cannot be less than or equal to 0");
            if (model is null) throw new BadRequestException("Request model cannot be null");
            if (model.RoomId <= 0) throw new BadRequestException("RoomId cannot be less than or equal to 0");
            if (string.IsNullOrWhiteSpace(guestId)) throw new UnauthorizedException("Guest identity is missing");
            ValidateStayDates(model.CheckInDate, model.CheckOutDate);

            return await unitOfWork.ExecuteInTransactionAsync(async ct =>
            {
                if (!await roomRepo.LockForBookingAsync(hotelId, model.RoomId, ct))
                    throw new NotFoundException($"Room with the Id {model.RoomId} not found");

                if (await HasOverlappingReservationAsync(model.RoomId, model.CheckInDate, model.CheckOutDate))
                    throw new NotAllowedException("The room is already reserved for the requested dates");

                var reservation = mapper.Map<Reservation>(model);
                reservation.GuestId = guestId;
                reservation.ReservationRooms = [new ReservationRoom { RoomId = model.RoomId }];

                await reservationRepo.AddAsync(reservation);
                await reservationRepo.SaveAsync(ct);

                return reservation.Id;
            });
        }

        public async Task<ReservationForGettingDto> GetReservationAsync(int reservationId)
        {
            if (reservationId <= 0) throw new BadRequestException("Reservation Id cannot be less than or equal to 0");

            var reservation = await GetReservationWithRoomsAsync(reservationId);
            EnsureCanAccess(reservation);

            return mapper.Map<ReservationForGettingDto>(reservation);
        }

        public async Task<PagedResponseDto<ReservationListForGettingDto>> GetAllReservationsOfGuestAsync(string guestId, PagedRequestDto parameters)
        {
            if (string.IsNullOrWhiteSpace(guestId)) throw new UnauthorizedException("Guest identity is missing");

            var reservations = await reservationRepo.GetAllAsync(
                filter: rs => rs.GuestId == guestId,
                orderBy: BuildOrderBy(parameters.SortBy),
                ascending: parameters.Ascending,
                pageSize: parameters.PageSize,
                pageNumber: parameters.PageNumber);

            return MapToPagedResponse(reservations, parameters);
        }

        public async Task<PagedResponseDto<ReservationListForGettingDto>> GetReservationsOfHotelAsync(int hotelId, PagedRequestDto parameters)
        {
            if (hotelId <= 0) throw new BadRequestException("HotelId cannot be less than or equal to 0");

            var reservations = await reservationRepo.GetAllAsync(
                filter: rs => rs.ReservationRooms
                .Any(rr => rr.Room.HotelId == hotelId),
                orderBy: BuildOrderBy(parameters.SortBy),
                ascending: parameters.Ascending,
                pageNumber: parameters.PageNumber,
                pageSize: parameters.PageSize);

            return MapToPagedResponse(reservations, parameters);
        }

        public async Task<PagedResponseDto<ReservationListForGettingDto>> GetReservationsBySearchParamsAsync(
            PagedRequestDto parameters,
            int? hotelId = null,
            string? guestId = null,
            int? roomId = null,
            bool? active = null,
            DateTime? date = null)
        {
            var now = DateTime.UtcNow;

            var reservations = await reservationRepo.GetAllAsync(
                filter: rs =>
                    (!hotelId.HasValue ||
                        rs.ReservationRooms.Any(rr => rr.Room.HotelId == hotelId.Value)) &&
                    (guestId == null ||
                        rs.GuestId == guestId) &&
                    (!roomId.HasValue ||
                        rs.ReservationRooms.Any(rr => rr.RoomId == roomId.Value)) &&
                    (!active.HasValue ||
                        (active.Value && rs.CheckOutDate > now) ||
                        (!active.Value && rs.CheckOutDate <= now)) &&
                    (!date.HasValue ||
                        (rs.CheckInDate <= date.Value &&
                        rs.CheckOutDate > date.Value)),
                orderBy: BuildOrderBy(parameters.SortBy),
                ascending: parameters.Ascending,
                pageSize: parameters.PageSize,
                pageNumber: parameters.PageNumber);

            return MapToPagedResponse(reservations, parameters);
        }

        public async Task<bool> HasActiveOrUpcomingReservations(string guestId)
        {
            if (guestId is null) throw new BadRequestException("GuestId cannot be null");

            return await reservationRepo.ExistsAsync(r =>
                r.GuestId == guestId &&
                r.CheckOutDate > DateTime.UtcNow);
        }

        public async Task<int> UpdateReservationAsync(int reservationId, ReservationForUpdatingDto model)
        {
            if (reservationId <= 0) throw new BadRequestException("ReservationId cannot be less than or equal to 0");
            if (model is null) throw new BadRequestException("Request model cannot be null");
            ValidateStayDates(model.CheckInDate, model.CheckOutDate);

            return await unitOfWork.ExecuteInTransactionAsync(async ct =>
            {
                var reservation = await GetReservationWithRoomsAsync(reservationId);
                EnsureCanAccess(reservation);

                if (reservation.CheckInDate <= DateTime.UtcNow)
                    throw new NotAllowedException("A reservation that has already started cannot be modified");

                foreach (var reservationRoom in reservation.ReservationRooms)
                {
                    await roomRepo.LockForBookingAsync(reservationRoom.Room.HotelId, reservationRoom.RoomId, ct);

                    if (await HasOverlappingReservationAsync(reservationRoom.RoomId, model.CheckInDate, model.CheckOutDate, reservation.Id))
                        throw new NotAllowedException("The room is already reserved for the requested dates");
                }

                mapper.Map(model, reservation);
                return await reservationRepo.SaveAsync(ct);
            });
        }

        public async Task<int> DeleteReservationAsync(int reservationId)
        {
            if (reservationId <= 0) throw new BadRequestException("ReservationId cannot be less than or equal to 0");

            var reservation = await GetReservationWithRoomsAsync(reservationId);
            EnsureCanAccess(reservation);

            if (currentUser.IsInRole(AppRoles.Guest) && reservation.CheckInDate <= DateTime.UtcNow)
                throw new NotAllowedException("A reservation that has already started cannot be cancelled");

            reservationRepo.Remove(reservation);
            return await reservationRepo.SaveAsync();
        }

        //Private Helpers
        private async Task<Reservation> GetReservationWithRoomsAsync(int reservationId)
        {
            var reservation = await reservationRepo.GetAsync(
                filter: rs => rs.Id == reservationId,
                include: q => q.Include(rs => rs.ReservationRooms).ThenInclude(rr => rr.Room));

            return reservation ?? throw new NotFoundException($"Reservation with the Id {reservationId} not found");
        }

        private void EnsureCanAccess(Reservation reservation)
        {
            if (currentUser.IsInRole(AppRoles.Admin)) return;

            if (currentUser.IsInRole(AppRoles.Manager) &&
                currentUser.ManagedHotelId is int hotelId &&
                reservation.ReservationRooms.Any(rr => rr.Room.HotelId == hotelId))
                return;

            if (currentUser.IsInRole(AppRoles.Guest) &&
                currentUser.UserId is not null &&
                reservation.GuestId == currentUser.UserId)
                return;

            throw new NotFoundException($"Reservation with the Id {reservation.Id} not found");
        }

        private Task<bool> HasOverlappingReservationAsync(int roomId, DateTime checkIn, DateTime checkOut, int? excludeReservationId = null) =>
            reservationRepo.ExistsAsync(rs =>
                (excludeReservationId == null || rs.Id != excludeReservationId) &&
                rs.ReservationRooms.Any(rr => rr.RoomId == roomId) &&
                rs.CheckInDate < checkOut &&
                rs.CheckOutDate > checkIn);

        private static void ValidateStayDates(DateTime checkIn, DateTime checkOut)
        {
            if (checkIn == default || checkOut == default)
                throw new BadRequestException("Check-in and check-out dates are required");

            if (checkIn >= checkOut)
                throw new BadRequestException("Check-in date must be before check-out date");

            if (checkIn.Date < DateTime.UtcNow.Date)
                throw new BadRequestException("Check-in date cannot be in the past");

            if ((checkOut - checkIn).TotalDays > 90)
                throw new BadRequestException("A reservation cannot exceed 90 nights");
        }

        private static Expression<Func<Reservation, object>> BuildOrderBy(string sortBy)
        {
            return sortBy?.ToLower() switch
            {
                "checkin" => rs => rs.CheckInDate,
                "checkout" => rs => rs.CheckOutDate,
                _ => rs => rs.Id
            };
        }

        private PagedResponseDto<ReservationListForGettingDto> MapToPagedResponse(
            (IEnumerable<Reservation> Items, int TotalCount) reservations,
            PagedRequestDto parameters)
        {
            return new PagedResponseDto<ReservationListForGettingDto>
            {
                Items = reservations.Items.Any()
                    ? mapper.Map<IEnumerable<ReservationListForGettingDto>>(reservations.Items)
                    : Enumerable.Empty<ReservationListForGettingDto>(),
                TotalCount = reservations.TotalCount,
                PageNumber = parameters.PageNumber,
                PageSize = parameters.PageSize
            };
        }
    }
}
```

> **Dependency changes:** `IRoomService` and `IReservationRoomRepository` are no longer needed by `ReservationService`, because the room lookup is replaced by the locking query and the join row is saved as part of the graph. `IReservationRoomRepository` can stay registered for other uses.

---

## Appendix B — Migrations & Rollout Checklist

**EF Core migrations** (run from the solution root):

```bash
dotnet ef migrations add SecurityAndIntegrityFixes  --project HotelManagement.Infrastructure --startup-project HotelManagement.API
dotnet ef migrations add ReviewsAmenitiesPhotosAudit --project HotelManagement.Infrastructure --startup-project HotelManagement.API
```

| Migration | Contents | Pre-/post-step |
|-----------|----------|----------------|
| `SecurityAndIntegrityFixes` | `IsDeleted`/`DeletedAt` on `Hotels` and `Rooms` (Item 8/12); `IX_ReservationRooms_RoomId` (Item 2); `CK_Hotels_Rating` (Item 16); `UPDATE Users SET LockoutEnabled = 1` (Item 10, via `migrationBuilder.Sql`) | Normalize out-of-range `Hotels.Rating` before applying |
| `ReviewsAmenitiesPhotosAudit` | `UserPhotos`, `Reviews`, `Amenities` (+ seed), `HotelAmenities`, `AuditLogs` (Item 17) | None |

> `Program.cs` auto-applies pending migrations at startup and catches **all** exceptions with only a `Console.WriteLine`. A failed migration or seeding step therefore lets the app start against an outdated schema. Log through `ILogger` and rethrow, so that the container health check fails and the deployment visibly stops.

**Rollout checklist**

- [ ] Rotate the leaked admin password on every environment and revoke its refresh tokens (Item 3).
- [ ] Add the `ADMIN_*` GitHub secrets, `docker-compose.yml` variables and User Secrets (Item 3).
- [ ] Register `AddHttpContextAccessor`, `ICurrentUserService`, `IUnitOfWork`, `HotelScopeHandler`, the `HotelScope` policy and `AuditSaveChangesInterceptor` in `Program.cs`.
- [ ] Configure `options.Lockout` and inject `SignInManager<AppUser>` into `AuthService` (Item 10).
- [ ] Frontend: call `refresh-token` with `credentials: 'include'` and no body (Item 9).
- [ ] Apply both migrations; verify `CK_Hotels_Rating` was created successfully.
- [ ] Run the regression tests:
  - parallel booking yields exactly one success (2);
  - a guest gets 404 on another guest's reservation (1);
  - a manager gets 403 on another hotel's update (4);
  - a room with only past bookings is deletable (8);
  - a hotel with an upcoming booking is not deletable (12);
  - 6 bad passwords → `IsLockedOut` (10);
  - `sortBy=checkin` orders by check-in date (14);
  - search without `date` excludes rooms occupied today (13);
  - `?roomId=` filters by room (6).
