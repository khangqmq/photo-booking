public record RegisterCustomerRequest(string Email, string Password, string? Name = null, string? Phone = null);

public record CustomerProfile(string? Name, string? Email, string? Phone);

public record UpdateCustomerProfileRequest(string Name, string Email, string Phone, string? CurrentPassword = null);
