using FpsCounter.Capture;
using FpsCounter.Stats;

namespace FpsCounter.Tests;

public class EtwProvidersTests
{
    [Theory]
    [InlineData("CA11C036-0102-4A2D-A6AD-F03CFED5D3C9", 42, PresentSource.Dxgi)]
    [InlineData("CA11C036-0102-4A2D-A6AD-F03CFED5D3C9", 55, PresentSource.Dxgi)]
    [InlineData("783ACA0A-790E-4D7F-8451-AA850511C6B9", 1, PresentSource.D3D9)]
    [InlineData("802EC45A-1E99-4B83-9920-87C98277BA9D", 184, PresentSource.DxgKrnl)]
    public void Mapped_pairs_resolve_to_source(string guid, int id, PresentSource expected)
    {
        Assert.True(EtwProviders.TryMap(Guid.Parse(guid), id, out var source));
        Assert.Equal(expected, source);
    }

    [Theory]
    [InlineData("CA11C036-0102-4A2D-A6AD-F03CFED5D3C9", 1)]
    [InlineData("783ACA0A-790E-4D7F-8451-AA850511C6B9", 42)]
    [InlineData("802EC45A-1E99-4B83-9920-87C98277BA9D", 42)]
    [InlineData("00000000-0000-0000-0000-000000000000", 42)]
    public void Unmapped_pairs_are_rejected(string guid, int id)
    {
        Assert.False(EtwProviders.TryMap(Guid.Parse(guid), id, out _));
    }
}
