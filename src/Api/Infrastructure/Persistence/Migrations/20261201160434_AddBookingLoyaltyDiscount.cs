using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PhotoBooking.Api.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddBookingLoyaltyDiscount : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "LoyaltyDiscount",
                table: "Bookings",
                type: "decimal(12,0)",
                precision: 12,
                scale: 0,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "LoyaltyDiscount",
                table: "Bookings");
        }
    }
}
