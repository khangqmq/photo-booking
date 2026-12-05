public static class AdminController
{
    public static void MapAdminEndpoints(this WebApplication app)
    {
        var admin = app.MapGroup("/api/admin")
            .RequireAuthorization("Admin")
            .AddEndpointFilter<CsrfFilter>();

        admin.MapGet("/revenue", async (DateOnly from, DateOnly to, AdminBookingService service, CancellationToken ct) =>
            (await service.RevenueAsync(from, to, ct)).ToHttp());

        admin.MapPost("/gallery", async (string name, HttpRequest request, GalleryService service, CancellationToken ct) =>
            (await service.UploadAsync(name, request.Body, request.ContentLength, ct))
                .ToHttp(photo => Results.Created($"/api/gallery/{photo.Id}", photo)));

        admin.MapDelete("/gallery/{id:int}", async (int id, GalleryService service, CancellationToken ct) =>
            await service.DeleteAsync(id, ct) ? Results.NoContent() : Results.NotFound());

        admin.MapGet("/services", async (CatalogService service, CancellationToken ct) =>
            Results.Ok(await service.ListAllAsync(ct)));

        admin.MapPut("/booking-fees", async (BookingFeeRequest request, CatalogService service, CancellationToken ct) =>
            (await service.UpdateBookingFeesAsync(request, ct)).ToHttp());

        admin.MapPost("/services", async (AdminServiceRequest request, CatalogService service, CancellationToken ct) =>
            (await service.CreateAsync(request, ct))
                .ToHttp(dto => Results.Created("/api/admin/services/" + dto.Id, dto)));

        admin.MapPut("/services/{id:int}",
            async (int id, AdminServiceRequest request, CatalogService service, CancellationToken ct) =>
                (await service.UpdateAsync(id, request, ct)).ToHttp());

        admin.MapGet("/bookings", async (DateOnly from, DateOnly to, string? status, int? page, int? pageSize,
            AdminBookingService service, CancellationToken ct) =>
            (await service.ListAsync(from, to, status, page, pageSize, ct)).ToHttp());

        admin.MapGet("/bookings/{id:guid}", async (Guid id, AdminBookingService service, CancellationToken ct) =>
        {
            var booking = await service.FindAsync(id, ct);
            return booking is null ? Results.NotFound() : Results.Ok(booking);
        });

        admin.MapPut("/bookings/{id:guid}",
            async (Guid id, UpdateBookingDetailsRequest request, AdminBookingService service, CancellationToken ct) =>
                (await service.UpdateDetailsAsync(id, request, ct)).ToHttp());

        admin.MapPost("/bookings/{id:guid}/confirm",
            async (Guid id, BookingActionRequest request, AdminBookingService service, CancellationToken ct) =>
                (await service.ConfirmAsync(id, request, ct)).ToHttp());

        admin.MapPost("/bookings/{id:guid}/cancel",
            async (Guid id, BookingActionRequest request, AdminBookingService service, CancellationToken ct) =>
                (await service.CancelAsync(id, request, ct)).ToHttp());

        admin.MapPost("/bookings/{id:guid}/complete",
            async (Guid id, BookingActionRequest request, AdminBookingService service, CancellationToken ct) =>
                (await service.CompleteAsync(id, request, ct)).ToHttp());

        admin.MapGet("/working-hours", async (ScheduleService service, CancellationToken ct) =>
            Results.Ok(await service.ListWorkingHoursAsync(ct)));

        admin.MapPut("/working-hours", async (List<WorkingHourDto> rows, ScheduleService service, CancellationToken ct) =>
            (await service.ReplaceWorkingHoursAsync(rows, ct)).ToHttp(_ => Results.NoContent()));

        admin.MapGet("/time-off", async (ScheduleService service, CancellationToken ct) =>
            Results.Ok(await service.ListTimeOffAsync(ct)));

        admin.MapPost("/time-off", async (TimeOffRequest request, ScheduleService service, CancellationToken ct) =>
            (await service.AddTimeOffAsync(request, ct)).ToHttp());

        admin.MapDelete("/time-off/{id:int}", async (int id, ScheduleService service, CancellationToken ct) =>
            await service.DeleteTimeOffAsync(id, ct) ? Results.NoContent() : Results.NotFound());
    }
}
