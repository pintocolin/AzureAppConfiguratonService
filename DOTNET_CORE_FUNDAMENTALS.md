# .NET Core/ASP.NET Core Fundamentals Guide

A quick reference for developers transitioning from .NET Framework to modern .NET Core/ASP.NET Core.

---

## Table of Contents

1. [The Builder Pattern in .NET Core](#the-builder-pattern-in-net-core)
2. [Service Registration & Dependency Injection](#service-registration--dependency-injection)
3. [Configuration with Options Pattern](#configuration-with-options-pattern)
4. [Application Startup Sequence](#application-startup-sequence)
5. [Security: OAuth, JWT & Authentication](#security-oauth-jwt--authentication)
6. [REST API: Controllers vs. Minimal APIs](#rest-api-controllers-vs-minimal-apis)
7. [Swagger vs. OpenAPI](#swagger-vs-openapi)
8. [Key Differences from .NET Framework](#key-differences-from-net-framework)
9. [Common Patterns & Best Practices](#common-patterns--best-practices)

---

## The Builder Pattern in .NET Core

### What is the Builder Pattern?

The **Builder Pattern** in .NET Core is a fluent API that constructs an application by chaining method calls. It's the primary way you configure and build .NET Core applications.

### .NET Framework vs .NET Core

**.NET Framework (Old Way):**
```csharp
// Global.asax or Startup.cs
protected void Application_Start()
{
    // Configure everything globally
    FilterConfig.RegisterGlobalFilters(GlobalFilters.Filters);
    RouteConfig.RegisterRoutes(RouteTable.Routes);
    BundleConfig.RegisterBundles(BundleTable.Bundles);
}
```

**.NET Core (New Way):**
```csharp
// Program.cs - Everything in one fluent chain
var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddSwaggerGen();
builder.Services.AddLogging();

var app = builder.Build();

app.UseHttpsRedirection();
app.MapControllers();

app.Run();
```

### Key Components of the Builder

```csharp
// 1. CREATE THE BUILDER
var builder = WebApplication.CreateBuilder(args);
//    ↓ Returns WebApplicationBuilder

// 2. CONFIGURE SERVICES (Dependency Injection Container)
builder.Services.AddControllers();
builder.Services.AddSingleton<IMyService, MyService>();
//    ↓ builder.Services = IServiceCollection

// 3. BUILD THE APPLICATION
var app = builder.Build();
//    ↓ Returns WebApplication

// 4. CONFIGURE MIDDLEWARE PIPELINE
app.UseHttpsRedirection();
app.UseRouting();
app.MapControllers();
//    ↓ Each Use* method adds middleware to the pipeline

// 5. RUN THE APPLICATION
app.Run();
```

### Why Builders?

✅ **Fluent & Chainable** — Readable configuration  
✅ **Immutable** — Once built, can't change configuration  
✅ **Explicit** — See exactly what's registered  
✅ **Testable** — Easy to mock dependencies  

### Real Example: Building a Web API

```csharp
var builder = WebApplication.CreateBuilder(args);

// Add services to the container
builder.Services
    .AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
    });

builder.Services.AddScoped<IOrderService, OrderService>();
builder.Services.AddScoped<IOrderRepository, OrderRepository>();
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

builder.Services.AddSwaggerGen();
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAll", policy =>
    {
        policy.AllowAnyOrigin()
              .AllowAnyMethod()
              .AllowAnyHeader();
    });
});

// Build the app
var app = builder.Build();

// Configure middleware pipeline
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();
app.UseCors("AllowAll");
app.UseRouting();
app.MapControllers();

app.Run();
```

---

## Service Registration & Dependency Injection

### What is Dependency Injection?

**Dependency Injection (DI)** is a design pattern that allows you to **decouple dependencies** by injecting them into classes rather than creating them internally.

### .NET Framework Way (Problematic)

```csharp
public class OrderService
{
    // ❌ PROBLEM: Hard-coded dependency, can't test or swap
    private readonly IOrderRepository _repository = new OrderRepository();

    public async Task<Order> GetOrderAsync(int id)
    {
        return await _repository.GetAsync(id);
    }
}

// Testing? Can't mock OrderRepository - stuck with real database
var service = new OrderService();
```

### .NET Core Way (Better)

```csharp
public class OrderService
{
    // ✅ SOLUTION: Inject the dependency
    private readonly IOrderRepository _repository;

    public OrderService(IOrderRepository repository)
    {
        _repository = repository;
    }

    public async Task<Order> GetOrderAsync(int id)
    {
        return await _repository.GetAsync(id);
    }
}

// In Program.cs
builder.Services.AddScoped<IOrderRepository, OrderRepository>();
builder.Services.AddScoped<IOrderService, OrderService>();

// In tests
var mockRepository = new Mock<IOrderRepository>();
var service = new OrderService(mockRepository.Object);  // Easy to mock!
```

### Service Lifetimes

| Lifetime | Use Case | Example |
|----------|----------|---------|
| **Transient** | New instance every time | Stateless utilities, DTOs |
| **Scoped** | New instance per HTTP request | DbContext, repositories |
| **Singleton** | One instance for app lifetime | Configuration, logging, caches |

```csharp
// TRANSIENT: New instance each time
builder.Services.AddTransient<IEmailService, EmailService>();

// SCOPED: New instance per HTTP request (most common)
builder.Services.AddScoped<IOrderRepository, OrderRepository>();
builder.Services.AddScoped<AppDbContext>();

// SINGLETON: One instance for lifetime of app
builder.Services.AddSingleton<ICache, MemoryCache>();
builder.Services.AddSingleton(new AppSettings { AppName = "MyApp" });
```

### Real Example: Multi-Layer DI

```csharp
// Program.cs
builder.Services
    // Data Access Layer
    .AddScoped<AppDbContext>()
    .AddScoped<IOrderRepository, OrderRepository>()
    .AddScoped<IProductRepository, ProductRepository>()
    
    // Business Logic Layer
    .AddScoped<IOrderService, OrderService>()
    .AddScoped<IProductService, ProductService>()
    
    // Cross-cutting concerns
    .AddScoped<ILogger, Logger>()
    .AddSingleton<ICache, MemoryCache>();

// OrderController automatically gets dependencies injected
public class OrderController : ControllerBase
{
    private readonly IOrderService _orderService;
    private readonly ILogger _logger;

    public OrderController(IOrderService orderService, ILogger logger)
    {
        _orderService = orderService;
        _logger = logger;
    }

    [HttpGet("{id}")]
    public async Task<ActionResult<OrderDto>> GetOrder(int id)
    {
        _logger.LogInformation($"Getting order {id}");
        var order = await _orderService.GetOrderAsync(id);
        return Ok(order);
    }
}
```

### ⚠️ Common DI Mistakes

```csharp
// ❌ WRONG: Creating instance instead of injecting
public class OrderService
{
    private readonly IOrderRepository _repository = new OrderRepository();
}

// ✅ CORRECT: Inject via constructor
public class OrderService
{
    private readonly IOrderRepository _repository;
    public OrderService(IOrderRepository repository) => _repository = repository;
}

// ❌ WRONG: Singleton with DbContext (database per-request issue)
builder.Services.AddSingleton<AppDbContext>();

// ✅ CORRECT: Scoped for DbContext
builder.Services.AddScoped<AppDbContext>();

// ❌ WRONG: Accessing DI container directly (Service Locator anti-pattern)
var service = ServiceLocator.GetService<IOrderService>();

// ✅ CORRECT: Let framework inject dependencies
public MyController(IOrderService service) { }
```

---

## Configuration with Options Pattern

### Why the Options Pattern?

In .NET Framework, you'd read config directly from `ConfigurationManager`:

```csharp
// .NET Framework (Old)
string connectionString = ConfigurationManager.ConnectionStrings["DefaultConnection"].ConnectionString;
string apiKey = ConfigurationManager.AppSettings["ApiKey"];
```

**Problems:**
- ❌ String-based access (typos aren't caught)
- ❌ No IntelliSense
- ❌ Hard to test
- ❌ No strongly-typed validation

### .NET Core Options Pattern (Better)

**Step 1: Create a strongly-typed settings class:**

```csharp
public class AppSettings
{
    public string ApiKey { get; set; }
    public string ApiSecret { get; set; }
    public int TimeoutSeconds { get; set; }
    public DatabaseSettings Database { get; set; }
}

public class DatabaseSettings
{
    public string ConnectionString { get; set; }
    public int CommandTimeout { get; set; }
}
```

**Step 2: Bind configuration in appsettings.json:**

```json
{
    "AppSettings": {
        "ApiKey": "my-key-123",
        "ApiSecret": "my-secret",
        "TimeoutSeconds": 30,
        "Database": {
            "ConnectionString": "Server=localhost;Database=mydb",
            "CommandTimeout": 30
        }
    }
}
```

**Step 3: Register in Program.cs:**

```csharp
// Option 1: Direct binding (simple)
builder.Services.Configure<AppSettings>(
    builder.Configuration.GetSection("AppSettings"));

// Option 2: With validation (recommended)
builder.Services.Configure<AppSettings>(options =>
{
    var section = builder.Configuration.GetSection("AppSettings");
    section.Bind(options);
    
    // Validate on startup
    if (string.IsNullOrWhiteSpace(options.ApiKey))
    {
        throw new InvalidOperationException("AppSettings:ApiKey is required");
    }
    if (options.TimeoutSeconds <= 0)
    {
        throw new InvalidOperationException("Timeout must be > 0");
    }
});
```

**Step 4: Inject IOptions<T> into your service:**

```csharp
public class PaymentService
{
    private readonly AppSettings _settings;
    private readonly ILogger<PaymentService> _logger;

    // Inject IOptions<T>
    public PaymentService(IOptions<AppSettings> options, ILogger<PaymentService> logger)
    {
        _settings = options.Value;  // ← Access the settings object
        _logger = logger;
    }

    public async Task<PaymentResult> ProcessPaymentAsync(decimal amount)
    {
        _logger.LogInformation($"Processing payment with timeout: {_settings.Database.CommandTimeout}s");
        
        using var client = new HttpClient();
        client.Timeout = TimeSpan.FromSeconds(_settings.AppSettings.TimeoutSeconds);
        
        // Use _settings.ApiKey, _settings.ApiSecret, etc.
        var request = new HttpRequestMessage(HttpMethod.Post, "https://api.example.com/pay")
        {
            Headers =
            {
                { "Authorization", $"Bearer {_settings.ApiKey}" }
            }
        };

        return await client.SendAsync(request);
    }
}
```

### Azure App Configuration + Options Pattern

This is where it gets powerful! Combine Azure App Configuration with the Options pattern:

```csharp
// Program.cs
builder.Configuration.AddAzureAppConfiguration(options =>
{
    options.Connect(builder.Configuration["AppConfigConnectionString"])
           .UseFeatureFlags();
});

// Now bind to your settings class
builder.Services.Configure<AppSettings>(
    builder.Configuration.GetSection("AppSettings"));

// Your service gets updated values from Azure automatically!
```

### Real Example: Email Service Configuration

```csharp
// appsettings.json
{
    "EmailSettings": {
        "SmtpServer": "smtp.gmail.com",
        "SmtpPort": 587,
        "FromAddress": "noreply@myapp.com",
        "EnableSsl": true,
        "TimeoutSeconds": 30
    }
}

// Settings class
public class EmailSettings
{
    public string SmtpServer { get; set; }
    public int SmtpPort { get; set; }
    public string FromAddress { get; set; }
    public bool EnableSsl { get; set; }
    public int TimeoutSeconds { get; set; }
}

// Program.cs
builder.Services.Configure<EmailSettings>(
    builder.Configuration.GetSection("EmailSettings"));

// EmailService
public class EmailService : IEmailService
{
    private readonly EmailSettings _settings;

    public EmailService(IOptions<EmailSettings> options)
    {
        _settings = options.Value;
    }

    public async Task SendEmailAsync(string to, string subject, string body)
    {
        using var client = new SmtpClient(_settings.SmtpServer, _settings.SmtpPort)
        {
            EnableSsl = _settings.EnableSsl,
            Timeout = _settings.TimeoutSeconds * 1000
        };

        var message = new MailMessage(_settings.FromAddress, to, subject, body);
        await client.SendMailAsync(message);
    }
}
```

---

## Application Startup Sequence

### .NET Core Startup Order

Understanding the startup sequence helps you know WHERE to put code:

```
1. Program.cs starts executing
   ↓
2. CreateBuilder() - Creates WebApplicationBuilder
   ↓
3. Services are REGISTERED (builder.Services.Add*)
   ↓
4. builder.Build() - Creates WebApplication instance
   ↓
5. MIDDLEWARE is registered (app.Use*)
   ↓
6. app.Run() - Application starts listening
   ↓
7. Request comes in → Middleware pipeline processes it
```

### Visual Example: Request Flow Through Middleware

```
HTTP Request arrives
    ↓
[HTTPS Redirection Middleware]
    ↓
[Authentication Middleware]
    ↓
[Authorization Middleware]
    ↓
[Routing Middleware]
    ↓
[Your Controller/Handler]
    ↓
HTTP Response sent back
```

### Complete Startup Example

```csharp
// Program.cs - Full startup sequence

// 1. CREATE BUILDER
var builder = WebApplication.CreateBuilder(args);

// 2. REGISTER SERVICES (Dependency Injection)
//    These run ONCE during startup
builder.Services.AddLogging();
builder.Services.AddControllers();
builder.Services.AddSwaggerGen();
builder.Services.AddDbContext<AppDbContext>(options =>
{
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection"));
});
builder.Services.AddScoped<IOrderService, OrderService>();
builder.Services.AddScoped<IOrderRepository, OrderRepository>();

// 3. BUILD THE APPLICATION
var app = builder.Build();

// 4. CONFIGURE MIDDLEWARE PIPELINE
//    Order matters! Middleware executes in this order for EACH request

if (app.Environment.IsDevelopment())
{
    // Development middleware
    app.UseDeveloperExceptionPage();
    app.UseSwagger();
    app.UseSwaggerUI();
}
else
{
    // Production middleware
    app.UseExceptionHandler("/error");
    app.UseHsts();  // HTTPS Strict Transport Security
}

// Standard middleware - ORDER MATTERS!
app.UseHttpsRedirection();          // Redirect HTTP → HTTPS
app.UseRouting();                   // Route requests to endpoints
app.UseAuthentication();            // Verify identity (JWT, OAuth, etc.)
app.UseAuthorization();             // Check permissions

// Map routes
app.MapControllers();               // Discover and map controller routes
app.MapHealthChecks("/health");     // Health check endpoint

// 5. RUN THE APPLICATION
app.Run();  // ← Blocks here, app runs indefinitely
```

### Key Concepts:

**Services Registration (Startup):**
- ✅ Registered ONCE during startup
- ✅ DI container is built
- ❌ Can't access HTTP request info
- ✅ Good for: Database, services, configuration

**Middleware Pipeline (Per-Request):**
- ✅ Runs on EVERY request
- ✅ Can access HTTP context
- ✅ Can short-circuit the pipeline
- ✅ Good for: Authentication, logging, CORS

### Important: Middleware Order

```csharp
// ❌ WRONG ORDER - Auth checks before HTTPS!
app.UseAuthentication();
app.UseHttpsRedirection();

// ✅ CORRECT ORDER - HTTPS first, then auth
app.UseHttpsRedirection();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();
```

---

## Security: OAuth, JWT & Authentication

### Authentication vs. Authorization

| Concept | Purpose | Example |
|---------|---------|---------|
| **Authentication** | Verify WHO you are | Login with username/password |
| **Authorization** | Verify WHAT you can do | User can only edit own orders |

```
Request comes in
    ↓
[Authentication] → "Who are you?" → Extract user identity
    ↓
[Authorization] → "Can you do this?" → Check permissions
    ↓
Execute endpoint
```

### JWT (JSON Web Token)

**How JWT Works:**

```
1. User logs in with credentials
2. Server validates credentials
3. Server issues JWT token
4. User sends token in future requests
5. Server validates token signature
6. Server grants access if valid
```

**JWT Structure:**

```
eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9.eyJzdWIiOiIxMjM0NTY3ODkwIiwibmFtZSI6IkpvaG4gRG9lIiwiaWF0IjoxNTE2MjM5MDIyfQ.SflKxwRJSMeKKF2QT4fwpMeJf36POk6yJV_adQssw5c
                         ↓ Header                    ↓ Payload                  ↓ Signature
```

### Implementing JWT in ASP.NET Core

**Step 1: Install NuGet Package**

```bash
dotnet add package System.IdentityModel.Tokens.Jwt
dotnet add package Microsoft.IdentityModel.Tokens
```

**Step 2: Add JWT Configuration**

```csharp
// appsettings.json
{
    "JwtSettings": {
        "Secret": "your-super-secret-key-min-32-characters-long!!",
        "Issuer": "https://myapp.com",
        "Audience": "myapp-users",
        "ExpirationMinutes": 60
    }
}

// JwtSettings class
public class JwtSettings
{
    public string Secret { get; set; }
    public string Issuer { get; set; }
    public string Audience { get; set; }
    public int ExpirationMinutes { get; set; }
}
```

**Step 3: Register Authentication Services**

```csharp
// Program.cs
builder.Services.Configure<JwtSettings>(
    builder.Configuration.GetSection("JwtSettings"));

var jwtSettings = builder.Configuration.GetSection("JwtSettings").Get<JwtSettings>();

builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
})
.AddJwtBearer(options =>
{
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true,
        ValidateAudience = true,
        ValidateLifetime = true,
        ValidateIssuerSigningKey = true,
        ValidIssuer = jwtSettings.Issuer,
        ValidAudience = jwtSettings.Audience,
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSettings.Secret))
    };
});

// In middleware pipeline
app.UseAuthentication();
app.UseAuthorization();
```

**Step 4: Create JWT Token Service**

```csharp
public interface ITokenService
{
    string GenerateToken(User user);
}

public class JwtTokenService : ITokenService
{
    private readonly JwtSettings _jwtSettings;
    private readonly ILogger<JwtTokenService> _logger;

    public JwtTokenService(IOptions<JwtSettings> options, ILogger<JwtTokenService> logger)
    {
        _jwtSettings = options.Value;
        _logger = logger;
    }

    public string GenerateToken(User user)
    {
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_jwtSettings.Secret));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new Claim(ClaimTypes.Name, user.Username),
            new Claim(ClaimTypes.Email, user.Email),
            new Claim("Role", user.Role)  // Custom claim
        };

        var token = new JwtSecurityToken(
            issuer: _jwtSettings.Issuer,
            audience: _jwtSettings.Audience,
            claims: claims,
            expires: DateTime.UtcNow.AddMinutes(_jwtSettings.ExpirationMinutes),
            signingCredentials: credentials);

        _logger.LogInformation($"JWT token generated for user {user.Username}");
        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}

// Register in DI
builder.Services.AddScoped<ITokenService, JwtTokenService>();
```

**Step 5: Create Login Endpoint**

```csharp
[ApiController]
[Route("api/[controller]")]
public class AuthController : ControllerBase
{
    private readonly ITokenService _tokenService;
    private readonly IUserService _userService;

    public AuthController(ITokenService tokenService, IUserService userService)
    {
        _tokenService = tokenService;
        _userService = userService;
    }

    [HttpPost("login")]
    public async Task<ActionResult<LoginResponse>> Login([FromBody] LoginRequest request)
    {
        // Validate credentials
        var user = await _userService.AuthenticateAsync(request.Username, request.Password);
        if (user == null)
            return Unauthorized("Invalid credentials");

        // Generate token
        var token = _tokenService.GenerateToken(user);

        return Ok(new LoginResponse { Token = token });
    }
}
```

**Step 6: Protect Your Endpoints**

```csharp
[ApiController]
[Route("api/[controller]")]
[Authorize]  // ← Requires JWT token
public class OrderController : ControllerBase
{
    [HttpGet("{id}")]
    public async Task<ActionResult<OrderDto>> GetOrder(int id)
    {
        var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        _logger.LogInformation($"User {userId} requesting order {id}");
        
        // Your logic here
        return Ok(new OrderDto());
    }

    [HttpDelete("{id}")]
    [Authorize(Roles = "Admin")]  // ← Only admins
    public async Task<ActionResult> DeleteOrder(int id)
    {
        // Delete logic
        return NoContent();
    }
}
```

### OAuth 2.0 (External Authentication)

For social login (Google, Microsoft, GitHub):

```csharp
// Program.cs
builder.Services
    .AddAuthentication(options =>
    {
        options.DefaultScheme = "cookie";
        options.DefaultChallengeScheme = "oidc";
    })
    .AddCookie("cookie")
    .AddOpenIdConnect("oidc", options =>
    {
        options.Authority = "https://accounts.google.com";
        options.ClientId = "your-client-id";
        options.ClientSecret = "your-client-secret";
        options.ResponseType = "code";
        options.SaveTokens = true;
        options.Scope.Add("openid");
        options.Scope.Add("profile");
        options.Scope.Add("email");
    });
```

---

## REST API: Controllers vs. Minimal APIs

### Traditional Controllers (Recommended for Larger Projects)

```csharp
[ApiController]
[Route("api/[controller]")]
public class OrderController : ControllerBase
{
    private readonly IOrderService _orderService;
    private readonly ILogger<OrderController> _logger;

    public OrderController(IOrderService orderService, ILogger<OrderController> logger)
    {
        _orderService = orderService;
        _logger = logger;
    }

    [HttpGet("{id}")]
    public async Task<ActionResult<OrderDto>> GetOrder(int id)
    {
        var order = await _orderService.GetOrderAsync(id);
        if (order == null)
            return NotFound();

        return Ok(order);
    }

    [HttpPost]
    [Authorize]
    public async Task<ActionResult<OrderDto>> CreateOrder([FromBody] CreateOrderRequest request)
    {
        var order = await _orderService.CreateOrderAsync(request);
        return CreatedAtAction(nameof(GetOrder), new { id = order.Id }, order);
    }

    [HttpPut("{id}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> UpdateOrder(int id, [FromBody] UpdateOrderRequest request)
    {
        var result = await _orderService.UpdateOrderAsync(id, request);
        if (!result)
            return NotFound();

        return NoContent();
    }

    [HttpDelete("{id}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> DeleteOrder(int id)
    {
        await _orderService.DeleteOrderAsync(id);
        return NoContent();
    }
}
```

**Advantages:**
- ✅ Clear, organized structure
- ✅ Built-in conventions
- ✅ Easy to test
- ✅ Scales well for large APIs
- ✅ Better documentation generation

### Minimal APIs (Great for Simple APIs & Microservices)

```csharp
// Program.cs - Define endpoints directly
var builder = WebApplication.CreateBuilder(args);

builder.Services.AddScoped<IOrderService, OrderService>();

var app = builder.Build();

// Define API endpoints inline
var orderGroup = app.MapGroup("/api/orders")
    .WithName("Orders")
    .WithOpenApi();

orderGroup.MapGet("/{id}", GetOrderAsync)
    .WithName("GetOrder")
    .WithOpenApi();

orderGroup.MapPost("/", CreateOrderAsync)
    .WithName("CreateOrder")
    .RequireAuthorization()
    .WithOpenApi();

orderGroup.MapPut("/{id}", UpdateOrderAsync)
    .WithName("UpdateOrder")
    .RequireAuthorization()
    .WithOpenApi();

orderGroup.MapDelete("/{id}", DeleteOrderAsync)
    .WithName("DeleteOrder")
    .RequireAuthorization(("Admin"))
    .WithOpenApi();

app.Run();

// Handler functions
async Task<IResult> GetOrderAsync(int id, IOrderService orderService)
{
    var order = await orderService.GetOrderAsync(id);
    return order is null ? Results.NotFound() : Results.Ok(order);
}

async Task<IResult> CreateOrderAsync(CreateOrderRequest request, IOrderService orderService)
{
    var order = await orderService.CreateOrderAsync(request);
    return Results.CreatedAtRoute("GetOrder", new { id = order.Id }, order);
}

async Task<IResult> UpdateOrderAsync(int id, UpdateOrderRequest request, IOrderService orderService)
{
    var result = await orderService.UpdateOrderAsync(id, request);
    return result ? Results.NoContent() : Results.NotFound();
}

async Task<IResult> DeleteOrderAsync(int id, IOrderService orderService)
{
    await orderService.DeleteOrderAsync(id);
    return Results.NoContent();
}
```

### When to Use What?

| Scenario | Use Controllers | Use Minimal APIs |
|----------|-----------------|------------------|
| Large enterprise API | ✅ Yes | ❌ No |
| Quick MVP / Microservice | ❌ No | ✅ Yes |
| Team of 5+ developers | ✅ Yes | ❌ No |
| Single developer / small team | ✅ Yes | ✅ Yes |
| CRUD operations only | ❌ No | ✅ Yes |
| Complex business logic | ✅ Yes | ❌ No |
| Learning / Tutorial | ✅ Yes | ✅ Both |

---

## Swagger vs. OpenAPI

### OpenAPI Specification

**OpenAPI** is an industry standard for describing REST APIs in a machine-readable format (YAML/JSON).

```yaml
# Example OpenAPI spec (partial)
openapi: 3.0.0
info:
  title: Order API
  version: 1.0.0
paths:
  /api/orders/{id}:
    get:
      summary: Get order by ID
      parameters:
        - name: id
          in: path
          required: true
          schema:
            type: integer
      responses:
        '200':
          description: Order found
          content:
            application/json:
              schema:
                $ref: '#/components/schemas/Order'
        '404':
          description: Order not found
```

### Swagger

**Swagger** is a toolset that generates API documentation FROM your OpenAPI spec.

**Swagger UI** = Interactive web interface to explore and test your API

### In ASP.NET Core

```csharp
// Program.cs

// 1. Add Swagger generation
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "My Order API",
        Version = "1.0.0",
        Description = "API for managing orders",
        Contact = new OpenApiContact
        {
            Name = "John Doe",
            Email = "john@example.com"
        }
    });

    // Add JWT security definition
    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Description = "JWT Authorization header using the Bearer scheme",
        Name = "Authorization",
        In = ParameterLocation.Header,
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT"
    });

    options.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" }
            },
            new string[] { }
        }
    });
});

var app = builder.Build();

// 2. Use Swagger middleware (development only)
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/swagger/v1/swagger.json", "Order API v1");
        options.RoutePrefix = string.Empty;  // Show at root
    });
}

app.MapControllers();
app.Run();
```

### Document Your Endpoints

```csharp
[ApiController]
[Route("api/[controller]")]
public class OrderController : ControllerBase
{
    /// <summary>
    /// Retrieves an order by ID
    /// </summary>
    /// <param name="id">The order ID</param>
    /// <returns>The order details</returns>
    /// <response code="200">Order found</response>
    /// <response code="404">Order not found</response>
    [HttpGet("{id}")]
    [ProducesResponseType(typeof(OrderDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<OrderDto>> GetOrder(int id)
    {
        // Implementation
        return Ok(new OrderDto());
    }

    /// <summary>
    /// Creates a new order
    /// </summary>
    /// <param name="request">Order creation request</param>
    /// <returns>Created order</returns>
    /// <response code="201">Order created successfully</response>
    /// <response code="400">Invalid request</response>
    [HttpPost]
    [Authorize]
    [ProducesResponseType(typeof(OrderDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<OrderDto>> CreateOrder([FromBody] CreateOrderRequest request)
    {
        // Implementation
        return CreatedAtAction(nameof(GetOrder), new { id = 1 }, new OrderDto());
    }
}
```

**Result:** Swagger UI automatically displays:
- ✅ All endpoints
- ✅ Parameter descriptions
- ✅ Request/response schemas
- ✅ Status codes and meanings
- ✅ "Try it out" functionality
- ✅ JWT authorization UI

---

## Key Differences from .NET Framework

### Startup & Configuration

| Feature | .NET Framework | .NET Core |
|---------|---|---|
| Entry point | `Global.asax` | `Program.cs` |
| Configuration | `web.config` | `appsettings.json` |
| DI container | Manual (Autofac, etc.) | Built-in (`IServiceCollection`) |
| Settings access | `ConfigurationManager` | `IConfiguration` |

### Project Structure

```
// .NET Framework
MyProject/
├── Global.asax
├── Global.asax.cs
├── Web.config
├── App_Start/
│   ├── RouteConfig.cs
│   ├── BundleConfig.cs
│   └── FilterConfig.cs
└── Controllers/

// .NET Core
MyProject/
├── Program.cs          ← One file!
├── appsettings.json
├── appsettings.Development.json
├── Controllers/
└── MyProject.csproj
```

### HTTP Request Processing

```
.NET Framework:
Request → IIS → HttpApplication → Modules → Handlers → Response

.NET Core:
Request → Server (Kestrel) → Middleware Pipeline → Endpoint → Response
```

### Configuration Management

```csharp
// .NET Framework
ConfigurationManager.AppSettings["key"]
ConfigurationManager.ConnectionStrings["name"].ConnectionString

// .NET Core - Structured
IConfiguration["key"]
IConfiguration.GetConnectionString("name")
IOptions<T>.Value
```

### Dependency Injection

```csharp
// .NET Framework - Manual
var repository = new OrderRepository();
var service = new OrderService(repository);

// .NET Core - Automatic via DI
builder.Services.AddScoped<IOrderRepository, OrderRepository>();
builder.Services.AddScoped<IOrderService, OrderService>();

// In controller - automatic injection
public OrderController(IOrderService service) { }
```

### Testing

```csharp
// .NET Framework - Hard to test (tight coupling)
var service = new OrderService();  // Real DB connection

// .NET Core - Easy to test (loose coupling)
var mockRepository = new Mock<IOrderRepository>();
var service = new OrderService(mockRepository.Object);
```

---

## Common Patterns & Best Practices

### 1. Repository Pattern

```csharp
// Interface
public interface IOrderRepository
{
    Task<Order> GetByIdAsync(int id);
    Task<IEnumerable<Order>> GetAllAsync();
    Task AddAsync(Order order);
    Task UpdateAsync(Order order);
    Task DeleteAsync(int id);
}

// Implementation
public class OrderRepository : IOrderRepository
{
    private readonly AppDbContext _context;

    public OrderRepository(AppDbContext context)
    {
        _context = context;
    }

    public async Task<Order> GetByIdAsync(int id)
    {
        return await _context.Orders.FindAsync(id);
    }

    // ... other methods
}

// In Program.cs
builder.Services.AddScoped<IOrderRepository, OrderRepository>();
```

### 2. Unit of Work Pattern

```csharp
public interface IUnitOfWork : IDisposable
{
    IOrderRepository Orders { get; }
    IProductRepository Products { get; }
    Task<int> SaveChangesAsync();
}

public class UnitOfWork : IUnitOfWork
{
    private readonly AppDbContext _context;
    private IOrderRepository _orderRepository;
    private IProductRepository _productRepository;

    public UnitOfWork(AppDbContext context)
    {
        _context = context;
    }

    public IOrderRepository Orders 
        => _orderRepository ??= new OrderRepository(_context);

    public IProductRepository Products 
        => _productRepository ??= new ProductRepository(_context);

    public async Task<int> SaveChangesAsync() 
        => await _context.SaveChangesAsync();

    public void Dispose() => _context?.Dispose();
}

// In Program.cs
builder.Services.AddScoped<IUnitOfWork, UnitOfWork>();
```

### 3. CQRS Pattern (Command Query Responsibility Segregation)

```csharp
// Queries - Read-only
public interface IQuery<TResult> { }

public class GetOrderQuery : IQuery<OrderDto>
{
    public int OrderId { get; set; }
}

public class GetOrderQueryHandler
{
    private readonly IOrderService _orderService;

    public async Task<OrderDto> Handle(GetOrderQuery query)
    {
        return await _orderService.GetOrderAsync(query.OrderId);
    }
}

// Commands - Write operations
public interface ICommand { }

public class CreateOrderCommand : ICommand
{
    public CreateOrderRequest Data { get; set; }
}

public class CreateOrderCommandHandler
{
    private readonly IOrderService _orderService;

    public async Task Handle(CreateOrderCommand command)
    {
        await _orderService.CreateOrderAsync(command.Data);
    }
}

// Use in controller
public class OrderController : ControllerBase
{
    private readonly IMediator _mediator;

    public OrderController(IMediator mediator)
    {
        _mediator = mediator;
    }

    [HttpGet("{id}")]
    public async Task<ActionResult<OrderDto>> GetOrder(int id)
    {
        var result = await _mediator.Send(new GetOrderQuery { OrderId = id });
        return Ok(result);
    }

    [HttpPost]
    public async Task<ActionResult> CreateOrder([FromBody] CreateOrderRequest request)
    {
        await _mediator.Send(new CreateOrderCommand { Data = request });
        return Ok();
    }
}
```

Install MediatR: `dotnet add package MediatR`

### 4. Decorator Pattern (Cross-Cutting Concerns)

```csharp
// Original service
public interface IOrderService
{
    Task<Order> GetOrderAsync(int id);
}

// Decorator for logging
public class LoggingOrderServiceDecorator : IOrderService
{
    private readonly IOrderService _inner;
    private readonly ILogger<LoggingOrderServiceDecorator> _logger;

    public LoggingOrderServiceDecorator(IOrderService inner, ILogger<LoggingOrderServiceDecorator> logger)
    {
        _inner = inner;
        _logger = logger;
    }

    public async Task<Order> GetOrderAsync(int id)
    {
        _logger.LogInformation($"Getting order {id}");
        var result = await _inner.GetOrderAsync(id);
        _logger.LogInformation($"Retrieved order {id}");
        return result;
    }
}

// Decorator for caching
public class CachingOrderServiceDecorator : IOrderService
{
    private readonly IOrderService _inner;
    private readonly IMemoryCache _cache;

    public async Task<Order> GetOrderAsync(int id)
    {
        var cacheKey = $"order_{id}";
        
        if (_cache.TryGetValue(cacheKey, out Order cached))
            return cached;

        var result = await _inner.GetOrderAsync(id);
        _cache.Set(cacheKey, result, TimeSpan.FromMinutes(5));
        return result;
    }
}

// Register in decorator order
builder.Services.AddScoped<OrderService>();
builder.Services.Decorate<IOrderService, LoggingOrderServiceDecorator>();
builder.Services.Decorate<IOrderService, CachingOrderServiceDecorator>();
```

### 5. Async/Await Best Practices

```csharp
// ✅ CORRECT: Async all the way
public async Task<OrderDto> GetOrderAsync(int id)
{
    return await _repository.GetOrderAsync(id);
}

// ❌ WRONG: Blocking call in async context
public async Task<OrderDto> GetOrderAsync(int id)
{
    return _repository.GetOrderAsync(id).Result;  // Deadlock risk!
}

// ✅ CORRECT: ConfigureAwait in library code
public async Task<OrderDto> GetOrderAsync(int id)
{
    return await _repository.GetOrderAsync(id).ConfigureAwait(false);
}

// ✅ CORRECT: Cancellation support
public async Task<OrderDto> GetOrderAsync(int id, CancellationToken ct)
{
    return await _repository.GetOrderAsync(id, ct);
}
```

### 6. Error Handling

```csharp
[ApiController]
[Route("api/[controller]")]
public class OrderController : ControllerBase
{
    [HttpGet("{id}")]
    public async Task<ActionResult<OrderDto>> GetOrder(int id)
    {
        try
        {
            var order = await _orderService.GetOrderAsync(id);
            if (order == null)
                return NotFound(new { message = "Order not found" });

            return Ok(order);
        }
        catch (InvalidOperationException ex)
        {
            _logger.LogError(ex, "Invalid operation");
            return BadRequest(new { message = ex.Message });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unexpected error");
            return StatusCode(500, new { message = "An error occurred" });
        }
    }
}

// Global exception handling middleware
public class ExceptionHandlingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<ExceptionHandlingMiddleware> _logger;

    public ExceptionHandlingMiddleware(RequestDelegate next, ILogger<ExceptionHandlingMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, ex.Message);
            context.Response.ContentType = "application/json";
            context.Response.StatusCode = StatusCodes.Status500InternalServerError;
            
            await context.Response.WriteAsJsonAsync(new
            {
                message = "An error occurred",
                statusCode = context.Response.StatusCode
            });
        }
    }
}

// In Program.cs
app.UseMiddleware<ExceptionHandlingMiddleware>();
```

---

## Quick Reference Cheat Sheet

### Program.cs Template

```csharp
var builder = WebApplication.CreateBuilder(args);

// Services
builder.Services.AddControllers();
builder.Services.AddSwaggerGen();
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));
builder.Services.AddScoped<IOrderService, OrderService>();
builder.Services.Configure<AppSettings>(
    builder.Configuration.GetSection("AppSettings"));

var app = builder.Build();

// Middleware
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

app.Run();
```

### Common NuGet Packages

```bash
# Database
dotnet add package Microsoft.EntityFrameworkCore
dotnet add package Microsoft.EntityFrameworkCore.SqlServer

# Authentication/Security
dotnet add package System.IdentityModel.Tokens.Jwt
dotnet add package Microsoft.AspNetCore.Authentication.JwtBearer

# API Documentation
dotnet add package Swashbuckle.AspNetCore

# Logging
dotnet add package Serilog
dotnet add package Serilog.Sinks.Console

# Configuration
dotnet add package Microsoft.Extensions.Configuration
dotnet add package Azure.Data.AppConfiguration

# Testing
dotnet add package xunit
dotnet add package Moq
dotnet add package Microsoft.NET.Test.Sdk

# Cloud/Azure
dotnet add package Microsoft.Azure.Cosmos.Table
dotnet add package Azure.Storage.Blobs
```

---

## Useful Comparisons

### Logging Configuration

```csharp
// .NET Framework
log4net, NLog (external packages)

// .NET Core (Built-in)
builder.Logging.ClearProviders();
builder.Logging.AddConsole();
builder.Logging.AddDebug();
builder.Logging.SetMinimumLevel(LogLevel.Information);

// Inject in class
private readonly ILogger<MyClass> _logger;
public MyClass(ILogger<MyClass> logger) => _logger = logger;

_logger.LogInformation("Message");
_logger.LogError(ex, "Error occurred");
```

### Entity Framework

```csharp
// .NET Framework (EF6)
var order = _context.Orders.FirstOrDefault(o => o.Id == id);

// .NET Core (EF Core) - Async recommended
var order = await _context.Orders
    .AsNoTracking()
    .FirstOrDefaultAsync(o => o.Id == id);
```

### Middleware vs. Filters

```csharp
// Middleware - Applies to ALL requests
app.Use(async (context, next) =>
{
    // Before request
    await next();
    // After request
});

// Filter - Applies only to matched endpoints
[HttpGet("{id}")]
[Authorize]  // ← Authorization filter
[ValidateModel]  // ← Custom filter
public async Task<ActionResult> GetOrder(int id) { }
```

---

## Final Summary

**Key Takeaways for .NET Framework Developers:**

1. ✅ **Builder Pattern** — Fluent, chainable configuration in Program.cs
2. ✅ **Dependency Injection** — Built-in, use it everywhere
3. ✅ **Configuration** — Use `IOptions<T>` with strongly-typed classes
4. ✅ **Async/Await** — Default pattern, use `async` everywhere
5. ✅ **Middleware** — Request pipeline is explicit and composable
6. ✅ **Testing** — Loose coupling makes unit testing easy
7. ✅ **Documentation** — Swagger/OpenAPI are first-class citizens
8. ✅ **Cloud-Native** — Built for containers, horizontal scaling

**Your learning path:**
1. Master Program.cs and the builder pattern
2. Understand DI and service lifetimes
3. Learn the middleware pipeline order
4. Implement authentication/authorization
5. Build APIs with controllers or minimal APIs
6. Document with Swagger
7. Deploy to Azure

Good luck with AZ-204! 🚀
