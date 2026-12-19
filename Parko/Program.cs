using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Parko.Data;
using Parko.Hubs;
using Parko.Models;
using Parko.Services;

internal class Program
{
    private static async Task Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);

        // Configuring Services 
        builder.Services.AddControllersWithViews();
        builder.Services.AddDbContext<ParkoDbContext>(options =>
            options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

        builder.Services.AddIdentity<ApplicationUser, IdentityRole>(options =>
        {
            options.User.RequireUniqueEmail = true;
            options.Password.RequiredLength = builder.Environment.IsDevelopment() ? 5 : 8;
            options.Password.RequireDigit = !builder.Environment.IsDevelopment();
            options.Password.RequireLowercase = !builder.Environment.IsDevelopment();
            options.Password.RequireUppercase = !builder.Environment.IsDevelopment();
            options.Password.RequireNonAlphanumeric = !builder.Environment.IsDevelopment();
            options.Lockout.MaxFailedAccessAttempts = 5;
            options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(10);
        })
        .AddEntityFrameworkStores<ParkoDbContext>()
        .AddDefaultTokenProviders();

        // Configuring Cookies
        builder.Services.ConfigureApplicationCookie(options =>
        {
            options.LoginPath = "/Account/Login";
            options.LogoutPath = "/Account/Logout";
            options.AccessDeniedPath = "/Error/Index/403";
            options.ExpireTimeSpan = TimeSpan.FromDays(30);
        });

        // Registering Services
        builder.Services.AddScoped<ParkingService>();
        builder.Services.AddScoped<IAccountService, AccountService>();
        builder.Services.AddScoped<IUserManagementService, UserManagementService>();

        // Real-time support chat (registered users <-> administrators)
        builder.Services.AddSignalR();
        builder.Services.AddSingleton<ChatStore>();

        var app = builder.Build();

        // Configuring Error Handling for Migrations
        try
        {
            await using AsyncServiceScope migrationScope = app.Services.CreateAsyncScope();
            await migrationScope.ServiceProvider.GetRequiredService<ParkoDbContext>().Database.MigrateAsync();
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Failed to migrate database: {ex.Message}");
            throw;
        }

        // Seed roles and the administrator account
        var adminPassword = builder.Configuration["AdminAccount:Password"];
        if (string.IsNullOrWhiteSpace(adminPassword))
        {
            if (!builder.Environment.IsDevelopment())
            {
                throw new InvalidOperationException(
                    "Configure AdminAccount:Password using a production secret before starting Parko.");
            }

            adminPassword = "admin";
        }

        var adminUserName = builder.Configuration["AdminAccount:UserName"] ?? "admin";

        await using (var seedScope = app.Services.CreateAsyncScope())
        {
            var seedServices = seedScope.ServiceProvider;
            await IdentitySeeder.EnsureAdministratorAsync(
                seedServices.GetRequiredService<UserManager<ApplicationUser>>(),
                seedServices.GetRequiredService<RoleManager<IdentityRole>>(),
                adminUserName,
                adminPassword);
        }

        // Sample users, VIP clients, cars and payments for local development.
        // Runs only in Development and only when the database has no business data yet.
        if (app.Environment.IsDevelopment() && builder.Configuration.GetValue("DemoData:Enabled", true))
        {
            await using var demoScope = app.Services.CreateAsyncScope();
            var demoServices = demoScope.ServiceProvider;
            await DemoDataSeeder.SeedAsync(
                demoServices.GetRequiredService<ParkoDbContext>(),
                demoServices.GetRequiredService<UserManager<ApplicationUser>>());
        }

        // Configuring the web application
        if (!app.Environment.IsDevelopment())
        {
            app.UseExceptionHandler("/Error");
        }

        app.UseStatusCodePagesWithReExecute("/Error/Index/{0}");

        app.UseStaticFiles();
        app.UseRouting();
        app.UseAuthentication();
        app.UseAuthorization();

        app.MapControllerRoute(
            name: "areas",
            pattern: "{area:exists}/{controller=Home}/{action=Index}/{id?}");
        app.MapControllerRoute("default", "{controller=Home}/{action=Index}/{id?}");
        app.MapHub<ChatHub>("/hubs/chat");

        app.Run();
    }

}