# Azure App Configuration Tips & Tricks

A comprehensive guide capturing real-world lessons learned while integrating Azure App Configuration with ASP.NET Core feature flags.

---

## Table of Contents

1. [Getting Started](#getting-started)
2. [Configuration Keys & Naming](#configuration-keys--naming)
3. [Feature Flags](#feature-flags)
4. [Configuration Refresh](#configuration-refresh)
5. [Debugging & Troubleshooting](#debugging--troubleshooting)
6. [Common Gotchas](#common-gotchas)
7. [Best Practices](#best-practices)
8. [Production Considerations](#production-considerations)

---

## Getting Started

### Installation

```bash
dotnet add package Microsoft.Azure.AppConfiguration.AspNetCore
dotnet add package Microsoft.FeatureManagement.AspNetCore
dotnet add package Microsoft.Data.SqlClient (if using SQL Database)
```

### Basic Setup in Program.cs

```csharp
using Microsoft.Azure.AppConfiguration.AspNetCore;
using Microsoft.FeatureManagement;

builder.Configuration.AddAzureAppConfiguration(options =>
{
    options.Connect(connectionString)
           .ConfigureRefresh(refresh =>
           {
               refresh.RegisterAll();
               refresh.SetRefreshInterval(TimeSpan.FromSeconds(5)); // Dev only!
           })
           .UseFeatureFlags(featureFlagOptions =>
           {
               featureFlagOptions.Select("*", labelFilter);
               featureFlagOptions.SetRefreshInterval(TimeSpan.FromSeconds(5));
           });
});

builder.Services.AddAzureAppConfiguration();
builder.Services.AddFeatureManagement();
```

### Critical: Don't Forget the Middleware

```csharp
// This MUST be early in the middleware pipeline
app.UseAzureAppConfiguration();

app.UseHttpsRedirection();
app.UseRouting();
// ... other middleware
```

**Why?** The middleware refreshes configuration on each request if the cache has expired. Without it, changes won't be detected.

---

## Configuration Keys & Naming

### ?? KEY GOTCHA: Hierarchical Keys Use `:` Separator

**Problem:**
```csharp
// These are NOT the same!
_configuration.GetSection("Common:Settings");  // ? Correct
_configuration.GetSection("Common:Setting");   // ? Won't find it
```

**Lesson Learned:** The 2-day debugging nightmare was caused by:
- Code: `Common:Settings` (plural)
- Azure: `Common:Setting` (singular)
- Result: Silently failed with no error!

**Solution:**
```csharp
// Always verify exact spelling
var section = _configuration.GetSection("Common:Settings");
if (!section.Exists())
{
    _logger.LogError("Configuration key not found!");
}
```

### Configuration Key Structure

| Source | Format | Example |
|--------|--------|---------|
| **appsettings.json** | Hierarchical with `:` | `"Common:Settings:dbpassword"` |
| **Azure App Config** | Hierarchical with `/` | `Common/Settings/dbpassword` |
| **Environment Variables** | Hierarchical with `__` | `Common__Settings__dbpassword` |
| **Feature Flags (Azure)** | Special prefix | `.appconfig.featureflag/NewFeature` |

### Testing Hierarchy

```csharp
// Log ALL keys to verify what's loaded
if (_configuration is IConfigurationRoot configRoot)
{
    var allChildren = configRoot.GetChildren();
    foreach (var child in allChildren)
    {
        _logger.LogInformation($"  - {child.Key}");
        var subChildren = child.GetChildren();
        if (subChildren.Count() > 0)
        {
            foreach (var subChild in subChildren)
            {
                _logger.LogInformation($"    ?? {subChild.Key} = {subChild.Value}");
            }
        }
    }
}
```

---

## Feature Flags

### ?? CRITICAL GOTCHA: Labels Matter!

**The Problem:**
Feature flags in Azure App Configuration have **labels**. By default, `.UseFeatureFlags()` only loads flags with **no label** (null label).

```csharp
// This loads all feature flags with NO label (default)
featureFlagOptions.Select("*", null);  // ?

// This loads flags with a specific label
featureFlagOptions.Select("*", "My new feature");  // ?

// This doesn't work - you'll get empty results!
featureFlagOptions.Select("*");  // ? Without explicit label filter
```

### Feature Flag Key Naming

**Azure stores feature flags with special prefix:**
```
.appconfig.featureflag/MyFeature
```

**After loading, it's available as:**
```csharp
bool enabled = await _featureManager.IsEnabledAsync("MyFeature");
_configuration["FeatureManagement:MyFeature"];
```

### Minimal Configuration = Success

**? Don't do this:**
```
Name: NewFeature
Label: "My new feature"
Description: "Learning appConfig"
Enabled: true
Feature filter(s): None
Telemetry: Disabled
Variants: None
```

**? Do this instead:**
```
Name: NewFeature
Label: (empty/null - leave blank)
Enabled: true
```

**Why?** Azure App Configuration is **very finicky** about extra metadata. When in doubt, keep it minimal. You learned this the hard way when toggling didn't work!

### Using Feature Flags in Razor Pages

**Tag Helper in View:**
```html
<feature name="NewFeature">
    <p>This only shows if enabled!</p>
</feature>
```

?? **Important:** The feature tag must be at **block level**, not nested inside tables or other invalid HTML:

```html
<!-- ? WRONG - inside table -->
<table>
    <tbody>
        <!-- ... -->
    </tbody>
    <feature name="MyFeature">
        <p>Won't work!</p>
    </feature>
</table>

<!-- ? CORRECT - outside table -->
<table>
    <!-- ... -->
</table>

<feature name="MyFeature">
    <p>Works perfectly!</p>
</feature>
```

**Programmatic Access:**
```csharp
private readonly IFeatureManager _featureManager;

public async Task OnGetAsync()
{
    bool isEnabled = await _featureManager.IsEnabledAsync("NewFeature");
    if (isEnabled)
    {
        // Feature-specific logic
    }
}
```

---

## Configuration Refresh

### ?? GOTCHA: Default Refresh Interval is 30 Seconds

**Problem:** Changes don't appear immediately

**Solution:** Configure refresh intervals explicitly:

```csharp
.ConfigureRefresh(refresh =>
{
    refresh.RegisterAll();
    refresh.SetRefreshInterval(TimeSpan.FromSeconds(30)); // Default
})
```

### Development vs. Production Refresh Intervals

```csharp
// In Program.cs
builder.Configuration.AddAzureAppConfiguration(options =>
{
    options.Connect(connectionString)
           .ConfigureRefresh(refresh =>
           {
               refresh.RegisterAll();
               
               // Different intervals based on environment
               if (builder.Environment.IsDevelopment())
               {
                   refresh.SetRefreshInterval(TimeSpan.FromSeconds(5));
                   _logger.LogInformation("Development: 5-second refresh");
               }
               else
               {
                   refresh.SetRefreshInterval(TimeSpan.FromSeconds(300)); // 5 minutes
                   _logger.LogInformation("Production: 5-minute refresh");
               }
           });
});
```

### Middleware Refresh vs. Manual Refresh

**Option 1: Middleware (Automatic) - Recommended**
```csharp
// Add to middleware pipeline
app.UseAzureAppConfiguration();

// This automatically checks and refreshes on each request
// if cache has expired
```

**Option 2: Manual Refresh (Advanced)**
```csharp
private readonly IConfigurationRefresher _refresher;

public async Task OnGetAsync()
{
    // Explicitly trigger refresh before reading config
    await _refresher.TryRefreshAsync();
    
    var value = _configuration["key"];
}
```

**?? Note:** We initially tried manual refresh with `IConfigurationRefresher` injection, but it caused DI resolution issues. The middleware approach is cleaner and recommended.

---

## Debugging & Troubleshooting

### Golden Rule: Log Everything

Always log at startup what configuration is loaded:

```csharp
var app = builder.Build();

var logger = app.Services.GetRequiredService<ILogger<Program>>();
logger.LogInformation("=== Startup Configuration Debug ===");

if (app.Configuration is IConfigurationRoot root)
{
    logger.LogInformation("Registered Configuration Providers:");
    foreach (var provider in root.Providers)
    {
        logger.LogInformation($"  - {provider.GetType().Name}");
    }
}

var featureMgmtSection = app.Configuration.GetSection("FeatureManagement");
logger.LogInformation($"FeatureManagement exists: {featureMgmtSection.Exists()}");
```

### Comprehensive Debug Logging Template

```csharp
_logger.LogInformation("\n??????????????????????????????????????????");
_logger.LogInformation("?   CONFIGURATION DEBUG INFO            ?");
_logger.LogInformation("??????????????????????????????????????????");

// 1. Log all providers
_logger.LogInformation("\n?? CONFIGURATION PROVIDERS:");
if (_configuration is IConfigurationRoot root)
{
    foreach (var provider in root.Providers)
    {
        _logger.LogInformation($"  ? {provider.GetType().Name}");
    }
}

// 2. Log all keys
_logger.LogInformation("\n?? ALL KEYS:");
if (_configuration is IConfigurationRoot configRoot)
{
    var allChildren = configRoot.GetChildren();
    if (allChildren.Count() == 0)
    {
        _logger.LogWarning("  ??  NO KEYS FOUND!");
    }
    else
    {
        foreach (var child in allChildren)
        {
            _logger.LogInformation($"  - {child.Key}");
            var subChildren = child.GetChildren();
            foreach (var subChild in subChildren)
            {
                _logger.LogInformation($"    ?? {subChild.Key} = {subChild.Value}");
            }
        }
    }
}

// 3. Log specific section
_logger.LogInformation("\n?? FEATURE FLAGS:");
var featureFlagsSection = _configuration.GetSection("FeatureManagement");
_logger.LogInformation($"  FeatureManagement exists: {featureFlagsSection.Exists()}");

// 4. Log specific feature flag
bool isEnabled = await _featureManager.IsEnabledAsync("NewFeature");
_logger.LogInformation($"  NewFeature: {(isEnabled ? "ENABLED ?" : "DISABLED ?")}");
```

### Common Debug Scenarios

| Scenario | What to Check |
|----------|---------------|
| **Configuration key not found** | 1. Verify exact spelling (case matters!) 2. Log all keys 3. Check hierarchy (`:` vs `/`) |
| **Feature flag not loading** | 1. Check label matches 2. Verify `.UseFeatureFlags()` called 3. Log FeatureManagement section 4. Verify it exists in Azure |
| **Changes not showing** | 1. Check refresh interval 2. Verify middleware is added 3. Wait for cache to expire 4. Refresh page |
| **Azure connection failing** | 1. Verify connection string format 2. Check firewall/IP whitelist 3. Verify Managed Identity permissions 4. Test with credentials first |

---

## Common Gotchas

### 1. **Missing `using` Statements**

```csharp
// ? Forgot this - causes runtime errors
// using Microsoft.Azure.AppConfiguration.AspNetCore;

// AddAzureAppConfiguration() won't be available
builder.Services.AddAzureAppConfiguration();  // ? Extension method not found
```

**Fix:** Always include:
```csharp
using Microsoft.Azure.AppConfiguration.AspNetCore;
using Microsoft.FeatureManagement;
```

### 2. **Dependency Injection Registration Order**

```csharp
// ? WRONG - middleware added before DI registration
app.UseAzureAppConfiguration();
builder.Services.AddAzureAppConfiguration();

// ? CORRECT - DI first, then middleware
builder.Services.AddAzureAppConfiguration();
var app = builder.Build();
app.UseAzureAppConfiguration();
```

### 3. **Configuration Lock After Build**

```csharp
var app = builder.Build();  // ? Configuration locked here!

// ? Adding configuration after Build() doesn't work
builder.Configuration.AddAzureAppConfiguration(options => ...);

// ? Add configuration BEFORE Build()
builder.Configuration.AddAzureAppConfiguration(options => ...);
var app = builder.Build();
```

### 4. **Obsolete API Methods**

```csharp
// ? OBSOLETE (old way)
featureFlagOptions.CacheExpirationInterval = TimeSpan.FromSeconds(5);

// ? CURRENT (new way)
featureFlagOptions.SetRefreshInterval(TimeSpan.FromSeconds(5));
```

**Lesson:** Always check IntelliSense warnings - Microsoft regularly updates APIs!

### 5. **Feature Flag Label Filtering**

```csharp
// ? Default - loads only flags with NO label
featureFlagOptions.Select("*", null);

// ? Won't work if you have labels
featureFlagOptions.Select("*");

// ? Explicitly specify label
featureFlagOptions.Select("*", "My new feature");
```

### 6. **HTML Structure Issues**

```html
<!-- ? Feature tag inside invalid HTML structure -->
<table>
    <tbody>
        ...
    </tbody>
    <feature name="Flag">Content</feature>  <!-- Won't render -->
</table>

<!-- ? Feature tag at block level -->
<table>
    ...
</table>
<feature name="Flag">Content</feature>  <!-- Works! -->
```

### 7. **Configuration Not Refreshing**

**Most Common Causes:**
1. Middleware not added: `app.UseAzureAppConfiguration()` missing
2. Cache hasn't expired: Default 30 seconds
3. Label mismatch: Code expects `null`, Azure has label
4. Connection string invalid: Silent failure
5. Feature flag has extra metadata: Use minimal config

---

## Best Practices

### 1. **Always Use Logging**

```csharp
private readonly ILogger<MyClass> _logger;

public MyClass(ILogger<MyClass> logger)
{
    _logger = logger;
}

public void DoSomething()
{
    _logger.LogInformation("Starting operation");
    _logger.LogError(ex, "Operation failed: {Message}", ex.Message);
}
```

### 2. **Start Simple, Then Iterate**

```
? Step 1: Create feature flag with ONLY name and enabled state
? Step 2: Verify it loads in code
? Step 3: Add labels/tags/descriptions as needed
? Don't create complex feature flags immediately
```

### 3. **Use Local Testing First**

```json
{
    "FeatureManagement": {
        "MyFeature": true
    }
}
```

Then migrate to Azure once working locally.

### 4. **Separate Dev and Prod Configurations**

```csharp
if (builder.Environment.IsDevelopment())
{
    featureFlagOptions.SetRefreshInterval(TimeSpan.FromSeconds(5));
}
else
{
    featureFlagOptions.SetRefreshInterval(TimeSpan.FromSeconds(300));
}
```

### 5. **Use Structured Logging**

```csharp
// ? Avoid string interpolation
_logger.LogInformation($"User {userId} performed action");

// ? Use structured logging
_logger.LogInformation("User performed action. UserId={UserId}", userId);
```

### 6. **Validate Configuration at Startup**

```csharp
var connectionString = configuration["Common:Settings:dbpassword"];
if (string.IsNullOrWhiteSpace(connectionString))
{
    throw new InvalidOperationException("Missing required configuration: Common:Settings:dbpassword");
}
```

### 7. **Handle Missing Configuration Gracefully**

```csharp
var section = _configuration.GetSection("MySection");
if (!section.Exists())
{
    _logger.LogWarning("Configuration section 'MySection' not found");
    // Use default value or skip feature
}
```

---

## Production Considerations

### 1. **Never Hardcode Secrets**

```csharp
// ? NEVER
var connStr = "Server=tcp:server.database.windows.net;Password=MyPassword123";

// ? Use Azure Key Vault or App Configuration
var connStr = _configuration["DatabasePassword"];
```

### 2. **Use Managed Identity**

```csharp
// ? Recommended for Azure
var credential = new DefaultAzureCredential();
options.Connect(new Uri(appConfigEndpoint), credential);

// Instead of connection string with secrets
```

### 3. **Set Appropriate Refresh Intervals**

| Environment | Interval | Reason |
|-------------|----------|--------|
| **Development** | 5 seconds | Fast feedback during development |
| **Staging** | 30 seconds | Reasonable refresh without overload |
| **Production** | 5+ minutes | Balance between freshness and performance |

### 4. **Monitor Configuration Changes**

```csharp
// Log configuration changes
_logger.LogInformation("Feature '{FeatureName}' changed to {State}", 
    featureName, isEnabled);
```

### 5. **Implement Feature Flag Metrics**

```csharp
// Track feature flag usage
var metric = new Dictionary<string, string>
{
    { "FeatureName", "MyFeature" },
    { "Enabled", isEnabled.ToString() }
};
_telemetryClient.TrackEvent("FeatureFlagEvaluated", metric);
```

### 6. **Version Your Configurations**

Use labels to version configurations:
```
MyConfig [label: v1.0]
MyConfig [label: v1.1]
MyConfig [label: production]
```

### 7. **Secure Your Connection String**

```csharp
// ? Store in environment variables or Key Vault
var connStr = Environment.GetEnvironmentVariable("APPCONFIG_CONNECTION_STRING");

// ? Never commit to code
var connStr = "Endpoint=https://...;Secret=...";
```

---

## Quick Troubleshooting Checklist

- [ ] Verified exact key spelling (case-sensitive!)
- [ ] Checked configuration hierarchy (`:` vs `/`)
- [ ] Confirmed feature flag label matches code
- [ ] Verified middleware is added: `app.UseAzureAppConfiguration()`
- [ ] Checked if cache has expired (default 30 seconds)
- [ ] Logged all configuration keys at startup
- [ ] Confirmed connection string is valid
- [ ] Verified DI registration order
- [ ] Checked for missing `using` statements
- [ ] Tested with local appsettings.json first
- [ ] Verified feature flag uses minimal configuration

---

## Key Lessons from Your Journey

1. **Configuration is Silent**: Missing keys don't throw errors - they return `null`. Always log.
2. **Details Matter**: A typo (singular vs plural) took 2 days to debug.
3. **Labels Are Critical**: Azure feature flags have labels - specify them explicitly.
4. **Minimal Wins**: Extra metadata in feature flags caused failures - keep it simple.
5. **Middleware Matters**: The refresh middleware is essential - don't skip it.
6. **Test Locally First**: Start with `appsettings.json` before going to Azure.
7. **HTML Structure Counts**: Feature tags must be in valid HTML structures.
8. **API Updates Often**: `CacheExpirationInterval` became `SetRefreshInterval()`.

---

## Resources

- [Azure App Configuration Documentation](https://learn.microsoft.com/azure/azure-app-configuration/)
- [Feature Management in .NET](https://learn.microsoft.com/dotnet/api/microsoft.featuremanagement)
- [ASP.NET Core Configuration](https://learn.microsoft.com/aspnet/core/fundamentals/configuration)
- [Best Practices for Configuration Refresh](https://learn.microsoft.com/azure/azure-app-configuration/howto-best-practices)

---

## Future Reference

Whenever you encounter Azure App Configuration issues:
1. **First**: Check the debug logging section above
2. **Second**: Review the common gotchas section
3. **Third**: Run the troubleshooting checklist
4. **Fourth**: Consult the resources section

Remember: **If in doubt, log it!** ??
