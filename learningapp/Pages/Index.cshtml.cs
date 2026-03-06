using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Data.SqlClient;
using Microsoft.FeatureManagement;

namespace learningapp.Pages;

public class IndexModel : PageModel
{
     public List<Courses> Courses=new List<Courses>();
    private readonly ILogger<IndexModel> _logger;
    private IConfiguration _configuration;
    private readonly IFeatureManager _featureManager;

    public IndexModel(
        ILogger<IndexModel> logger, 
        IConfiguration configuration, 
        IFeatureManager featureManager)
    {
        _logger = logger;
        _configuration = configuration;
        _featureManager = featureManager;
    }

    public async Task OnGetAsync()
    {
        _logger.LogInformation("\n??????????????????????????????????????????");
        _logger.LogInformation("?   FEATURE FLAG & CONFIG DEBUG INFO     ?");
        _logger.LogInformation("??????????????????????????????????????????");

        // Log all configuration sources
        _logger.LogInformation("\n?? CONFIGURATION PROVIDERS:");
        if (_configuration is IConfigurationRoot root)
        {
            foreach (var provider in root.Providers)
            {
                _logger.LogInformation($"  ? {provider.GetType().Name}");
            }
        }

        // Log ALL keys to see what's actually loaded
        _logger.LogInformation("\n?? ALL CONFIGURATION KEYS:");
        if (_configuration is IConfigurationRoot configRoot)
        {
            var allChildren = configRoot.GetChildren();
            if (allChildren.Count() == 0)
            {
                _logger.LogWarning("  ??  NO KEYS FOUND AT ALL!");
            }
            else
            {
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
        }

        // Check feature management section
        _logger.LogInformation("\n?? FEATURE FLAGS:");
        var featureFlagsSection = _configuration.GetSection("FeatureManagement");
        _logger.LogInformation($"  FeatureManagement section exists: {featureFlagsSection.Exists()}");
        
        if (featureFlagsSection.Exists())
        {
            var ffChildren = featureFlagsSection.GetChildren();
            foreach (var child in ffChildren)
            {
                _logger.LogInformation($"    - {child.Key} = {child.Value}");
            }
        }
        else
        {
            _logger.LogWarning("  ??  No FeatureManagement section found!");
        }

        // Check specific feature flag
        bool isNewFeatureEnabled = await _featureManager.IsEnabledAsync("NewFeature");
        _logger.LogInformation($"\n  NewFeature (IFeatureManager): {(isNewFeatureEnabled ? "ENABLED ?" : "DISABLED ?")}");

        var directValue = _configuration["FeatureManagement:NewFeature"];
        _logger.LogInformation($"  NewFeature (Direct config): {directValue ?? "NULL"}");

        var rawValue = _configuration[".appconfig.featureflag/NewFeature"];
        _logger.LogInformation($"  NewFeature (Raw Azure key): {rawValue ?? "NULL"}");

        // Database config
        _logger.LogInformation("\n???  DATABASE CONFIG:");
        var config = _configuration.GetSection("Common:Settings");
        _logger.LogInformation($"  Common:Settings section exists: {config.Exists()}");
        
        string? connectionString = config.GetValue<string>("dbpassword");
        _logger.LogInformation($"  Database password retrieved: {(string.IsNullOrEmpty(connectionString) ? "NULL/EMPTY ?" : "FOUND ?")}");

        _logger.LogInformation("\n???????????????????????????????????????????\n");

        var sqlConnection = new SqlConnection(connectionString);
        sqlConnection.Open();

        var sqlcommand = new SqlCommand(
        "SELECT CourseID,CourseName,Rating FROM Courses;",sqlConnection);
         using (SqlDataReader sqlDatareader = sqlcommand.ExecuteReader())
         {
             while (sqlDatareader.Read())
                {
                    Courses.Add(new Courses() {CourseID=Int32.Parse(sqlDatareader["CourseID"].ToString() ?? "0"),
                    CourseName=sqlDatareader["CourseName"].ToString() ?? "",
                    Rating=Decimal.Parse(sqlDatareader["Rating"].ToString() ?? "0")});
                }
         }
    }
}
