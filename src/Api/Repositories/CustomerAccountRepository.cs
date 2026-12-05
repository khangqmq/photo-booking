using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Npgsql;

public class CustomerAccountRepository(AppDbContext db, UserManager<IdentityUser> users)
{
    public Task<CustomerProfile?> FindProfileAsync(string id, CancellationToken ct) =>
        db.Users.AsNoTracking().Where(u => u.Id == id)
            .Select(u => new CustomerProfile(
                db.UserClaims.Where(c => c.UserId == u.Id && c.ClaimType == ClaimTypes.GivenName)
                    .OrderBy(c => c.Id).Select(c => c.ClaimValue).FirstOrDefault(),
                u.Email, u.PhoneNumber))
            .FirstOrDefaultAsync(ct);

    public async Task<IdentityResult> CreateAsync(IdentityUser user, string? password, string? name, CancellationToken ct,
        UserLoginInfo? externalLogin = null)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        try
        {
            var result = password is null ? await users.CreateAsync(user) : await users.CreateAsync(user, password);
            if (!result.Succeeded) return result;

            result = await users.AddToRoleAsync(user, "Customer");
            if (!result.Succeeded) return result;

            if (externalLogin is not null)
            {
                result = await users.AddLoginAsync(user, externalLogin);
                if (!result.Succeeded) return result;
            }

            if (name is not null)
            {
                result = await users.AddClaimAsync(user, new Claim(ClaimTypes.GivenName, name));
                if (!result.Succeeded) return result;
            }

            await transaction.CommitAsync(ct);
            return result;
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            return IdentityResult.Failed(new IdentityError { Code = "DuplicateUserName" });
        }
    }

    public async Task<IdentityResult> UpdateAsync(IdentityUser user, string name, string phone,
        string email, bool emailChanged, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        try
        {
            if (user.PhoneNumber != phone)
            {
                user.PhoneNumber = phone;
                user.PhoneNumberConfirmed = false;
            }

            if (emailChanged)
            {
                user.Email = user.UserName = email;
                user.EmailConfirmed = false;
            }

            var result = emailChanged ? await users.UpdateSecurityStampAsync(user) : await users.UpdateAsync(user);
            if (!result.Succeeded) return result;

            var existingName = (await users.GetClaimsAsync(user)).FirstOrDefault(c => c.Type == ClaimTypes.GivenName);
            if (existingName?.Value != name)
            {
                var claim = new Claim(ClaimTypes.GivenName, name);
                result = existingName is null
                    ? await users.AddClaimAsync(user, claim)
                    : await users.ReplaceClaimAsync(user, existingName, claim);
                if (!result.Succeeded) return result;
            }

            await transaction.CommitAsync(ct);
            return result;
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            return IdentityResult.Failed(new IdentityError { Code = "DuplicateUserName" });
        }
    }
}
