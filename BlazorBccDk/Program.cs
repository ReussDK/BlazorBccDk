using BlazorBccDk;
using BlazorBccDk.Components;
using BlazorBccDk.Data;
using BlazorBccDk.Models;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

builder.Services.Configure<SiteSettings>(builder.Configuration.GetSection("Site"));
builder.Services.Configure<AdminSettings>(builder.Configuration.GetSection("Admin"));

// Database (connection string "Blog" is stored in user-secrets in development)
builder.Services.AddDbContextFactory<BlogDbContext>(o =>
    o.UseSqlServer(builder.Configuration.GetConnectionString("Blog")
        ?? throw new InvalidOperationException("Connection string 'Blog' is missing."),
        sql => sql.EnableRetryOnFailure()));

builder.Services.AddScoped<BlogService>();
builder.Services.AddSingleton<ImageStorage>();
builder.Services.AddHttpClient<BlazorBccDk.WordPress.WordPressImporter>(c =>
{
    c.Timeout = TimeSpan.FromSeconds(30);
    c.DefaultRequestHeaders.UserAgent.ParseAdd("BlogImporter/1.0");
});

// Admin login (simple cookie auth with the username/password from configuration "Admin")
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(o =>
    {
        o.LoginPath = "/admin/login";
        o.Cookie.Name = "blog_admin";
        o.ExpireTimeSpan = TimeSpan.FromDays(14);
        o.SlidingExpiration = true;
    });
builder.Services.AddAuthorization();
builder.Services.AddCascadingAuthenticationState();

var app = builder.Build();

await BlogDbContext.InitializeAsync(app.Services);

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseHttpsRedirection();

app.UseRewriter(LegacyUrlRules.Create()); // keeps old bcc.dk links working (301s)
app.UseStaticFiles(); // serves images uploaded at runtime (wwwroot/uploads)
app.MapStaticAssets();

app.UseAuthentication();
app.UseAuthorization();
app.UseAntiforgery();

// Used by the search overlay in the header (wwwroot/js/site.js).
app.MapGet("/api/search", async (string? q, BlogService blog) =>
    (await blog.SearchAsync(q ?? "")).Select(p => new
    {
        p.Title,
        p.Excerpt,
        p.Url,
        p.Image,
        Date = BlogService.FormatDate(p.Date)
    }));

app.MapPost("/admin/logout", async (HttpContext ctx) =>
{
    await ctx.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
    return Results.LocalRedirect("/");
});

app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();
