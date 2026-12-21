using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Runtime.InteropServices;

namespace CupShowLibre
{
    public static class ImageProcessor
    {
        // Paleta exacta de 18 tonos café/caramelo comestible (compatible 100% con CupSHOW)
        private static readonly Color[] CoffeePalette = new Color[]
        {
            Color.FromArgb(0x6d, 0x3e, 0x00),
            Color.FromArgb(0x74, 0x44, 0x05),
            Color.FromArgb(0x79, 0x4a, 0x0b),
            Color.FromArgb(0x82, 0x53, 0x14),
            Color.FromArgb(0x88, 0x5a, 0x1c),
            Color.FromArgb(0x8e, 0x61, 0x26),
            Color.FromArgb(0x96, 0x6b, 0x32),
            Color.FromArgb(0x9e, 0x75, 0x3e),
            Color.FromArgb(0xa7, 0x80, 0x4c),
            Color.FromArgb(0xaf, 0x8a, 0x59),
            Color.FromArgb(0xb7, 0x95, 0x69),
            Color.FromArgb(0xc0, 0xa2, 0x7a),
            Color.FromArgb(0xc9, 0xae, 0x8b),
            Color.FromArgb(0xd4, 0xbe, 0xa1),
            Color.FromArgb(0xdc, 0xcb, 0xb3),
            Color.FromArgb(0xe6, 0xd9, 0xc8),
            Color.FromArgb(0xf1, 0xea, 0xe0),
            Color.FromArgb(0xff, 0xff, 0xff)
        };

        /// <summary>
        /// Carga una imagen desde disco sin bloquear el archivo.
        /// </summary>
        public static Bitmap LoadBitmapUnlocked(string filePath)
        {
            byte[] bytes = File.ReadAllBytes(filePath);
            using (MemoryStream ms = new MemoryStream(bytes))
            using (Image tmp = Image.FromStream(ms))
            {
                Bitmap bmp = new Bitmap(tmp.Width, tmp.Height, PixelFormat.Format32bppArgb);
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.DrawImage(tmp, 0, 0, tmp.Width, tmp.Height);
                }
                return bmp;
            }
        }

        /// <summary>
        /// Convierte una imagen al modo Tono Café (18 niveles de tinta marrón comestible).
        /// Preserva transparencia alfa para plantillas y texto.
        /// </summary>
        public static Bitmap ApplyCoffeeColorFilter(Image srcImage)
        {
            Bitmap bmp = new Bitmap(srcImage.Width, srcImage.Height, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.DrawImage(srcImage, 0, 0, srcImage.Width, srcImage.Height);
            }

            Rectangle rect = new Rectangle(0, 0, bmp.Width, bmp.Height);
            BitmapData data = bmp.LockBits(rect, ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb);
            try
            {
                int stride = data.Stride;
                int totalBytes = stride * bmp.Height;
                byte[] buffer = new byte[totalBytes];
                Marshal.Copy(data.Scan0, buffer, 0, totalBytes);

                double step = 255.0 / CoffeePalette.Length;
                int w = bmp.Width;
                int h = bmp.Height;

                for (int y = 0; y < h; y++)
                {
                    int rowOffset = y * stride;
                    for (int x = 0; x < w; x++)
                    {
                        int idx = rowOffset + x * 4;
                        byte a = buffer[idx + 3];
                        if (a == 0) continue;

                        double gray = buffer[idx] * 0.333 + buffer[idx + 1] * 0.333 + buffer[idx + 2] * 0.333;
                        int palIdx = (int)(gray / step);
                        if (palIdx < 0) palIdx = 0;
                        if (palIdx >= CoffeePalette.Length) palIdx = CoffeePalette.Length - 1;

                        Color c = CoffeePalette[palIdx];
                        buffer[idx] = c.B;
                        buffer[idx + 1] = c.G;
                        buffer[idx + 2] = c.R;
                    }
                }
                Marshal.Copy(buffer, 0, data.Scan0, totalBytes);
            }
            finally
            {
                bmp.UnlockBits(data);
            }
            return bmp;
        }

        /// <summary>
        /// Recorta una imagen en formato circular limpio con antialiasing.
        /// </summary>
        public static Bitmap CutCircle(Image srcImage, int size)
        {
            Bitmap dst = new Bitmap(size, size, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(dst))
            {
                g.SmoothingMode = SmoothingMode.HighQuality;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.CompositingQuality = CompositingQuality.HighQuality;
                g.Clear(Color.Transparent);

                using (GraphicsPath path = new GraphicsPath())
                {
                    path.AddEllipse(0, 0, size, size);
                    g.SetClip(path);
                    g.DrawImage(srcImage, new Rectangle(0, 0, size, size), new Rectangle(0, 0, srcImage.Width, srcImage.Height), GraphicsUnit.Pixel);
                }
            }
            return dst;
        }

        /// <summary>
        /// Recorta una región rectangular de la imagen fuente.
        /// </summary>
        public static Bitmap CropRect(Image srcImage, float x, float y, float w, float h)
        {
            int iw = Math.Max(1, (int)Math.Round(w));
            int ih = Math.Max(1, (int)Math.Round(h));
            Bitmap dst = new Bitmap(iw, ih, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(dst))
            {
                g.SmoothingMode = SmoothingMode.HighQuality;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.CompositingQuality = CompositingQuality.HighQuality;
                g.Clear(Color.White);
                g.DrawImage(srcImage, new RectangleF(0, 0, iw, ih), new RectangleF(x, y, w, h), GraphicsUnit.Pixel);
            }
            return dst;
        }

        /// <summary>
        /// Rota una imagen por múltiplos de 90 grados (o ángulo arbitrario).
        /// </summary>
        public static Bitmap RotateImage(Image srcImage, int angle)
        {
            int norm = ((angle % 360) + 360) % 360;
            Bitmap bmp = new Bitmap(srcImage.Width, srcImage.Height, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.DrawImage(srcImage, 0, 0, srcImage.Width, srcImage.Height);
            }
            if (norm == 90) bmp.RotateFlip(RotateFlipType.Rotate90FlipNone);
            else if (norm == 180) bmp.RotateFlip(RotateFlipType.Rotate180FlipNone);
            else if (norm == 270) bmp.RotateFlip(RotateFlipType.Rotate270FlipNone);
            return bmp;
        }

        /// <summary>
        /// Redimensiona una imagen manteniendo alta calidad.
        /// </summary>
        public static Bitmap ResizeImage(Image srcImage, int width, int height)
        {
            Bitmap dst = new Bitmap(Math.Max(1, width), Math.Max(1, height), PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(dst))
            {
                g.SmoothingMode = SmoothingMode.HighQuality;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.CompositingQuality = CompositingQuality.HighQuality;
                g.DrawImage(srcImage, 0, 0, dst.Width, dst.Height);
            }
            return dst;
        }

        /// <summary>
        /// Genera una imagen transparente con el texto renderizado (horizontal o vertical).
        /// </summary>
        public static Bitmap RenderTextImage(string text, string fontName, Color color, bool vertical, float fontSize)
        {
            using (Font font = new Font(fontName, fontSize, FontStyle.Bold, GraphicsUnit.Point))
            using (SolidBrush brush = new SolidBrush(color))
            using (StringFormat sf = new StringFormat())
            {
                if (vertical) sf.FormatFlags = StringFormatFlags.DirectionVertical;

                SizeF measured;
                using (Bitmap probe = new Bitmap(1, 1))
                using (Graphics gp = Graphics.FromImage(probe))
                {
                    gp.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                    measured = gp.MeasureString(text, font, PointF.Empty, sf);
                }

                int w = Math.Max(4, (int)Math.Ceiling(measured.Width) + 8);
                int h = Math.Max(4, (int)Math.Ceiling(measured.Height) + 8);
                Bitmap bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.SmoothingMode = SmoothingMode.HighQuality;
                    g.CompositingQuality = CompositingQuality.HighQuality;
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                    g.Clear(Color.Transparent);
                    g.DrawString(text, font, brush, new RectangleF(4, 4, measured.Width + 4, measured.Height + 4), sf);
                }
                return bmp;
            }
        }

        /// <summary>
        /// Encuentra la coordenada Y del primer píxel con tinta (no blanco y no transparente) de arriba hacia abajo.
        /// Réplica exacta de PictureCalculate.GetColorPoint para el cálculo del Anti-Ghosting en HP DeskJet 1110.
        /// </summary>
        public static int FindFirstInkRowY(Bitmap srcBitmap)
        {
            if (srcBitmap == null) return 0;
            Bitmap bmp = srcBitmap;
            bool created = false;
            if (srcBitmap.PixelFormat != PixelFormat.Format32bppArgb)
            {
                bmp = new Bitmap(srcBitmap.Width, srcBitmap.Height, PixelFormat.Format32bppArgb);
                using (Graphics g = Graphics.FromImage(bmp)) g.DrawImage(srcBitmap, 0, 0);
                created = true;
            }

            try
            {
                Rectangle rect = new Rectangle(0, 0, bmp.Width, bmp.Height);
                BitmapData data = bmp.LockBits(rect, ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                try
                {
                    int stride = data.Stride;
                    byte[] pixels = new byte[stride * bmp.Height];
                    Marshal.Copy(data.Scan0, pixels, 0, pixels.Length);

                    int w = bmp.Width;
                    int h = bmp.Height;
                    for (int y = 0; y < h; y++)
                    {
                        int row = y * stride;
                        for (int x = 0; x < w; x++)
                        {
                            int idx = row + x * 4;
                            byte b = pixels[idx];
                            byte g = pixels[idx + 1];
                            byte r = pixels[idx + 2];
                            byte a = pixels[idx + 3];
                            if (a != 0 && (b < 254 || g < 254 || r < 254))
                            {
                                return y;
                            }
                        }
                    }
                    return 0;
                }
                finally
                {
                    bmp.UnlockBits(data);
                }
            }
            finally
            {
                if (created) bmp.Dispose();
            }
        }

        /// <summary>
        /// Crea la superposición visual (máscara tipo CupSHOW) para el editor:
        /// Fondo semioscuro afuera, abertura circular / cuadrada / A4 en el centro con borde guía.
        /// </summary>
        public static Bitmap CreateEditorMask(int width, int height, int cupType, float a4WidthMm, float a4HeightMm)
        {
            Bitmap mask = new Bitmap(Math.Max(10, width), Math.Max(10, height), PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(mask))
            {
                g.SmoothingMode = SmoothingMode.HighQuality;
                g.Clear(Color.Transparent);

                int editArea = (int)Math.Round(width * (652.0 / 742.0));
                int margin = (width - editArea) / 2;

                if (cupType == 5)
                {
                    // Máscara A4 proporcional
                    float ratio = (a4HeightMm > 0 && a4WidthMm > 0) ? (a4WidthMm / a4HeightMm) : (203f / 290f);
                    int boxH = height - 40;
                    int boxW = (int)Math.Round(boxH * ratio);
                    if (boxW > width - 30)
                    {
                        boxW = width - 30;
                        boxH = (int)Math.Round(boxW / ratio);
                    }
                    int bx = (width - boxW) / 2;
                    int by = (height - boxH) / 2;

                    using (GraphicsPath outer = new GraphicsPath())
                    {
                        outer.AddRectangle(new Rectangle(0, 0, width, height));
                        outer.AddRectangle(new Rectangle(bx, by, boxW, boxH));
                        using (SolidBrush br = new SolidBrush(Color.FromArgb(165, 240, 240, 245)))
                            g.FillPath(br, outer);
                    }
                    using (Pen pen = new Pen(Color.FromArgb(220, 45, 137, 239), 2.5f))
                    {
                        pen.DashStyle = DashStyle.Dash;
                        g.DrawRectangle(pen, bx, by, boxW, boxH);
                    }
                }
                else if (cupType == 4)
                {
                    // Máscara Cuadrada
                    int cy = (height - editArea) / 2;
                    if (cy < 20) cy = 20;
                    using (GraphicsPath outer = new GraphicsPath())
                    {
                        outer.AddRectangle(new Rectangle(0, 0, width, height));
                        outer.AddRectangle(new Rectangle(margin, cy, editArea, editArea));
                        using (SolidBrush br = new SolidBrush(Color.FromArgb(170, 242, 238, 234)))
                            g.FillPath(br, outer);
                    }
                    using (Pen rim = new Pen(Color.FromArgb(200, 120, 85, 55), 3f))
                    {
                        g.DrawRectangle(rim, margin, cy, editArea, editArea);
                    }
                }
                else
                {
                    // Máscara Circular (Modos 1, 2, 3, 6, 7) - Estilo taza/torta CupSHOW
                    int cy = margin;
                    using (GraphicsPath outer = new GraphicsPath())
                    {
                        outer.AddRectangle(new Rectangle(0, 0, width, height));
                        outer.AddEllipse(margin, cy, editArea, editArea);
                        using (SolidBrush br = new SolidBrush(Color.FromArgb(175, 245, 242, 238)))
                            g.FillPath(br, outer);
                    }
                    // Aro exterior sutil simulando borde de torta/taza
                    using (Pen outerRim = new Pen(Color.FromArgb(160, 180, 150, 120), 6f))
                    {
                        g.DrawEllipse(outerRim, margin - 4, cy - 4, editArea + 8, editArea + 8);
                    }
                    using (Pen innerRim = new Pen(Color.FromArgb(220, 110, 68, 30), 2f))
                    {
                        g.DrawEllipse(innerRim, margin, cy, editArea, editArea);
                    }
                }
            }
            return mask;
        }
    }
}
