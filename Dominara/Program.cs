
using Dominara.Data;
using Dominara.Models;
using Dominara.Repositories;
using Dominara.Services;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;

var builder = WebApplication.CreateBuilder(args);

// --------------------------------------------------
// MVC CONFIGURATION
// --------------------------------------------------

builder.Services.AddControllersWithViews();

// --------------------------------------------------
// AUTHENTICATION AND AUTHORIZATION
// --------------------------------------------------

// Configure authentication using secure cookies.
builder.Services
    .AddAuthentication(
        CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        // Pages used when authentication is required.
        options.LoginPath = "/Account/Login";
        options.AccessDeniedPath = "/Account/AccessDenied";

        // Authentication cookie settings.
        options.Cookie.Name = "Dominara.Authentication";
        options.Cookie.HttpOnly = true;
        options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
        options.Cookie.SameSite = SameSiteMode.Lax;

        // Login session duration.
        options.ExpireTimeSpan = TimeSpan.FromHours(8);
        options.SlidingExpiration = true;
    });

// Enable permission-based access control.
builder.Services.AddAuthorization();

// Register ASP.NET Core's built-in password hasher.
// Passwords will never be stored as plain text.
builder.Services.AddScoped<
    IPasswordHasher<UserAccount>,
    PasswordHasher<UserAccount>>();

// --------------------------------------------------
// DATABASE LAYER
// --------------------------------------------------

// MongoDB Atlas connection.
builder.Services.AddSingleton<MongoDbContext>();

// Country catalogue.
builder.Services.AddSingleton<CountryRepository>();

// Game sessions.
builder.Services.AddSingleton<GameRepository>();

// Gameplay event history.
builder.Services.AddSingleton<GameEventRepository>();

// NEW: Registered player accounts.
builder.Services.AddSingleton<UserAccountRepository>();

// --------------------------------------------------
// GAME ENGINE SERVICES
// --------------------------------------------------

// Population-based soldier calculation.
builder.Services.AddSingleton<SoldierCalculationService>();

// Game creation and gameplay operations.
builder.Services.AddSingleton<GameService>();

// Turns and rounds.
builder.Services.AddSingleton<TurnManager>();

// Reinforcement calculations and allocation.
builder.Services.AddSingleton<ReinforcementService>();

// Soldier transfers between owned countries.
builder.Services.AddSingleton<SoldierTransferService>();

// Dice rolling and battle resolution.
builder.Services.AddSingleton<BattleService>();

// Country conquest.
builder.Services.AddSingleton<ConquestService>();

// Elimination and victory checking.
builder.Services.AddSingleton<GameEndService>();

// --------------------------------------------------
// AI SERVICES
// --------------------------------------------------

// Groq AI HTTP client.
builder.Services.AddHttpClient<GroqAiService>();

// NPC strategic decision-making.
builder.Services.AddTransient<NpcStrategyService>();

// Executes NPC decisions.
builder.Services.AddTransient<NpcTurnService>();

// Generates battle commentary.
builder.Services.AddTransient<BattleCommentaryService>();

// Simulates NPC gameplay.
builder.Services.AddTransient<NpcSimulationService>();

// --------------------------------------------------
// BUILD APPLICATION
// --------------------------------------------------

var app = builder.Build();

// --------------------------------------------------
// HTTP REQUEST PIPELINE
// --------------------------------------------------

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

// Require HTTPS where appropriate.
app.UseHttpsRedirection();

// Enable routing.
app.UseRouting();

// Identify the authenticated player.
// Authentication must run before authorization.
app.UseAuthentication();

// Enforce access permissions.
app.UseAuthorization();

// Serve CSS, JavaScript and other static assets.
app.MapStaticAssets();

// Configure MVC routes.
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

// Start Dominara.
app.Run();
