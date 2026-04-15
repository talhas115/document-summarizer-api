// Add resilience package
using Microsoft.Extensions.Http.Resilience;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddControllersWithViews();

builder.Services.AddHttpClient("SummarizerApi", client =>
{
    // Point this to where the actual API is running
    var apiBaseUrl = builder.Configuration["ApiBaseUrl"] ?? "http://localhost:5200";
    client.BaseAddress = new Uri(apiBaseUrl);
})
.AddStandardResilienceHandler(); // Add Polly exponential backoff and circuit breaking to all API calls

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
