using Microsoft.EntityFrameworkCore;
using Swapster.Data;
using Swapster.Services;
using System;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllersWithViews();

builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(
        builder.Configuration.GetConnectionString("DefaultConnection")
    )
);

builder.Services.AddScoped<EmailService>();

// Counts wrong login attempts (one shared instance for the whole app).
builder.Services.AddSingleton<LoginAttemptTracker>();

// Address of the Flask AI service (recommendations and chatbot).
// Set in appsettings.json under "AiService:BaseUrl".
string aiServiceUrl =
    builder.Configuration["AiService:BaseUrl"]
    ?? "https://swapster-ai-fyp-2026.azurewebsites.net/";

builder.Services.AddHttpClient<AiRecommendationService>(client =>
{
    client.BaseAddress =
        new Uri(aiServiceUrl);

    client.Timeout =
        TimeSpan.FromSeconds(120);
});

builder.Services.AddDistributedMemoryCache();

builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromMinutes(30);
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
});

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();
app.UseSession();
app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}"
);

app.Run();