using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Printing;

namespace CupShowLibre
{
    public class PrintJobData
    {
        public int CupType;
        public Bitmap SingleImage;     // Modos 1, 4, 5
        public Bitmap[] SlotImages;    // Modo 2 (4), Modo 3 (9), Modo 6 (12), Modo 7 (8 filas x 5 cols)
    }

    public static class PrinterEngine
    {
        /// <summary>
        /// Convierte milímetros a unidades de PrintDocument (1/100 de pulgada).
        /// Idéntico a CommonHelper.CMToPixel(mm / 10.0, dpi) en CupSHOW.
        /// </summary>
        public static float MmToHundredthsInch(double mm)
        {
            return (float)((mm / 10.0) / 2.54 * 100.0);
        }

        public static void ExecutePrint(AppSettings settings, PrintJobData job)
        {
            if (settings == null) throw new ArgumentNullException("settings");
            if (job == null) throw new ArgumentNullException("job");

            // Validar que la impresora elegida exista en Windows
            bool printerExists = false;
            foreach (string installed in PrinterSettings.InstalledPrinters)
            {
                if (string.Equals(installed, settings.PrinterName, StringComparison.OrdinalIgnoreCase))
                {
                    printerExists = true;
                    break;
                }
            }

            using (PrintDocument pd = new PrintDocument())
            {
                pd.DocumentName = "CupSHOW Libre - " + AppSettings.GetModeDisplayName(settings.CupType);
                if (printerExists && !string.IsNullOrEmpty(settings.PrinterName))
                {
                    pd.PrinterSettings.PrinterName = settings.PrinterName;
                }

                pd.PrintPage += delegate(object sender, PrintPageEventArgs e)
                {
                    RenderPrintPage(e.Graphics, settings, job);
                    e.HasMorePages = false;
                };

                pd.Print();
            }
        }

        /// <summary>
        /// Imprime una hoja de calibración en milímetros para alinear físicamente la HP DeskJet 1110.
        /// </summary>
        public static void PrintCalibrationSheet(AppSettings settings)
        {
            using (PrintDocument pd = new PrintDocument())
            {
                pd.DocumentName = "CupSHOW Libre - Hoja de Calibracion";
                if (!string.IsNullOrEmpty(settings.PrinterName))
                {
                    foreach (string installed in PrinterSettings.InstalledPrinters)
                    {
                        if (string.Equals(installed, settings.PrinterName, StringComparison.OrdinalIgnoreCase))
                        {
                            pd.PrinterSettings.PrinterName = settings.PrinterName;
                            break;
                        }
                    }
                }

                pd.PrintPage += delegate(object sender, PrintPageEventArgs e)
                {
                    Graphics g = e.Graphics;
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    using (Pen thinPen = new Pen(Color.Black, 1.5f))
                    using (Pen crossPen = new Pen(Color.DarkRed, 1f))
                    using (Font titleFont = new Font("Segoe UI", 10f, FontStyle.Bold))
                    using (Font lblFont = new Font("Segoe UI", 8f))
                    using (SolidBrush txtBrush = new SolidBrush(Color.Black))
                    {
                        g.DrawString(
                            string.Format("CupSHOW Libre - Calibracion Modo {0}: {1}", settings.CupType, AppSettings.GetModeDisplayName(settings.CupType)),
                            titleFont, txtBrush, MmToHundredthsInch(10), MmToHundredthsInch(5));

                        if (settings.LineEnable == 1)
                        {
                            float lx = MmToHundredthsInch(settings.LineX);
                            using (SolidBrush ag = new SolidBrush(Color.FromArgb(225, 225, 225)))
                                g.FillRectangle(ag, lx, MmToHundredthsInch(15), 5, MmToHundredthsInch(250));
                        }

                        if (settings.CupType == 1)
                        {
                            DrawCalCircle(g, thinPen, crossPen, lblFont, txtBrush, settings.X1, settings.Y1, settings.Diameter1, "1");
                        }
                        else if (settings.CupType == 2)
                        {
                            for (int i = 0; i < 4; i++)
                                DrawCalCircle(g, thinPen, crossPen, lblFont, txtBrush, settings.X2[i], settings.Y2[i], settings.Diameter2, (i + 1).ToString());
                        }
                        else if (settings.CupType == 3)
                        {
                            for (int i = 0; i < 9; i++)
                                DrawCalCircle(g, thinPen, crossPen, lblFont, txtBrush, settings.X3[i], settings.Y3[i], settings.Diameter3, (i + 1).ToString());
                        }
                        else if (settings.CupType == 4)
                        {
                            float s = MmToHundredthsInch(settings.Diameter4);
                            float x = MmToHundredthsInch(settings.X4 - settings.Diameter4 / 2f);
                            float y = MmToHundredthsInch(settings.Y4 - settings.Diameter4 / 2f);
                            g.DrawRectangle(thinPen, x, y, s, s);
                            DrawCross(g, crossPen, MmToHundredthsInch(settings.X4), MmToHundredthsInch(settings.Y4));
                            g.DrawString(string.Format("Cuadrado {0}mm ({1},{2})", settings.Diameter4, settings.X4, settings.Y4), lblFont, txtBrush, x + 4, y + 4);
                        }
                        else if (settings.CupType == 5)
                        {
                            float x = MmToHundredthsInch(settings.X5);
                            float y = MmToHundredthsInch(settings.Y5);
                            float w = MmToHundredthsInch(settings.Width5);
                            float h = MmToHundredthsInch(settings.Height5);
                            g.DrawRectangle(thinPen, x, y, w, h);
                            g.DrawString(string.Format("A4 {0}x{1}mm ({2},{3})", settings.Width5, settings.Height5, settings.X5, settings.Y5), lblFont, txtBrush, x + 8, y + 18);
                        }
                        else if (settings.CupType == 6)
                        {
                            for (int i = 0; i < 12; i++)
                                DrawCalCircle(g, thinPen, crossPen, lblFont, txtBrush, settings.X6[i], settings.Y6[i], settings.Diameter6, (i + 1).ToString());
                        }
                        else if (settings.CupType == 7)
                        {
                            for (int r = 0; r < 8; r++)
                                for (int c = 0; c < 5; c++)
                                    DrawCalCircle(g, thinPen, crossPen, lblFont, txtBrush, settings.X7[c], settings.Y7[r], settings.Diameter7, (r + 1).ToString());
                        }
                    }
                    e.HasMorePages = false;
                };
                pd.Print();
            }
        }

        private static void DrawCalCircle(Graphics g, Pen p, Pen cp, Font f, Brush b, float cxMm, float cyMm, float diamMm, string label)
        {
            float d = MmToHundredthsInch(diamMm);
            float x = MmToHundredthsInch(cxMm - diamMm / 2f);
            float y = MmToHundredthsInch(cyMm - diamMm / 2f);
            g.DrawEllipse(p, x, y, d, d);
            DrawCross(g, cp, MmToHundredthsInch(cxMm), MmToHundredthsInch(cyMm));
            g.DrawString(label, f, b, MmToHundredthsInch(cxMm) + 2, MmToHundredthsInch(cyMm) + 2);
        }

        private static void DrawCross(Graphics g, Pen p, float cx, float cy)
        {
            g.DrawLine(p, cx - 10, cy, cx + 10, cy);
            g.DrawLine(p, cx, cy - 10, cx, cy + 10);
        }

        private static void RenderPrintPage(Graphics g, AppSettings s, PrintJobData job)
        {
            g.SmoothingMode = SmoothingMode.HighQuality;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.CompositingQuality = CompositingQuality.HighQuality;

            float lineXUnits = MmToHundredthsInch(s.LineX);
            float leadInUnits = MmToHundredthsInch(15.0); // 1.5 cm exactos antes de la primera tinta

            switch (s.CupType)
            {
                case 1:
                    PrintSingleCircle(g, s, job.SingleImage, s.X1, s.Y1, s.Diameter1, lineXUnits, leadInUnits);
                    break;
                case 2:
                    PrintMultiCircle(g, s, job.SlotImages, s.X2, s.Y2, s.Diameter2, lineXUnits, leadInUnits);
                    break;
                case 3:
                    PrintMultiCircle(g, s, job.SlotImages, s.X3, s.Y3, s.Diameter3, lineXUnits, leadInUnits);
                    break;
                case 4:
                    PrintSingleSquare(g, s, job.SingleImage, s.X4, s.Y4, s.Diameter4, lineXUnits, leadInUnits);
                    break;
                case 5:
                    PrintA4(g, s, job.SingleImage);
                    break;
                case 6:
                    PrintMultiCircle(g, s, job.SlotImages, s.X6, s.Y6, s.Diameter6, lineXUnits, leadInUnits);
                    break;
                case 7:
                    Print40Hole(g, s, job.SlotImages, lineXUnits, leadInUnits);
                    break;
            }
        }

        private static Bitmap PreparePrintableBitmap(Bitmap src, int rotateAngle, bool circular)
        {
            Bitmap img = circular ? ImageProcessor.CutCircle(src, Math.Min(src.Width, src.Height)) : new Bitmap(src);
            if (rotateAngle != 0)
            {
                Bitmap rotated = ImageProcessor.RotateImage(img, rotateAngle);
                img.Dispose();
                return rotated;
            }
            return img;
        }

        private static void DrawAntiGhostingStrip(Graphics g, float lineXUnits, float topY, float bottomY)
        {
            float height = bottomY - topY;
            if (height <= 1f) return;
            using (SolidBrush br = new SolidBrush(Color.FromArgb(225, 225, 225)))
            {
                g.FillRectangle(br, (int)lineXUnits, (int)topY, 5, (int)height);
            }
        }

        private static void PrintSingleCircle(Graphics g, AppSettings s, Bitmap source, float cxMm, float cyMm, float diamMm, float lineXUnits, float leadInUnits)
        {
            if (source == null) return;
            using (Bitmap img = PreparePrintableBitmap(source, s.Rotate, true))
            {
                float d = MmToHundredthsInch(diamMm);
                float x = MmToHundredthsInch(cxMm - diamMm / 2f);
                float y = MmToHundredthsInch(cyMm - diamMm / 2f);

                if (s.LineEnable == 1)
                {
                    int firstY = ImageProcessor.FindFirstInkRowY(img);
                    float scale = d / Math.Max(1, img.Width);
                    float inkTop = y + firstY * scale;
                    DrawAntiGhostingStrip(g, lineXUnits, inkTop - leadInUnits, y + d);
                }

                g.DrawImage(img, new RectangleF(x, y, d, d), new RectangleF(0, 0, img.Width, img.Height), GraphicsUnit.Pixel);
                using (Pen whiteRim = new Pen(Color.White, 4f))
                {
                    g.DrawEllipse(whiteRim, x, y, d, d);
                }
            }
        }

        private static void PrintSingleSquare(Graphics g, AppSettings s, Bitmap source, float cxMm, float cyMm, float sizeMm, float lineXUnits, float leadInUnits)
        {
            if (source == null) return;
            using (Bitmap img = PreparePrintableBitmap(source, s.Rotate, false))
            {
                float d = MmToHundredthsInch(sizeMm);
                float x = MmToHundredthsInch(cxMm - sizeMm / 2f);
                float y = MmToHundredthsInch(cyMm - sizeMm / 2f);

                if (s.LineEnable == 1)
                {
                    int firstY = ImageProcessor.FindFirstInkRowY(img);
                    float scale = d / Math.Max(1, img.Width);
                    float inkTop = y + firstY * scale;
                    DrawAntiGhostingStrip(g, lineXUnits, inkTop - leadInUnits, y + d);
                }

                g.DrawImage(img, new RectangleF(x, y, d, d), new RectangleF(0, 0, img.Width, img.Height), GraphicsUnit.Pixel);
            }
        }

        private static void PrintA4(Graphics g, AppSettings s, Bitmap source)
        {
            if (source == null) return;
            using (Bitmap img = PreparePrintableBitmap(source, s.Rotate, false))
            {
                float x = MmToHundredthsInch(s.X5);
                float y = MmToHundredthsInch(s.Y5);
                float w = MmToHundredthsInch(s.Width5);
                float h = MmToHundredthsInch(s.Height5);
                g.DrawImage(img, new RectangleF(x, y, w, h), new RectangleF(0, 0, img.Width, img.Height), GraphicsUnit.Pixel);
            }
        }

        private static void PrintMultiCircle(Graphics g, AppSettings s, Bitmap[] slots, float[] xs, float[] ys, float diamMm, float lineXUnits, float leadInUnits)
        {
            if (slots == null) return;
            float d = MmToHundredthsInch(diamMm);
            float minInkTop = float.MaxValue;
            float maxBottom = float.MinValue;
            bool anyPrinted = false;

            int count = Math.Min(slots.Length, Math.Min(xs.Length, ys.Length));
            List<Bitmap> prepared = new List<Bitmap>();

            try
            {
                for (int i = 0; i < count; i++)
                {
                    if (slots[i] == null)
                    {
                        prepared.Add(null);
                        continue;
                    }
                    Bitmap img = PreparePrintableBitmap(slots[i], s.Rotate, true);
                    prepared.Add(img);
                    anyPrinted = true;

                    float y = MmToHundredthsInch(ys[i] - diamMm / 2f);
                    if (s.LineEnable == 1)
                    {
                        int firstY = ImageProcessor.FindFirstInkRowY(img);
                        float scale = d / Math.Max(1, img.Width);
                        float inkTop = y + firstY * scale;
                        if (inkTop < minInkTop) minInkTop = inkTop;
                        if (y + d > maxBottom) maxBottom = y + d;
                    }
                }

                if (anyPrinted && s.LineEnable == 1 && minInkTop < float.MaxValue)
                {
                    DrawAntiGhostingStrip(g, lineXUnits, minInkTop - leadInUnits, maxBottom);
                }

                using (Pen whiteRim = new Pen(Color.White, 4f))
                {
                    for (int i = 0; i < count; i++)
                    {
                        if (prepared[i] == null) continue;
                        float x = MmToHundredthsInch(xs[i] - diamMm / 2f);
                        float y = MmToHundredthsInch(ys[i] - diamMm / 2f);
                        g.DrawImage(prepared[i], new RectangleF(x, y, d, d), new RectangleF(0, 0, prepared[i].Width, prepared[i].Height), GraphicsUnit.Pixel);
                        g.DrawEllipse(whiteRim, x, y, d, d);
                    }
                }
            }
            finally
            {
                for (int i = 0; i < prepared.Count; i++)
                {
                    if (prepared[i] != null) prepared[i].Dispose();
                }
            }
        }

        private static void Print40Hole(Graphics g, AppSettings s, Bitmap[] rowSlots, float lineXUnits, float leadInUnits)
        {
            if (rowSlots == null) return;
            float d = MmToHundredthsInch(s.Diameter7);
            float minInkTop = float.MaxValue;
            float maxBottom = float.MinValue;
            bool anyPrinted = false;

            // Soporta tanto 8 imágenes (1 por fila x 5 columnas, igual que CupSHOW) como 40 individuales
            bool isFull40 = rowSlots.Length >= 40;
            Bitmap[] prepared = new Bitmap[rowSlots.Length];

            try
            {
                for (int i = 0; i < rowSlots.Length; i++)
                {
                    if (rowSlots[i] == null) continue;
                    prepared[i] = PreparePrintableBitmap(rowSlots[i], s.Rotate, true);
                    anyPrinted = true;

                    int row = isFull40 ? (i / 5) : i;
                    if (row >= 8) continue;
                    float y = MmToHundredthsInch(s.Y7[row] - s.Diameter7 / 2f);

                    if (s.LineEnable == 1)
                    {
                        int firstY = ImageProcessor.FindFirstInkRowY(prepared[i]);
                        float scale = d / Math.Max(1, prepared[i].Width);
                        float inkTop = y + firstY * scale;
                        if (inkTop < minInkTop) minInkTop = inkTop;
                        if (y + d > maxBottom) maxBottom = y + d;
                    }
                }

                if (anyPrinted && s.LineEnable == 1 && minInkTop < float.MaxValue)
                {
                    DrawAntiGhostingStrip(g, lineXUnits, minInkTop - leadInUnits, maxBottom);
                }

                using (Pen whiteRim = new Pen(Color.White, 2f))
                {
                    for (int row = 0; row < 8; row++)
                    {
                        float y = MmToHundredthsInch(s.Y7[row] - s.Diameter7 / 2f);
                        for (int col = 0; col < 5; col++)
                        {
                            int idx = isFull40 ? (row * 5 + col) : row;
                            if (idx >= prepared.Length || prepared[idx] == null) continue;
                            float x = MmToHundredthsInch(s.X7[col] - s.Diameter7 / 2f);
                            g.DrawImage(prepared[idx], new RectangleF(x, y, d, d), new RectangleF(0, 0, prepared[idx].Width, prepared[idx].Height), GraphicsUnit.Pixel);
                            g.DrawEllipse(whiteRim, x, y, d, d);
                        }
                    }
                }
            }
            finally
            {
                for (int i = 0; i < prepared.Length; i++)
                {
                    if (prepared[i] != null) prepared[i].Dispose();
                }
            }
        }
    }
}
