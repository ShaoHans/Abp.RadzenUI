using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using Volo.Abp;
using Volo.Abp.Autofac;
using Volo.Abp.EntityFrameworkCore;
using Volo.Abp.EntityFrameworkCore.Sqlite;
using Volo.Abp.FeatureManagement;
using Volo.Abp.Identity.EntityFrameworkCore;
using Volo.Abp.Modularity;
using Volo.Abp.PermissionManagement;
using Volo.Abp.SettingManagement;
using Volo.Abp.SettingManagement.EntityFrameworkCore;

namespace Abp.RadzenUI.Application.Tests;

/// <summary>Runs the application layer against an in-memory SQLite database.</summary>
[DependsOn(
    typeof(AbpRadzenUIApplicationModule),
    typeof(AbpIdentityEntityFrameworkCoreModule),
    typeof(AbpSettingManagementEntityFrameworkCoreModule),
    typeof(AbpEntityFrameworkCoreSqliteModule),
    typeof(AbpAutofacModule),
    typeof(AbpTestBaseModule)
)]
public class ApplicationTestModule : AbpModule
{
    private SqliteConnection? _connection;

    public override void ConfigureServices(ServiceConfigurationContext context)
    {
        // These would read and write tables the tests do not create.
        Configure<PermissionManagementOptions>(options =>
        {
            options.SaveStaticPermissionsToDatabase = false;
            options.IsDynamicPermissionStoreEnabled = false;
        });
        Configure<FeatureManagementOptions>(options =>
        {
            options.SaveStaticFeaturesToDatabase = false;
            options.IsDynamicFeatureStoreEnabled = false;
        });
        Configure<SettingManagementOptions>(options =>
        {
            options.SaveStaticSettingsToDatabase = false;
            options.IsDynamicSettingStoreEnabled = false;
        });

        context.Services.AddAlwaysAllowAuthorization();

        _connection = new SqliteConnection("Data Source=:memory:");
        _connection.Open();
        CreateTables<IdentityDbContext>(options => new IdentityDbContext(options));
        CreateTables<SettingManagementDbContext>(options => new SettingManagementDbContext(options));

        Configure<AbpDbContextOptions>(options =>
            options.Configure(x => x.DbContextOptions.UseSqlite(_connection))
        );
    }

    public override void OnApplicationShutdown(ApplicationShutdownContext context)
    {
        _connection?.Dispose();
    }

    private void CreateTables<TDbContext>(Func<DbContextOptions<TDbContext>, TDbContext> create)
        where TDbContext : DbContext
    {
        using var db = create(new DbContextOptionsBuilder<TDbContext>().UseSqlite(_connection!).Options);
        db.GetService<IRelationalDatabaseCreator>().CreateTables();
    }
}
