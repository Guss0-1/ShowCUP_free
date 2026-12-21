using System;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using System.Xml;

namespace CupShowLibre
{
    public class AppSettings
    {
        // 0 = Color, 1 = Tono Café
        public int ColorType = 0;
        // 0, 90, 180, 270
        public int Rotate = 0;
        // Anti-ghosting (Antirreflejo)
        public int LineEnable = 0;
        public float LineX = 5f;
        // Impresora y Puerto COM del elevador
        public string PrinterName = "";
        public string ComPort = "";
        // Modo activo (1..7)
        // 1=1 Torta/Taza, 2=4 Tazas, 3=9 Tazas, 4=Cuadrada, 5=Hoja A4, 6=12 Huecos, 7=40 Huecos
        public int CupType = 1;
        // Puerto HTTP del servidor QR local
        public int QrServerPort = 8787;

        // Modo 1: 1 Torta / Taza grande (circular)
        public float Diameter1 = 100f;
        public float X1 = 100f;
        public float Y1 = 100f;

        // Modo 2: 4 Tazas (2x2)
        public float Diameter2 = 70f;
        public float[] X2 = new float[] { 58f, 158f, 58f, 158f };
        public float[] Y2 = new float[] { 55f, 55f, 155f, 155f };

        // Modo 3: 9 Tazas (3x3)
        public float Diameter3 = 40f;
        public float[] X3 = new float[] { 42f, 107f, 172f, 42f, 107f, 172f, 40f, 105f, 172f };
        public float[] Y3 = new float[] { 40f, 40f, 40f, 105f, 105f, 105f, 170f, 170f, 170f };

        // Modo 4: Torta / Galleta cuadrada
        public float Diameter4 = 70f;
        public float X4 = 105f;
        public float Y4 = 105f;

        // Modo 5: Hoja A4 rectangular
        public float Width5 = 203f;
        public float Height5 = 290f;
        public float X5 = 0f;
        public float Y5 = 0f;

        // Modo 6: Bandeja 12 huecos (3x4)
        public float Diameter6 = 50f;
        public float[] X6 = new float[] { 32f, 102f, 172f, 32f, 102f, 172f, 32f, 102f, 172f, 32f, 102f, 172f };
        public float[] Y6 = new float[] { 44.5f, 44.5f, 44.5f, 114.2f, 114.2f, 114.2f, 184.2f, 184.2f, 184.2f, 253.6f, 253.6f, 253.6f };

        // Modo 7: Bandeja 40 huecos (5 cols x 8 filas)
        public float Diameter7 = 10f;
        public float[] X7 = new float[] { 30.5f, 66.5f, 102.5f, 138.5f, 174.5f };
        public float[] Y7 = new float[] { 25.5f, 61.5f, 97.3f, 133.1f, 169.1f, 204.9f, 240.7f, 276.6f };

        public static string BaseDataDir
        {
            get
            {
                string asmLoc = typeof(AppSettings).Assembly.Location;
                string exeDir = !string.IsNullOrEmpty(asmLoc)
                    ? Path.GetDirectoryName(asmLoc)
                    : AppDomain.CurrentDomain.BaseDirectory;
                return Path.Combine(exeDir, "data");
            }
        }

        public static string ConfigFilePath { get { return Path.Combine(BaseDataDir, "configuracion.xml"); } }
        public static string MaterialsDir { get { return Path.Combine(BaseDataDir, "materiales"); } }
        public static string TemplatesDir { get { return Path.Combine(BaseDataDir, "plantillas"); } }
        public static string UploadsDir { get { return Path.Combine(BaseDataDir, "subidas"); } }
        public static string PhrasesDir { get { return Path.Combine(BaseDataDir, "frases_img"); } }
        public static string SavedDir { get { return Path.Combine(BaseDataDir, "guardados"); } }
        public static string PhrasesFilePath { get { return Path.Combine(BaseDataDir, "frases.txt"); } }

        public static void EnsureDirectories()
        {
            Directory.CreateDirectory(BaseDataDir);
            Directory.CreateDirectory(MaterialsDir);
            Directory.CreateDirectory(TemplatesDir);
            Directory.CreateDirectory(UploadsDir);
            Directory.CreateDirectory(PhrasesDir);
            Directory.CreateDirectory(SavedDir);
        }

        public static string GetModeDisplayName(int cupType)
        {
            switch (cupType)
            {
                case 1: return "1 Torta / Taza";
                case 2: return "4 Tazas (2x2)";
                case 3: return "9 Tazas (3x3)";
                case 4: return "Cuadrada";
                case 5: return "Hoja A4";
                case 6: return "12 Huecos (3x4)";
                case 7: return "40 Huecos (5x8)";
                default: return "1 Torta / Taza";
            }
        }

        public static float ClampMm(float val, float min, float max, float fallback)
        {
            if (float.IsNaN(val) || float.IsInfinity(val)) return fallback;
            if (val < min) return min;
            if (val > max) return max;
            return val;
        }

        public static bool IsValidComPort(string port)
        {
            if (string.IsNullOrEmpty(port)) return true;
            return Regex.IsMatch(port, @"^COM\d{1,3}$", RegexOptions.IgnoreCase);
        }

        public AppSettings Clone()
        {
            AppSettings c = new AppSettings();
            c.ColorType = this.ColorType;
            c.Rotate = this.Rotate;
            c.LineEnable = this.LineEnable;
            c.LineX = this.LineX;
            c.PrinterName = this.PrinterName;
            c.ComPort = this.ComPort;
            c.CupType = this.CupType;
            c.QrServerPort = this.QrServerPort;
            c.Diameter1 = this.Diameter1;
            c.X1 = this.X1;
            c.Y1 = this.Y1;
            c.Diameter2 = this.Diameter2;
            Array.Copy(this.X2, c.X2, 4);
            Array.Copy(this.Y2, c.Y2, 4);
            c.Diameter3 = this.Diameter3;
            Array.Copy(this.X3, c.X3, 9);
            Array.Copy(this.Y3, c.Y3, 9);
            c.Diameter4 = this.Diameter4;
            c.X4 = this.X4;
            c.Y4 = this.Y4;
            c.Width5 = this.Width5;
            c.Height5 = this.Height5;
            c.X5 = this.X5;
            c.Y5 = this.Y5;
            c.Diameter6 = this.Diameter6;
            Array.Copy(this.X6, c.X6, 12);
            Array.Copy(this.Y6, c.Y6, 12);
            c.Diameter7 = this.Diameter7;
            Array.Copy(this.X7, c.X7, 5);
            Array.Copy(this.Y7, c.Y7, 8);
            return c;
        }

        public static AppSettings Load()
        {
            EnsureDirectories();
            AppSettings s = new AppSettings();
            if (!File.Exists(ConfigFilePath))
            {
                s.AutoDetectPrinter();
                s.Save();
                return s;
            }

            try
            {
                XmlReaderSettings readerSettings = new XmlReaderSettings();
                readerSettings.DtdProcessing = DtdProcessing.Prohibit;
                readerSettings.XmlResolver = null;
                readerSettings.IgnoreComments = true;

                XmlDocument doc = new XmlDocument();
                doc.XmlResolver = null;
                using (XmlReader xr = XmlReader.Create(ConfigFilePath, readerSettings))
                {
                    doc.Load(xr);
                }

                XmlNode root = doc.SelectSingleNode("setting");
                if (root != null)
                {
                    foreach (XmlNode node in root.ChildNodes)
                    {
                        if (node.NodeType != XmlNodeType.Element) continue;
                        string key = node.Name;
                        string val = node.InnerText != null ? node.InnerText.Trim() : "";
                        ApplyKey(s, key, val);
                    }
                }
            }
            catch
            {
                // Si el XML está corrupto, usar valores seguros por defecto
            }

            if (string.IsNullOrEmpty(s.PrinterName))
            {
                s.AutoDetectPrinter();
            }
            return s;
        }

        public void AutoDetectPrinter()
        {
            try
            {
                string first = "";
                foreach (string p in System.Drawing.Printing.PrinterSettings.InstalledPrinters)
                {
                    if (string.IsNullOrEmpty(first)) first = p;
                    if (p.IndexOf("1110", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        this.PrinterName = p;
                        return;
                    }
                }
                if (string.IsNullOrEmpty(this.PrinterName))
                {
                    System.Drawing.Printing.PrinterSettings ps = new System.Drawing.Printing.PrinterSettings();
                    this.PrinterName = !string.IsNullOrEmpty(ps.PrinterName) ? ps.PrinterName : first;
                }
            }
            catch { }
        }

        private static float ParseF(string val, float fallback, float min, float max)
        {
            float f;
            string norm = val.Replace(',', '.');
            if (float.TryParse(norm, NumberStyles.Float, CultureInfo.InvariantCulture, out f))
            {
                return ClampMm(f, min, max, fallback);
            }
            return fallback;
        }

        private static int ParseI(string val, int fallback)
        {
            int i;
            if (int.TryParse(val, out i)) return i;
            return fallback;
        }

        private static void ApplyKey(AppSettings s, string key, string val)
        {
            switch (key)
            {
                case "color": s.ColorType = (ParseI(val, 0) == 1) ? 1 : 0; break;
                case "rotate":
                    int r = ParseI(val, 0);
                    s.Rotate = (r == 90 || r == 180 || r == 270) ? r : 0;
                    break;
                case "lineEnable": s.LineEnable = (ParseI(val, 0) == 1) ? 1 : 0; break;
                case "line": s.LineX = ParseF(val, 5f, 0f, 300f); break;
                case "printer": s.PrinterName = val; break;
                case "port": s.ComPort = IsValidComPort(val) ? val.ToUpperInvariant() : ""; break;
                case "cupType":
                    int ct = ParseI(val, 1);
                    s.CupType = (ct >= 1 && ct <= 7) ? ct : 1;
                    break;
                case "qrPort":
                    int qp = ParseI(val, 8787);
                    s.QrServerPort = (qp >= 1024 && qp <= 65535) ? qp : 8787;
                    break;

                // Modo 1
                case "diameter": s.Diameter1 = ParseF(val, 100f, 5f, 300f); break;
                case "x": s.X1 = ParseF(val, 100f, 0f, 320f); break;
                case "y": s.Y1 = ParseF(val, 100f, 0f, 320f); break;

                // Modo 2 (4 Tazas)
                case "diameter2": s.Diameter2 = ParseF(val, 70f, 5f, 200f); break;
                case "x2_1": s.X2[0] = ParseF(val, 58f, 0f, 320f); break;
                case "y2_1": s.Y2[0] = ParseF(val, 55f, 0f, 320f); break;
                case "x2_2": s.X2[1] = ParseF(val, 158f, 0f, 320f); break;
                case "y2_2": s.Y2[1] = ParseF(val, 55f, 0f, 320f); break;
                case "x2_3": s.X2[2] = ParseF(val, 58f, 0f, 320f); break;
                case "y2_3": s.Y2[2] = ParseF(val, 155f, 0f, 320f); break;
                case "x2_4": s.X2[3] = ParseF(val, 158f, 0f, 320f); break;
                case "y2_4": s.Y2[3] = ParseF(val, 155f, 0f, 320f); break;

                // Modo 3 (9 Tazas)
                case "diameter3": s.Diameter3 = ParseF(val, 40f, 5f, 150f); break;
                case "x3": s.X3[0] = ParseF(val, 42f, 0f, 320f); break;
                case "y3": s.Y3[0] = ParseF(val, 40f, 0f, 320f); break;
                case "x3_2": s.X3[1] = ParseF(val, 107f, 0f, 320f); break;
                case "y3_2": s.Y3[1] = ParseF(val, 40f, 0f, 320f); break;
                case "x3_3": s.X3[2] = ParseF(val, 172f, 0f, 320f); break;
                case "y3_3": s.Y3[2] = ParseF(val, 40f, 0f, 320f); break;
                case "x3_4": s.X3[3] = ParseF(val, 42f, 0f, 320f); break;
                case "y3_4": s.Y3[3] = ParseF(val, 105f, 0f, 320f); break;
                case "x3_5": s.X3[4] = ParseF(val, 107f, 0f, 320f); break;
                case "y3_5": s.Y3[4] = ParseF(val, 105f, 0f, 320f); break;
                case "x3_6": s.X3[5] = ParseF(val, 172f, 0f, 320f); break;
                case "y3_6": s.Y3[5] = ParseF(val, 105f, 0f, 320f); break;
                case "x3_7": s.X3[6] = ParseF(val, 40f, 0f, 320f); break;
                case "y3_7": s.Y3[6] = ParseF(val, 170f, 0f, 320f); break;
                case "x3_8": s.X3[7] = ParseF(val, 105f, 0f, 320f); break;
                case "y3_8": s.Y3[7] = ParseF(val, 170f, 0f, 320f); break;
                case "x3_9": s.X3[8] = ParseF(val, 172f, 0f, 320f); break;
                case "y3_9": s.Y3[8] = ParseF(val, 170f, 0f, 320f); break;

                // Modo 4 (Cuadrada)
                case "diameter4": s.Diameter4 = ParseF(val, 70f, 5f, 300f); break;
                case "x4": s.X4 = ParseF(val, 105f, 0f, 320f); break;
                case "y4": s.Y4 = ParseF(val, 105f, 0f, 320f); break;

                // Modo 5 (Hoja A4)
                case "width5": s.Width5 = ParseF(val, 203f, 10f, 320f); break;
                case "height5": s.Height5 = ParseF(val, 290f, 10f, 350f); break;
                case "x5": s.X5 = ParseF(val, 0f, 0f, 320f); break;
                case "y5": s.Y5 = ParseF(val, 0f, 0f, 320f); break;

                // Modo 6 (12 Huecos)
                case "diameter6": s.Diameter6 = ParseF(val, 50f, 5f, 150f); break;
                case "x6": s.X6[0] = ParseF(val, 32f, 0f, 320f); break;
                case "y6": s.Y6[0] = ParseF(val, 44.5f, 0f, 320f); break;
                case "x6_2": s.X6[1] = ParseF(val, 102f, 0f, 320f); break;
                case "y6_2": s.Y6[1] = ParseF(val, 44.5f, 0f, 320f); break;
                case "x6_3": s.X6[2] = ParseF(val, 172f, 0f, 320f); break;
                case "y6_3": s.Y6[2] = ParseF(val, 44.5f, 0f, 320f); break;
                case "x6_4": s.X6[3] = ParseF(val, 32f, 0f, 320f); break;
                case "y6_4": s.Y6[3] = ParseF(val, 114.2f, 0f, 320f); break;
                case "x6_5": s.X6[4] = ParseF(val, 102f, 0f, 320f); break;
                case "y6_5": s.Y6[4] = ParseF(val, 114.2f, 0f, 320f); break;
                case "x6_6": s.X6[5] = ParseF(val, 172f, 0f, 320f); break;
                case "y6_6": s.Y6[5] = ParseF(val, 114.2f, 0f, 320f); break;
                case "x6_7": s.X6[6] = ParseF(val, 32f, 0f, 320f); break;
                case "y6_7": s.Y6[6] = ParseF(val, 184.2f, 0f, 320f); break;
                case "x6_8": s.X6[7] = ParseF(val, 102f, 0f, 320f); break;
                case "y6_8": s.Y6[7] = ParseF(val, 184.2f, 0f, 320f); break;
                case "x6_9": s.X6[8] = ParseF(val, 172f, 0f, 320f); break;
                case "y6_9": s.Y6[8] = ParseF(val, 184.2f, 0f, 320f); break;
                case "x6_10": s.X6[9] = ParseF(val, 32f, 0f, 320f); break;
                case "y6_10": s.Y6[9] = ParseF(val, 253.6f, 0f, 320f); break;
                case "x6_11": s.X6[10] = ParseF(val, 102f, 0f, 320f); break;
                case "y6_11": s.Y6[10] = ParseF(val, 253.6f, 0f, 320f); break;
                case "x6_12": s.X6[11] = ParseF(val, 172f, 0f, 320f); break;
                case "y6_12": s.Y6[11] = ParseF(val, 253.6f, 0f, 320f); break;

                // Modo 7 (40 Huecos)
                case "diameter7": s.Diameter7 = ParseF(val, 10f, 2f, 100f); break;
                case "x7": s.X7[0] = ParseF(val, 30.5f, 0f, 320f); break;
                case "x7_2": s.X7[1] = ParseF(val, 66.5f, 0f, 320f); break;
                case "x7_3": s.X7[2] = ParseF(val, 102.5f, 0f, 320f); break;
                case "x7_4": s.X7[3] = ParseF(val, 138.5f, 0f, 320f); break;
                case "x7_5": s.X7[4] = ParseF(val, 174.5f, 0f, 320f); break;
                case "y7": s.Y7[0] = ParseF(val, 25.5f, 0f, 320f); break;
                case "y7_2": s.Y7[1] = ParseF(val, 61.5f, 0f, 320f); break;
                case "y7_3": s.Y7[2] = ParseF(val, 97.3f, 0f, 320f); break;
                case "y7_4": s.Y7[3] = ParseF(val, 133.1f, 0f, 320f); break;
                case "y7_5": s.Y7[4] = ParseF(val, 169.1f, 0f, 320f); break;
                case "y7_6": s.Y7[5] = ParseF(val, 204.9f, 0f, 320f); break;
                case "y7_7": s.Y7[6] = ParseF(val, 240.7f, 0f, 320f); break;
                case "y7_8": s.Y7[7] = ParseF(val, 276.6f, 0f, 320f); break;
            }
        }

        private static string Fmt(float v)
        {
            return v.ToString("0.##", CultureInfo.InvariantCulture);
        }

        private static void AddNode(XmlDocument doc, XmlElement root, string name, string val)
        {
            XmlElement el = doc.CreateElement(name);
            el.InnerText = val ?? "";
            root.AppendChild(el);
        }

        public void Save()
        {
            EnsureDirectories();
            XmlDocument doc = new XmlDocument();
            XmlDeclaration decl = doc.CreateXmlDeclaration("1.0", "utf-8", "");
            doc.AppendChild(decl);
            XmlElement root = doc.CreateElement("setting");
            doc.AppendChild(root);

            AddNode(doc, root, "color", ColorType.ToString());
            AddNode(doc, root, "rotate", Rotate.ToString());
            AddNode(doc, root, "diameter", Fmt(Diameter1));
            AddNode(doc, root, "x", Fmt(X1));
            AddNode(doc, root, "y", Fmt(Y1));
            AddNode(doc, root, "line", Fmt(LineX));
            AddNode(doc, root, "printer", PrinterName);
            AddNode(doc, root, "port", ComPort);
            AddNode(doc, root, "lineEnable", LineEnable.ToString());
            AddNode(doc, root, "cupType", CupType.ToString());
            AddNode(doc, root, "qrPort", QrServerPort.ToString());

            // Modo 2
            AddNode(doc, root, "diameter2", Fmt(Diameter2));
            for (int i = 0; i < 4; i++)
            {
                AddNode(doc, root, "x2_" + (i + 1), Fmt(X2[i]));
                AddNode(doc, root, "y2_" + (i + 1), Fmt(Y2[i]));
            }

            // Modo 3
            AddNode(doc, root, "diameter3", Fmt(Diameter3));
            AddNode(doc, root, "x3", Fmt(X3[0]));
            AddNode(doc, root, "y3", Fmt(Y3[0]));
            for (int i = 1; i < 9; i++)
            {
                AddNode(doc, root, "x3_" + (i + 1), Fmt(X3[i]));
                AddNode(doc, root, "y3_" + (i + 1), Fmt(Y3[i]));
            }

            // Modo 4
            AddNode(doc, root, "diameter4", Fmt(Diameter4));
            AddNode(doc, root, "x4", Fmt(X4));
            AddNode(doc, root, "y4", Fmt(Y4));

            // Modo 5
            AddNode(doc, root, "x5", Fmt(X5));
            AddNode(doc, root, "y5", Fmt(Y5));
            AddNode(doc, root, "width5", Fmt(Width5));
            AddNode(doc, root, "height5", Fmt(Height5));

            // Modo 6
            AddNode(doc, root, "diameter6", Fmt(Diameter6));
            AddNode(doc, root, "x6", Fmt(X6[0]));
            AddNode(doc, root, "y6", Fmt(Y6[0]));
            for (int i = 1; i < 12; i++)
            {
                AddNode(doc, root, "x6_" + (i + 1), Fmt(X6[i]));
                AddNode(doc, root, "y6_" + (i + 1), Fmt(Y6[i]));
            }

            // Modo 7
            AddNode(doc, root, "diameter7", Fmt(Diameter7));
            AddNode(doc, root, "x7", Fmt(X7[0]));
            for (int i = 1; i < 5; i++)
                AddNode(doc, root, "x7_" + (i + 1), Fmt(X7[i]));
            AddNode(doc, root, "y7", Fmt(Y7[0]));
            for (int i = 1; i < 8; i++)
                AddNode(doc, root, "y7_" + (i + 1), Fmt(Y7[i]));

            doc.Save(ConfigFilePath);
        }
    }
}
