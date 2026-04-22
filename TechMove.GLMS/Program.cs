using Microsoft.EntityFrameworkCore;
using TechMove.GLMS.Data;
using TechMove.GLMS.Interfaces;
using TechMove.GLMS.Repositories;
using TechMove.GLMS.Services;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddControllersWithViews();

builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

// Observer registrations — singletons so AuditLogObserver's trail persists for the app lifetime
builder.Services.AddSingleton<AuditLogObserver>();
builder.Services.AddSingleton<IContractObserver, EmailNotificationObserver>();
builder.Services.AddSingleton<IContractObserver>(sp => sp.GetRequiredService<AuditLogObserver>());
builder.Services.AddSingleton<IContractObserver, DashboardObserver>();

builder.Services.AddScoped<IClientRepository, ClientRepository>();
builder.Services.AddScoped<IContractRepository, ContractRepository>();
builder.Services.AddScoped<IServiceRequestRepository, ServiceRequestRepository>();
builder.Services.AddHttpClient<CurrencyService>();
builder.Services.AddScoped<CurrencyCalculationService>();
builder.Services.AddScoped<FileValidationService>();
builder.Services.AddScoped<WorkflowValidationService>();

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

app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();
