using System.IO;
using System.Runtime.InteropServices;

namespace FpsCounter.Tray;

internal static class IconFactory
{
    [DllImport("user32.dll")]
    private static extern bool DestroyIcon(IntPtr hIcon);

    /// <summary>Ícone 32×32: quadrado arredondado escuro com "FPS" em verde.</summary>
    public static System.Drawing.Icon Create()
    {
        using var bmp = Render(32);
        var hIcon = bmp.GetHicon();
        try
        {
            using var tmp = System.Drawing.Icon.FromHandle(hIcon);
            return (System.Drawing.Icon)tmp.Clone();
        }
        finally { DestroyIcon(hIcon); }
    }

    /// <summary>Desenha o ícone em <paramref name="size"/>×<paramref name="size"/> (o desenho é feito em 32×32 e escalado).</summary>
    internal static System.Drawing.Bitmap Render(int size)
    {
        var bmp = new System.Drawing.Bitmap(size, size, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        using (var g = System.Drawing.Graphics.FromImage(bmp))
        {
            g.ScaleTransform(size / 32f, size / 32f);
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            g.Clear(System.Drawing.Color.Transparent);

            using var path = new System.Drawing.Drawing2D.GraphicsPath();
            const int r = 8, d = r * 2, s = 31;
            path.AddArc(0, 0, d, d, 180, 90);
            path.AddArc(s - d, 0, d, d, 270, 90);
            path.AddArc(s - d, s - d, d, d, 0, 90);
            path.AddArc(0, s - d, d, d, 90, 90);
            path.CloseFigure();
            using var back = new System.Drawing.SolidBrush(System.Drawing.Color.FromArgb(0x1B, 0x1B, 0x1F));
            g.FillPath(back, path);

            using var font = new System.Drawing.Font("Segoe UI", 10f, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Pixel);
            using var fore = new System.Drawing.SolidBrush(System.Drawing.Color.FromArgb(0x3D, 0xDC, 0x84));
            using var fmt = new System.Drawing.StringFormat
            {
                Alignment = System.Drawing.StringAlignment.Center,
                LineAlignment = System.Drawing.StringAlignment.Center,
            };
            g.DrawString("FPS", font, fore, new System.Drawing.RectangleF(0, 0, 32, 33), fmt);
        }
        return bmp;
    }

    /// <summary>Monta um .ico multi-tamanho (cada imagem em PNG) com o mesmo desenho do ícone da bandeja.</summary>
    internal static byte[] BuildIco(params int[] sizes)
    {
        var pngs = new List<byte[]>();
        foreach (var size in sizes)
        {
            using var bmp = Render(size);
            using var ms = new MemoryStream();
            bmp.Save(ms, System.Drawing.Imaging.ImageFormat.Png);
            pngs.Add(ms.ToArray());
        }

        using var output = new MemoryStream();
        using var w = new BinaryWriter(output);
        w.Write((ushort)0);
        w.Write((ushort)1);
        w.Write((ushort)sizes.Length);
        var offset = 6 + 16 * sizes.Length;
        for (var i = 0; i < sizes.Length; i++)
        {
            var dim = sizes[i] >= 256 ? (byte)0 : (byte)sizes[i];
            w.Write(dim);
            w.Write(dim);
            w.Write((byte)0);
            w.Write((byte)0);
            w.Write((ushort)1);
            w.Write((ushort)32);
            w.Write(pngs[i].Length);
            w.Write(offset);
            offset += pngs[i].Length;
        }
        foreach (var png in pngs) w.Write(png);
        w.Flush();
        return output.ToArray();
    }
}
