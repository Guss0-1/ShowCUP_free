using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Printing;
using System.Globalization;
using System.Windows.Forms;

namespace CupShowLibre
{
    /// <summary>
    /// Ventana de Configuración completa en español, equivalente a FormSetting de CupSHOW.
    /// Incluye selección de HP DeskJet 1110, Puerto COM del elevador (con botón de prueba),
    /// Anti-Ghosting (Antirreflejo), Color/Tono Café, Rotación, y calibración exacta en mm de los 7 modos.
    /// </summary>
    public class FormSetting : Form
    {
        private AppSettings _settings;
        private ComboBox _cboxColor;
        private ComboBox _cboxRotate;
        private ComboBox _cboxPrinter;
        private ComboBox _cboxPort;
        private Button _btnLineToggle;
        private TextBox _txtLineX;

        private Button[] _modeButtons = new Button[7];
        private Panel _modeFieldsHost;
        private Dictionary<string, TextBox> _numBoxes = new Dictionary<string, TextBox>();
        private int _selectedCupType;
        private int _lineEnable;

        public AppSettings UpdatedSettings { get { return _settings; } }

        public FormSetting(AppSettings current)
        {
            _settings = current.Clone();
            _selectedCupType = _settings.CupType;
            _lineEnable = _settings.LineEnable;
            BuildUi();
            LoadValuesToUi();
            SelectMode(_selectedCupType);
        }

        private void BuildUi()
        {
            this.Text = "Configuración - CupSHOW Libre";
            this.Size = new Size(880, 620);
            this.StartPosition = FormStartPosition.CenterParent;
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.BackColor = Color.FromArgb(248, 246, 242);

            // Cabecera negra estilo CupSHOW
            Panel header = new Panel();
            header.Dock = DockStyle.Top;
            header.Height = 46;
            header.BackColor = Color.FromArgb(24, 24, 27);
            Label lblHeader = new Label();
            lblHeader.Text = "Configuración de Impresora, Elevador y Bandejas (mm)";
            lblHeader.ForeColor = Color.Gold;
            lblHeader.Font = new Font("Segoe UI", 12f, FontStyle.Bold);
            lblHeader.Dock = DockStyle.Fill;
            lblHeader.TextAlign = ContentAlignment.MiddleCenter;
            header.Controls.Add(lblHeader);

            // Columna Izquierda: Ajustes Generales
            GroupBox grpGen = new GroupBox();
            grpGen.Text = "Ajustes Generales y Hardware";
            grpGen.Font = new Font("Segoe UI", 10f, FontStyle.Bold);
            grpGen.Location = new Point(16, 58);
            grpGen.Size = new Size(340, 465);
            grpGen.BackColor = Color.White;

            int y = 32;
            AddLabel(grpGen, "Modo de Color:", 16, y);
            _cboxColor = new ComboBox();
            _cboxColor.DropDownStyle = ComboBoxStyle.DropDownList;
            _cboxColor.Font = new Font("Segoe UI", 9.5f);
            _cboxColor.Location = new Point(16, y + 22);
            _cboxColor.Size = new Size(304, 28);
            _cboxColor.Items.Add("Color (Tinta Comestible RGB)");
            _cboxColor.Items.Add("Tono Café (Sepia 18 niveles)");
            grpGen.Controls.Add(_cboxColor);

            y += 62;
            AddLabel(grpGen, "Rotación de Salida al Imprimir:", 16, y);
            _cboxRotate = new ComboBox();
            _cboxRotate.DropDownStyle = ComboBoxStyle.DropDownList;
            _cboxRotate.Font = new Font("Segoe UI", 9.5f);
            _cboxRotate.Location = new Point(16, y + 22);
            _cboxRotate.Size = new Size(304, 28);
            _cboxRotate.Items.AddRange(new object[] { "0°", "90°", "180°", "270°" });
            grpGen.Controls.Add(_cboxRotate);

            y += 62;
            AddLabel(grpGen, "Controladora de Impresión (HP DJ 1110):", 16, y);
            _cboxPrinter = new ComboBox();
            _cboxPrinter.DropDownStyle = ComboBoxStyle.DropDownList;
            _cboxPrinter.Font = new Font("Segoe UI", 9.5f);
            _cboxPrinter.Location = new Point(16, y + 22);
            _cboxPrinter.Size = new Size(304, 28);
            foreach (string p in PrinterSettings.InstalledPrinters)
            {
                _cboxPrinter.Items.Add(p);
            }
            grpGen.Controls.Add(_cboxPrinter);

            y += 62;
            AddLabel(grpGen, "Puerto COM del Elevador Automático:", 16, y);
            _cboxPort = new ComboBox();
            _cboxPort.DropDownStyle = ComboBoxStyle.DropDownList;
            _cboxPort.Font = new Font("Segoe UI", 9.5f);
            _cboxPort.Location = new Point(16, y + 22);
            _cboxPort.Size = new Size(190, 28);
            PopulateComPorts();
            grpGen.Controls.Add(_cboxPort);

            Button btnTestCom = new Button();
            btnTestCom.Text = "Probar Elevador";
            btnTestCom.Location = new Point(212, y + 21);
            btnTestCom.Size = new Size(108, 29);
            btnTestCom.FlatStyle = FlatStyle.Flat;
            btnTestCom.BackColor = Color.FromArgb(37, 99, 235);
            btnTestCom.ForeColor = Color.White;
            btnTestCom.Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
            btnTestCom.Click += BtnTestCom_Click;
            grpGen.Controls.Add(btnTestCom);

            y += 66;
            AddLabel(grpGen, "Antirreflejo / Anti-Ghosting (HP DJ 1110):", 16, y);
            _btnLineToggle = new Button();
            _btnLineToggle.Location = new Point(16, y + 24);
            _btnLineToggle.Size = new Size(135, 32);
            _btnLineToggle.FlatStyle = FlatStyle.Flat;
            _btnLineToggle.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
            _btnLineToggle.Click += delegate
            {
                _lineEnable = (_lineEnable == 1) ? 0 : 1;
                UpdateLineToggleStyle();
            };
            grpGen.Controls.Add(_btnLineToggle);

            Label lblLx = new Label();
            lblLx.Text = "Posición X (mm):";
            lblLx.Font = new Font("Segoe UI", 9f);
            lblLx.Location = new Point(162, y + 30);
            lblLx.Size = new Size(95, 22);
            grpGen.Controls.Add(lblLx);

            _txtLineX = new TextBox();
            _txtLineX.Location = new Point(260, y + 27);
            _txtLineX.Size = new Size(60, 26);
            _txtLineX.Font = new Font("Segoe UI", 9.5f);
            grpGen.Controls.Add(_txtLineX);

            Label lblAgInfo = new Label();
            lblAgInfo.Text = "Dibuja una línea guía tenue (#E1E1E1) 15 mm antes del dibujo para estabilizar el cabezal HP 1110 y evitar doble imagen.";
            lblAgInfo.Font = new Font("Segoe UI", 8.2f);
            lblAgInfo.ForeColor = Color.DimGray;
            lblAgInfo.Location = new Point(16, y + 64);
            lblAgInfo.Size = new Size(306, 46);
            grpGen.Controls.Add(lblAgInfo);

            // Columna Derecha: Los 7 Modos de Impresión y Coordenadas
            GroupBox grpModes = new GroupBox();
            grpModes.Text = "Modo de Bandeja y Coordenadas de Calibración (en milímetros)";
            grpModes.Font = new Font("Segoe UI", 10f, FontStyle.Bold);
            grpModes.Location = new Point(368, 58);
            grpModes.Size = new Size(484, 465);
            grpModes.BackColor = Color.White;

            string[] modeShortNames = new string[]
            {
                "1 Torta", "4 Tazas", "9 Tazas", "Cuadrada", "Hoja A4", "12 Huecos", "40 Huecos"
            };
            for (int i = 0; i < 7; i++)
            {
                int modeIdx = i + 1;
                Button mb = new Button();
                mb.Text = modeShortNames[i];
                mb.Font = new Font("Segoe UI", 8.3f, FontStyle.Bold);
                mb.FlatStyle = FlatStyle.Flat;
                mb.Size = new Size(64, 40);
                mb.Location = new Point(12 + i * 66, 26);
                mb.Cursor = Cursors.Hand;
                mb.Click += delegate
                {
                    SaveCurrentVisibleFieldsToSettings();
                    SelectMode(modeIdx);
                };
                _modeButtons[i] = mb;
                grpModes.Controls.Add(mb);
            }

            _modeFieldsHost = new Panel();
            _modeFieldsHost.Location = new Point(12, 74);
            _modeFieldsHost.Size = new Size(460, 380);
            _modeFieldsHost.AutoScroll = true;
            _modeFieldsHost.BorderStyle = BorderStyle.FixedSingle;
            _modeFieldsHost.BackColor = Color.FromArgb(252, 251, 249);
            grpModes.Controls.Add(_modeFieldsHost);

            // Botones Inferiores
            Button btnCalib = new Button();
            btnCalib.Text = "Imprimir Hoja de Calibración";
            btnCalib.Location = new Point(16, 534);
            btnCalib.Size = new Size(215, 38);
            btnCalib.FlatStyle = FlatStyle.Flat;
            btnCalib.BackColor = Color.FromArgb(14, 116, 144);
            btnCalib.ForeColor = Color.White;
            btnCalib.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
            btnCalib.Click += delegate
            {
                if (!CollectAllAndValidate()) return;
                try
                {
                    PrinterEngine.PrintCalibrationSheet(_settings);
                    MessageBox.Show("Hoja de calibración enviada a " + _settings.PrinterName, "Calibración", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                catch (Exception ex)
                {
                    MessageBox.Show("Error al imprimir calibración: " + ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            };

            Button btnDefaults = new Button();
            btnDefaults.Text = "Valores de Fábrica";
            btnDefaults.Location = new Point(242, 534);
            btnDefaults.Size = new Size(148, 38);
            btnDefaults.FlatStyle = FlatStyle.Flat;
            btnDefaults.BackColor = Color.FromArgb(107, 114, 128);
            btnDefaults.ForeColor = Color.White;
            btnDefaults.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
            btnDefaults.Click += delegate
            {
                if (MessageBox.Show("¿Restaurar las coordenadas y diámetros originales de fábrica?", "Confirmar", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
                {
                    string keepPrinter = _cboxPrinter.SelectedItem != null ? _cboxPrinter.SelectedItem.ToString() : _settings.PrinterName;
                    string keepPort = GetSelectedComPort();
                    _settings = new AppSettings();
                    _settings.PrinterName = keepPrinter;
                    _settings.ComPort = keepPort;
                    _selectedCupType = _settings.CupType;
                    _lineEnable = _settings.LineEnable;
                    LoadValuesToUi();
                    SelectMode(_selectedCupType);
                }
            };

            Button btnOk = new Button();
            btnOk.Text = "Aceptar y Guardar";
            btnOk.Location = new Point(560, 534);
            btnOk.Size = new Size(160, 38);
            btnOk.FlatStyle = FlatStyle.Flat;
            btnOk.BackColor = Color.FromArgb(22, 163, 74);
            btnOk.ForeColor = Color.White;
            btnOk.Font = new Font("Segoe UI", 10f, FontStyle.Bold);
            btnOk.Click += delegate
            {
                if (!CollectAllAndValidate()) return;
                _settings.Save();
                this.DialogResult = DialogResult.OK;
                this.Close();
            };

            Button btnCancel = new Button();
            btnCancel.Text = "Cancelar";
            btnCancel.Location = new Point(732, 534);
            btnCancel.Size = new Size(120, 38);
            btnCancel.FlatStyle = FlatStyle.Flat;
            btnCancel.BackColor = Color.FromArgb(220, 38, 38);
            btnCancel.ForeColor = Color.White;
            btnCancel.Font = new Font("Segoe UI", 10f, FontStyle.Bold);
            btnCancel.Click += delegate
            {
                this.DialogResult = DialogResult.Cancel;
                this.Close();
            };

            this.Controls.Add(header);
            this.Controls.Add(grpGen);
            this.Controls.Add(grpModes);
            this.Controls.Add(btnCalib);
            this.Controls.Add(btnDefaults);
            this.Controls.Add(btnOk);
            this.Controls.Add(btnCancel);
        }

        private void AddLabel(Control parent, string text, int x, int y)
        {
            Label l = new Label();
            l.Text = text;
            l.Font = new Font("Segoe UI", 9.2f, FontStyle.Bold);
            l.ForeColor = Color.FromArgb(45, 45, 45);
            l.Location = new Point(x, y);
            l.Size = new Size(310, 20);
            parent.Controls.Add(l);
        }

        private void PopulateComPorts()
        {
            _cboxPort.Items.Clear();
            _cboxPort.Items.Add("Manual (Sin COM)");
            string[] ports = ElevatorController.GetAvailablePorts();
            for (int i = 0; i < ports.Length; i++)
            {
                _cboxPort.Items.Add(ports[i]);
            }
            // Si hay un puerto guardado que no está conectado ahora, agregarlo para no perderlo
            if (!string.IsNullOrEmpty(_settings.ComPort) && !_cboxPort.Items.Contains(_settings.ComPort))
            {
                _cboxPort.Items.Add(_settings.ComPort);
            }
        }

        private string GetSelectedComPort()
        {
            if (_cboxPort.SelectedIndex <= 0) return "";
            return _cboxPort.SelectedItem.ToString();
        }

        private void BtnTestCom_Click(object sender, EventArgs e)
        {
            string port = GetSelectedComPort();
            if (string.IsNullOrEmpty(port))
            {
                MessageBox.Show("Seleccioná primero un puerto COM (ej. COM3) para probar el elevador automático.", "Elevador", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            this.Cursor = Cursors.WaitCursor;
            try
            {
                ElevatorResult res = ElevatorController.EnsurePlatformRaised(port);
                string msg = string.Format("Estado: {0}\nDetalle: {1}\nRespuesta cruda: {2}",
                    res.Status, res.Message, string.IsNullOrEmpty(res.RawResponse) ? "(sin respuesta)" : res.RawResponse.Trim());
                MessageBox.Show(msg, "Prueba de Elevador (" + port + ")", MessageBoxButtons.OK,
                    res.Status == ElevatorCheckStatus.ReadyToPrint ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
            }
            finally
            {
                this.Cursor = Cursors.Default;
            }
        }

        private void LoadValuesToUi()
        {
            _cboxColor.SelectedIndex = (_settings.ColorType == 1) ? 1 : 0;

            int rotIdx = 0;
            if (_settings.Rotate == 90) rotIdx = 1;
            else if (_settings.Rotate == 180) rotIdx = 2;
            else if (_settings.Rotate == 270) rotIdx = 3;
            _cboxRotate.SelectedIndex = rotIdx;

            if (!string.IsNullOrEmpty(_settings.PrinterName) && _cboxPrinter.Items.Contains(_settings.PrinterName))
                _cboxPrinter.SelectedItem = _settings.PrinterName;
            else if (_cboxPrinter.Items.Count > 0)
                _cboxPrinter.SelectedIndex = 0;

            if (string.IsNullOrEmpty(_settings.ComPort))
                _cboxPort.SelectedIndex = 0;
            else
                _cboxPort.SelectedItem = _settings.ComPort;

            _txtLineX.Text = Fmt(_settings.LineX);
            UpdateLineToggleStyle();
        }

        private void UpdateLineToggleStyle()
        {
            if (_lineEnable == 1)
            {
                _btnLineToggle.Text = "Activado";
                _btnLineToggle.BackColor = Color.FromArgb(22, 163, 74);
                _btnLineToggle.ForeColor = Color.White;
            }
            else
            {
                _btnLineToggle.Text = "Desactivado";
                _btnLineToggle.BackColor = Color.FromArgb(156, 163, 175);
                _btnLineToggle.ForeColor = Color.White;
            }
        }

        private void SelectMode(int cupType)
        {
            _selectedCupType = cupType;
            for (int i = 0; i < 7; i++)
            {
                bool active = (i + 1 == cupType);
                _modeButtons[i].BackColor = active ? Color.FromArgb(245, 158, 11) : Color.FromArgb(229, 231, 235);
                _modeButtons[i].ForeColor = active ? Color.White : Color.FromArgb(40, 40, 40);
            }

            _modeFieldsHost.Controls.Clear();
            _numBoxes.Clear();

            Label title = new Label();
            title.Text = "Modo " + cupType + ": " + AppSettings.GetModeDisplayName(cupType);
            title.Font = new Font("Segoe UI", 10.5f, FontStyle.Bold);
            title.ForeColor = Color.FromArgb(180, 83, 9);
            title.Location = new Point(12, 10);
            title.Size = new Size(420, 24);
            _modeFieldsHost.Controls.Add(title);

            if (cupType == 1)
            {
                AddNumField("d1", "Diámetro (mm):", _settings.Diameter1, 14, 48);
                AddNumField("x1", "Centro Eje X (mm):", _settings.X1, 14, 88);
                AddNumField("y1", "Centro Eje Y (mm):", _settings.Y1, 14, 128);
            }
            else if (cupType == 2)
            {
                AddNumField("d2", "Diámetro (mm):", _settings.Diameter2, 14, 46);
                for (int i = 0; i < 4; i++)
                {
                    int rowY = 90 + i * 38;
                    AddNumField("x2_" + i, "Taza " + (i + 1) + " - X:", _settings.X2[i], 14, rowY, 90, 75);
                    AddNumField("y2_" + i, "Y:", _settings.Y2[i], 215, rowY, 30, 75);
                }
            }
            else if (cupType == 3)
            {
                AddNumField("d3", "Diámetro (mm):", _settings.Diameter3, 14, 44);
                for (int i = 0; i < 9; i++)
                {
                    int rowY = 82 + i * 32;
                    AddNumField("x3_" + i, "Pos " + (i + 1) + " X:", _settings.X3[i], 14, rowY, 75, 70);
                    AddNumField("y3_" + i, "Y:", _settings.Y3[i], 185, rowY, 26, 70);
                }
            }
            else if (cupType == 4)
            {
                AddNumField("d4", "Lado del Cuadrado (mm):", _settings.Diameter4, 14, 48);
                AddNumField("x4", "Centro Eje X (mm):", _settings.X4, 14, 88);
                AddNumField("y4", "Centro Eje Y (mm):", _settings.Y4, 14, 128);
            }
            else if (cupType == 5)
            {
                AddNumField("w5", "Ancho Hoja (mm):", _settings.Width5, 14, 48);
                AddNumField("h5", "Alto Hoja (mm):", _settings.Height5, 14, 88);
                AddNumField("x5", "Margen X (mm):", _settings.X5, 14, 128);
                AddNumField("y5", "Margen Y (mm):", _settings.Y5, 14, 168);
            }
            else if (cupType == 6)
            {
                AddNumField("d6", "Diámetro (mm):", _settings.Diameter6, 14, 44);
                for (int i = 0; i < 12; i++)
                {
                    int col = i % 2;
                    int row = i / 2;
                    int bx = col == 0 ? 10 : 230;
                    int by = 84 + row * 38;
                    AddNumField("x6_" + i, "#" + (i + 1) + " X:", _settings.X6[i], bx, by, 45, 55);
                    AddNumField("y6_" + i, "Y:", _settings.Y6[i], bx + 110, by, 22, 55);
                }
            }
            else if (cupType == 7)
            {
                AddNumField("d7", "Diámetro (mm):", _settings.Diameter7, 14, 44);
                Label lx = new Label();
                lx.Text = "Columnas (Eje X en mm):";
                lx.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
                lx.Location = new Point(14, 80);
                lx.Size = new Size(200, 20);
                _modeFieldsHost.Controls.Add(lx);

                for (int c = 0; c < 5; c++)
                    AddNumField("x7_" + c, "Col " + (c + 1) + ":", _settings.X7[c], 14, 104 + c * 32, 55, 70);

                Label ly = new Label();
                ly.Text = "Filas (Eje Y en mm):";
                ly.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
                ly.Location = new Point(220, 80);
                ly.Size = new Size(200, 20);
                _modeFieldsHost.Controls.Add(ly);

                for (int r = 0; r < 8; r++)
                    AddNumField("y7_" + r, "Fila " + (r + 1) + ":", _settings.Y7[r], 220, 104 + r * 32, 55, 70);
            }
        }

        private void AddNumField(string key, string label, float val, int x, int y, int labelW = 165, int boxW = 90)
        {
            Label l = new Label();
            l.Text = label;
            l.Font = new Font("Segoe UI", 9f);
            l.Location = new Point(x, y + 3);
            l.Size = new Size(labelW, 20);
            _modeFieldsHost.Controls.Add(l);

            TextBox tb = new TextBox();
            tb.Text = Fmt(val);
            tb.Font = new Font("Segoe UI", 9.5f);
            tb.Location = new Point(x + labelW + 4, y);
            tb.Size = new Size(boxW, 24);
            _modeFieldsHost.Controls.Add(tb);
            _numBoxes[key] = tb;
        }

        private static string Fmt(float v)
        {
            return v.ToString("0.##", CultureInfo.InvariantCulture);
        }

        private bool TryReadBox(string key, float min, float max, out float result)
        {
            result = 0f;
            TextBox tb;
            if (!_numBoxes.TryGetValue(key, out tb)) return true;
            string txt = (tb.Text ?? "").Trim().Replace(',', '.');
            float v;
            if (!float.TryParse(txt, NumberStyles.Float, CultureInfo.InvariantCulture, out v) || v < min || v > max)
            {
                MessageBox.Show(string.Format("Valor inválido en campo ({0}). Ingresá un número entre {1} y {2}.", key, min, max),
                    "Validación", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                tb.Focus();
                return false;
            }
            result = v;
            return true;
        }

        private bool SaveCurrentVisibleFieldsToSettings()
        {
            float v;
            if (_selectedCupType == 1)
            {
                if (!TryReadBox("d1", 5, 300, out v)) return false; _settings.Diameter1 = v;
                if (!TryReadBox("x1", 0, 320, out v)) return false; _settings.X1 = v;
                if (!TryReadBox("y1", 0, 320, out v)) return false; _settings.Y1 = v;
            }
            else if (_selectedCupType == 2)
            {
                if (!TryReadBox("d2", 5, 200, out v)) return false; _settings.Diameter2 = v;
                for (int i = 0; i < 4; i++)
                {
                    if (!TryReadBox("x2_" + i, 0, 320, out v)) return false; _settings.X2[i] = v;
                    if (!TryReadBox("y2_" + i, 0, 320, out v)) return false; _settings.Y2[i] = v;
                }
            }
            else if (_selectedCupType == 3)
            {
                if (!TryReadBox("d3", 5, 150, out v)) return false; _settings.Diameter3 = v;
                for (int i = 0; i < 9; i++)
                {
                    if (!TryReadBox("x3_" + i, 0, 320, out v)) return false; _settings.X3[i] = v;
                    if (!TryReadBox("y3_" + i, 0, 320, out v)) return false; _settings.Y3[i] = v;
                }
            }
            else if (_selectedCupType == 4)
            {
                if (!TryReadBox("d4", 5, 300, out v)) return false; _settings.Diameter4 = v;
                if (!TryReadBox("x4", 0, 320, out v)) return false; _settings.X4 = v;
                if (!TryReadBox("y4", 0, 320, out v)) return false; _settings.Y4 = v;
            }
            else if (_selectedCupType == 5)
            {
                if (!TryReadBox("w5", 10, 320, out v)) return false; _settings.Width5 = v;
                if (!TryReadBox("h5", 10, 350, out v)) return false; _settings.Height5 = v;
                if (!TryReadBox("x5", 0, 320, out v)) return false; _settings.X5 = v;
                if (!TryReadBox("y5", 0, 320, out v)) return false; _settings.Y5 = v;
            }
            else if (_selectedCupType == 6)
            {
                if (!TryReadBox("d6", 5, 150, out v)) return false; _settings.Diameter6 = v;
                for (int i = 0; i < 12; i++)
                {
                    if (!TryReadBox("x6_" + i, 0, 320, out v)) return false; _settings.X6[i] = v;
                    if (!TryReadBox("y6_" + i, 0, 320, out v)) return false; _settings.Y6[i] = v;
                }
            }
            else if (_selectedCupType == 7)
            {
                if (!TryReadBox("d7", 2, 100, out v)) return false; _settings.Diameter7 = v;
                for (int c = 0; c < 5; c++)
                {
                    if (!TryReadBox("x7_" + c, 0, 320, out v)) return false; _settings.X7[c] = v;
                }
                for (int r = 0; r < 8; r++)
                {
                    if (!TryReadBox("y7_" + r, 0, 320, out v)) return false; _settings.Y7[r] = v;
                }
            }
            return true;
        }

        private bool CollectAllAndValidate()
        {
            if (!SaveCurrentVisibleFieldsToSettings()) return false;

            float lx;
            string lxTxt = (_txtLineX.Text ?? "").Trim().Replace(',', '.');
            if (!float.TryParse(lxTxt, NumberStyles.Float, CultureInfo.InvariantCulture, out lx) || lx < 0 || lx > 300)
            {
                MessageBox.Show("Ingresá un valor numérico válido para Antirreflejo X (0 a 300 mm).", "Validación", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                _txtLineX.Focus();
                return false;
            }

            _settings.ColorType = (_cboxColor.SelectedIndex == 1) ? 1 : 0;
            int[] rots = new int[] { 0, 90, 180, 270 };
            _settings.Rotate = (_cboxRotate.SelectedIndex >= 0 && _cboxRotate.SelectedIndex < 4) ? rots[_cboxRotate.SelectedIndex] : 0;
            _settings.PrinterName = _cboxPrinter.SelectedItem != null ? _cboxPrinter.SelectedItem.ToString() : "";
            _settings.ComPort = GetSelectedComPort();
            _settings.LineEnable = _lineEnable;
            _settings.LineX = lx;
            _settings.CupType = _selectedCupType;
            return true;
        }
    }
}
