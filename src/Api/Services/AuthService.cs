using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;

public class AuthService(SignInManager<IdentityUser> signIn, UserManager<IdentityUser> users,
    CustomerAccountRepository accounts, BookingRepository bookings)
{
    public async Task<bool> SignInAsync(LoginRequest request, string role)
    {
        if (string.IsNullOrWhiteSpace(request.Email) || string.IsNullOrEmpty(request.Password)) return false;
        var user = await users.FindByNameAsync(request.Email.Trim());
        return user is not null && await users.IsInRoleAsync(user, role) &&
            await users.HasPasswordAsync(user) &&
            (await signIn.PasswordSignInAsync(user, request.Password,
                isPersistent: false, lockoutOnFailure: role != "Admin")).Succeeded;
    }

    public async Task<Result<bool>> SignInGoogleCustomerAsync(VerifiedGoogleUser identity, CancellationToken ct)
    {
        const string provider = "Google";
        var email = NormalizeEmail(identity.Email);
        if (email is null) return Result<bool>.Fail("Email Google không hợp lệ.", ErrorKind.Invalid);

        var user = await users.FindByLoginAsync(provider, identity.Subject);
        if (user is null)
        {
            if (await users.FindByNameAsync(email) is not null)
                return Result<bool>.Fail("Email này đã được sử dụng.");

            user = new IdentityUser { UserName = email, Email = email, EmailConfirmed = true };
            var name = identity.Name?.Trim();
            var created = await accounts.CreateAsync(user, password: null,
                name is { Length: > 0 and <= 100 } ? name : null, ct, new(provider, identity.Subject, "Google"));
            if (!created.Succeeded)
                return Result<bool>.Fail("Không tạo được tài khoản Google.", ErrorKind.Invalid);
        }
        if (!await users.IsInRoleAsync(user, "Customer") || !await signIn.CanSignInAsync(user) ||
            await users.IsLockedOutAsync(user))
            return Result<bool>.Fail("Không đăng nhập được tài khoản Google.", ErrorKind.Invalid);

        await signIn.SignInAsync(user, isPersistent: false, authenticationMethod: provider);
        return Result<bool>.Ok(true);
    }

    public async Task<Result<bool>> RegisterCustomerAsync(RegisterCustomerRequest request, CancellationToken ct)
    {
        var email = NormalizeEmail(request.Email);
        if (email is null)
            return Result<bool>.Fail("Địa chỉ email không hợp lệ.", ErrorKind.Invalid);
        if (request.Password is not { Length: >= 12 and <= 128 })
            return Result<bool>.Fail("Mật khẩu phải dài từ 12 đến 128 ký tự.", ErrorKind.Invalid);

        var name = request.Name?.Trim();
        if (name is { Length: 0 or > 100 })
            return Result<bool>.Fail("Họ tên phải có từ 1 đến 100 ký tự.", ErrorKind.Invalid);

        var phone = request.Phone?.Trim();
        if (phone is not null && !IsValidPhone(phone))
            return Result<bool>.Fail("Số điện thoại không hợp lệ.", ErrorKind.Invalid);

        var user = new IdentityUser { UserName = email, Email = email, PhoneNumber = phone };
        var result = await accounts.CreateAsync(user, request.Password, name, ct);
        if (!result.Succeeded)
        {
            if (result.Errors.Any(e => e.Code is "DuplicateUserName" or "DuplicateEmail"))
                return Result<bool>.Fail("Email này đã được sử dụng. Bạn có thể đăng nhập bằng tài khoản hiện có.");

            return Result<bool>.Fail(
                "Mật khẩu cần ít nhất 12 ký tự, gồm chữ hoa, chữ thường, số và ký tự đặc biệt.", ErrorKind.Invalid);
        }

        await signIn.SignInAsync(user, isPersistent: false);
        return Result<bool>.Ok(true);
    }

    public async Task<CustomerProfile> GetCustomerProfileAsync(string id, CancellationToken ct)
    {
        var profile = await accounts.FindProfileAsync(id, ct);
        if (profile is null) return new(null, null, null);
        if (profile.Name is null || profile.Phone is null)
        {
            var latest = await bookings.FindLatestCustomerContactAsync(id, ct);
            return profile with { Name = profile.Name ?? latest.Name, Phone = profile.Phone ?? latest.Phone };
        }

        return profile;
    }

    public async Task<Result<CustomerProfile>> UpdateCustomerProfileAsync(
        string id, UpdateCustomerProfileRequest request, CancellationToken ct)
    {
        var name = request.Name?.Trim();
        if (name is not { Length: > 0 and <= 100 })
            return Result<CustomerProfile>.Fail("Họ tên phải có từ 1 đến 100 ký tự.", ErrorKind.Invalid);
        var phone = request.Phone?.Trim();
        if (phone is null || !IsValidPhone(phone))
            return Result<CustomerProfile>.Fail("Số điện thoại không hợp lệ.", ErrorKind.Invalid);
        var email = NormalizeEmail(request.Email);
        if (email is null)
            return Result<CustomerProfile>.Fail("Địa chỉ email không hợp lệ.", ErrorKind.Invalid);

        var customer = await users.FindByIdAsync(id);
        if (customer is null) return Result<CustomerProfile>.NotFound();

        var emailChanged = !string.Equals(customer.Email, email, StringComparison.OrdinalIgnoreCase);
        if (emailChanged)
        {
            if (request.CurrentPassword is not { Length: > 0 and <= 128 } password)
                return Result<CustomerProfile>.Fail("Nhập mật khẩu hiện tại để đổi email.", ErrorKind.Invalid);
            if (!(await signIn.CheckPasswordSignInAsync(customer, password, lockoutOnFailure: true)).Succeeded)
                return Result<CustomerProfile>.Fail("Mật khẩu hiện tại không đúng hoặc tài khoản đang bị khóa.", ErrorKind.Invalid);
        }

        var updated = await accounts.UpdateAsync(customer, name, phone, email, emailChanged, ct);
        if (!updated.Succeeded)
            return Result<CustomerProfile>.Fail(updated.Errors.Any(e => e.Code is "DuplicateUserName" or "DuplicateEmail")
                ? "Email này đã được sử dụng."
                : "Không lưu được thông tin. Vui lòng tải lại và thử lại.");

        if (emailChanged) await signIn.RefreshSignInAsync(customer);
        return Result<CustomerProfile>.Ok(new(name, customer.Email, phone));
    }

    static string? NormalizeEmail(string? email)
    {
        email = email?.Trim().ToLowerInvariant();
        return email is { Length: > 0 and <= 200 } && new EmailAddressAttribute().IsValid(email) ? email : null;
    }

    static bool IsValidPhone(string phone) =>
        phone.Length <= 13 && Regex.IsMatch(phone, CustomerContact.PhonePattern);

    public Task SignOutAsync() => signIn.SignOutAsync();
}
