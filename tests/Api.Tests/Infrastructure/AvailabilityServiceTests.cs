using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;
using Shouldly;
using Xunit;

public class AvailabilityServiceTests
{
    static readonly DateOnly Monday = new(2026, 12, 7);
    static readonly DateOnly Sunday = new(2026, 12, 6);
    static readonly DateTimeOffset LongBefore = new(2026, 12, 1, 0, 0, 0, TimeSpan.Zero);

    static DateTime At(DateOnly d, int hour, int minute = 0) =>
        VietnamTime.ToUtc(d, new TimeSpan(hour, minute, 0));

    static (AppDbContext db, AvailabilityService svc) Arrange(
        DateTimeOffset? now = null, int duration = 60, bool active = true)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        var db = new AppDbContext(options);

        db.Services.Add(new Service { Id = 1, Name = "Chân dung", DurationMinutes = duration, IsActive = active });
        db.WorkingHours.Add(new WorkingHour
        {
            Day = DayOfWeek.Monday, Start = new TimeOnly(9, 0), End = new TimeOnly(17, 0),
        });
        db.SaveChanges();

        var clock = new FakeTimeProvider(now ?? LongBefore);
        return (db, new AvailabilityService(new CatalogRepository(db), new ScheduleRepository(db), clock));
    }

    static Booking NewBooking(DateTime start, DateTime end, BookingStatus status) => new()
    {
        ServiceId = 1, StartUtc = start, EndUtc = end, Status = status,
        CustomerName = "A", CustomerEmail = "a@example.com", CustomerPhone = "0900000000",
        ManageToken = Guid.NewGuid().ToString("N"),
    };

    [Fact]
    public async Task Day_without_working_hours_has_no_slots()
    {
        var (_, svc) = Arrange();
        (await svc.GetSlotsAsync(Sunday, 1, default)).ShouldBeEmpty();
    }

    [Fact]
    public async Task Inactive_service_has_no_slots()
    {
        var (_, svc) = Arrange(active: false);
        (await svc.GetSlotsAsync(Monday, 1, default)).ShouldBeEmpty();
    }

    [Theory]
    [InlineData(60, 16, 0, 15)]
    [InlineData(90, 15, 30, 14)]
    [InlineData(120, 15, 0, 13)]
    public async Task Last_slot_never_runs_past_closing_time(int duration, int lastHour, int lastMinute, int count)
    {
        var (_, svc) = Arrange(duration: duration);

        var slots = await svc.GetSlotsAsync(Monday, 1, default);

        slots.First().ShouldBe(At(Monday, 9));
        slots.Last().ShouldBe(At(Monday, lastHour, lastMinute));
        slots.Count.ShouldBe(count);
    }

    [Fact]
    public async Task Slots_less_than_two_hours_ahead_are_removed()
    {
        // 08:01 giờ VN: sớm nhất là 10:01, nên slot đầu tiên là 10:30
        var now = new DateTimeOffset(At(Monday, 8, 1), TimeSpan.Zero);
        var (_, svc) = Arrange(now);

        (await svc.GetSlotsAsync(Monday, 1, default)).First().ShouldBe(At(Monday, 10, 30));
    }

    [Fact]
    public async Task Slot_exactly_two_hours_ahead_is_kept()
    {
        var now = new DateTimeOffset(At(Monday, 8), TimeSpan.Zero);
        var (_, svc) = Arrange(now);

        (await svc.GetSlotsAsync(Monday, 1, default)).First().ShouldBe(At(Monday, 10));
    }

    [Fact]
    public async Task Active_booking_blocks_every_overlapping_slot()
    {
        var (db, svc) = Arrange();
        db.Bookings.Add(NewBooking(At(Monday, 10), At(Monday, 11), BookingStatus.Confirmed));
        db.SaveChanges();

        var slots = await svc.GetSlotsAsync(Monday, 1, default);

        slots.ShouldNotContain(At(Monday, 9, 30));   // 9:30–10:30 chồng lên
        slots.ShouldNotContain(At(Monday, 10));
        slots.ShouldNotContain(At(Monday, 10, 30));
        slots.ShouldContain(At(Monday, 9));          // 9:00–10:00 sát nhưng không chồng
        slots.ShouldContain(At(Monday, 11));
    }

    [Fact]
    public async Task Cancelled_booking_does_not_block()
    {
        var (db, svc) = Arrange();
        db.Bookings.Add(NewBooking(At(Monday, 10), At(Monday, 11), BookingStatus.Cancelled));
        db.SaveChanges();

        (await svc.GetSlotsAsync(Monday, 1, default)).ShouldContain(At(Monday, 10));
    }

    [Fact]
    public async Task Time_off_blocks_only_its_own_range()
    {
        var (db, svc) = Arrange();
        db.TimeOffs.Add(new TimeOff { StartUtc = At(Monday, 12), EndUtc = At(Monday, 13), Reason = "Nghỉ trưa" });
        db.SaveChanges();

        var slots = await svc.GetSlotsAsync(Monday, 1, default);

        slots.ShouldNotContain(At(Monday, 11, 30));
        slots.ShouldNotContain(At(Monday, 12));
        slots.ShouldNotContain(At(Monday, 12, 30));
        slots.ShouldContain(At(Monday, 11));
        slots.ShouldContain(At(Monday, 13));
    }

    [Fact]
    public async Task Full_day_off_leaves_no_slots()
    {
        var (db, svc) = Arrange();
        db.TimeOffs.Add(new TimeOff
        {
            StartUtc = At(Monday, 0), EndUtc = VietnamTime.ToUtc(Monday.AddDays(1), TimeSpan.Zero),
        });
        db.SaveChanges();

        (await svc.GetSlotsAsync(Monday, 1, default)).ShouldBeEmpty();
    }
}
