using System.Runtime.InteropServices;

namespace FpsCounter.Tray;

internal static class IconFactory
{
    [DllImport("user32.dll")]
    private static extern bool DestroyIcon(IntPtr hIcon);

    /// <summary>Ícone 32×32: quadrado arredondado escuro com "FPS" em verde.</summary>
    public static System.Drawing.Icon Create()
    {
        using var bmp = new System.Drawing.Bitmap(32, 32, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        using (var g = System.Drawing.Graphics.FromImage(bmp))
        {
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

        var hIcon = bmp.GetHicon();
        try
        {
            using var tmp = System.Drawing.Icon.FromHandle(hIcon);
            return (System.Drawing.Icon)tmp.Clone();
        }
        finally { DestroyIcon(hIcon); }
    }
}
