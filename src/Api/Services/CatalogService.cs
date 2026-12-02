using Microsoft.Extensions.Caching.Hybrid;

public class CatalogService(CatalogRepository repository, HybridCache cache)
{
    const string ActiveServicesCacheKey = "services:active";

    public async Task<BookingFeeDto> GetBookingFeesAsync(CancellationToken ct)
    {
        var fees = await repository.GetBookingFeesAsync(ct);
        return new(fees.MakeupFee, fees.OvertimePer10Minutes);
    }

    public async Task<Result<BookingFeeDto>> UpdateBookingFeesAsync(BookingFeeRequest request, CancellationToken ct)
    {
        if (!IsValidFee(request.MakeupFee) || !IsValidFee(request.OvertimePer10Minutes))
            return Result<BookingFeeDto>.Fail("Mỗi mức phí phải là số nguyên dương tối đa 999.999.999.999 đồng.",
                ErrorKind.Invalid);

        var fees = await repository.GetBookingFeesAsync(ct);
        fees.MakeupFee = request.MakeupFee;
        fees.OvertimePer10Minutes = request.OvertimePer10Minutes;
        await repository.SaveAsync(ct);
        return Result<BookingFeeDto>.Ok(new(fees.MakeupFee, fees.OvertimePer10Minutes));
    }

    static bool IsValidFee(decimal amount) => amount is > 0 and <= 999_999_999_999 && amount == decimal.Truncate(amount);

    public ValueTask<List<ServiceDto>> ListActiveAsync(CancellationToken ct) =>
        cache.GetOrCreateAsync(ActiveServicesCacheKey,
            async token => await repository.ListActiveAsync(token),
            new HybridCacheEntryOptions { Expiration = TimeSpan.FromMinutes(5) },
            cancellationToken: ct);

    public Task<List<AdminServiceDto>> ListAllAsync(CancellationToken ct) => repository.ListAllAsync(ct);

    public async Task<Result<AdminServiceDto>> CreateAsync(AdminServiceRequest request, CancellationToken ct)
    {
        if (Validate(request) is { } errors) return Result<AdminServiceDto>.Invalid(errors);

        var service = new Service { Name = request.Name };
        Apply(service, request);
        await repository.AddAsync(service, ct);
        await cache.RemoveAsync(ActiveServicesCacheKey, ct);
        return Result<AdminServiceDto>.Ok(ToDto(service));
    }

    public async Task<Result<AdminServiceDto>> UpdateAsync(int id, AdminServiceRequest request, CancellationToken ct)
    {
        if (Validate(request) is { } errors) return Result<AdminServiceDto>.Invalid(errors);

        var service = await repository.FindAsync(id, ct);
        if (service is null) return Result<AdminServiceDto>.NotFound();

        Apply(service, request);
        await repository.SaveAsync(ct);
        await cache.RemoveAsync(ActiveServicesCacheKey, ct);
        return Result<AdminServiceDto>.Ok(ToDto(service));
    }

    static Dictionary<string, string[]>? Validate(AdminServiceRequest request)
    {
        var errors = new Dictionary<string, string[]>();
        var step = AvailabilityService.StepMinutes;

        if (string.IsNullOrWhiteSpace(request.Name) || request.Name.Trim().Length > 100)
            errors["name"] = ["Tên gói bắt buộc, tối đa 100 ký tự."];
        if (request.Description is { Length: > 500 })
            errors["description"] = ["Mô tả tối đa 500 ký tự."];
        if (request.DurationMinutes < step || request.DurationMinutes > 480 || request.DurationMinutes % step != 0)
            errors["durationMinutes"] = [$"Thời lượng phải là bội số của {step} phút, tối đa 480 phút."];
        if (request.Price < 0)
            errors["price"] = ["Giá không được âm."];

        return errors.Count == 0 ? null : errors;
    }

    static void Apply(Service service, AdminServiceRequest request)
    {
        service.Name = request.Name.Trim();
        service.Description = request.Description?.Trim() ?? "";
        service.DurationMinutes = request.DurationMinutes;
        service.Price = request.Price;
        service.IsActive = request.IsActive;
    }

    static AdminServiceDto ToDto(Service service) =>
        new(service.Id, service.Name, service.Description, service.DurationMinutes, service.Price, service.IsActive);
}
