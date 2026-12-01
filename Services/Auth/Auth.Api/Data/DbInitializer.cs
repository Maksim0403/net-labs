using Auth.Api.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Auth.Api.Data;

public static class DbInitializer
{
    public static async Task SeedAsync(IServiceProvider serviceProvider)
    {
        using var scope = serviceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("DbInitializer");

        try
        {
            if (context.Database.IsRelational())
            {
                await context.Database.MigrateAsync();
            }
            else
            {
                await context.Database.EnsureCreatedAsync();
            }

            // Ролі User та Admin
            string[] roles = ["Admin", "User", "Manager", "Guest"];
            foreach (var role in roles)
            {
                if (!await roleManager.RoleExistsAsync(role))
                {
                    await roleManager.CreateAsync(new IdentityRole(role));
                    logger.LogInformation("Role '{Role}' created.", role);
                }
            }

            // Початковий адміністратор
            var adminUser = await userManager.FindByNameAsync("admin");
            if (adminUser == null)
            {
                adminUser = new ApplicationUser
                {
                    UserName = "admin",
                    Email = "admin@platform.local",
                    EmailConfirmed = true,
                    FirstName = "System",
                    LastName = "Administrator",
                    CreatedAt = DateTime.UtcNow
                };

                var createAdminResult = await userManager.CreateAsync(adminUser, "Admin123!");
                if (createAdminResult.Succeeded)
                {
                    await userManager.AddToRoleAsync(adminUser, "Admin");
                    await userManager.AddToRoleAsync(adminUser, "User");
                    logger.LogInformation("Default Admin user created successfully.");
                }
            }

            // Початковий користувач
            var testUser = await userManager.FindByNameAsync("user");
            if (testUser == null)
            {
                testUser = new ApplicationUser
                {
                    UserName = "user",
                    Email = "user@platform.local",
                    EmailConfirmed = true,
                    FirstName = "Test",
                    LastName = "User",
                    CreatedAt = DateTime.UtcNow
                };

                var createUserResult = await userManager.CreateAsync(testUser, "User1234!");
                if (createUserResult.Succeeded)
                {
                    await userManager.AddToRoleAsync(testUser, "User");
                    logger.LogInformation("Default User created successfully.");
                }
            }
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "An error occurred while seeding the Auth database.");
        }
    }
}

