using Microsoft.AspNetCore.Identity;

public static class AdminSeeder
{
    public static async Task SeedAsync(IServiceProvider sp, IConfiguration cfg)
    {
        var um = sp.GetRequiredService<UserManager<IdentityUser>>();
        var rm = sp.GetRequiredService<RoleManager<IdentityRole>>();
        if (!await rm.RoleExistsAsync("Admin")) await rm.CreateAsync(new IdentityRole("Admin"));

        var email = cfg["Admin:Email"];
        var password = cfg["Admin:Password"];
        if (!string.IsNullOrEmpty(email) && !string.IsNullOrEmpty(password) &&
            await um.FindByEmailAsync(email) is null)
        {
            var user = new IdentityUser { UserName = email, Email = email, EmailConfirmed = true };
            var created = await um.CreateAsync(user, password);
            if (!created.Succeeded)
                throw new InvalidOperationException("Không tạo được admin: "
                    + string.Join("; ", created.Errors.Select(e => e.Description)));

            var assigned = await um.AddToRoleAsync(user, "Admin");
            if (!assigned.Succeeded)
                throw new InvalidOperationException("Không cấp được quyền admin: "
                    + string.Join("; ", assigned.Errors.Select(e => e.Description)));
        }

        foreach (var admin in await um.GetUsersInRoleAsync("Admin"))
        {
            if (!admin.LockoutEnabled && admin.LockoutEnd is null && admin.AccessFailedCount == 0) continue;

            admin.LockoutEnabled = false;
            admin.LockoutEnd = null;
            admin.AccessFailedCount = 0;
            var updated = await um.UpdateAsync(admin);
            if (!updated.Succeeded)
                throw new InvalidOperationException("Không cập nhật được trạng thái khóa admin: "
                    + string.Join("; ", updated.Errors.Select(e => e.Description)));
        }
    }
}
