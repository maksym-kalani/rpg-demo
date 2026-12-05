using System.Globalization;
using System.Text;
using Unrolld.Business.Constants;
using Unrolld.Business.Helpers;

namespace Unrolld.Business.Tests.Helpers;

public sealed class CompositeFormatExtensionsTests
{
    [Fact]
    public void Format_OnSharedTemplates_PreservesMessages()
    {
        // Arrange
        var until = new DateTime(2030, 1, 2, 3, 4, 5, DateTimeKind.Utc);

        // Act & Assert
        Assert.Equal("You are permanently banned. Reason: spam",
            StringConstants.BannedPermanently.Format("spam"));
        Assert.Equal("You are banned until 2030-01-02 03:04:05Z. Reason: spam",
            StringConstants.BannedTemporarily.Format(until, "spam"));
        Assert.Equal("User 'user-123' not found.", StringConstants.UserNotFound.Format("user-123"));
        Assert.Equal("Invalid role 'Guest'. Valid roles: Admin, Moderator, User",
            StringConstants.InvalidRole.Format("Guest", "Admin, Moderator, User"));
        Assert.Equal("User already has role 'Admin'.", StringConstants.UserAlreadyHasRole.Format("Admin"));
        Assert.Equal("Sort field 'unknown' is not supported. Supported fields: Name, CreatedAt.",
            StringConstants.UnsupportedSortField.Format("unknown", "Name, CreatedAt"));
    }

    [Fact]
    public void SharedTemplates_OnRepeatedAccess_ReuseParsedFormats()
    {
        // Arrange
        CompositeFormat[] formats =
        [
            StringConstants.BannedPermanently,
            StringConstants.BannedTemporarily,
            StringConstants.UserNotFound,
            StringConstants.InvalidRole,
            StringConstants.UserAlreadyHasRole,
            StringConstants.UnsupportedSortField,
        ];

        // Act & Assert
        Assert.Same(StringConstants.BannedPermanently, formats[0]);
        Assert.Same(StringConstants.BannedTemporarily, formats[1]);
        Assert.Same(StringConstants.UserNotFound, formats[2]);
        Assert.Same(StringConstants.InvalidRole, formats[3]);
        Assert.Same(StringConstants.UserAlreadyHasRole, formats[4]);
        Assert.Same(StringConstants.UnsupportedSortField, formats[5]);
    }

    [Fact]
    public void Format_OnCultureChange_UsesCurrentCultureForSameFormat()
    {
        // Arrange
        var originalCulture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-US");
            CompositeFormat format = StringConstants.UserNotFound;

            // Act
            var english = format.Format(1234.5m);
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("tr-TR");
            var turkish = format.Format(1234.5m);

            // Assert
            Assert.Equal("User '1234.5' not found.", english);
            Assert.Equal("User '1234,5' not found.", turkish);
        }
        finally
        {
            CultureInfo.CurrentCulture = originalCulture;
        }
    }

    [Fact]
    public void Format_OnNullArgument_UsesEmptyString()
    {
        // Arrange
        var format = StringConstants.UserNotFound;

        // Act
        var result = format.Format((object?)null);

        // Assert
        Assert.Equal("User '' not found.", result);
    }

    [Fact]
    public void Format_OnMissingArguments_ThrowsFormatException()
    {
        // Arrange
        var format = StringConstants.BannedTemporarily;

        // Act & Assert
        Assert.Throws<FormatException>(() => format.Format(DateTime.UnixEpoch));
    }

    [Fact]
    public void Format_OnNullArgumentsArray_ThrowsArgumentNullException()
    {
        // Arrange
        var format = StringConstants.UserNotFound;

        // Act & Assert
        Assert.Throws<ArgumentNullException>(() => format.Format(null!));
    }
}
