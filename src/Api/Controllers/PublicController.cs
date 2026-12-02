using System.Security.Claims;

public static class PublicController
{
    public static void MapPublicEndpoints(this RouteGroupBuilder api)
    {
        api.MapGet("/services", async (CatalogService service, CancellationToken ct) =>
            Results.Ok(await service.ListActiveAsync(ct)));

        api.MapGet("/gallery", async (int? page, GalleryService service, CancellationToken ct) =>
            Results.Ok(await service.ListAsync(page ?? 1, ct)));

        api.MapGet("/gallery/{id:int}", async (int id, HttpContext context, GalleryService service, CancellationToken ct) =>
        {
            var photo = await service.FindAsync(id, ct);
            if (photo is null) return Results.NotFound();
            context.Response.Headers.CacheControl = "no-cache";
            return Results.File(photo.Content, photo.ContentType);
        });

        api.MapGet("/booking-fees", async (CatalogService service, ITurnstileVerifier turnstile, CancellationToken ct) =>
        {
            var fees = await service.GetBookingFeesAsync(ct);
            return Results.Ok(new { fees.MakeupFee, fees.OvertimePer10Minutes, TurnstileRequired = turnstile.Required });
        });

        api.MapGet("/availability",
            async (DateOnly date, int serviceId, AvailabilityService svc, CancellationToken ct) =>
                TypedResults.Ok(await svc.GetSlotsAsync(date, serviceId, ct)));

        api.MapGet("/bookings/quote", async (int serviceId, HttpContext context, BookingService service, CancellationToken ct) =>
        {
            context.Response.Headers.CacheControl = "no-store";
            var quote = await service.GetQuoteAsync(serviceId, context.User.FindFirstValue(ClaimTypes.NameIdentifier)!, ct);
            return quote is null ? Results.NotFound() : Results.Ok(quote);
        }).RequireAuthorization("Customer");

        api.MapPost("/bookings",
            async (CreateBookingRequest request, ClaimsPrincipal user, BookingService service, CancellationToken ct) =>
                (await service.CreateAsync(request, user.FindFirstValue(ClaimTypes.NameIdentifier)!,
                    user.FindFirstValue(ClaimTypes.Email)!, ct)).ToHttp(booking =>
                    Results.Created("/api/bookings/manage/" + booking.ManageToken,
                        BookingDto.From(booking) with { ManageToken = booking.ManageToken })))
            .RequireAuthorization("Customer")
            .AddEndpointFilter<CsrfFilter>()
            .AddEndpointFilter<ValidationFilter<CreateBookingRequest>>()
            .RequireRateLimiting("booking");

        api.MapGet("/bookings/manage/{token}",
            async (string token, BookingService svc, CancellationToken ct) =>
            {
                var booking = await svc.FindByTokenAsync(token, ct);
                return booking is null ? Results.NotFound() : Results.Ok(booking);
            });

        api.MapPost("/bookings/manage/{token}/cancel",
            async (string token, BookingService service, CancellationToken ct) =>
                (await service.CancelAsync(token, ct)).ToHttp(_ => Results.NoContent()))
            .RequireRateLimiting("booking");
    }
}
