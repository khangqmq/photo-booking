using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PhotoBooking.Api.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddBookingRevenue : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "RecognizedRevenue",
                table: "Bookings",
                type: "decimal(18,0)",
                precision: 18,
                scale: 0,
                nullable: true);

            migrationBuilder.Sql("""
                UPDATE booking
                SET RecognizedRevenue = booking.BasePrice
                    - COALESCE(booking.LoyaltyDiscount, 0)
                    + COALESCE(booking.MakeupFee, 0)
                    + CASE WHEN elapsed.Microseconds > 0
                        THEN booking.OvertimePer10Minutes * CEILING(elapsed.Microseconds / 600000000.0)
                        ELSE 0 END
                FROM dbo.Bookings AS booking
                CROSS APPLY (VALUES (DATEDIFF_BIG(microsecond, booking.EndUtc,
                    DATEADD(minute, booking.ActualMinutes, booking.StartUtc)))) AS elapsed(Microseconds)
                WHERE booking.Status = N'Completed' AND booking.BasePrice IS NOT NULL;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "RecognizedRevenue",
                table: "Bookings");
        }
    }
}
