public record RevenueDayDto(DateOnly Date, decimal Revenue, int CompletedCount, int UnpricedCount);
public record RevenueDto(decimal TotalRevenue, int CompletedCount, int UnpricedCount, List<RevenueDayDto> Daily);
