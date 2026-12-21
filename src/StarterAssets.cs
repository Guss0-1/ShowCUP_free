using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Text;

namespace CupShowLibre
{
    /// <summary>
    /// Genera galería inicial propia y libre (materiales, plantillas transparentes y frases en español)
    /// la primera vez que se abre la aplicación.
    /// </summary>
    public static class StarterAssets
    {
        public static void EnsureStarterContent()
        {
            AppSettings.EnsureDirectories();

            // 1. Frases iniciales en español
            if (!File.Exists(AppSettings.PhrasesFilePath))
            {
                string[] frases = new string[]
                {
                    "¡Feliz Cumpleaños!",
                    "¡Felicidades!",
                    "Te Amo Mucho",
                    "¡Que todos tus sueños se cumplan!",
                    "¡Feliz Día!",
                    "Gracias por estar siempre",
                    "¡Disfrutá tu día especial!",
                    "Hecho con amor",
                    "¡Sos increíble!",
                    "¡Sonreí, hoy es un gran día!"
                };
                File.WriteAllLines(AppSettings.PhrasesFilePath, frases, Encoding.UTF8);
            }

            // 2. Materiales iniciales si la carpeta está vacía
            if (Directory.GetFiles(AppSettings.MaterialsDir).Length == 0)
            {
                SaveStarterMaterial("01_Feliz_Cumpleanos.png", Color.FromArgb(255, 248, 225), Color.FromArgb(217, 70, 100), "¡FELIZ\nCUMPLE!", true);
                SaveStarterMaterial("02_Corazon_Amor.png", Color.FromArgb(255, 240, 245), Color.FromArgb(220, 38, 38), "TE AMO", false);
                SaveStarterMaterial("03_Estrella_Dorada.png", Color.FromArgb(255, 251, 235), Color.FromArgb(217, 119, 6), "¡SOS\nGENIAL!", true);
                SaveStarterMaterial("04_Feliz_Dia.png", Color.FromArgb(236, 253, 245), Color.FromArgb(5, 150, 105), "¡FELIZ\nDÍA!", true);
                SaveStarterMaterial("05_Cafe_Especial.png", Color.FromArgb(250, 243, 234), Color.FromArgb(120, 63, 4), "BUEN\nDÍA", false);
                SaveStarterMaterial("06_Celebracion.png", Color.FromArgb(238, 242, 255), Color.FromArgb(79, 70, 229), "¡SALUD!", true);
            }

            // 3. Plantillas / Marcos transparentes iniciales si la carpeta está vacía
            if (Directory.GetFiles(AppSettings.TemplatesDir).Length == 0)
            {
                SaveStarterFrame("01_Marco_Cumpleanos.png", Color.FromArgb(236, 72, 153), Color.FromArgb(251, 191, 36), "¡FELIZ CUMPLEAÑOS!");
                SaveStarterFrame("02_Marco_Dorado.png", Color.FromArgb(180, 130, 30), Color.FromArgb(245, 200, 80), "EDICIÓN ESPECIAL");
                SaveStarterFrame("03_Marco_Amor.png", Color.FromArgb(220, 38, 38), Color.FromArgb(251, 113, 133), "CON MUCHO AMOR");
                SaveStarterFrame("04_Marco_Clasico_Cafe.png", Color.FromArgb(109, 62, 0), Color.FromArgb(180, 135, 80), "RECUERDO ESPECIAL");
            }

            // 4. Imágenes de frases aleatorias si la carpeta está vacía
            if (Directory.GetFiles(AppSettings.PhrasesDir).Length == 0)
            {
                string[] frases = File.ReadAllLines(AppSettings.PhrasesFilePath, Encoding.UTF8);
                Color[] bgColors = new Color[]
                {
                    Color.FromArgb(255, 247, 237),
                    Color.FromArgb(254, 242, 242),
                    Color.FromArgb(236, 253, 245),
                    Color.FromArgb(239, 246, 255),
                    Color.FromArgb(250, 245, 255)
                };
                Color[] fgColors = new Color[]
                {
                    Color.FromArgb(154, 52, 18),
                    Color.FromArgb(185, 28, 28),
                    Color.FromArgb(6, 95, 70),
                    Color.FromArgb(30, 64, 175),
                    Color.FromArgb(107, 33, 168)
                };
                for (int i = 0; i < frases.Length; i++)
                {
                    string f = frases[i].Trim();
                    if (string.IsNullOrEmpty(f)) continue;
                    string path = Path.Combine(AppSettings.PhrasesDir, string.Format("frase_{0:00}.png", i + 1));
                    SavePhraseCard(path, bgColors[i % bgColors.Length], fgColors[i % fgColors.Length], f);
                }
            }
        }

        private static void SaveStarterMaterial(string fileName, Color bg, Color accent, string text, bool drawStars)
        {
            string path = Path.Combine(AppSettings.MaterialsDir, fileName);
            using (Bitmap bmp = new Bitmap(600, 600, PixelFormat.Format32bppArgb))
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.HighQuality;
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                g.Clear(bg);

                using (Pen ring = new Pen(accent, 14f))
                    g.DrawEllipse(ring, 30, 30, 540, 540);
                using (Pen dash = new Pen(Color.FromArgb(180, accent), 4f))
                {
                    dash.DashStyle = DashStyle.Dot;
                    g.DrawEllipse(dash, 55, 55, 490, 490);
                }

                if (drawStars)
                {
                    using (SolidBrush br = new SolidBrush(Color.FromArgb(200, accent)))
                    {
                        DrawStar(g, br, 300, 115, 30, 14);
                        DrawStar(g, br, 160, 165, 20, 9);
                        DrawStar(g, br, 440, 165, 20, 9);
                        DrawStar(g, br, 300, 485, 24, 11);
                    }
                }
                else
                {
                    using (SolidBrush br = new SolidBrush(Color.FromArgb(220, accent)))
                    {
                        DrawHeart(g, br, 300, 130, 45);
                        DrawHeart(g, br, 300, 470, 32);
                    }
                }

                using (Font f = new Font("Segoe UI", 56f, FontStyle.Bold))
                using (SolidBrush tb = new SolidBrush(accent))
                using (StringFormat sf = new StringFormat())
                {
                    sf.Alignment = StringAlignment.Center;
                    sf.LineAlignment = StringAlignment.Center;
                    g.DrawString(text, f, tb, new RectangleF(70, 150, 460, 300), sf);
                }

                bmp.Save(path, ImageFormat.Png);
            }
        }

        private static void SaveStarterFrame(string fileName, Color primary, Color secondary, string bannerText)
        {
            string path = Path.Combine(AppSettings.TemplatesDir, fileName);
            using (Bitmap bmp = new Bitmap(600, 600, PixelFormat.Format32bppArgb))
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.HighQuality;
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                g.Clear(Color.Transparent);

                // Anillo exterior transparente en el centro para superponer sobre fotos
                using (Pen outer = new Pen(primary, 24f))
                    g.DrawEllipse(outer, 16, 16, 568, 568);
                using (Pen inner = new Pen(secondary, 6f))
                {
                    inner.DashStyle = DashStyle.Dash;
                    g.DrawEllipse(inner, 36, 36, 528, 528);
                }

                // Banda inferior para texto sobre la foto
                using (GraphicsPath band = new GraphicsPath())
                {
                    band.AddRectangle(new Rectangle(75, 455, 450, 68));
                    using (SolidBrush br = new SolidBrush(Color.FromArgb(225, primary)))
                        g.FillPath(br, band);
                    using (Pen bp = new Pen(secondary, 3f))
                        g.DrawPath(bp, band);
                }

                using (Font f = new Font("Segoe UI", 24f, FontStyle.Bold))
                using (SolidBrush tb = new SolidBrush(Color.White))
                using (StringFormat sf = new StringFormat())
                {
                    sf.Alignment = StringAlignment.Center;
                    sf.LineAlignment = StringAlignment.Center;
                    g.DrawString(bannerText, f, tb, new RectangleF(80, 458, 440, 62), sf);
                }

                bmp.Save(path, ImageFormat.Png);
            }
        }

        public static void SavePhraseCard(string path, Color bg, Color fg, string phrase)
        {
            using (Bitmap bmp = new Bitmap(600, 600, PixelFormat.Format32bppArgb))
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.HighQuality;
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                g.Clear(bg);

                using (Pen p = new Pen(fg, 10f))
                    g.DrawEllipse(p, 28, 28, 544, 544);

                float fontSize = phrase.Length > 25 ? 36f : 48f;
                using (Font f = new Font("Segoe UI", fontSize, FontStyle.Bold))
                using (SolidBrush b = new SolidBrush(fg))
                using (StringFormat sf = new StringFormat())
                {
                    sf.Alignment = StringAlignment.Center;
                    sf.LineAlignment = StringAlignment.Center;
                    g.DrawString(phrase, f, b, new RectangleF(75, 90, 450, 420), sf);
                }
                bmp.Save(path, ImageFormat.Png);
            }
        }

        private static void DrawStar(Graphics g, Brush b, float cx, float cy, float outerR, float innerR)
        {
            PointF[] pts = new PointF[10];
            for (int i = 0; i < 10; i++)
            {
                double ang = -Math.PI / 2 + i * Math.PI / 5;
                float r = (i % 2 == 0) ? outerR : innerR;
                pts[i] = new PointF(cx + (float)(Math.Cos(ang) * r), cy + (float)(Math.Sin(ang) * r));
            }
            g.FillPolygon(b, pts);
        }

        private static void DrawHeart(Graphics g, Brush b, float cx, float cy, float size)
        {
            using (GraphicsPath p = new GraphicsPath())
            {
                float s = size * 0.5f;
                p.AddBezier(cx, cy + s * 0.8f, cx - s * 1.4f, cy - s * 0.1f, cx - s * 0.8f, cy - s * 1.1f, cx, cy - s * 0.35f);
                p.AddBezier(cx, cy - s * 0.35f, cx + s * 0.8f, cy - s * 1.1f, cx + s * 1.4f, cy - s * 0.1f, cx, cy + s * 0.8f);
                g.FillPath(b, p);
            }
        }
    }
}
