using System;
using Microsoft.EntityFrameworkCore;
using MK.Pharmacy.Data;
using MK.Pharmacy.Models;
using MK.Pharmacy.Services;
using OfficeOpenXml;
using QuestPDF.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

var licenseSetting = builder.Configuration["EPPlus:License"];
QuestPDF.Settings.License = LicenseType.Community;

if (!string.IsNullOrEmpty(licenseSetting))
{
    if (licenseSetting.StartsWith("NonCommercialOrganization:", StringComparison.OrdinalIgnoreCase))
    {
        var orgName = licenseSetting.Substring("NonCommercialOrganization:".Length);
        ExcelPackage.License.SetNonCommercialOrganization(orgName);
    }
    else if (licenseSetting.StartsWith("NonCommercialPersonal:", StringComparison.OrdinalIgnoreCase))
    {
        var personName = licenseSetting.Substring("NonCommercialPersonal:".Length);
        ExcelPackage.License.SetNonCommercialPersonal(personName);
    }
    else if (licenseSetting.StartsWith("Commercial:", StringComparison.OrdinalIgnoreCase))
    {
        var key = licenseSetting.Substring("Commercial:".Length);
        ExcelPackage.License.SetCommercial(key);
    }
    else
    {
        throw new InvalidOperationException("Invalid EPPlus license format in appsettings.json");
    }
}
else
{
    throw new InvalidOperationException("EPPlus license not found in configuration. Please set EPPlus:License.");
}

// Add services to the container.
builder.Services.AddControllersWithViews();

// Add session support
builder.Services.AddDistributedMemoryCache();

builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromMinutes(30);
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
});

// Email
builder.Services.Configure<SmtpSettings>(builder.Configuration.GetSection("Smtp"));
builder.Services.AddTransient<EmailService>();
builder.Services.AddScoped<AuditService>();
builder.Services.AddScoped<PdfReportService>();
builder.Services.AddScoped<IBackupService, BackupService>();
builder.Services.AddHostedService<AutomaticBackupService>();

var smtpSection = builder.Configuration.GetSection("Smtp");

builder.Services.AddHttpClient();

builder.Services.AddDbContext<CoreLinkContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnectionString"),
        sqlOptions => sqlOptions.EnableRetryOnFailure()));

builder.Services.AddHttpContextAccessor();

builder.Services.AddAuthentication("MyCookieAuth")
    .AddCookie("MyCookieAuth", options =>
    {
        options.LoginPath = "/Login/Index";
        options.ExpireTimeSpan = TimeSpan.FromHours(1);
    });

builder.Services.AddAuthorization();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();

app.UseRouting();

// Add session middleware
app.UseSession();
app.UseAuthentication();

// Add role-based redirect middleware
app.UseMiddleware<MK.Pharmacy.Middleware.RoleBasedRedirectMiddleware>();

app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Login}/{action=Index}/{id?}");

app.MapControllerRoute(
    name: "pos",
    pattern: "pos/{action=Index}/{id?}",
    defaults: new { controller = "POS" });

app.Use(async (context, next) =>
{
    try
    {
        await next();
    }
    catch (Exception ex)
    {
        var logger = context.RequestServices.GetRequiredService<ILogger<Program>>();
        logger.LogError(ex, "Unhandled exception occurred");
        throw;
    }
});

app.Run();