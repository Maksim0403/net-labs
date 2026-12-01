using Duende.IdentityServer.EntityFramework.DbContexts;
using Duende.IdentityServer.EntityFramework.Mappers;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Platform.IdentityServer.Data;
using Platform.IdentityServer.Models;

namespace Platform.IdentityServer;

public static class SeedData
{
    public static async Task EnsureSeedDataAsync(IServiceProvider serviceProvider)
    {
        using var scope = serviceProvider.CreateScope();
        var services = scope.ServiceProvider;
        var logger = services.GetRequiredService<ILoggerFactory>().CreateLogger("IdentityServerSeed");

        try
        {
            var appDbContext = services.GetRequiredService<ApplicationDbContext>();
            if (appDbContext.Database.IsRelational())
                await appDbContext.Database.MigrateAsync();
            else
                await appDbContext.Database.EnsureCreatedAsync();

            var configDbContext = services.GetRequiredService<ConfigurationDbContext>();
            if (configDbContext.Database.IsRelational())
                await configDbContext.Database.MigrateAsync();
            else
                await configDbContext.Database.EnsureCreatedAsync();

            var persistedGrantDbContext = services.GetRequiredService<PersistedGrantDbContext>();
            if (persistedGrantDbContext.Database.IsRelational())
                await persistedGrantDbContext.Database.MigrateAsync();
            else
                await persistedGrantDbContext.Database.EnsureCreatedAsync();

            // 1. Seed IdentityResources
            if (!await configDbContext.IdentityResources.AnyAsync())
            {
                foreach (var resource in Config.IdentityResources)
                {
                    configDbContext.IdentityResources.Add(resource.ToEntity());
                }
                await configDbContext.SaveChangesAsync();
                logger.LogInformation("IdentityResources seeded.");
            }

            // 2. Seed ApiScopes
            if (!await configDbContext.ApiScopes.AnyAsync())
            {
                foreach (var scopeItem in Config.ApiScopes)
                {
                    configDbContext.ApiScopes.Add(scopeItem.ToEntity());
                }
                await configDbContext.SaveChangesAsync();
                logger.LogInformation("ApiScopes seeded.");
            }

            // 3. Seed ApiResources
            if (!await configDbContext.ApiResources.AnyAsync())
            {
                foreach (var resource in Config.ApiResources)
                {
                    configDbContext.ApiResources.Add(resource.ToEntity());
                }
                await configDbContext.SaveChangesAsync();
                logger.LogInformation("ApiResources seeded.");
            }

            // 4. Seed Clients
            if (!await configDbContext.Clients.AnyAsync())
            {
                foreach (var client in Config.Clients)
                {
                    configDbContext.Clients.Add(client.ToEntity());
                }
                await configDbContext.SaveChangesAsync();
                logger.LogInformation("Clients (postman, aggregator_service, swagger) seeded.");
            }

            // 5. Seed Users
            var userManager = services.GetRequiredService<UserManager<ApplicationUser>>();
            var roleManager = services.GetRequiredService<RoleManager<IdentityRole>>();

            string[] roles = ["Admin", "User", "Manager", "Guest"];
            foreach (var role in roles)
            {
                if (!await roleManager.RoleExistsAsync(role))
                {
                    await roleManager.CreateAsync(new IdentityRole(role));
                }
            }

            var alice = await userManager.FindByNameAsync("alice");
            if (alice == null)
            {
                alice = new ApplicationUser
                {
                    UserName = "alice",
                    Email = "alice@example.com",
                    EmailConfirmed = true,
                    FirstName = "Alice",
                    LastName = "Smith"
                };
                var result = await userManager.CreateAsync(alice, "Alice123!");
                if (result.Succeeded)
                {
                    await userManager.AddToRoleAsync(alice, "Admin");
                    logger.LogInformation("User 'alice' (Admin) created.");
                }
            }

            var bob = await userManager.FindByNameAsync("bob");
            if (bob == null)
            {
                bob = new ApplicationUser
                {
                    UserName = "bob",
                    Email = "bob@example.com",
                    EmailConfirmed = true,
                    FirstName = "Bob",
                    LastName = "Jones"
                };
                var result = await userManager.CreateAsync(bob, "Bob12345!");
                if (result.Succeeded)
                {
                    await userManager.AddToRoleAsync(bob, "Manager");
                    logger.LogInformation("User 'bob' (Manager) created.");
                }
            }
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error while seeding IdentityServer databases.");
        }
    }
}

