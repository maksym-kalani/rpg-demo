using System.Reflection;
using Microsoft.EntityFrameworkCore.Migrations;
using Unrolld.Data.Migrations;

namespace Unrolld.Business.Tests.Migrations;

public sealed class AddAppUserRoleNavigationTests
{
    [Fact]
    public void Migration_OnValidExecution_KeepsIdentityAndZeroOperations()
    {
        // Arrange
        var migration = new ExposedMigration { ActiveProvider = "Npgsql.EntityFrameworkCore.PostgreSQL" };
        var up = new MigrationBuilder(migration.ActiveProvider);
        var down = new MigrationBuilder(migration.ActiveProvider);

        // Act
        migration.ApplyUp(up);
        migration.ApplyDown(down);

        // Assert
        Assert.Empty(up.Operations);
        Assert.Empty(down.Operations);
        Assert.Empty(migration.UpOperations);
        Assert.Empty(migration.DownOperations);
        Assert.Equal("20260713164247_AddAppUserRoleNavigation",
            typeof(AddAppUserRoleNavigation).GetCustomAttribute<MigrationAttribute>()!.Id);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Migration_OnNullBuilder_RejectsInvalidArgument(bool up)
    {
        // Arrange
        var migration = new ExposedMigration();
        Action<MigrationBuilder> apply = up ? migration.ApplyUp : migration.ApplyDown;

        // Act
        var exception = Assert.Throws<ArgumentNullException>(() => apply(null!));

        // Assert
        Assert.Equal("migrationBuilder", exception.ParamName);
    }

    private sealed class ExposedMigration : AddAppUserRoleNavigation
    {
        public void ApplyUp(MigrationBuilder builder) => Up(builder);

        public void ApplyDown(MigrationBuilder builder) => Down(builder);
    }
}
