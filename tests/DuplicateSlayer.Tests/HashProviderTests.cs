using System.Text;
using DuplicateSlayer.Comparison.Hashing;

namespace DuplicateSlayer.Tests;

public class HashProviderTests
{
    [Fact]
    public async Task XxHashProvider_ComputesDeterministicHash()
    {
        byte[] data1 = Encoding.UTF8.GetBytes("DuplicateSlayer Test Content String 12345");
        byte[] data2 = Encoding.UTF8.GetBytes("DuplicateSlayer Test Content String 12345");
        byte[] data3 = Encoding.UTF8.GetBytes("Different Content");

        using var stream1 = new MemoryStream(data1);
        using var stream2 = new MemoryStream(data2);
        using var stream3 = new MemoryStream(data3);

        string hash1 = await XxHashProvider.ComputeHashAsync(stream1);
        string hash2 = await XxHashProvider.ComputeHashAsync(stream2);
        string hash3 = await XxHashProvider.ComputeHashAsync(stream3);

        Assert.Equal(hash1, hash2);
        Assert.NotEqual(hash1, hash3);
        Assert.False(string.IsNullOrWhiteSpace(hash1));
    }

    [Fact]
    public async Task Blake3Provider_ComputesDeterministicHash()
    {
        byte[] data1 = Encoding.UTF8.GetBytes("Blake3 test verification payload");
        byte[] data2 = Encoding.UTF8.GetBytes("Blake3 test verification payload");

        using var stream1 = new MemoryStream(data1);
        using var stream2 = new MemoryStream(data2);

        string hash1 = await Blake3Provider.ComputeHashAsync(stream1);
        string hash2 = await Blake3Provider.ComputeHashAsync(stream2);

        Assert.Equal(hash1, hash2);
    }
}
