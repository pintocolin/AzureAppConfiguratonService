# Learning App - Azure App Configuration & Feature Flags

A practical ASP.NET Core 8 Razor Pages application demonstrating **Azure App Configuration** and **Feature Management** integration.

## ?? Features

- ? **Azure App Configuration Integration** - Centralized configuration management
- ? **Feature Flags** - Dynamic feature toggling without code deployment
- ? **Configuration Refresh** - Real-time updates with 5-second refresh interval (dev) / 30-second (prod)
- ? **Azure SQL Database** - Data retrieval from cloud database
- ? **Structured Logging** - Comprehensive debug logging for troubleshooting
- ? **Local Testing** - Support for both local (appsettings.json) and cloud (Azure App Configuration) feature flags

## ??? Tech Stack

- **Framework**: ASP.NET Core 8.0
- **Language**: C# 12.0
- **UI**: Razor Pages with Bootstrap
- **Database**: Azure SQL Database
- **Configuration**: Azure App Configuration
- **Feature Management**: Microsoft.FeatureManagement

## ?? Prerequisites

- .NET 8.0 SDK or later
- Visual Studio 2022 (Community, Professional, or Enterprise)
- Azure Subscription (for Azure App Configuration and SQL Database)
- Git

## ?? Getting Started

### 1. Clone the Repository

```bash
git clone https://github.com/yourusername/learningapp.git
cd learningapp
```

### 2. Configure Azure App Configuration

1. Create an Azure App Configuration resource
2. Add your connection string to `appsettings.json` or environment variables
3. Create feature flags in Azure (e.g., `NewFeature` with label `My new feature`)

### 3. Configure Azure SQL Database

1. Create an Azure SQL Database
2. Add connection string to Azure App Configuration under `Common:Settings:dbpassword`
3. Ensure database has a `Courses` table with `CourseID`, `CourseName`, and `Rating` columns

### 4. Run the Application

```bash
dotnet restore
dotnet build
dotnet run
```

Navigate to `https://localhost:7076` or `http://localhost:5101`

## ?? Key Learnings

### Azure App Configuration
- Centralized key-value store for application settings
- Feature flags with labels and tags
- Automatic refresh without application restart
- Hierarchical configuration with `:` separator

### Feature Flags
- Toggle features in Azure portal in real-time
- Support for local testing via `appsettings.json`
- `<feature>` tag helper in Razor pages
- `IFeatureManager` for programmatic access

### Configuration Refresh
- Middleware-driven refresh with `app.UseAzureAppConfiguration()`
- Configurable refresh intervals (5s for dev, 30s for prod)
- Automatic cache expiration and reloading

## ?? Debugging Tips

Check the debug output for:
- **Configuration Providers**: Which providers are loaded
- **Feature Flags Status**: Whether flags exist and their values
- **Database Config**: Connection string validation
- **Key Naming**: Verify exact key names match between code and Azure

## ?? Project Structure

```
learningapp/
??? Pages/
?   ??? Index.cshtml              # Main page with course list
?   ??? Index.cshtml.cs           # Page model with logging
?   ??? Shared/
?   ?   ??? _Layout.cshtml        # Master layout with feature flag demo
?   ??? _ViewImports.cshtml       # Tag helper registration
??? Program.cs                    # Configuration and DI setup
??? appsettings.json              # Local settings (includes local feature flags)
??? learningapp.csproj            # Project file
??? .gitignore                    # Git ignore rules
```

## ?? Important Security Notes

- **Never commit secrets** to repository
- Use Azure Key Vault for production secrets
- Store connection strings in environment variables
- Use Managed Identity for Azure authentication when possible

## ?? Interview Talking Points

> "I successfully integrated Azure App Configuration with ASP.NET Core feature flags, enabling dynamic feature toggling without application restarts. The solution uses middleware-driven configuration refresh on each request, implementing a 5-second cache interval for development and 30 seconds for production. I debugged complex dependency injection and configuration provider ordering issues, demonstrating strong troubleshooting skills and understanding of cloud-native application patterns."

## ?? Resources

- [Azure App Configuration Documentation](https://learn.microsoft.com/azure/azure-app-configuration/)
- [Feature Management in .NET](https://learn.microsoft.com/dotnet/api/microsoft.featuremanagement)
- [ASP.NET Core Configuration](https://learn.microsoft.com/aspnet/core/fundamentals/configuration)
- [Razor Pages in ASP.NET Core](https://learn.microsoft.com/aspnet/core/razor-pages/)

## ?? License

This project is licensed under the MIT License - see the LICENSE file for details.

## ?? Author

Created as part of AZ-204 (Developing Solutions for Microsoft Azure) learning journey.

## ?? Contributing

Feel free to fork this repository and submit pull requests for improvements!

## ?? Contact

For questions or feedback, please open an issue in the repository.
