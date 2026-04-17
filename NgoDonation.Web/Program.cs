using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;
using NgoDonation.Core.Interfaces;
using NgoDonation.Data;
using NgoDonation.Data.Repositories;
using NgoDonation.Services.BackgroundJobs;
using NgoDonation.Services.Implementations;
using NgoDonation.Services.Interfaces;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddControllersWithViews();
builder.Services.AddSwaggerGen();

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("DefaultConnection") ?? "Host=localhost;Database=ngodonation;Username=postgres;Password=postgres"));

builder.Services.AddScoped(typeof(IGenericRepository<>), typeof(GenericRepository<>));
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<IDonationService, DonationService>();
builder.Services.AddScoped<IAidDistributionService, AidDistributionService>();

// Session & HTTP context
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<IUserSession, UserSession>();

// TCMB Currency Service (HttpClient registered)
builder.Services.AddHttpClient<ICurrencyService, CurrencyService>();

// Notification Services (Mock — swap with real provider by replacing implementation)
builder.Services.AddScoped<ISmsService, MockSmsService>();
builder.Services.AddScoped<IEmailService, MockEmailService>();

// Nightly Database Backup (BackgroundService)
builder.Services.AddHostedService<DatabaseBackupService>();

builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Auth/Login";
        options.AccessDeniedPath = "/Auth/AccessDenied";
        options.ExpireTimeSpan = TimeSpan.FromHours(1);
    });

var app = builder.Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();

app.UseSwagger();
app.UseSwaggerUI(c => {
    c.SwaggerEndpoint("/swagger/v1/swagger.json", "NGO Donation API V1");
});
app.UseStaticFiles();

app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

NgoDonation.Web.SeedData.Initialize(app);

app.Run();

// In Web layer we define the UserSession implementation
public class UserSession : IUserSession
{
    private readonly IHttpContextAccessor _httpContextAccessor;

    public UserSession(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    public int? GetCurrentUserId()
    {
        var idClaim = _httpContextAccessor.HttpContext?.User?.Claims.FirstOrDefault(c => c.Type == "UserId")?.Value;
        if (int.TryParse(idClaim, out int id))
        {
            return id;
        }
        return null;
    }

    public string? GetIpAddress()
    {
        return _httpContextAccessor.HttpContext?.Connection?.RemoteIpAddress?.ToString();
    }
}
