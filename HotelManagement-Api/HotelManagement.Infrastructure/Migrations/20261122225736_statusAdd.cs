using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HotelManagement.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class statusAdd : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Status",
                table: "Reservations",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "");

            migrationBuilder.UpdateData(
                table: "Hotels",
                keyColumn: "Id",
                keyValue: 1,
                column: "Description",
                value: "A flagship five-star retreat in Tbilisi blending Georgian hospitality with refined modern elegance. Enjoy spacious rooms, attentive service, and a prime base for exploring the city's historic streets, vibrant dining scene, and dramatic surroundings.");

            migrationBuilder.UpdateData(
                table: "Hotels",
                keyColumn: "Id",
                keyValue: 2,
                column: "Description",
                value: "A dependable, well-kept three-star hotel in Berlin offering clean, comfortable rooms and straightforward amenities for city travelers. Conveniently positioned for getting around town, resting up after sightseeing, and enjoying great everyday value.");

            migrationBuilder.UpdateData(
                table: "Hotels",
                keyColumn: "Id",
                keyValue: 3,
                column: "Description",
                value: "A polished four-star hotel in Washington, D.C. combining classic comfort with convenient access to the capital's monuments, museums, and business districts. Well-suited for both leisure visitors and working trips looking for quality and ease.");

            migrationBuilder.UpdateData(
                table: "Rooms",
                keyColumn: "Id",
                keyValue: 1,
                column: "Description",
                value: "Spacious and refined suite featuring elevated views, a dedicated lounge area, plush bedding, and generous natural light. Designed for travelers looking for extra comfort, quiet relaxation, and a standout stay.");

            migrationBuilder.UpdateData(
                table: "Rooms",
                keyColumn: "Id",
                keyValue: 2,
                column: "Description",
                value: "Clean, comfortable, and thoughtfully laid out with everything you need for a restful stay, including a cozy bed, climate control, workspace, and private bathroom. Practical value without sacrificing everyday comfort.");

            migrationBuilder.UpdateData(
                table: "Rooms",
                keyColumn: "Id",
                keyValue: 3,
                column: "Description",
                value: "A step up from standard accommodations, offering a brighter layout, extra seating or storage space, and a calmer atmosphere ideal for longer stays or unwinding after a busy day. Balanced comfort right between standard and luxury rates.");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Status",
                table: "Reservations");

            migrationBuilder.UpdateData(
                table: "Hotels",
                keyColumn: "Id",
                keyValue: 1,
                column: "Description",
                value: "");

            migrationBuilder.UpdateData(
                table: "Hotels",
                keyColumn: "Id",
                keyValue: 2,
                column: "Description",
                value: "");

            migrationBuilder.UpdateData(
                table: "Hotels",
                keyColumn: "Id",
                keyValue: 3,
                column: "Description",
                value: "");

            migrationBuilder.UpdateData(
                table: "Rooms",
                keyColumn: "Id",
                keyValue: 1,
                column: "Description",
                value: "");

            migrationBuilder.UpdateData(
                table: "Rooms",
                keyColumn: "Id",
                keyValue: 2,
                column: "Description",
                value: "");

            migrationBuilder.UpdateData(
                table: "Rooms",
                keyColumn: "Id",
                keyValue: 3,
                column: "Description",
                value: "");
        }
    }
}
