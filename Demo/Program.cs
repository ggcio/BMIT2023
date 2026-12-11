global using Demo.Models;
global using Demo;
using Microsoft.AspNetCore.Authorization;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddControllersWithViews();
builder.Services.AddSqlServer<DB>($@"
    Data Source=(LocalDB)\MSSQLLocalDB;
    AttachDbFilename={builder.Environment.ContentRootPath}\DB.mdf;
");
builder.Services.AddScoped<Helper>();
builder.Services.AddAuthentication().AddCookie(options =>
{
    var goToLogin = options.Events.OnRedirectToLogin;

    // Logged-out visitors: admin pages go to the admin login, other pages to the member login
    options.Events.OnRedirectToLogin = context =>
    {
        var roles = context.HttpContext.GetEndpoint()?.Metadata.GetMetadata<AuthorizeAttribute>()?.Roles ?? "";

        if (roles.Contains("admin", StringComparison.OrdinalIgnoreCase))
        {
            context.RedirectUri = context.RedirectUri.Replace("/Account/Login?", "/Admin/Login?");
        }

        return goToLogin(context);
    };
});
builder.Services.AddHttpContextAccessor();
builder.Services.AddSession();

var app = builder.Build();
app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRequestLocalization("en-MY");
app.UseSession();
app.UseAuthentication();
app.UseAuthorization();
app.Use(async (context, next) =>
{
    // Set the headers just before the response starts (after that they are read-only)
    context.Response.OnStarting(() =>
    {
        if (context.User.Identity?.IsAuthenticated == true)
        {
            context.Response.Headers.CacheControl = "no-store, no-cache, max-age=0, must-revalidate";
            context.Response.Headers.Pragma = "no-cache";
            context.Response.Headers.Expires = "0";
        }
        return Task.CompletedTask;
    });

    await next();
});
app.MapControllerRoute("default", "{controller=Catalog}/{action=Index}/{id?}");
app.Run();
