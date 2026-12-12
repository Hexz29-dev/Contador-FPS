using System.IO;
using FpsCounter.Tray;

namespace FpsCounter.Tests;

public class AppIconTests
{
    private static readonly int[] Sizes = { 16, 24, 32, 48, 64, 256 };

    private static string IcoPath()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "FpsCounter.sln"))) dir = dir.Parent;
        Assert.NotNull(dir);
        return Path.Combine(dir!.FullName, "src", "FpsCounter", "Assets", "app.ico");
    }

    /// <summary>Para regenerar o ícone: defina FPS_WRITE_ICON=1 e rode este teste (grava src/FpsCounter/Assets/app.ico).</summary>
    [Fact]
    public void Committed_ico_has_all_sizes_and_can_be_regenerated()
    {
        var path = IcoPath();
        if (Environment.GetEnvironmentVariable("FPS_WRITE_ICON") == "1")
            File.WriteAllBytes(path, IconFactory.BuildIco(Sizes));

        var bytes = File.ReadAllBytes(path);
        Assert.Equal(1, BitConverter.ToUInt16(bytes, 2));
        var count = BitConverter.ToUInt16(bytes, 4);
        Assert.Equal(Sizes.Length, count);
        for (var i = 0; i < count; i++)
        {
            var w = bytes[6 + i * 16];
            Assert.Equal(Sizes[i] >= 256 ? 0 : Sizes[i], w);
        }
    }

    [Fact]
    public void BuildIco_header_is_valid()
    {
        var bytes = IconFactory.BuildIco(Sizes);
        Assert.Equal(0, BitConverter.ToUInt16(bytes, 0));
        Assert.Equal(1, BitConverter.ToUInt16(bytes, 2));
        Assert.Equal(Sizes.Length, BitConverter.ToUInt16(bytes, 4));
    }
}
