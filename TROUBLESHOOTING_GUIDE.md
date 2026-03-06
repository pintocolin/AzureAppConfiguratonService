# Troubleshooting Guide: Distributed Systems, Microservices & Containers

A practical reference for debugging cloud-native applications on Azure. Built from real-world debugging experiences.

---

## Table of Contents

1. [Core Debugging Principles](#core-debugging-principles)
2. [Configuration & Environment Issues](#configuration--environment-issues)
3. [Microservices Communication](#microservices-communication)
4. [Container & Docker Issues](#container--docker-issues)
5. [Azure-Specific Troubleshooting](#azure-specific-troubleshooting)
6. [Logging & Observability](#logging--observability)
7. [Performance & Resource Issues](#performance--resource-issues)
8. [Testing Strategies](#testing-strategies)
9. [Interview Prep Tips](#interview-prep-tips)

---

## Core Debugging Principles

### 1. **Don't Skip the Logs**
Most developers (even senior ones) ignore detailed logs and output windows. **This is a mistake.**

- **Always check:**
  - Visual Studio Debug Output window (`View ? Output` or `Ctrl+Alt+O`)
  - Application logs (console, files, Application Insights)
  - Infrastructure logs (Container registries, Kubernetes, App Service)

- **Example:** When Azure App Configuration wasn't loading, the answer was in the provider chain visibility. By logging `provider.GetType().Name`, you could see exactly what was registered.

**?? Pro Tip:** Make logging a habit from day one. Log configuration initialization, external service connections, and data transformations.

### 2. **Verify Exact Matches in Configuration**
Configuration systems are **unforgiving** about:
- ? Typos (singular vs. plural: `Setting` vs `Settings`)
- ? Case sensitivity (depending on the provider)
- ? Whitespace
- ? Key hierarchy separators (`:` in Azure App Config)

**Rule:** When configuration silently fails, **always log available keys and their sources.**

```csharp
// Debug: Log all configuration keys
_logger.LogInformation("=== Configuration Keys ===");
if (_configuration is IConfigurationRoot configRoot)
{
    var children = configRoot.GetChildren();
    foreach (var child in children)
    {
        _logger.LogInformation($"Key: {child.Key}, Source: {child.Provider?.GetType().Name}");
    }
}
```

### 3. **Use Provider Chain Awareness**
ASP.NET Core loads configuration from multiple sources in order:
1. Command-line args (highest priority)
2. Environment variables
3. User secrets (dev only)
4. appsettings.json
5. Custom providers (Azure App Config, Key Vault) ? Add these FIRST
6. Defaults (lowest priority)

**Issue:** If you add `AddAzureAppConfiguration()` after `WebApplication.Build()`, it's too late.

```csharp
// ? CORRECT: Add before Build()
builder.Configuration.AddAzureAppConfiguration(options =>
{
    options.Connect(connectionString);
});

var app = builder.Build();  // Configuration locked here

// ? WRONG: Too late, configuration already built
app.UseAzureAppConfiguration();  // This is middleware, different!
```

### 4. **Test with Null Values**
Configuration lookups return `null` silently. Always handle null:

```csharp
string? value = config.GetValue<string>("key");
if (string.IsNullOrWhiteSpace(value))
{
    _logger.LogError("Configuration key 'key' not found or empty");
    throw new InvalidOperationException("Missing required configuration");
}
```

---

## Configuration & Environment Issues

### Problem: Configuration Key Not Found

**Symptoms:**
- Code compiles fine, but `GetValue<T>()` returns `null`
- Feature flags don't activate
- Connection strings are empty

**Debugging Steps:**

1. **Log all providers** to verify your custom provider is loaded
2. **Log all available keys** to see what's actually there
3. **Compare exact spelling** between code and Azure/appsettings
4. **Check hierarchy levels** — is it `Common:Setting:dbpassword` or `Common:Settings:dbpassword`?
5. **Verify connection string** — is it actually connecting to the right Azure App Config?

**Real Example:**
```
? Code: GetSection("Common:Settings")
? Azure: Common:Setting (missing the 's')

Result: config.Exists() = false, connectionString = null ? crash
```

### Problem: Wrong Configuration Source Being Used

**Symptoms:**
- Using hardcoded values instead of Azure settings
- Environment variables override Azure values unexpectedly
- appsettings.json takes precedence over Azure App Config

**Root Cause:**
Configuration providers are checked in order. Environment variables come BEFORE custom providers by default.

**Fix:**
Explicitly control provider order:

```csharp
builder.Configuration
    .Sources.Clear();  // Remove defaults

builder.Configuration
    .AddAzureAppConfiguration(options => options.Connect(connectionString))
    .AddJsonFile("appsettings.json", optional: false)
    .AddEnvironmentVariables();
```

### Problem: Development vs. Production Configuration Mismatch

**Symptoms:**
- Works locally, fails in staging/production
- Connection strings don't match
- Feature flags behave differently

**Fix:**
Always log your environment and configuration source at startup:

```csharp
_logger.LogInformation($"Environment: {app.Environment.EnvironmentName}");
_logger.LogInformation($"Configuration sources: {string.Join(", ", providers)}");
_logger.LogInformation($"Database: {config["ConnectionStrings:Database"]}");
```

---

## Microservices Communication

### Problem: Service-to-Service Communication Failures

**Symptoms:**
- HTTP 404 or 500 errors when calling other microservices
- Timeouts
- Intermittent failures

**Debugging Checklist:**

1. **Verify service discovery:**
   ```csharp
   // Log the URL being called
   _logger.LogInformation($"Calling service at: {serviceUrl}");
   ```

2. **Check network policies:**
   - Are services in the same virtual network?
   - Are NSGs (Network Security Groups) blocking traffic?
   - Do firewall rules allow inter-service communication?

3. **Test with curl/Postman first:**
   ```bash
   curl -v https://service-name:port/api/endpoint
   ```

4. **Enable detailed HTTP logging:**
   ```csharp
   services.AddHttpClient<IMyService, MyService>()
       .ConfigureHttpClient(client => 
       {
           client.Timeout = TimeSpan.FromSeconds(30);
       });
   ```

5. **Implement circuit breaker pattern:**
   ```csharp
   // Use Polly for retry/circuit breaker
   var policy = Policy
       .Handle<HttpRequestException>()
       .OrResult<HttpResponseMessage>(r => !r.IsSuccessStatusCode)
       .CircuitBreakerAsync(handledEventsAllowedBeforeBreaking: 3, 
                             durationOfBreak: TimeSpan.FromSeconds(30));
   ```

### Problem: Distributed Transaction Failures

**Symptoms:**
- Partial data consistency across services
- Saga pattern failures
- Compensating transactions not firing

**Best Practice:**
Use compensating transactions (Saga pattern):

```csharp
// Service A: Reserve inventory
var reservation = await inventoryService.ReserveAsync(orderId);

try 
{
    // Service B: Process payment
    await paymentService.ChargeAsync(orderId);
}
catch (Exception ex)
{
    _logger.LogError($"Payment failed, compensating: {ex.Message}");
    // Compensate: Release reservation
    await inventoryService.ReleaseAsync(reservation.Id);
    throw;
}
```

---

## Container & Docker Issues

### Problem: Application Works Locally, Fails in Container

**Symptoms:**
- Works fine with `dotnet run`
- Crashes immediately in Docker
- Connection strings are wrong in container

**Debugging Steps:**

1. **Check entrypoint is correct:**
   ```dockerfile
   # ? Correct
   ENTRYPOINT ["dotnet", "MyApp.dll"]
   
   # ? Wrong (shell form loses signals)
   ENTRYPOINT dotnet MyApp.dll
   ```

2. **Use multi-stage builds for smaller images:**
   ```dockerfile
   FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
   WORKDIR /build
   COPY . .
   RUN dotnet publish -c Release -o /app

   FROM mcr.microsoft.com/dotnet/runtime:8.0
   WORKDIR /app
   COPY --from=build /app .
   ENTRYPOINT ["dotnet", "MyApp.dll"]
   ```

3. **Log environment variables in container:**
   ```csharp
   _logger.LogInformation("Container environment variables:");
   foreach (var env in Environment.GetEnvironmentVariables())
   {
       _logger.LogInformation($"{env.Key}={env.Value}");
   }
   ```

4. **Check file permissions:**
   ```dockerfile
   RUN chmod +x /app/entrypoint.sh
   ```

5. **Enable detailed startup logs:**
   ```bash
   docker logs -f container_id
   docker inspect container_id  # Check actual running config
   ```

### Problem: Port Mapping Issues

**Symptoms:**
- Container runs but can't connect from host
- Port already in use
- Wrong port exposed

**Fix:**
```dockerfile
# Dockerfile
EXPOSE 8080

# docker-compose.yml
services:
  api:
    ports:
      - "5000:8080"  # host:container
    environment:
      - ASPNETCORE_URLS=http://+:8080
```

### Problem: Configuration Not Available in Container

**Symptoms:**
- Environment variables not set
- Connection strings missing
- Secrets not accessible

**Solutions:**

1. **Docker Compose with environment file:**
   ```yaml
   services:
     api:
       environment:
         - ConnectionStrings__DefaultConnection=Server=db;Database=myapp
         - ASPNETCORE_ENVIRONMENT=Development
   ```

2. **Azure Container Instances with env vars:**
   ```bash
   az container create \
     -g mygroup \
     -n mycontainer \
     --image myregistry.azurecr.io/myapp:latest \
     -e ConnectionStrings__DefaultConnection="Server=..." \
     --registry-username username \
     --registry-password password
   ```

3. **Kubernetes secrets:**
   ```bash
   kubectl create secret generic app-secrets \
     --from-literal=DbPassword=secret123
   ```

---

## Azure-Specific Troubleshooting

### Problem: Azure App Configuration Not Loading

**Symptoms:**
- Keys exist in Azure but code returns null
- Different values in development vs. staging
- Feature flags not working

**Debugging:**

1. **Verify connection string format:**
   ```
   ? Endpoint=https://myconfig.azconfig.io;Id=xxxx;Secret=yyyy
   ? Endpoint=https://myconfig.azconfig.io (missing credentials)
   ```

2. **Check authentication:**
   - Use Managed Identity in Azure (recommended)
   - Or ensure connection string has correct credentials
   - Verify firewall rules allow your IP/service

3. **Enable feature flags in configuration:**
   ```csharp
   builder.Configuration.AddAzureAppConfiguration(options =>
   {
       options.Connect(connectionString)
              .UseFeatureFlags();  // ? Critical!
   });
   ```

4. **Log what's being loaded:**
   ```csharp
   _logger.LogInformation($"App Config loaded: {config.Count()} keys");
   foreach (var item in config.AsEnumerable())
   {
       _logger.LogInformation($"  {item.Key} = {item.Value}");
   }
   ```

### Problem: Azure SQL Connection Issues

**Symptoms:**
- Connection timeout
- "Login failed" errors
- Works locally, fails in Azure

**Debugging:**

1. **Check connection string structure:**
   ```
   ? Server=tcp:server.database.windows.net,1433;Initial Catalog=db;Persist Security Info=False;User ID=user;Password=pwd
   ? Server=server.database.windows.net (missing port 1433)
   ```

2. **Verify firewall rules:**
   ```bash
   # Allow your IP
   az sql server firewall-rule create \
     -g mygroup \
     -s myserver \
     -n AllowClientIP \
     --start-ip-address 1.2.3.4 \
     --end-ip-address 1.2.3.4
   ```

3. **Check connection pool exhaustion:**
   ```csharp
   // Add connection string tuning
   "Connection Timeout=30;Pooling=true;Max Pool Size=100;"
   ```

4. **Test with SQL Server Management Studio first:**
   ```bash
   sqlcmd -S server.database.windows.net -U user -P password -d database
   ```

### Problem: Azure Key Vault Secrets Not Accessible

**Symptoms:**
- 403 Forbidden when accessing secrets
- Secrets are null in code
- Works locally with CLI, fails in Azure

**Fix:**

1. **Use Managed Identity (recommended):**
   ```csharp
   var tokenProvider = new DefaultAzureCredential();
   builder.Configuration.AddAzureKeyVault(
       new Uri("https://myvault.vault.azure.net/"),
       tokenProvider);
   ```

2. **Grant access policies:**
   ```bash
   az keyvault set-policy \
     -n myvault \
     --object-id <managed-identity-id> \
     --secret-permissions get list
   ```

3. **Verify Managed Identity is assigned:**
   - App Service ? Identity ? System assigned ? Enabled
   - Check the Object ID
   - Verify it's in Key Vault's access policies

---

## Logging & Observability

### Best Practice: Structured Logging

**? Avoid:**
```csharp
_logger.LogInformation($"Order {orderId} processed by user {userId}");
```

**? Use:**
```csharp
_logger.LogInformation(
    "Order processed successfully. OrderId={OrderId}, UserId={UserId}, Amount={Amount}",
    orderId, userId, amount);
```

Why? Structured logging allows:
- Searching and filtering in Application Insights
- Machine parsing
- Performance analysis
- Correlation across services

### Implement Correlation IDs

For distributed tracing across microservices:

```csharp
// Middleware to capture correlation ID
public class CorrelationIdMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<CorrelationIdMiddleware> _logger;

    public CorrelationIdMiddleware(RequestDelegate next, ILogger<CorrelationIdMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var correlationId = context.Request.Headers.ContainsKey("X-Correlation-ID")
            ? context.Request.Headers["X-Correlation-ID"].ToString()
            : Guid.NewGuid().ToString();

        using (_logger.BeginScope(new { CorrelationId = correlationId }))
        {
            context.Items["CorrelationId"] = correlationId;
            context.Response.Headers.Add("X-Correlation-ID", correlationId);
            
            _logger.LogInformation("Request started. Method={Method}, Path={Path}",
                context.Request.Method, context.Request.Path);
            
            await _next(context);
            
            _logger.LogInformation("Request completed. StatusCode={StatusCode}",
                context.Response.StatusCode);
        }
    }
}

// In Program.cs
app.UseMiddleware<CorrelationIdMiddleware>();
```

### Application Insights Integration

```csharp
// Add to Program.cs
services.AddApplicationInsightsTelemetry();

// Log with context
_logger.LogInformation(
    "Payment processed. OrderId={OrderId}, Provider={PaymentProvider}",
    orderId, provider);

// Custom events
var client = services.GetRequiredService<TelemetryClient>();
client.TrackEvent("OrderProcessed", 
    new Dictionary<string, string> 
    { 
        { "OrderId", orderId },
        { "Status", "Success" }
    });
```

---

## Performance & Resource Issues

### Problem: Slow Database Queries

**Symptoms:**
- API responses > 500ms
- High CPU usage
- SQL timeout errors

**Debugging:**

1. **Enable query logging in Entity Framework:**
   ```csharp
   options.LogTo(Console.WriteLine)
          .EnableSensitiveDataLogging();
   ```

2. **Use Query Profiler:**
   ```csharp
   var stopwatch = Stopwatch.StartNew();
   var result = await _context.Orders.Where(o => o.Status == "Pending").ToListAsync();
   stopwatch.Stop();
   _logger.LogWarning("Query took {ElapsedMilliseconds}ms", stopwatch.ElapsedMilliseconds);
   ```

3. **Add SQL indexes:**
   ```csharp
   modelBuilder.Entity<Order>()
       .HasIndex(o => o.Status)
       .IsUnique(false);
   ```

4. **Use EXPLAIN PLAN in Azure SQL:**
   ```sql
   SET STATISTICS IO ON;
   SELECT * FROM Orders WHERE Status = 'Pending';
   SET STATISTICS IO OFF;
   ```

### Problem: Memory Leaks in Container

**Symptoms:**
- Container memory usage grows over time
- Eventual OutOfMemoryException
- Restart required daily

**Debugging:**

1. **Monitor with Application Insights:**
   ```csharp
   var metric = new MetricTelemetry("Memory", GC.GetTotalMemory(false));
   client.TrackEvent(metric);
   ```

2. **Use memory profiler locally:**
   - Visual Studio ? Debug ? Performance Profiler ? Memory
   - Look for unreleased objects

3. **Check for event handler leaks:**
   ```csharp
   // ? Bad: Subscriber never unsubscribed
   MyEvent += Handler;

   // ? Good: Unsubscribe when done
   MyEvent += Handler;
   // Later...
   MyEvent -= Handler;
   ```

4. **Use `using` statements:**
   ```csharp
   // ? Correct
   using (var connection = new SqlConnection(...))
   {
       // Use connection
   } // Disposed automatically

   // ? Wrong
   var connection = new SqlConnection(...);
   connection.Open();  // Never disposed
   ```

---

## Testing Strategies

### Unit Testing Best Practices

**Test behavior, not implementation:**

```csharp
[Theory]
[InlineData(100, true)]
[InlineData(50, false)]
public async Task ProcessOrder_WithSufficientInventory_Succeeds(int inventory, bool expected)
{
    // Arrange
    var mockInventory = new Mock<IInventoryService>();
    mockInventory.Setup(x => x.HasStockAsync(It.IsAny<string>(), It.IsAny<int>()))
        .ReturnsAsync(expected);
    
    var service = new OrderService(mockInventory.Object);

    // Act
    var result = await service.ProcessOrderAsync("SKU123", inventory);

    // Assert
    Assert.Equal(expected, result.Success);
}
```

### Integration Testing with Containers

```csharp
// Use Testcontainers for integration tests
public class DatabaseTests : IAsyncLifetime
{
    private readonly MsSqlContainer _container = 
        new MsSqlBuilder()
            .WithPassword("Password123!")
            .Build();

    public async Task InitializeAsync()
    {
        await _container.StartAsync();
    }

    public async Task DisposeAsync()
    {
        await _container.StopAsync();
    }

    [Fact]
    public async Task Query_WithValidConnection_ReturnsData()
    {
        var connectionString = _container.GetConnectionString();
        // Run test against real database
    }
}
```

### Load Testing

```bash
# Using Apache Bench
ab -n 1000 -c 10 https://myapi.com/api/endpoint

# Using k6 (modern approach)
k6 run script.js
```

---

## Interview Prep Tips

### 1. **Understand the Full Stack**

For AZ-204 and microservices roles, be able to discuss:

- **Frontend:** Razor Pages, configuration binding
- **Backend:** ASP.NET Core, dependency injection, configuration
- **Data:** SQL Server, Entity Framework, connection pools
- **Cloud:** Azure App Configuration, Key Vault, App Service, Container Registry
- **Containers:** Docker, composition, networking
- **Monitoring:** Application Insights, structured logging

**Interview Question Example:**
> *"Walk me through how you'd troubleshoot an Azure App Configuration key not being loaded in your application."*

Your answer should cover:
1. Check provider registration
2. Verify connection string
3. Log available keys
4. Check for typos/case sensitivity
5. Verify authentication/permissions
6. Use Application Insights

### 2. **Master Azure Concepts**

**Key topics for AZ-204:**

| Topic | Interview Focus |
|-------|-----------------|
| **App Configuration** | Key-value storage, feature flags, versioning |
| **Key Vault** | Secrets management, access policies, Managed Identity |
| **App Service** | Deployment slots, scaling, SSL/TLS |
| **Container Registry** | Image management, webhooks, authentication |
| **SQL Database** | Connection strings, firewall rules, performance |
| **Application Insights** | Instrumentation, custom events, correlation |
| **Service Bus/Queue** | Message patterns, dead-letter handling |
| **Functions** | Triggers, bindings, durable functions |

### 3. **Prepare Real-World Scenarios**

Be ready to discuss:

- **"Tell me about a time you debugged a production issue in a distributed system"**
  - Answer with your Azure App Configuration story!
  - Explain symptoms, investigation steps, root cause, resolution
  - Show you log and monitor

- **"How do you ensure configuration is consistent across environments?"**
  - Use Azure App Configuration
  - Separate dev/staging/prod configs
  - Log configuration on startup
  - Implement health checks

- **"What's your approach to microservice communication?"**
  - Service discovery
  - Circuit breakers (Polly)
  - Retry policies
  - Correlation IDs for tracing

- **"How do you handle database connections in containers?"**
  - Connection pooling
  - Timeouts
  - Multi-stage Docker builds
  - Environment variables for secrets

### 4. **Code Examples to Practice**

Have these patterns ready to code in interviews:

```csharp
// 1. Dependency Injection
services.AddScoped<IOrderService, OrderService>();

// 2. Configuration Binding
var settings = new AppSettings();
configuration.GetSection("AppSettings").Bind(settings);

// 3. HTTP Client with Retry
services.AddHttpClient<IApiService, ApiService>()
    .AddTransientHttpErrorPolicy(p => 
        p.WaitAndRetryAsync(3, _ => TimeSpan.FromSeconds(2)));

// 4. Custom Middleware
app.Use(async (context, next) =>
{
    // Before
    await next();
    // After
});

// 5. Entity Framework Query
var orders = await _context.Orders
    .Where(o => o.Status == "Pending")
    .OrderByDescending(o => o.CreatedDate)
    .ToListAsync();

// 6. Async Task with Cancellation
public async Task ProcessAsync(CancellationToken ct)
{
    ct.ThrowIfCancellationRequested();
    await Task.Delay(1000, ct);
}
```

### 5. **Demonstrate Cloud-Native Thinking**

Interviewers want to see you understand:

- **12-Factor App principles:** Config from environment, stateless services
- **Containerization:** Images, registries, orchestration
- **Scalability:** Horizontal vs. vertical, load balancing
- **Resilience:** Circuit breakers, retries, bulkheads
- **Observability:** Logging, metrics, tracing
- **Security:** Secrets management, least privilege, encryption

### 6. **Ask Intelligent Questions**

Show you understand Azure and microservices:

- *"How do you currently handle secrets in production?"* (shows you know Key Vault)
- *"What's your approach to service-to-service communication?"* (shows you know circuit breakers)
- *"How do you monitor and trace requests across services?"* (shows you know correlation IDs)
- *"What's your strategy for database connection management at scale?"* (shows you know pooling)

---

## Quick Reference: Common Error Messages

| Error | Root Cause | Fix |
|-------|-----------|-----|
| `Configuration key not found` | Typo in key name or wrong provider | Log available keys, verify spelling |
| `Connection timeout` | Wrong host, port, or firewall | Test with SSMS, check firewall rules |
| `403 Forbidden (Key Vault)` | Missing access policy | Add Managed Identity to Key Vault |
| `Docker container exits immediately` | Wrong entrypoint or missing env vars | Check logs: `docker logs container_id` |
| `OutOfMemoryException` | Memory leak or undersized container | Profile memory, check event handlers |
| `Intermittent HTTP 500` | Transient failures in dependencies | Implement retry with exponential backoff |

---

## Final Thoughts

**The debugging mindset:**
1. **Don't assume** — verify with logs and data
2. **Reproduce first** — understand how to trigger the issue
3. **Isolate variables** — change one thing at a time
4. **Log everything** — especially at integration points
5. **Automate tests** — catch issues before production
6. **Document patterns** — share knowledge with your team

**For your job search:**
- Build a GitHub portfolio with these patterns
- Deploy real projects to Azure
- Write blog posts about debugging experiences
- Practice AZ-204 exam questions
- Contribute to open-source projects

**Good luck with your AZ-204 preparation and job search! You've got this. ??**
