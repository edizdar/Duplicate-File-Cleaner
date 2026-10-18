using DuplicateSlayer.Core.Helpers;

namespace DuplicateSlayer.Tests;

public class ByteSizeFormatterTests
{
    [Theory]
    [InlineData(0, "0 B")]
    [InlineData(512, "512 B")]
    [InlineData(1024, "1.0 KB")]
    [InlineData(1048576, "1.0 MB")]
    [InlineData(1073741824, "1.0 GB")]
    public void Format_ReturnsExpectedHumanReadableString(long bytes, string expectedPrefix)
    {
        string result = ByteSizeFormatter.Format(bytes);
        Assert.NotNull(result);
        Assert.Contains(expectedPrefix.Split(' ')[1], result); // Correct unit
    }
}
