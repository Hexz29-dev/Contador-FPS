using FpsCounter.Stats;

namespace FpsCounter.Capture;

/// <summary>GUIDs, IDs de evento e mapeamento provedor/evento para <see cref="PresentSource"/>.</summary>
public static class EtwProviders
{
    public static readonly Guid Dxgi = new("CA11C036-0102-4A2D-A6AD-F03CFED5D3C9");
    public static readonly Guid D3D9 = new("783ACA0A-790E-4D7F-8451-AA850511C6B9");
    public static readonly Guid DxgKrnl = new("802EC45A-1E99-4B83-9920-87C98277BA9D");

    /// <summary>Keywords do DxgKrnl: 0x1 + bit 63.</summary>
    public const ulong DxgKrnlKeywords = 0x1UL | 0x8000000000000000UL;

    internal static readonly int[] DxgiEventIds = { 42, 55 };
    internal static readonly int[] D3D9EventIds = { 1 };
    internal static readonly int[] DxgKrnlEventIds = { 184 };

    /// <summary>Nome legivel do provedor (usado pela sonda).</summary>
    public static string Name(Guid providerGuid) =>
        providerGuid == Dxgi ? "DXGI" :
        providerGuid == D3D9 ? "D3D9" :
        providerGuid == DxgKrnl ? "DxgKrnl" : providerGuid.ToString();

    /// <summary>Sem alocacao: mapeia (provedor, evento) para a origem de Present.</summary>
    public static bool TryMap(Guid providerGuid, int eventId, out PresentSource source)
    {
        if (providerGuid == Dxgi && (eventId == 42 || eventId == 55)) { source = PresentSource.Dxgi; return true; }
        if (providerGuid == D3D9 && eventId == 1) { source = PresentSource.D3D9; return true; }
        if (providerGuid == DxgKrnl && eventId == 184) { source = PresentSource.DxgKrnl; return true; }
        source = default;
        return false;
    }
}
