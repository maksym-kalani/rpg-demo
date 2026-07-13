using RpgDemo.Business.Models.Common;

namespace RpgDemo.Business.Tests.Models.Common;

public class NoNullByteAttributeTests
{
    private readonly NoNullByteAttribute _attribute = new();

    [Fact]
    public void IsValid_StringWithoutNullByte_ReturnsTrue()
    {
        Assert.True(_attribute.IsValid("abcdef"));
    }

    [Fact]
    public void IsValid_StringContainingNullByte_ReturnsFalse()
    {
        Assert.False(_attribute.IsValid("abc\0def"));
    }

    [Fact]
    public void IsValid_NullValue_ReturnsTrue()
    {
        Assert.True(_attribute.IsValid(null));
    }

    [Fact]
    public void IsValid_EmptyString_ReturnsTrue()
    {
        Assert.True(_attribute.IsValid(string.Empty));
    }
}
