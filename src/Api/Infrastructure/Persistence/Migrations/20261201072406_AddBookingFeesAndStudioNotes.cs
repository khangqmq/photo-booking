using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PhotoBooking.Api.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddBookingFeesAndStudioNotes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "ActualMinutes",
                table: "Bookings",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "BasePrice",
                table: "Bookings",
                type: "decimal(12,0)",
                precision: 12,
                scale: 0,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "MakeupFee",
                table: "Bookings",
                type: "decimal(12,0)",
                precision: 12,
                scale: 0,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "OvertimePer10Minutes",
                table: "Bookings",
                type: "decimal(12,0)",
                precision: 12,
                scale: 0,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "StudioNote",
                table: "Bookings",
                type: "nvarchar(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "BookingFees",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    MakeupFee = table.Column<decimal>(type: "decimal(12,0)", precision: 12, scale: 0, nullable: true),
                    OvertimePer10Minutes = table.Column<decimal>(type: "decimal(12,0)", precision: 12, scale: 0, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BookingFees", x => x.Id);
                });

            migrationBuilder.InsertData(
                table: "BookingFees",
                columns: new[] { "Id", "MakeupFee", "OvertimePer10Minutes" },
                values: new object[] { 1, null, null });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "BookingFees");

            migrationBuilder.DropColumn(
                name: "ActualMinutes",
                table: "Bookings");

            migrationBuilder.DropColumn(
                name: "BasePrice",
                table: "Bookings");

            migrationBuilder.DropColumn(
                name: "MakeupFee",
                table: "Bookings");

            migrationBuilder.DropColumn(
                name: "OvertimePer10Minutes",
                table: "Bookings");

            migrationBuilder.DropColumn(
                name: "StudioNote",
                table: "Bookings");
        }
    }
}
