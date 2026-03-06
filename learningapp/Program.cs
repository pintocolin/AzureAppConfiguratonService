using Microsoft.Azure.AppConfiguration.AspNetCore;
using Microsoft.Extensions.Configuration;
using Microsoft.FeatureManagement;

var builder = WebApplication.CreateBuilder(args);

// Get connection string from User Secrets (dev) or environment variables (prod)
var appConfigConnectionString = builder.Configuration["AppConfigConnectionString"]
    ?? throw new InvalidOperationException("AppConfigConnectionString is not configured. Set via user-secrets or environment variables.");

if (string.IsNullOrWhiteSpace(appConfigConnectionString))
{
    throw new InvalidOperationException("Azure App Configuration connection string is missing. Set 'AppConfigConnectionString' in user secrets or environment variables.");
}

builder.Configuration.AddAzureAppConfiguration(options =>
{
    options.Connect(appConfigConnectionString)
           // Configure refresh for regular configuration values
           .ConfigureRefresh(refresh =>
           {
               refresh.RegisterAll();
               refresh.SetRefreshInterval(TimeSpan.FromSeconds(5));
           })
           // UseFeatureFlags automatically registers feature flags for refresh
           .UseFeatureFlags(featureFlagOptions =>
           {
               // Load feature flags with the "My new feature" label
               featureFlagOptions.Select("*", "My new feature");
               // Set refresh interval to 5 seconds for TESTING (default is 30 seconds)
               // WARNING: Don't use this in production - causes excessive Azure App Config calls
               featureFlagOptions.SetRefreshInterval(TimeSpan.FromSeconds(5));
           });
});

builder.Services.AddAzureAppConfiguration();
builder.Services.AddFeatureManagement();
builder.Services.AddRazorPages();

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();

// CRITICAL: This middleware refreshes configuration on each request
// It checks if the cache has expired and reloads from Azure if needed
app.UseAzureAppConfiguration();

app.UseRouting();

app.UseAuthorization();

app.MapRazorPages();

app.Run();
