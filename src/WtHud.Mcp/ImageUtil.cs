using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace WtHud.Mcp;

internal sealed record ImportedImage(byte[] Png, int Width, int Height, int OriginalWidth, int OriginalHeight, string OriginalExt);

/// <summary>Small System.Drawing helpers for reference normalization and visual comparison sheets.</summary>
internal static class ImageUtil
{
    public static byte[] ReadFileBytes(string path)
    {
        var fi = new FileInfo(path);
        if (!fi.Exists) throw new McpToolException("参考图不存在: " + path);
        if (fi.Length == 0) throw new McpToolException("参考图为空: " + path);
        if (fi.Length > McpOptions.MaxReferenceBytes) throw new McpToolException($"参考图超过 {McpOptions.MaxReferenceBytes / 1024 / 1024} MB 限制");
        return File.ReadAllBytes(path);
    }

    public static ImportedImage ReadReference(byte[] bytes, string sourceLabel, double[]? crop, bool normalize)
    {
        try
        {
            using var ms = new MemoryStream(bytes);
            using var src = Image.FromStream(ms, useEmbeddedColorManagement: false, validateImageData: true);
            var ow = src.Width;
            var oh = src.Height;
            if (ow < 8 || oh < 8) throw new McpToolException("参考图尺寸过小");
            if (ow > 10000 || oh > 10000) throw new McpToolException("参考图尺寸过大（最大 10000px）");
            var rx = 0; var ry = 0; var rw = ow; var rh = oh;
            if (crop is { Length: 4 })
            {
                if (crop.Any(v => !double.IsFinite(v))) throw new McpToolException("crop 不是有限数");
                var x = Math.Clamp(crop[0], 0, 1); var y = Math.Clamp(crop[1], 0, 1);
                var w = Math.Clamp(crop[2], 0.01, 1 - x); var h = Math.Clamp(crop[3], 0.01, 1 - y);
                rx = (int)Math.Round(x * ow); ry = (int)Math.Round(y * oh);
                rw = Math.Max(1, (int)Math.Round(w * ow)); rh = Math.Max(1, (int)Math.Round(h * oh));
            }
            int tw, th;
            if (normalize)
            {
                // Fit inside 1280x720, preserving aspect ratio (letterbox, no stretch).
                var scale = Math.Min(1280.0 / rw, 720.0 / rh);
                tw = Math.Max(1, (int)Math.Round(rw * scale)); th = Math.Max(1, (int)Math.Round(rh * scale));
            }
            else
            {
                tw = rw; th = rh;
            }
            var outW = normalize ? Math.Max(1280, tw) : tw;
            var outH = normalize ? Math.Max(720, th) : th;
            using var bmp = new Bitmap(outW, outH, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.FromArgb(255, 16, 20, 24));
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                var dx = (outW - tw) / 2.0; var dy = (outH - th) / 2.0;
                g.DrawImage(src, new RectangleF((float)dx, (float)dy, tw, th), new RectangleF(rx, ry, rw, rh), GraphicsUnit.Pixel);
            }
            using var outMs = new MemoryStream();
            bmp.Save(outMs, ImageFormat.Png);
            var ext = ".png";
            return new ImportedImage(outMs.ToArray(), outW, outH, ow, oh, ext);
        }
        catch (McpToolException) { throw; }
        catch (Exception ex) { throw new McpToolException("参考图解码失败（支持 PNG/JPEG/BMP/GIF，最大 40MB）: " + ex.Message); }
    }

    public static byte[] LoadPngBytes(string path)
    {
        try
        {
            using var img = Image.FromFile(path);
            using var ms = new MemoryStream();
            img.Save(ms, ImageFormat.Png);
            return ms.ToArray();
        }
        catch (Exception ex) { throw new McpToolException("无法读取图片 " + path + ": " + ex.Message); }
    }

    private static Bitmap FitOnCanvas(Image img, int w, int h)
    {
        var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(bmp);
        g.Clear(Color.FromArgb(255, 14, 18, 22));
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        var s = Math.Min((double)w / img.Width, (double)h / img.Height);
        var dw = (int)Math.Round(img.Width * s); var dh = (int)Math.Round(img.Height * s);
        g.DrawImage(img, new Rectangle((w - dw) / 2, (h - dh) / 2, dw, dh));
        return bmp;
    }

    public static double MeanAbsDiff(Image a, Image b)
    {
        const int sw = 160, sh = 90;
        using var ba = FitOnCanvas(a, sw, sh);
        using var bb = FitOnCanvas(b, sw, sh);
        double sum = 0; var n = 0;
        for (var y = 0; y < sh; y += 2)
            for (var x = 0; x < sw; x += 2)
            {
                var ca = ba.GetPixel(x, y); var cb = bb.GetPixel(x, y);
                sum += Math.Abs(ca.R - cb.R) + Math.Abs(ca.G - cb.G) + Math.Abs(ca.B - cb.B);
                n += 3;
            }
        return n == 0 ? 0 : sum / n;
    }

    public static byte[] SideBySide(string refPath, string previewPath, string outPath, bool overlay)
    {
        using var refImg = Image.FromFile(refPath);
        using var prevImg = Image.FromFile(previewPath);
        const int cellW = 800, cellH = 450, labelH = 34;
        using var canvas = new Bitmap(cellW * 2, cellH + labelH, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(canvas))
        {
            g.Clear(Color.FromArgb(255, 12, 16, 20));
            using var font = new Font("Segoe UI", 14, FontStyle.Bold, GraphicsUnit.Pixel);
            using var brush = new SolidBrush(Color.FromArgb(255, 225, 235, 245));
            g.DrawString("REFERENCE", font, brush, 14, 8);
            g.DrawString("WTHUD PREVIEW", font, brush, cellW + 14, 8);
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.DrawImage(refImg, new Rectangle(0, labelH, cellW, cellH));
            g.DrawImage(prevImg, new Rectangle(cellW, labelH, cellW, cellH));
            using var pen = new Pen(Color.FromArgb(255, 70, 84, 96), 1);
            g.DrawLine(pen, cellW, labelH, cellW, labelH + cellH);
        }
        Directory.CreateDirectory(Path.GetDirectoryName(outPath)!);
        canvas.Save(outPath, ImageFormat.Png);
        if (overlay)
        {
            using var ov = new Bitmap(1280, 720, PixelFormat.Format32bppArgb);
            using var g = Graphics.FromImage(ov);
            using var a = FitOnCanvas(refImg, 1280, 720);
            using var b = FitOnCanvas(prevImg, 1280, 720);
            g.DrawImage(a, 0, 0);
            using var ia = new ImageAttributes();
            var cm = new ColorMatrix { Matrix33 = 0.5f };
            ia.SetColorMatrix(cm);
            g.DrawImage(b, new Rectangle(0, 0, 1280, 720), 0, 0, 1280, 720, GraphicsUnit.Pixel, ia);
            var ovPath = Path.ChangeExtension(outPath, ".overlay.png");
            ov.Save(ovPath, ImageFormat.Png);
        }
        return LoadPngBytes(outPath);
    }
}
