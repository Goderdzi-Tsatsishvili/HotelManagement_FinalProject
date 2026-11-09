# Hotels Management System (HMS) — Backend Documentation

> **Source of truth:** This document was produced by a read-only audit of the `main` branch (commit `89686a3`) on 2026-10-27. Everything below describes what the code **actually does**. Where the code differs from the expected specification, or a rule behaves differently from what its name suggests, this is called out in a **⚠ Note**.

---

## 0. Audit Summary: Specification vs. Codebase

The audit brief expected four newly added domain models and several dedicated entity classes. **None of these exist in the codebase.** No class, DbSet, migration, DTO, service, or endpoint references them.

| Expected by brief | Present in code? | What actually exists |
|---|---|---|
| `Hotel` | ✅ Yes | `Hotel` |
| `Room` | ✅ Yes | `Room` |
| `Reservation` | ✅ Yes | `Reservation` |
| `ReservationRoom` | ✅ Yes | `ReservationRoom` (composite-key junction) |
| `Manager` | ❌ No separate entity | `AppUser` in the **Manager** role, with `HotelId` set |
| `Guest` | ❌ No separate entity | `AppUser` in the **Guest** role |
| `UserRefreshToken` | ❌ Different name | `RefreshToken` |
| `UserPhoto` | ❌ **Not implemented** | — (no user/profile photo support of any kind) |
| `Review` | ❌ **Not implemented** | — |
| `Amenity` / `HotelAmenity` | ❌ **Not implemented** | — |
| `AuditLog` | ❌ **Not implemented** | — |
| *(not in brief)* | ✅ Yes | `HotelImage` (Cloudinary-backed hotel photos) |
| *(not in brief)* | ✅ Yes | `RoomImage` (Cloudinary-backed room photos) |
| `/api/users/profile-photo` | ❌ **Not implemented** | No `/api/users/*` routes exist |

The only image support is for **hotels and rooms**, through `HotelImage` and `RoomImage`. If `UserPhoto`, `Review`, `Amenity`, and `AuditLog` were added on another branch or machine, they have not been committed to `main`.

---

## 1. System Overview & Architecture

### 1.1 Overview

HMS is a REST API for managing hotels, their rooms, and guest reservations. It has three roles: **Admin**, **Manager** (assigned to one hotel), and **Guest**. It supports email-OTP account verification, password reset, JWT access tokens with rotating refresh tokens, and image uploads to Cloudinary.

### 1.2 Tech Stack

| Concern | Technology | Version |
|---|---|---|
| Runtime / Framework | .NET / ASP.NET Core Web API | `net10.0` |
| ORM | Entity Framework Core (SQL Server provider) | 10.0.10 |
| Database | Microsoft SQL Server | 2022 (Docker image) |
| Identity | ASP.NET Core Identity (`IdentityDbContext<AppUser>`) | 10.0.10 |
| Auth | JWT Bearer (`HmacSha512`) + opaque refresh tokens | 10.0.10 |
| Object mapping | Mapster (+ `Mapster.DependencyInjection`) | 10.0.11 |
| Distributed cache (OTP storage) | Redis via `StackExchangeRedis` (`InstanceName = "HMS_"`) | 10.0.12 |
| Email | MailKit / MimeKit (SMTP, Gmail on port 465 / SSL) | 4.17.0 |
| Image storage | Cloudinary (`CloudinaryDotNet`) | 1.29.3 |
| API docs | Swashbuckle (Swagger UI, Bearer security scheme) | 10.2.3 |
| Hosting | Docker Compose (API + SQL Server + Redis), GHCR image, GitHub Actions → SSH deploy to Ubuntu VM | — |

### 1.3 Solution Layout & Layer Responsibilities

```
HotelManagement.API.slnx
├── HotelManagement.Domain          → Entities only (depends on Identity for AppUser)
├── HotelManagement.Application     → Contracts, Services, DTOs, Mapping, Exceptions
├── HotelManagement.Infrastructure  → AppDbContext, Repositories, Migrations, Seeder
└── HotelManagement.API             → Controllers, Middleware, Background Jobs, Program.cs
```

| Layer | Project | Responsibilities |
|---|---|---|
| **Presentation** | `HotelManagement.API` | Controllers (`Auth`, `Hotel`, `Room`, `Reservation`); `CommonResponse` envelope; `ErrorHandlingMiddleware` (exception → HTTP status); `RefreshTokenCleanupJob` hosted service; DI composition, CORS, Swagger, JWT config, auto-migration and admin seeding on startup; `/health` endpoint. |
| **Application** | `HotelManagement.Application` | Business logic services (`AuthService`, `HotelService`, `RoomService`, `ReservationService`, `CloudinaryService`, `EmailService`, `OtpService`, `JwtTokenGenerator`, `SmtpServiceWrapper`); repository and service interfaces (`Contracts/`); request/response DTOs (`Models/`); Mapster config; custom exceptions. |
| **Domain** | `HotelManagement.Domain` | POCO entities: `AppUser`, `Hotel`, `HotelImage`, `Room`, `RoomImage`, `Reservation`, `ReservationRoom`, `RefreshToken`. |
| **Infrastructure** | `HotelManagement.Infrastructure` | `AppDbContext` + Fluent API; generic `RepositoryBase<T, TContext>` and one repository per aggregate; EF Core migrations; `DataSeeder` (indexes, Identity table renames, seed data, admin bootstrap). |

> ⚠ **Note:** Application services reference `Microsoft.AspNetCore.Identity`, `IFormFile`, and EF Core `Include` directly, so the Application layer is coupled to infrastructure and web concerns. It is not a strict Clean Architecture boundary.

### 1.4 Request Pipeline (in order)

1. `MapHealthChecks("/health")`
2. `UseCors("AllowFrontend")`: origin `http://localhost:5173` only, any method/header, credentials allowed
3. `ErrorHandlingMiddleware`
4. Swagger + Swagger UI (enabled in **all** environments)
5. `UseHttpsRedirection()` (non-Development only)
6. `UseAuthentication()` → `UseAuthorization()`
7. `MapControllers()`

On startup, pending migrations are applied and the Admin role and an admin user are seeded (`DataSeeder.SeedAdminAsync`). Migration failures are written to the console and swallowed.

---

## 2. Entity-Relationship Model & Schema Definition

### 2.1 ER Diagram

```mermaid
erDiagram
    Hotel ||--o{ Room : "has (cascade)"
    Hotel ||--o{ HotelImage : "has (cascade)"
    Hotel |o--o{ AppUser : "managed by (Manager.HotelId, nullable)"
    Room ||--o{ RoomImage : "has (cascade)"
    Room ||--o{ ReservationRoom : "booked in (NO ACTION)"
    Reservation ||--o{ ReservationRoom : "includes (cascade)"
    AppUser ||--o{ Reservation : "guest makes (cascade)"
    AppUser ||--o{ RefreshToken : "owns (cascade)"
```

### 2.2 Entity Definitions

Table names follow the DbSet names unless noted. Identity tables are renamed by `NormalizeIdentityTableNames()`.

#### `AppUser` : `IdentityUser` → table **`Users`**

Used for Admins, Managers, and Guests. The role (stored in `UserRoles`) determines which one a user is.

| Field | C# type | SQL type | Null | Key / Constraint |
|---|---|---|---|---|
| `Id` | `string` | `nvarchar(450)` | No | **PK** (GUID string from Identity) |
| `FirstName` | `string` | `nvarchar(max)` | No | |
| `LastName` | `string?` | `nvarchar(max)` | Yes | |
| `PersonalNumber` | `string` | `nvarchar(450)` | No | **Unique index** |
| `PhoneNumber` | `string?` *(Identity)* | `nvarchar(450)` | Yes | **Unique index** |
| `Email` / `NormalizedEmail` | `string?` | `nvarchar(256)` | Yes | Unique enforced by Identity (`RequireUniqueEmail = true`); `EmailIndex` (non-unique) |
| `UserName` / `NormalizedUserName` | `string?` | `nvarchar(256)` | Yes | `UserNameIndex` unique (filtered); always set to the email |
| `HotelId` | `int?` | `int` | Yes | **FK → `Hotels.Id`** (only set for Managers) |
| *Identity fields* | | | | `PasswordHash`, `SecurityStamp`, `ConcurrencyStamp`, `EmailConfirmed`, `PhoneNumberConfirmed`, `TwoFactorEnabled`, `LockoutEnd`, `LockoutEnabled`, `AccessFailedCount` |

Navigations: `ManagerHotel` (Hotel), `Reservations` (as guest), `RefreshTokens`.

#### `Hotel` → table **`Hotels`**

| Field | C# type | SQL type | Null | Key / Constraint |
|---|---|---|---|---|
| `Id` | `int` | `int` | No | **PK**, identity |
| `Name` | `string` | `nvarchar(max)` | No | |
| `Rating` | `int` | `int` | No | Service validates 0–5 on create |
| `Country` | `string` | `nvarchar(max)` | No | |
| `City` | `string` | `nvarchar(max)` | No | |
| `Address` | `string` | `nvarchar(max)` | No | |

Navigations: `HotelImages`, `Managers` (AppUser), `Rooms`.

#### `HotelImage` → table **`HotelImages`**

| Field | C# type | SQL type | Null | Key / Constraint |
|---|---|---|---|---|
| `Id` | `int` | `int` | No | **PK**, identity |
| `Url` | `string` | `nvarchar(max)` | No | Cloudinary secure URL |
| `PublicId` | `string` | `nvarchar(max)` | No | Cloudinary public ID, used for deletion |
| `HotelId` | `int` | `int` | No | **FK → `Hotels.Id`**, `ON DELETE CASCADE` |

#### `Room` → table **`Rooms`**

| Field | C# type | SQL type | Null | Key / Constraint |
|---|---|---|---|---|
| `Id` | `int` | `int` | No | **PK**, identity |
| `Name` | `string` | `nvarchar(max)` | No | |
| `Price` | `decimal` | `decimal(18,2)` | No | Service validates > 0 |
| `HotelId` | `int` | `int` | No | **FK → `Hotels.Id`**, `ON DELETE CASCADE` |

Navigations: `RoomHotel`, `RoomImages`, `ReservationRooms`.

#### `RoomImage` → table **`RoomImages`**

| Field | C# type | SQL type | Null | Key / Constraint |
|---|---|---|---|---|
| `Id` | `int` | `int` | No | **PK**, identity |
| `Url` | `string` | `nvarchar(max)` | No | |
| `PublicId` | `string` | `nvarchar(max)` | No | |
| `RoomId` | `int` | `int` | No | **FK → `Rooms.Id`**, `ON DELETE CASCADE` |

#### `Reservation` → table **`Reservations`**

| Field | C# type | SQL type | Null | Key / Constraint |
|---|---|---|---|---|
| `Id` | `int` | `int` | No | **PK**, identity |
| `CheckInDate` | `DateTime` | `datetime2` | No | |
| `CheckOutDate` | `DateTime` | `datetime2` | No | |
| `GuestId` | `string` | `nvarchar(450)` | No | **FK → `Users.Id`**, `ON DELETE CASCADE` |

Navigations: `Guest` (AppUser), `ReservationRooms`.

#### `ReservationRoom` → table **`ReservationRooms`** (M:N junction)

| Field | C# type | Null | Key / Constraint |
|---|---|---|---|
| `ReservationId` | `int` | No | **Composite PK (1/2)**, **FK → `Reservations.Id`**, `ON DELETE CASCADE` |
| `RoomId` | `int` | No | **Composite PK (2/2)**, **FK → `Rooms.Id`**, `ON DELETE NO ACTION` |

Configured in `AppDbContext.OnModelCreating` with Fluent API. In practice the service always creates **one** `ReservationRoom` per reservation (see §5.3).

#### `RefreshToken` → table **`RefreshTokens`**

| Field | C# type | SQL type | Null | Key / Constraint |
|---|---|---|---|---|
| `Id` | `Guid` | `uniqueidentifier` | No | **PK** |
| `Token` | `string` | `nvarchar(512)` | No | **Unique index**; 64 random bytes, Base64 |
| `UserId` | `string` | `nvarchar(450)` | No | **FK → `Users.Id`**, `ON DELETE CASCADE` |
| `ExpiresAt` | `DateTimeOffset` | `datetimeoffset` | No | |
| `CreatedAt` | `DateTimeOffset` | `datetimeoffset` | No | |
| `RevokedAt` | `DateTimeOffset?` | `datetimeoffset` | Yes | |
| `IsExpired` / `IsRevoked` / `IsActive` | `bool` | — | — | Computed in C#, **not mapped** |

#### Identity tables (renamed)

`IdentityRoles`, `UserRoles`, `UserClaims`, `UserLogins`, `RoleClaims`, `UserTokens`. These are the standard Identity schemas. All user/role FKs cascade.

### 2.3 Entity Relationship Matrix

| Parent | Child | Cardinality | FK | Required | On Delete |
|---|---|---|---|---|---|
| `Hotel` | `Room` | 1 : N | `Room.HotelId` | Yes | **Cascade** |
| `Hotel` | `HotelImage` | 1 : N | `HotelImage.HotelId` | Yes | **Cascade** |
| `Hotel` | `AppUser` (Manager) | 1 : N (0..1 on user side) | `AppUser.HotelId` | No | ClientSetNull (DB: No Action) |
| `Room` | `RoomImage` | 1 : N | `RoomImage.RoomId` | Yes | **Cascade** |
| `Room` | `ReservationRoom` | 1 : N | `ReservationRoom.RoomId` | Yes | **No Action** |
| `Reservation` | `ReservationRoom` | 1 : N | `ReservationRoom.ReservationId` | Yes | **Cascade** |
| `Room` ⟷ `Reservation` | via `ReservationRoom` | **M : N** | composite PK | — | — |
| `AppUser` (Guest) | `Reservation` | 1 : N | `Reservation.GuestId` | Yes | **Cascade** |
| `AppUser` | `RefreshToken` | 1 : N | `RefreshToken.UserId` | Yes | **Cascade** |
| `IdentityRole` ⟷ `AppUser` | via `UserRoles` | M : N | composite PK | — | Cascade |

> ⚠ **Note:** Because `Room → ReservationRoom` is `NO ACTION`, the database rejects deleting a room that has **any** reservation history, including past stays. The service-level guard only checks active and upcoming bookings (§5.2), so deleting a room with past reservations fails with an FK violation, which surfaces as HTTP 500.

### 2.4 Seed Data

| Type | Records |
|---|---|
| Hotels (via `HasData`) | `1` Hotel 1 — Tbilisi, Georgia, ★5 · `2` Hotel 2 — Berlin, Germany, ★3 · `3` Hotel 3 — Washington D.C, USA, ★4 |
| Rooms (via `HasData`) | `1` Room 1 — 299.99 (Hotel 1) · `2` Room 2 — 150.99 (Hotel 2) · `3` Room 3 — 160.50 (Hotel 3) |
| Admin (runtime, `SeedAdminAsync`) | Creates the `Admin` role and one admin user if missing |

> ⚠ **Security note:** `DataSeeder.SeedAdminAsync` hard-codes the admin's email, **plaintext password**, and personal details in source control. Move these to configuration or secrets and rotate the password.

---

## 3. Security, Authentication & Background Services

### 3.1 Identity Configuration

- Password: min **10** chars; requires digit, uppercase, lowercase, and non-alphanumeric.
- `RequireUniqueEmail = true`; `UserName` is always set to the email.
- New users start with `EmailConfirmed = false` and cannot log in until they verify by OTP.

### 3.2 JWT Access Tokens

| Setting | Value / Source |
|---|---|
| Algorithm | `HmacSha512Signature` (symmetric key from `JWT:Secret`) |
| Issuer / Audience | `HotelManagement-API` / `HotelManagement-Client` |
| Lifetime | `JWT:AccessTokenExpiryMinutes` = **15** min |
| Claims | `sub` (user Id), `email`, `jti` (GUID), one `role` claim per role |
| Validation | Issuer, audience, lifetime, signing key all validated |

The access token is returned in the response body (`result`) of `login` and `refresh-token`.

### 3.3 Refresh Tokens & Rotation

- **Generation:** 64 cryptographically random bytes, Base64-encoded, saved as a `RefreshToken` row. Expiry is `Jwt:RefreshTokenExpiryDays` = **7** days.
- **Delivery:** set as an `HttpOnly`, `Secure`, `SameSite=Strict` cookie named `refreshToken`, scoped to `Path=/api/auth`, with a 10-day cookie expiry.
- **Rotation (`POST /api/auth/refresh-token`):**
  1. Look up the token. Unknown → 400.
  2. If it is not active: expired → 401 *"Refresh token has expired"*; revoked → 401 *"Refresh token has been revoked"*.
  3. Set `RevokedAt = now` on the old token.
  4. Issue a new access token and refresh token, and set the new cookie.
- **Logout (`POST /api/auth/logout`):** revokes the first refresh token found for the current user, then revokes the token in the cookie (if present), and deletes the cookie.
- **Admin revoke (`POST /api/auth/revoke-token`):** revokes a given token. Already inactive → 400.

> ⚠ **Notes:**
> - `refresh-token` reads the token from the **JSON body** (a bare string), **not** from the `refreshToken` cookie the API sets. A browser client can't read an `HttpOnly` cookie, so it can't supply the token this way.
> - There is no token-reuse detection: presenting a revoked token returns 401 but does not revoke the rest of the user's tokens.
> - `logout` has no `[Authorize]` attribute. Called anonymously, `userId` is null, which causes a server error.
> - `LogoutAsync` picks an arbitrary token for the user (`FirstOrDefault`), which may already be revoked.

### 3.4 Email Verification & Password Reset (OTP)

- `OtpService` generates a 6-digit OTP (`RandomNumberGenerator`, 100000–999999) and stores it in Redis at key `otp:{email}` with a **5-minute** absolute expiry.
- A successful validation deletes the key, so each OTP works once.
- **Registration** (any role) sends the OTP email. `POST confirm-email` with `{ email, otp }` sets `EmailConfirmed = true`, enables lockout, and resets the failed-access count.
- **Forgot password** (`POST forgot-password`, body is a bare email string) sends a new OTP. `POST reset-password` with `{ email, otp, newPassword }` validates the OTP and resets the password through an Identity reset token.
- Emails are sent over SMTP (MailKit) using the `EmailSettings:*` config. Both flows use the subject "Account Verification".

> ⚠ **Note:** `LoginAsync` checks `EmailConfirmed` and the password but **never checks lockout or increments failed attempts**, so the lockout settings have no effect.

### 3.5 Background Worker: `RefreshTokenCleanupJob`

| Property | Value |
|---|---|
| Type | `BackgroundService`, registered via `AddHostedService` |
| Interval | `Jobs:RefreshTokenCleanupJob:ExpiryHours` = **1 hour** (`Task.Delay`) |
| Scope | Creates a new DI scope per iteration to resolve `AppDbContext` |
| Action | `ExecuteDeleteAsync` (set-based, no change tracking) on `RefreshTokens WHERE ExpiresAt < now OR RevokedAt IS NOT NULL` |
| Logging | Logs `Information` with the deleted count when > 0; logs `Error` on exceptions and keeps looping |
| Shutdown | Honours the `stoppingToken` |

> ⚠ **Note:** Revoked tokens are hard-deleted within an hour, which leaves no audit trail of revocations. (No `AuditLog` entity exists.)

### 3.6 Cloudinary Integration (`CloudinaryService`)

- Credentials come from `CloudinarySettings:CloudName/ApiKey/ApiSecret`.
- Hotel images are uploaded to the folder `HotelManagement/Hotel_Images`; room images to `HotelManagement/Room_Images`. Both use `UseFilename` and `UniqueFilename`.
- Multi-file uploads run in parallel (`Task.WhenAll`). Empty files are skipped, and if no valid files remain the service returns 400.
- Deleting an image looks up its `PublicId`, calls `DestroyAsync`, and removes the DB row.
- There is **no** validation of file type, size, or count.

### 3.7 Error Handling → HTTP Status

`ErrorHandlingMiddleware` catches all exceptions and returns a `CommonResponse` with `isSuccess = false`:

| Exception | Status |
|---|---|
| `BadRequestException` | 400 |
| `UnauthorizedException` | 401 |
| `NotAllowedException` | 403 |
| `NotFoundException` | 404 |
| anything else (incl. `InternalServerException`, `DbUpdateException`, `NullReferenceException`) | 500 |

The exception message goes back to the client as `message`, including for 500 errors.

### 3.8 RBAC Permissions Matrix

Roles are checked with `[Authorize(Roles = ...)]` only. "Public" means the action has **no `[Authorize]` attribute** and there is no global fallback policy.

| Endpoint | Public | Guest | Manager | Admin |
|---|:-:|:-:|:-:|:-:|
| `POST /api/auth/register` | ✅ | ✅ | ✅ | ✅ |
| `POST /api/auth/register-admin` | | | | ✅ |
| `POST /api/auth/{hotelId}/add-manager` | | | | ✅ |
| `POST /api/auth/login`, `confirm-email`, `forgot-password`, `reset-password`, `refresh-token` | ✅ | ✅ | ✅ | ✅ |
| `POST /api/auth/logout`, `GET /api/auth/me` | ✅¹ | ✅ | ✅ | ✅ |
| `POST /api/auth/revoke-token` | | | | ✅ |
| `GET /api/auth/get-manager/{managerId}` | | | | ✅ |
| `DELETE /api/auth/guest/{guestId}/delete-guest` | | | | ✅ |
| `DELETE /api/auth/managers/{managerId}/delete-manager` | | | | ✅ |
| `GET /api/hotels/get/{id}`, `get-all`, `search`, `{id}/get-with-manager` | ✅ | ✅ | ✅ | ✅ |
| `POST /api/hotels/create-hotel` | | | | ✅ |
| `PATCH /api/hotels/update-hotel/{hotelId}` | | | ✅² | ✅ |
| `DELETE /api/hotels/delete-hotel/{hotelId}` | | | | ✅ |
| `GET /api/hotels/{hotelId}/rooms/{roomId}`, `get-by-price`, `get-all-of-hotel` | ✅ | ✅ | ✅ | ✅ |
| `GET /api/hotels/rooms/get-all` | | | | ✅ |
| `POST/PATCH/DELETE` rooms | | | ✅² | ✅ |
| `POST /api/hotels/{hotelId}/reservations` | | ✅ | | |
| `GET /api/hotels/reservations/search` | | ✅ | | |
| `GET /api/hotels/reservations/{id}`, `{hotelId}/reservations/get`, `reservations/get-all-of-guest` | ✅¹ | ✅ | ✅ | ✅ |
| `PATCH .../reservations/{id}/update`, `DELETE .../reservations/{id}/remove` | ✅¹ | ✅ | ✅ | ✅ |

¹ **⚠ Not protected.** These endpoints work without a token. Endpoints that read the user Id from claims fail with a server error when called anonymously, while `GET /reservations/{id}`, `GET /{hotelId}/reservations/get`, `PATCH update`, and `DELETE remove` **succeed for anyone, on any reservation**.
² **⚠ No hotel-ownership check.** A Manager can edit any hotel, or create, edit, or delete rooms in any hotel. The Manager's `HotelId` is never compared to the route `hotelId`.

> ⚠ **Note:** There are no ownership checks on reservations either. A guest can view, update, or delete another guest's reservation by Id.

---

## 4. REST API Directory

### 4.1 Standard Response Envelope (`CommonResponse`)

Every endpoint, on success or error, returns:

```json
{
  "message": "Request Processed successfully",
  "httpStatusCode": 200,
  "isSuccess": true,
  "result": { }
}
```

| Field | Type | Notes |
|---|---|---|
| `message` | string | Default success text is `"Request Processed successfully"`; some auth endpoints use custom text. On errors, this is the exception message. |
| `httpStatusCode` | int | Mirrors the HTTP status code |
| `isSuccess` | bool | `false` for anything produced by the middleware |
| `result` | any / null | Payload. `null` on errors and on void operations. |

**Pagination.** `PagedRequestDto` query parameters are `pageSize` (default 10), `pageNumber` (default 1), `sortBy` (default `"name"`), and `ascending` (default `true`). Paged results come back as `PagedResponseDto<T>`:

```json
{ "items": [ ], "totalCount": 42, "pageSize": 10, "pageNumber": 1, "totalPages": 5 }
```

Sort keys by resource (unknown values fall back to `Id`):
- **Hotels:** `country`, `city`, `rating`. The default `"name"` is not a hotel key, so hotels sort by `Id` by default.
- **Rooms:** `name`, `price`.
- **Reservations:** `checkout`, and `checjin` (sic). ⚠ Because of that typo, `checkin` does not sort by check-in date.

**Create/update/delete return values.** Most write endpoints return the `int` from `SaveChangesAsync`, which is the number of affected rows, **not** the new entity's Id.

### 4.2 Auth — `api/auth` (`AuthController`)

| Method | Route | Auth | Body / Params | `result` |
|---|---|---|---|---|
| POST | `/api/auth/register` | Public | `RegistrationRequestDto` | New user Id (string). **201** |
| POST | `/api/auth/register-admin` | Admin | `RegistrationRequestDto` | New user Id. **201** |
| POST | `/api/auth/{hotelId}/add-manager` | Admin | route `hotelId:int`; `RegistrationRequestDto` | New manager Id. **200** |
| POST | `/api/auth/login` | Public | `LoginRequestDto` | Access token (string); sets `refreshToken` cookie |
| POST | `/api/auth/logout` | *(none)* | cookie `refreshToken` (optional) | null; deletes cookie |
| POST | `/api/auth/refresh-token` | Public | JSON string: `"<refreshToken>"` | New access token; sets new cookie |
| POST | `/api/auth/revoke-token` | Admin | JSON string: `"<refreshToken>"` | null |
| POST | `/api/auth/confirm-email` | Public | `EmailConfirmationDto` | null |
| GET | `/api/auth/me` | *(none)* | — | `GuestForGettingDto` (used for any role) |
| GET | `/api/auth/get-manager/{managerId}` | Admin | route `managerId:string` | `ManagerForGettingDto` |
| DELETE | `/api/auth/guest/{guestId}/delete-guest` | Admin | route `guestId:string` | `1` (see §5.2 — **does not delete**) |
| DELETE | `/api/auth/managers/{managerId}/delete-manager` | Admin | route `managerId:string` | `1` |
| POST | `/api/auth/forgot-password` | Public | JSON string: `"user@example.com"` | null |
| POST | `/api/auth/reset-password` | Public | `PasswordResetDto` | null |

**DTOs**

```text
RegistrationRequestDto { firstName: string, lastName?: string, email: string, password: string,
                         personalNumber: string, phoneNumber: string }
LoginRequestDto        { email: string, password: string }
EmailConfirmationDto   { email: string, otp: string }
PasswordResetDto       { email: string, newPassword: string, otp: string }
GuestForGettingDto     { id, firstName, lastName, email, personalNumber, phoneNumber }
ManagerForGettingDto   { id, firstName, lastName, email, personalNumber, phoneNumber, hotelId: int }
```

### 4.3 Hotels — `api/hotels` (`HotelController`)

| Method | Route | Auth | Body / Params | `result` |
|---|---|---|---|---|
| POST | `/api/hotels/create-hotel` | Admin | **multipart/form-data** `HotelForCreatingDto` | rows affected. **201** |
| GET | `/api/hotels/get/{hotelId}` | Public | route `hotelId:int` | `HotelForGettingDto` |
| GET | `/api/hotels/get-all` | Public | query `PagedRequestDto` | `PagedResponseDto<HotelListForGettingDto>` |
| GET | `/api/hotels/{hotelId}/get-with-manager` | Public | route `hotelId:int` | `HotelWithManagerForGettingDto` |
| GET | `/api/hotels/search` | Public | query `countryName?`, `city?`, `rating?` + paging | `PagedResponseDto<HotelListForGettingDto>` |
| PATCH | `/api/hotels/update-hotel/{hotelId}` | Manager, Admin | **multipart** `HotelForUpdatingDto`; query `imageId?:int` (image to delete) | rows affected |
| DELETE | `/api/hotels/delete-hotel/{hotelId}` | Admin | route `hotelId:int` | rows affected |

```text
HotelForCreatingDto  { name, rating:int, country, city, address, hotelImages: IFormFile[] }
HotelForUpdatingDto  { name?, address?, rating?:int, hotelImages?: IFormFile[] }  // null fields ignored
HotelForGettingDto / HotelListForGettingDto
                     { id, name, rating, country, city, address, hotelImages: ImageDto[] }
HotelWithManagerForGettingDto = HotelForGettingDto + { managers: ManagerForGettingDto[] }
ImageDto             { id:int, url, publicId }
```

Search matches country and city exactly, ignoring case, and rating exactly. `country` and `city` cannot be changed through update.

> ⚠ **Note:** `get-with-manager` is public and returns each manager's email, personal number, and phone number.

### 4.4 Rooms — `api/hotels` (`RoomController`)

| Method | Route | Auth | Body / Params | `result` |
|---|---|---|---|---|
| GET | `/api/hotels/{hotelId}/rooms/{roomId}` | Public | route ints | `RoomForGettingDto` |
| GET | `/api/hotels/{hotelId}/rooms/get-by-price` | Public | query `minPrice?`, `maxPrice?`, `date?` + paging | `PagedResponseDto<RoomListForGettingDto>` |
| GET | `/api/hotels/rooms/get-all` | Admin | query paging | `PagedResponseDto<RoomListForGettingDto>` |
| GET | `/api/hotels/{hotelId}/rooms/get-all-of-hotel` | Public | query paging | `PagedResponseDto<RoomListForGettingDto>` |
| POST | `/api/hotels/{hotelId}/rooms/create-new-room` | Manager, Admin | **multipart** `RoomForCreatingDto` | rows affected. **201** |
| PATCH | `/api/hotels/{hotelId}/rooms/{roomId}/update` | Manager, Admin | **multipart** `RoomForUpdatingDto`; query `imageId?` | rows affected |
| DELETE | `/api/hotels/{hotelId}/rooms/{roomId}/remove` | Manager, Admin | route ints | rows affected |

```text
RoomForCreatingDto       { name, price:decimal, roomImages: IFormFile[] }
RoomForUpdatingDto       { name?, price?:decimal, roomImages?: IFormFile[] }   // null fields ignored
RoomForGettingDto / RoomListForGettingDto
                         { id, name, price, roomImages: ImageDto[], hotelId }
RoomForGettingBySearchDto { maxPrice?:decimal, minPrice?:decimal, date?:DateTime }
```

> ⚠ **Note:** `create-new-room` does not check that `hotelId` exists. An invalid Id causes an FK violation, which returns 500.

### 4.5 Reservations — `api/hotels` (`ReservationController`)

| Method | Route | Auth | Body / Params | `result` |
|---|---|---|---|---|
| POST | `/api/hotels/{hotelId}/reservations` | Guest | `ReservationForCreatingDto` | rows affected. **201** |
| GET | `/api/hotels/reservations/{reservationId}` | *(none)* | route int | `ReservationForGettingDto` |
| GET | `/api/hotels/{hotelId}/reservations/get` | *(none)* | query paging | `PagedResponseDto<ReservationListForGettingDto>` |
| GET | `/api/hotels/reservations/search` | Guest | query `roomId?`, `hotelId?`, `active?:bool`, `date?` + paging | `PagedResponseDto<ReservationListForGettingDto>` (always limited to the caller's reservations) |
| GET | `/api/hotels/reservations/get-all-of-guest` | *(none)* | query paging | `PagedResponseDto<ReservationListForGettingDto>` for the caller |
| PATCH | `/api/hotels/reservations/{reservationId}/update` | *(none)* | `ReservationForUpdatingDto` | rows affected |
| DELETE | `/api/hotels/reservations/{reservationId}/remove` | *(none)* | route int | rows affected |

```text
ReservationForCreatingDto  { roomId:int, checkInDate:DateTime, checkOutDate:DateTime }
ReservationForUpdatingDto  { checkInDate:DateTime, checkOutDate:DateTime }
ReservationForGettingDto / ReservationListForGettingDto
                           { id, checkInDate, checkOutDate, guestId }
```

> ⚠ **Bug: `reservations/search` swaps `roomId` and `hotelId`.** The controller calls `GetReservationsBySearchParamsAsync(parameters, roomId, guestId, hotelId, ...)`, but the service signature is `(parameters, hotelId, guestId, roomId, ...)`. A `roomId` filter is applied as a hotel filter, and the other way round.

### 4.6 Infrastructure Endpoints

| Method | Route | Purpose |
|---|---|---|
| GET | `/health` | ASP.NET Core health check (used by the Docker `healthcheck`) |
| GET | `/swagger`, `/swagger/v1/swagger.json` | Swagger UI / OpenAPI document (all environments) |

---

## 5. Business Logic & Domain Validation Rules

### 5.1 Room Availability Algorithm

Endpoint: `GET /api/hotels/{hotelId}/rooms/get-by-price` → `RoomService.GetRoomsByPriceAndAvailabilityAsync`.

Availability is calculated **dynamically by a query**. No availability flag or calendar is stored. A room is returned when **all** of the following hold:

```text
room.HotelId == hotelId
AND (minPrice is null OR room.Price >= minPrice)
AND (maxPrice is null OR room.Price <= maxPrice)
AND NOT EXISTS reservation r linked to room
        WHERE r.CheckInDate <= date AND r.CheckOutDate > date
```

- Availability is checked for a **single night** (`date`), not a stay range. Check-in day counts as occupied; check-out day counts as free.
- Validation: `hotelId > 0`; `minPrice` and `maxPrice` must be > 0 when supplied (else 400).
- ⚠ If `date` is omitted, the comparison is against `NULL` and evaluates to false, so the occupancy filter is skipped and **every** room in the price range is returned as available.
- `minPrice > maxPrice` is not rejected and simply returns no rooms.

**Booking-time conflict check** (`CreateReservationAsync`) uses the standard half-open interval overlap test over a date **range**:

```text
conflict exists if ANY reservation on model.RoomId satisfies
    existing.CheckInDate < new.CheckOutDate AND existing.CheckOutDate > new.CheckInDate
```

This lets back-to-back stays share a turnover day (one guest checks out the day the next checks in).

### 5.2 Deletion Guard Constraints

| Entity | Guard as implemented | Notes |
|---|---|---|
| **Hotel** (`DeleteHotelAsync`) | `hotelId > 0`; must exist; **rejected (403) if the hotel has any rooms**; then rejected if any room has a reservation with `CheckOutDate > UtcNow` | ⚠ The reservation check can never run, because any hotel with rooms is already rejected. In effect, only room-less hotels can be deleted. Hotel images cascade in the DB, but their Cloudinary assets are **not** deleted. |
| **Room** (`DeleteRoomAsync`) | IDs > 0; room must belong to `hotelId`; 403 if it has an **active** reservation (`CheckIn <= now < CheckOut`); 403 if it has an **upcoming** one (`CheckIn > now`) | ⚠ Rooms with only **past** reservations still fail at the DB (`NO ACTION` FK), returning 500. Room images cascade in the DB; Cloudinary assets are not deleted. |
| **Manager** (`DeleteManagerAsync`) | Id not null; user must exist and be in role `Manager` (else 403); hotel must exist; **403 unless the hotel has at least one other manager** | Deletes the Identity user, which cascades their refresh tokens and reservations. |
| **Guest** (`DeleteGuestAsync`) | Id not null; user must exist and be in role `Guest` (else 403); then checks `HasActiveOrUpcomingReservations` (`CheckOutDate > UtcNow`) | ⚠ **Inverted and incomplete.** It throws 404 *"doesn't have any reservations"* when the guest has **no** active reservations, and returns `1` when they do, **without ever deleting the user**. No guest can actually be deleted. |
| **Reservation** (`DeleteReservationAsync`) | Id > 0; must exist | No ownership or date guard. `ReservationRooms` cascade. |

> ⚠ **Note:** Several not-found branches build their message from the null object (for example `$"Manager '{manager.FirstName} ...'"` after `manager is null`). These throw `NullReferenceException` (500) instead of 404. This affects `DeleteManagerAsync`, `DeleteGuestAsync`, `ResetPasswordAsync`, `RegisterManagerAsync`, and `UpdateReservationAsync`.

### 5.3 Reservation Date Validation & Creation Flow

`CreateReservationAsync(hotelId, model, guestId)`:

1. `hotelId > 0`, model not null, `RoomId > 0` (otherwise 400).
2. **`CheckInDate < CheckOutDate`** (otherwise 400 *"Check-in date must be before check-out date"*).
3. The room must exist **in that hotel** (`RoomService.GetRoomAsync(hotelId, roomId)`; otherwise 404).
4. Run the overlap query from §5.1. If there is a conflict → 403 *"The room is already reserved for the requested dates"*.
5. Insert the `Reservation` with `GuestId` from the JWT `sub` claim, then **`SaveChanges` #1**.
6. Insert the `ReservationRoom(reservationId, roomId)`, then **`SaveChanges` #2**.

**Rules that are *not* enforced:**
- Check-in dates in the **past** are accepted.
- There is no maximum stay length and no lead-time rule.
- `DateTime` is stored without timezone (`datetime2`) and compared against `DateTime.UtcNow` elsewhere. Clients must send UTC to get consistent results.

**`UpdateReservationAsync`** maps the new dates directly onto the reservation. ⚠ It does **not** check `CheckIn < CheckOut`, does **not** re-run the overlap check, and does not check ownership, so an update can create double bookings or reversed date ranges.

### 5.4 Transaction & Concurrency Safeguards

**None exist beyond EF Core defaults.**

| Concern | Current state |
|---|---|
| Explicit transactions | None. Reservation creation uses **two separate `SaveChanges` calls**. If step 6 fails, an orphan `Reservation` with no room remains. |
| Double-booking race | The check-then-insert in steps 4–6 is **not atomic**. Two concurrent requests for overlapping dates on the same room can both pass the overlap check and both commit. There is no unique constraint, serializable isolation, row lock (`UPDLOCK/HOLDLOCK`), or optimistic concurrency token (`rowversion`) on `Room` or `Reservation`. |
| Optimistic concurrency | Only Identity's built-in `ConcurrencyStamp` on `Users`. Domain entities have none. |
| Connection resilience | `EnableRetryOnFailure(maxRetryCount: 5, maxRetryDelay: 10s)`. This covers transient faults only. If explicit transactions are added later, they must be wrapped in `Database.CreateExecutionStrategy().ExecuteAsync(...)`, because the retrying strategy rejects user-initiated transactions otherwise. |

**Recommended fix (not implemented):** wrap steps 4–6 in a single `SERIALIZABLE` transaction, or a transaction that locks the room row (`SELECT ... WITH (UPDLOCK, HOLDLOCK)`), inside the execution strategy. Insert `Reservation` and `ReservationRoom` together through the navigation property so a single `SaveChanges` persists both.

### 5.5 Other Validation Rules

| Rule | Where | Behaviour |
|---|---|---|
| Hotel rating 0–5 | `CreateNewHotelAsync` | 403 if out of range |
| Hotel rating ≥ 0 | `UpdateHotelAsync` | 400 if negative. ⚠ **No upper bound on update**, so a rating of 9 is accepted. |
| Room price > 0 | create / update room | 403 if ≤ 0 |
| Image deletion on update | `?imageId=` on hotel/room PATCH | Image must belong to that hotel/room (else 404); removed from Cloudinary and the DB |
| Manager registration | `RegisterManagerAsync` | Hotel must exist; the user is created **before** being linked to the hotel, and not in one transaction |
| Unique user fields | DB indexes + Identity | Email, PersonalNumber, and PhoneNumber must be unique. A duplicate PersonalNumber or PhoneNumber gives a DB exception (500), not a friendly 400. |
| Email format | `EmailService` | Validated with `MailAddress` before sending (400 on failure) |

---

## Appendix A — Configuration Keys

Values are omitted. In production they are supplied through environment variables in `docker-compose.yml`.

| Key | Purpose |
|---|---|
| `ConnectionStrings:DefaultConnection` | SQL Server |
| `ConnectionStrings:Redis` | Redis (OTP cache) |
| `JWT:Secret`, `JWT:Issuer`, `JWT:Audience` | Token signing and validation |
| `JWT:AccessTokenExpiryMinutes` (15), `JWT:RefreshTokenExpiryDays` (7) | Token lifetimes |
| `CloudinarySettings:CloudName/ApiKey/ApiSecret` | Image storage |
| `EmailSettings:Sender/SmtpServer/Port/UseSsl/Username/Password` | SMTP |
| `Jobs:RefreshTokenCleanupJob:ExpiryHours` (1) | Cleanup interval |

## Appendix B — Deployment

- `docker-compose.yml` defines three services:
  - `HMS-Api` (port `5010→8080`)
  - `HMS-DB` (SQL Server 2022, `1433`, persistent volume)
  - `HMS-Redis` (`6379`)

  All three have health checks, and the API waits for the DB and Redis to be healthy before starting.
- The GitHub Actions workflow (`.github/workflows/deploy.yml`) builds the image, pushes it to GHCR, and deploys to an Ubuntu VM over SSH.
- Database migrations apply automatically when the API starts.

## Appendix C — Consolidated Issue List

| # | Severity | Issue | Location |
|---|---|---|---|
| 1 | High | Reservation read, update, and delete endpoints have no auth and no ownership check | `ReservationController` |
| 2 | High | Double-booking race; reservation insert is not transactional | `ReservationService.CreateReservationAsync` |
| 3 | High | Hard-coded admin password in source | `DataSeeder.SeedAdminAsync` |
| 4 | High | Managers are not restricted to their own hotel | `HotelController`, `RoomController` |
| 5 | Medium | `DeleteGuestAsync` guard is inverted and never deletes | `AuthService.DeleteGuestAsync` |
| 6 | Medium | `roomId`/`hotelId` arguments swapped in reservation search | `ReservationController.GetReservationsBySearch` |
| 7 | Medium | Reservation update skips date and overlap validation | `ReservationService.UpdateReservationAsync` |
| 8 | Medium | Room deletion with past reservations → FK violation (500) | `RoomService.DeleteRoomAsync` / FK `NO ACTION` |
| 9 | Medium | `refresh-token` reads the body, not the HttpOnly cookie | `AuthController.RefreshToken` |
| 10 | Medium | Lockout never enforced on login | `AuthService.LoginAsync` |
| 11 | Low | Null dereference inside not-found branches (500 instead of 404) | `AuthService`, `ReservationService` |
| 12 | Low | Hotel deletion's reservation check can never run | `HotelService.DeleteHotelAsync` |
| 13 | Low | Availability search with no `date` ignores occupancy | `RoomService.GetRoomsByPriceAndAvailabilityAsync` |
| 14 | Low | `checjin` sort-key typo; hotels' default sort `"name"` is unsupported | `ReservationService`, `HotelService` |
| 15 | Low | Cloudinary assets are orphaned when hotels or rooms are deleted | `HotelService`, `RoomService` |
| 16 | Low | Hotel rating has no upper bound on update | `HotelService.UpdateHotelAsync` |
| 17 | Info | `UserPhoto`, `Review`, `Amenity`/`HotelAmenity`, `AuditLog` are not implemented | Domain |
