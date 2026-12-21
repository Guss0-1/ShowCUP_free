using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace CupShowLibre
{
    /// <summary>
    /// Ventana principal con la misma distribución, flujo de trabajo y funciones que CupSHOW,
    /// 100% en español, sin login obligatorio ni nube paga, con soporte nativo HP DeskJet 1110,
    /// elevador motorizado por puerto COM y servidor QR Wi-Fi local gratuito.
    /// </summary>
    public class FormMain : Form
    {
        // Arrastre de ventana sin bordes
        [DllImport("user32.dll")]
        private static extern bool ReleaseCapture();
        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, int wParam, int lParam);

        private AppSettings _settings;
        private LocalUploadServer _uploadServer;

        // Estado del lienzo de edición (misma arquitectura por capas acumulables de CupSHOW)
        private const int CanvasRes = 742;
        private const int EditAreaRes = 652;
        private const int A4CanvasW = 1015;
        private const int A4CanvasH = 1450;
        private int ActiveCanvasW { get { return (_settings != null && _settings.CupType == 5) ? A4CanvasW : CanvasRes; } }
        private int ActiveCanvasH { get { return (_settings != null && _settings.CupType == 5) ? A4CanvasH : CanvasRes; } }
        private Bitmap _backBitmap;       // Fondo acumulado antes de la capa activa
        private Bitmap _activeLayer;      // Capa activa (imagen, plantilla o texto)
        private Bitmap _composedCanvas;   // Resultado compuesto actual (742x742 o A4)
        private Bitmap _maskOverlay;      // Máscara circular / cuadrada / A4
        private bool _hasImage;
        private double _drawX;
        private double _drawY;
        private double _drawW;
        private double _drawH;
        private bool _isDragging;
        private Point _lastMousePos;
        private Color _textColor = Color.Black;

        // Imágenes asignadas para modos multi-bandeja (persisten entre impresiones hasta limpiar)
        private Bitmap[] _traySlots4 = new Bitmap[4];
        private Bitmap[] _traySlots9 = new Bitmap[9];
        private Bitmap[] _traySlots12 = new Bitmap[12];
        private Bitmap[] _traySlots40 = new Bitmap[8];

        // Controles principales (misma jerarquía de paneles que CupSHOW)
        private Panel _panelTopBar;
        private Label _lblStatusBadge;
        private Panel _panelLeft;
        private Panel _panelRight;
        private Panel _panelHeaderBrand;
        private PictureBox _picQrCode;
        private Label _lblQrCaption;
        private Panel _panelEditorArea;
        private Panel _panelEditBg;
        private PictureBox _picCanvas;
        private Panel _panelEditTools;
        private Panel _panelLeftBottom;
        private Panel _panelRightBottom;
        private TabControl _tabMain;

        // Botones de barra izquierda inferior (Texto, Limpiar, Guardar, Imprimir)
        private Button _btnText;
        private Button _btnClear;
        private Button _btnSave;
        private Button _btnPrint;

        // Botones laterales del editor (Rotar, Agrandar, Achicar)
        private Button _btnRotate;
        private Button _btnLarge;
        private Button _btnSmall;

        // Botones de barra derecha inferior (Materiales, Subidas, Frases, Plantillas, Configuración)
        private Button _btnTabMaterials;
        private Button _btnTabUploads;
        private Button _btnTabPhrases;
        private Button _btnTabTemplates;
        private Button _btnSetting;

        // Galerías (ListViews + ImageLists + rutas)
        private ListView _lvMaterials;
        private ImageList _ilMaterials;
        private List<string> _pathsMaterials = new List<string>();

        private ListView _lvUploads;
        private ImageList _ilUploads;
        private List<string> _pathsUploads = new List<string>();

        private ListView _lvPhrases;
        private ImageList _ilPhrases;
        private List<string> _pathsPhrases = new List<string>();
        private DataGridView _dgvPhrases;

        private ListView _lvTemplates;
        private ImageList _ilTemplates;
        private List<string> _pathsTemplates = new List<string>();

        // Controles pestaña Texto
        private ComboBox _cboxFontName;
        private ComboBox _cboxFontDir;
        private ComboBox _cboxFontSize;
        private TextBox _txtInputText;
        private Panel _pnlSelectedColor;

        // Timer auto-actualización de subidas (120s igual que CupSHOW)
        private System.Windows.Forms.Timer _refreshTimer;
        private volatile bool _isPrinting;

        public FormMain()
        {
            _settings = AppSettings.Load();
            StarterAssets.EnsureStarterContent();

            this.Text = "CupSHOW Libre - Impresión Comestible";
            this.FormBorderStyle = FormBorderStyle.None;
            this.WindowState = FormWindowState.Maximized;
            this.MinimumSize = new Size(1024, 680);
            this.BackColor = Color.White;
            this.DoubleBuffered = true;
            this.AllowDrop = true;
            this.DragEnter += FormMain_DragEnter;
            this.DragDrop += FormMain_DragDrop;

            BuildUi();
            InitCanvasBlank();
            StartLocalQrServer();
            LoadAllGalleries();
            UpdateHeaderStatus();
            UpdateActiveNavHighlight(0);

            _refreshTimer = new System.Windows.Forms.Timer();
            _refreshTimer.Interval = 120000;
            _refreshTimer.Tick += delegate { LoadUploadsGallery(); };
            _refreshTimer.Start();

            this.Resize += delegate { LayoutResponsiveControls(); };
            this.Shown += delegate
            {
                LayoutResponsiveControls();
                RebuildMaskOverlay();
            };
            this.FormClosing += delegate
            {
                if (_uploadServer != null) _uploadServer.Dispose();
            };
        }

        private void BuildUi()
        {
            // 1. Barra superior negra (panel5 en CupSHOW)
            _panelTopBar = new Panel();
            _panelTopBar.Dock = DockStyle.Top;
            _panelTopBar.Height = 42;
            _panelTopBar.BackColor = Color.FromArgb(20, 20, 22);
            _panelTopBar.MouseDown += TopBar_MouseDown;

            Label lblBrandTop = new Label();
            lblBrandTop.Text = "  CupSHOW Libre  |  Edición Gratuita en Español";
            lblBrandTop.ForeColor = Color.Gold;
            lblBrandTop.Font = new Font("Segoe UI", 11f, FontStyle.Bold);
            lblBrandTop.AutoSize = true;
            lblBrandTop.Location = new Point(10, 10);
            lblBrandTop.MouseDown += TopBar_MouseDown;

            _lblStatusBadge = new Label();
            _lblStatusBadge.ForeColor = Color.FromArgb(220, 220, 220);
            _lblStatusBadge.Font = new Font("Segoe UI", 9.5f);
            _lblStatusBadge.AutoSize = true;
            _lblStatusBadge.Location = new Point(370, 12);
            _lblStatusBadge.MouseDown += TopBar_MouseDown;

            Button btnClose = CreateWindowCtrlBtn("✕", Color.FromArgb(220, 38, 38));
            btnClose.Dock = DockStyle.Right;
            btnClose.Click += delegate { this.Close(); };

            Button btnMax = CreateWindowCtrlBtn("□", Color.FromArgb(63, 63, 70));
            btnMax.Dock = DockStyle.Right;
            btnMax.Click += delegate
            {
                this.WindowState = (this.WindowState == FormWindowState.Maximized) ? FormWindowState.Normal : FormWindowState.Maximized;
            };

            Button btnMin = CreateWindowCtrlBtn("—", Color.FromArgb(63, 63, 70));
            btnMin.Dock = DockStyle.Right;
            btnMin.Click += delegate { this.WindowState = FormWindowState.Minimized; };

            _panelTopBar.Controls.Add(lblBrandTop);
            _panelTopBar.Controls.Add(_lblStatusBadge);
            _panelTopBar.Controls.Add(btnMin);
            _panelTopBar.Controls.Add(btnMax);
            _panelTopBar.Controls.Add(btnClose);

            // 2. Panel Izquierdo (panel2 en CupSHOW, ~45% del ancho)
            _panelLeft = new Panel();
            _panelLeft.Dock = DockStyle.Left;
            _panelLeft.Width = 540;
            _panelLeft.BackColor = Color.FromArgb(247, 244, 240);

            // 2a. Cabecera izquierda: Logo + Código QR (panel4)
            _panelHeaderBrand = new Panel();
            _panelHeaderBrand.Dock = DockStyle.Top;
            _panelHeaderBrand.Height = 148;
            _panelHeaderBrand.BackColor = Color.White;
            _panelHeaderBrand.Paint += delegate(object s, PaintEventArgs e)
            {
                using (Pen p = new Pen(Color.FromArgb(230, 225, 218), 1))
                    e.Graphics.DrawLine(p, 0, _panelHeaderBrand.Height - 1, _panelHeaderBrand.Width, _panelHeaderBrand.Height - 1);
            };

            Panel logoCard = new Panel();
            logoCard.Location = new Point(18, 18);
            logoCard.Size = new Size(270, 112);
            logoCard.BackColor = Color.Transparent;

            Label lblLogoMain = new Label();
            lblLogoMain.Text = "CupSHOW";
            lblLogoMain.Font = new Font("Segoe UI", 26f, FontStyle.Bold);
            lblLogoMain.ForeColor = Color.FromArgb(120, 53, 15);
            lblLogoMain.Location = new Point(0, 8);
            lblLogoMain.AutoSize = true;

            Label lblLogoSub = new Label();
            lblLogoSub.Text = "Impresora de Tortas y Bebidas Comestibles\nUso Libre • HP DeskJet 1110 + Elevador";
            lblLogoSub.Font = new Font("Segoe UI", 9f);
            lblLogoSub.ForeColor = Color.FromArgb(100, 90, 80);
            lblLogoSub.Location = new Point(4, 60);
            lblLogoSub.Size = new Size(265, 42);

            logoCard.Controls.Add(lblLogoMain);
            logoCard.Controls.Add(lblLogoSub);

            _picQrCode = new PictureBox();
            _picQrCode.Size = new Size(112, 112);
            _picQrCode.SizeMode = PictureBoxSizeMode.Zoom;
            _picQrCode.BorderStyle = BorderStyle.FixedSingle;
            _picQrCode.Cursor = Cursors.Hand;
            _picQrCode.DoubleClick += delegate { OpenQrDialog(); };
            _picQrCode.Click += delegate { OpenQrDialog(); };

            _lblQrCaption = new Label();
            _lblQrCaption.Text = "QR Clientes (Clic)";
            _lblQrCaption.Font = new Font("Segoe UI", 8f, FontStyle.Bold);
            _lblQrCaption.ForeColor = Color.FromArgb(120, 53, 15);
            _lblQrCaption.Size = new Size(124, 18);
            _lblQrCaption.TextAlign = ContentAlignment.MiddleCenter;

            _panelHeaderBrand.Controls.Add(logoCard);
            _panelHeaderBrand.Controls.Add(_picQrCode);
            _panelHeaderBrand.Controls.Add(_lblQrCaption);

            // 2b. Barra inferior izquierda: 4 botones (Texto, Limpiar, Guardar, Imprimir) (panel6)
            _panelLeftBottom = new Panel();
            _panelLeftBottom.Dock = DockStyle.Bottom;
            _panelLeftBottom.Height = 110;
            _panelLeftBottom.BackColor = Color.FromArgb(240, 236, 230);

            _btnText = CreateTileButton("Texto", "Aa", Color.FromArgb(79, 70, 229));
            _btnClear = CreateTileButton("Limpiar", "⌫", Color.FromArgb(107, 114, 128));
            _btnSave = CreateTileButton("Guardar", "💾", Color.FromArgb(14, 116, 144));
            _btnPrint = CreateTileButton("Imprimir", "🖨", Color.FromArgb(22, 163, 74));

            _btnText.Click += delegate { SwitchTab(4); };
            _btnClear.Click += delegate { InitCanvasBlank(); };
            _btnSave.Click += BtnSave_Click;
            _btnPrint.Click += BtnPrint_Click;

            _panelLeftBottom.Controls.Add(_btnText);
            _panelLeftBottom.Controls.Add(_btnClear);
            _panelLeftBottom.Controls.Add(_btnSave);
            _panelLeftBottom.Controls.Add(_btnPrint);

            // 2c. Zona central de edición (panel8 = panelEditBg + panel10 herramientas laterales)
            _panelEditorArea = new Panel();
            _panelEditorArea.Dock = DockStyle.Fill;
            _panelEditorArea.BackColor = Color.White;

            _panelEditTools = new Panel();
            _panelEditTools.Dock = DockStyle.Right;
            _panelEditTools.Width = 96;
            _panelEditTools.BackColor = Color.FromArgb(250, 248, 245);

            _btnRotate = CreateTileButton("Rotar", "↻", Color.FromArgb(217, 119, 6));
            _btnLarge = CreateTileButton("Agrandar", "+", Color.FromArgb(37, 99, 235));
            _btnSmall = CreateTileButton("Achicar", "−", Color.FromArgb(37, 99, 235));

            _btnRotate.Click += delegate { RotateActiveLayer(); };
            _btnLarge.Click += delegate { ScaleActiveLayer(1.1); };
            _btnSmall.Click += delegate { ScaleActiveLayer(1.0 / 1.1); };

            _panelEditTools.Controls.Add(_btnRotate);
            _panelEditTools.Controls.Add(_btnLarge);
            _panelEditTools.Controls.Add(_btnSmall);

            _panelEditBg = new Panel();
            _panelEditBg.Dock = DockStyle.Fill;
            _panelEditBg.BackColor = Color.White;

            _picCanvas = new PictureBox();
            _picCanvas.SizeMode = PictureBoxSizeMode.StretchImage;
            _picCanvas.BackColor = Color.White;
            _picCanvas.BorderStyle = BorderStyle.FixedSingle;
            _picCanvas.Cursor = Cursors.SizeAll;
            _picCanvas.MouseDown += PicCanvas_MouseDown;
            _picCanvas.MouseMove += PicCanvas_MouseMove;
            _picCanvas.MouseUp += PicCanvas_MouseUp;
            _picCanvas.MouseWheel += PicCanvas_MouseWheel;
            _picCanvas.Paint += PicCanvas_Paint;

            _panelEditBg.Controls.Add(_picCanvas);
            _panelEditorArea.Controls.Add(_panelEditBg);
            _panelEditorArea.Controls.Add(_panelEditTools);

            _panelLeft.Controls.Add(_panelEditorArea);
            _panelLeft.Controls.Add(_panelHeaderBrand);
            _panelLeft.Controls.Add(_panelLeftBottom);

            // 3. Panel Derecho (panel9 en CupSHOW, ~55% del ancho)
            _panelRight = new Panel();
            _panelRight.Dock = DockStyle.Fill;
            _panelRight.BackColor = Color.White;

            // 3a. Barra inferior derecha: 5 botones (Materiales, Subidas, Frases, Plantillas, Configuración) (panel7)
            _panelRightBottom = new Panel();
            _panelRightBottom.Dock = DockStyle.Bottom;
            _panelRightBottom.Height = 110;
            _panelRightBottom.BackColor = Color.FromArgb(240, 236, 230);

            _btnTabMaterials = CreateTileButton("Materiales", "🎨", Color.FromArgb(180, 83, 9));
            _btnTabUploads = CreateTileButton("Subidas", "📱", Color.FromArgb(37, 99, 235));
            _btnTabPhrases = CreateTileButton("Frases", "✨", Color.FromArgb(147, 51, 234));
            _btnTabTemplates = CreateTileButton("Plantillas", "🖼", Color.FromArgb(13, 148, 136));
            _btnSetting = CreateTileButton("Config.", "⚙", Color.FromArgb(55, 65, 81));

            _btnTabMaterials.Click += delegate { SwitchTab(0); };
            _btnTabUploads.Click += delegate { SwitchTab(1); LoadUploadsGallery(); };
            _btnTabPhrases.Click += delegate { SwitchTab(2); LoadPhrasesGallery(); };
            _btnTabTemplates.Click += delegate { SwitchTab(3); };
            _btnSetting.Click += BtnSetting_Click;

            _panelRightBottom.Controls.Add(_btnTabMaterials);
            _panelRightBottom.Controls.Add(_btnTabUploads);
            _panelRightBottom.Controls.Add(_btnTabPhrases);
            _panelRightBottom.Controls.Add(_btnTabTemplates);
            _panelRightBottom.Controls.Add(_btnSetting);

            // 3b. TabControl principal con las 5 pestañas de CupSHOW
            _tabMain = new TabControl();
            _tabMain.Dock = DockStyle.Fill;
            _tabMain.Appearance = TabAppearance.FlatButtons;
            _tabMain.ItemSize = new Size(0, 1);
            _tabMain.SizeMode = TabSizeMode.Fixed;

            _tabMain.TabPages.Add(BuildMaterialsTab());
            _tabMain.TabPages.Add(BuildUploadsTab());
            _tabMain.TabPages.Add(BuildPhrasesTab());
            _tabMain.TabPages.Add(BuildTemplatesTab());
            _tabMain.TabPages.Add(BuildTextTab());

            _panelRight.Controls.Add(_tabMain);
            _panelRight.Controls.Add(_panelRightBottom);

            // Ensamblar ventana principal
            Panel divider = new Panel();
            divider.Dock = DockStyle.Left;
            divider.Width = 2;
            divider.BackColor = Color.FromArgb(220, 215, 208);

            this.Controls.Add(_panelRight);
            this.Controls.Add(divider);
            this.Controls.Add(_panelLeft);
            this.Controls.Add(_panelTopBar);
        }

        private Button CreateWindowCtrlBtn(string text, Color hoverColor)
        {
            Button b = new Button();
            b.Text = text;
            b.Width = 44;
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderSize = 0;
            b.FlatAppearance.MouseOverBackColor = hoverColor;
            b.BackColor = Color.Transparent;
            b.ForeColor = Color.White;
            b.Font = new Font("Segoe UI", 10f, FontStyle.Bold);
            b.Cursor = Cursors.Hand;
            return b;
        }

        private Button CreateTileButton(string label, string iconText, Color accent)
        {
            Button b = new Button();
            b.Text = iconText + "\r\n" + label;
            b.BackColor = accent;
            b.ForeColor = Color.White;
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderSize = 0;
            b.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
            b.Cursor = Cursors.Hand;
            b.Tag = accent;
            return b;
        }

        private Button CreateToolbarBtn(string text, Color bg, int w)
        {
            Button b = new Button();
            b.Text = text;
            b.BackColor = bg;
            b.ForeColor = Color.White;
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderSize = 0;
            b.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
            b.Size = new Size(w, 30);
            b.Cursor = Cursors.Hand;
            return b;
        }

        private ListView CreateGalleryListView(out ImageList imgList)
        {
            imgList = new ImageList();
            imgList.ImageSize = new Size(100, 100);
            imgList.ColorDepth = ColorDepth.Depth32Bit;

            ListView lv = new ListView();
            lv.Dock = DockStyle.Fill;
            lv.View = View.LargeIcon;
            lv.LargeImageList = imgList;
            lv.MultiSelect = false;
            lv.BackColor = Color.White;
            lv.BorderStyle = BorderStyle.None;
            lv.Font = new Font("Segoe UI", 8.5f);
            return lv;
        }

        private TabPage BuildMaterialsTab()
        {
            TabPage tp = new TabPage("Materiales");
            tp.BackColor = Color.White;

            Panel bar = new Panel();
            bar.Dock = DockStyle.Top;
            bar.Height = 44;
            bar.BackColor = Color.FromArgb(248, 246, 242);

            Label lbl = new Label();
            lbl.Text = "Galería de Materiales";
            lbl.Font = new Font("Segoe UI", 10.5f, FontStyle.Bold);
            lbl.ForeColor = Color.FromArgb(120, 53, 15);
            lbl.Location = new Point(12, 12);
            lbl.AutoSize = true;

            Button btnAdd = CreateToolbarBtn("+ Agregar Imagen", Color.FromArgb(22, 163, 74), 132);
            btnAdd.Location = new Point(195, 7);
            btnAdd.Click += delegate { ImportImagesToFolder(AppSettings.MaterialsDir, LoadMaterialsGallery); };

            Button btnOpen = CreateToolbarBtn("Abrir Carpeta", Color.FromArgb(75, 85, 99), 110);
            btnOpen.Location = new Point(335, 7);
            btnOpen.Click += delegate { OpenFolder(AppSettings.MaterialsDir); };

            Button btnRef = CreateToolbarBtn("Actualizar", Color.FromArgb(37, 99, 235), 90);
            btnRef.Location = new Point(453, 7);
            btnRef.Click += delegate { LoadMaterialsGallery(); };

            bar.Controls.Add(lbl);
            bar.Controls.Add(btnAdd);
            bar.Controls.Add(btnOpen);
            bar.Controls.Add(btnRef);

            _lvMaterials = CreateGalleryListView(out _ilMaterials);
            _lvMaterials.Click += delegate { OnGalleryItemSelected(_lvMaterials, _pathsMaterials, false); };

            tp.Controls.Add(_lvMaterials);
            tp.Controls.Add(bar);
            return tp;
        }

        private TabPage BuildUploadsTab()
        {
            TabPage tp = new TabPage("Subidas");
            tp.BackColor = Color.White;

            Panel bar = new Panel();
            bar.Dock = DockStyle.Top;
            bar.Height = 44;
            bar.BackColor = Color.FromArgb(248, 246, 242);

            Label lbl = new Label();
            lbl.Text = "Auto-actualización: 120s";
            lbl.Font = new Font("Segoe UI", 9.2f, FontStyle.Bold);
            lbl.ForeColor = Color.FromArgb(55, 65, 81);
            lbl.Location = new Point(12, 13);
            lbl.AutoSize = true;

            Button btnRef = CreateToolbarBtn("Actualizar", Color.FromArgb(37, 99, 235), 92);
            btnRef.Location = new Point(178, 7);
            btnRef.Click += delegate { LoadUploadsGallery(); };

            Button btnFromPc = CreateToolbarBtn("+ Cargar desde PC", Color.FromArgb(22, 163, 74), 135);
            btnFromPc.Location = new Point(278, 7);
            btnFromPc.Click += delegate { LoadImageDirectFromPc(); };

            Button btnClearUp = CreateToolbarBtn("Limpiar Cola", Color.FromArgb(220, 38, 38), 104);
            btnClearUp.Location = new Point(421, 7);
            btnClearUp.Click += delegate
            {
                if (MessageBox.Show("¿Borrar todas las fotos temporales subidas por QR?", "Confirmar", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
                {
                    foreach (string f in Directory.GetFiles(AppSettings.UploadsDir))
                    {
                        try { File.Delete(f); } catch { }
                    }
                    LoadUploadsGallery();
                }
            };

            bar.Controls.Add(lbl);
            bar.Controls.Add(btnRef);
            bar.Controls.Add(btnFromPc);
            bar.Controls.Add(btnClearUp);

            _lvUploads = CreateGalleryListView(out _ilUploads);
            _lvUploads.Click += delegate { OnGalleryItemSelected(_lvUploads, _pathsUploads, false); };

            tp.Controls.Add(_lvUploads);
            tp.Controls.Add(bar);
            return tp;
        }

        private TabPage BuildPhrasesTab()
        {
            TabPage tp = new TabPage("Frases");
            tp.BackColor = Color.White;

            Panel bar = new Panel();
            bar.Dock = DockStyle.Top;
            bar.Height = 44;
            bar.BackColor = Color.FromArgb(248, 246, 242);

            Label lbl = new Label();
            lbl.Text = "Frases / Dedicatorias";
            lbl.Font = new Font("Segoe UI", 10f, FontStyle.Bold);
            lbl.ForeColor = Color.FromArgb(107, 33, 168);
            lbl.Location = new Point(12, 12);
            lbl.AutoSize = true;

            Button btnRand = CreateToolbarBtn("🎲 Aleatorio", Color.FromArgb(147, 51, 234), 108);
            btnRand.Location = new Point(182, 7);
            btnRand.Click += BtnRandomPhrase_Click;

            Button btnAddPhrase = CreateToolbarBtn("+ Nueva Frase", Color.FromArgb(22, 163, 74), 118);
            btnAddPhrase.Location = new Point(298, 7);
            btnAddPhrase.Click += BtnAddPhrase_Click;

            Button btnRef = CreateToolbarBtn("Actualizar", Color.FromArgb(37, 99, 235), 90);
            btnRef.Location = new Point(424, 7);
            btnRef.Click += delegate { LoadPhrasesGallery(); };

            bar.Controls.Add(lbl);
            bar.Controls.Add(btnRand);
            bar.Controls.Add(btnAddPhrase);
            bar.Controls.Add(btnRef);

            Panel body = new Panel();
            body.Dock = DockStyle.Fill;

            _dgvPhrases = new DataGridView();
            _dgvPhrases.Dock = DockStyle.Left;
            _dgvPhrases.Width = 220;
            _dgvPhrases.ReadOnly = true;
            _dgvPhrases.AllowUserToAddRows = false;
            _dgvPhrases.AllowUserToDeleteRows = false;
            _dgvPhrases.RowHeadersVisible = false;
            _dgvPhrases.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            _dgvPhrases.BackgroundColor = Color.FromArgb(250, 248, 255);
            _dgvPhrases.BorderStyle = BorderStyle.FixedSingle;
            _dgvPhrases.Columns.Add("ColNum", "N°");
            _dgvPhrases.Columns.Add("ColPhrase", "Frase");
            _dgvPhrases.Columns[0].Width = 38;
            _dgvPhrases.Columns[1].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            _dgvPhrases.CellClick += delegate(object s, DataGridViewCellEventArgs e)
            {
                if (e.RowIndex >= 0 && e.RowIndex < _pathsPhrases.Count)
                {
                    AddLayerFromFile(_pathsPhrases[e.RowIndex]);
                }
            };

            _lvPhrases = CreateGalleryListView(out _ilPhrases);
            _lvPhrases.Click += delegate { OnGalleryItemSelected(_lvPhrases, _pathsPhrases, false); };

            body.Controls.Add(_lvPhrases);
            body.Controls.Add(_dgvPhrases);

            tp.Controls.Add(body);
            tp.Controls.Add(bar);
            return tp;
        }

        private TabPage BuildTemplatesTab()
        {
            TabPage tp = new TabPage("Plantillas");
            tp.BackColor = Color.White;

            Panel bar = new Panel();
            bar.Dock = DockStyle.Top;
            bar.Height = 44;
            bar.BackColor = Color.FromArgb(248, 246, 242);

            Label lbl = new Label();
            lbl.Text = "Marcos y Plantillas (PNG Transparente)";
            lbl.Font = new Font("Segoe UI", 10f, FontStyle.Bold);
            lbl.ForeColor = Color.FromArgb(15, 118, 110);
            lbl.Location = new Point(12, 12);
            lbl.AutoSize = true;

            Button btnAdd = CreateToolbarBtn("+ Agregar Marco", Color.FromArgb(22, 163, 74), 130);
            btnAdd.Location = new Point(280, 7);
            btnAdd.Click += delegate { ImportImagesToFolder(AppSettings.TemplatesDir, LoadTemplatesGallery); };

            Button btnOpen = CreateToolbarBtn("Abrir Carpeta", Color.FromArgb(75, 85, 99), 108);
            btnOpen.Location = new Point(418, 7);
            btnOpen.Click += delegate { OpenFolder(AppSettings.TemplatesDir); };

            bar.Controls.Add(lbl);
            bar.Controls.Add(btnAdd);
            bar.Controls.Add(btnOpen);

            _lvTemplates = CreateGalleryListView(out _ilTemplates);
            _lvTemplates.Click += delegate { OnGalleryItemSelected(_lvTemplates, _pathsTemplates, true); };

            tp.Controls.Add(_lvTemplates);
            tp.Controls.Add(bar);
            return tp;
        }

        private TabPage BuildTextTab()
        {
            TabPage tp = new TabPage("Texto");
            tp.BackColor = Color.FromArgb(250, 249, 247);
            tp.Padding = new Padding(24);

            Label lblTitle = new Label();
            lblTitle.Text = "Generar Texto sobre la Imagen";
            lblTitle.Font = new Font("Segoe UI", 13f, FontStyle.Bold);
            lblTitle.ForeColor = Color.FromArgb(55, 48, 163);
            lblTitle.Location = new Point(24, 20);
            lblTitle.AutoSize = true;

            Label lblFont = new Label();
            lblFont.Text = "Fuente:";
            lblFont.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
            lblFont.Location = new Point(24, 64);
            lblFont.AutoSize = true;

            _cboxFontName = new ComboBox();
            _cboxFontName.DropDownStyle = ComboBoxStyle.DropDownList;
            _cboxFontName.Font = new Font("Segoe UI", 10f);
            _cboxFontName.Location = new Point(24, 86);
            _cboxFontName.Size = new Size(210, 28);
            _cboxFontName.Items.AddRange(new object[]
            {
                "Segoe UI", "Arial", "Arial Black", "Georgia", "Comic Sans MS",
                "Impact", "Times New Roman", "Courier New", "Calibri", "Tahoma"
            });
            _cboxFontName.SelectedIndex = 0;

            Label lblDir = new Label();
            lblDir.Text = "Dirección:";
            lblDir.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
            lblDir.Location = new Point(250, 64);
            lblDir.AutoSize = true;

            _cboxFontDir = new ComboBox();
            _cboxFontDir.DropDownStyle = ComboBoxStyle.DropDownList;
            _cboxFontDir.Font = new Font("Segoe UI", 10f);
            _cboxFontDir.Location = new Point(250, 86);
            _cboxFontDir.Size = new Size(130, 28);
            _cboxFontDir.Items.AddRange(new object[] { "Horizontal", "Vertical" });
            _cboxFontDir.SelectedIndex = 0;

            Label lblSz = new Label();
            lblSz.Text = "Tamaño:";
            lblSz.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
            lblSz.Location = new Point(396, 64);
            lblSz.AutoSize = true;

            _cboxFontSize = new ComboBox();
            _cboxFontSize.DropDownStyle = ComboBoxStyle.DropDownList;
            _cboxFontSize.Font = new Font("Segoe UI", 10f);
            _cboxFontSize.Location = new Point(396, 86);
            _cboxFontSize.Size = new Size(80, 28);
            _cboxFontSize.Items.AddRange(new object[] { "36", "48", "60", "72", "90", "110" });
            _cboxFontSize.SelectedIndex = 3; // 72pt por defecto igual que CupSHOW

            Label lblTxt = new Label();
            lblTxt.Text = "Escribí el mensaje a imprimir:";
            lblTxt.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
            lblTxt.Location = new Point(24, 130);
            lblTxt.AutoSize = true;

            _txtInputText = new TextBox();
            _txtInputText.Multiline = true;
            _txtInputText.Font = new Font("Segoe UI", 16f, FontStyle.Bold);
            _txtInputText.Location = new Point(24, 154);
            _txtInputText.Size = new Size(452, 95);
            _txtInputText.Text = "¡Feliz Cumpleaños!";

            Label lblColors = new Label();
            lblColors.Text = "Color del Texto:";
            lblColors.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
            lblColors.Location = new Point(24, 266);
            lblColors.AutoSize = true;

            _pnlSelectedColor = new Panel();
            _pnlSelectedColor.Location = new Point(140, 264);
            _pnlSelectedColor.Size = new Size(40, 22);
            _pnlSelectedColor.BackColor = _textColor;
            _pnlSelectedColor.BorderStyle = BorderStyle.FixedSingle;

            Color[] palette = new Color[]
            {
                Color.Black, Color.FromArgb(120, 53, 15), Color.FromArgb(220, 38, 38), Color.FromArgb(234, 88, 12),
                Color.FromArgb(202, 138, 4), Color.FromArgb(22, 163, 74), Color.FromArgb(13, 148, 136), Color.FromArgb(37, 99, 235),
                Color.FromArgb(79, 70, 229), Color.FromArgb(147, 51, 234), Color.FromArgb(219, 39, 119), Color.White
            };

            for (int i = 0; i < palette.Length; i++)
            {
                Color c = palette[i];
                Button cb = new Button();
                cb.BackColor = c;
                cb.FlatStyle = FlatStyle.Flat;
                cb.Size = new Size(34, 34);
                cb.Location = new Point(24 + (i % 6) * 42, 294 + (i / 6) * 42);
                cb.Cursor = Cursors.Hand;
                cb.Click += delegate
                {
                    _textColor = c;
                    _pnlSelectedColor.BackColor = c;
                    _txtInputText.ForeColor = (c == Color.White) ? Color.Gray : c;
                };
                tp.Controls.Add(cb);
            }

            Button btnMoreColors = CreateToolbarBtn("Más colores...", Color.FromArgb(75, 85, 99), 120);
            btnMoreColors.Location = new Point(284, 314);
            btnMoreColors.Click += delegate
            {
                using (ColorDialog cd = new ColorDialog())
                {
                    cd.Color = _textColor;
                    if (cd.ShowDialog() == DialogResult.OK)
                    {
                        _textColor = cd.Color;
                        _pnlSelectedColor.BackColor = cd.Color;
                        _txtInputText.ForeColor = cd.Color;
                    }
                }
            };

            Button btnGen = new Button();
            btnGen.Text = "Generar Texto en el Lienzo";
            btnGen.Location = new Point(24, 396);
            btnGen.Size = new Size(452, 48);
            btnGen.FlatStyle = FlatStyle.Flat;
            btnGen.FlatAppearance.BorderSize = 0;
            btnGen.BackColor = Color.FromArgb(79, 70, 229);
            btnGen.ForeColor = Color.White;
            btnGen.Font = new Font("Segoe UI", 11.5f, FontStyle.Bold);
            btnGen.Cursor = Cursors.Hand;
            btnGen.Click += BtnGenerateText_Click;

            tp.Controls.Add(lblTitle);
            tp.Controls.Add(lblFont);
            tp.Controls.Add(_cboxFontName);
            tp.Controls.Add(lblDir);
            tp.Controls.Add(_cboxFontDir);
            tp.Controls.Add(lblSz);
            tp.Controls.Add(_cboxFontSize);
            tp.Controls.Add(lblTxt);
            tp.Controls.Add(_txtInputText);
            tp.Controls.Add(lblColors);
            tp.Controls.Add(_pnlSelectedColor);
            tp.Controls.Add(btnMoreColors);
            tp.Controls.Add(btnGen);
            return tp;
        }

        private void LayoutResponsiveControls()
        {
            if (this.ClientSize.Width <= 0 || this.ClientSize.Height <= 0) return;

            // Proporción idéntica a FormMain.SetControls de CupSHOW (45% izquierda, 55% derecha)
            _panelLeft.Width = (int)(this.ClientSize.Width * 0.45);

            // QR alineado a la derecha del panelHeaderBrand
            _picQrCode.Location = new Point(_panelHeaderBrand.Width - _picQrCode.Width - 20, 10);
            _lblQrCaption.Location = new Point(_picQrCode.Left - 6, _picQrCode.Bottom + 4);

            // 4 botones inferiores izquierdos espaciados uniformemente
            LayoutHorizontalButtons(_panelLeftBottom, new Button[] { _btnText, _btnClear, _btnSave, _btnPrint });

            // 5 botones inferiores derechos espaciados uniformemente
            LayoutHorizontalButtons(_panelRightBottom, new Button[] { _btnTabMaterials, _btnTabUploads, _btnTabPhrases, _btnTabTemplates, _btnSetting });

            // 3 botones laterales del editor espaciados verticalmente
            int sideBtnSize = Math.Min(76, Math.Max(56, (_panelEditTools.Height - 40) / 3));
            int sideGap = Math.Max(10, (_panelEditTools.Height - sideBtnSize * 3) / 4);
            Button[] sideBtns = new Button[] { _btnRotate, _btnLarge, _btnSmall };
            for (int i = 0; i < sideBtns.Length; i++)
            {
                sideBtns[i].Size = new Size(sideBtnSize, sideBtnSize);
                sideBtns[i].Location = new Point((_panelEditTools.Width - sideBtnSize) / 2, sideGap + i * (sideBtnSize + sideGap));
            }

            // Centrar lienzo manteniendo proporción
            int availW = Math.Max(120, _panelEditBg.Width - 24);
            int availH = Math.Max(120, _panelEditBg.Height - 24);
            int side = Math.Min(availW, availH);
            if (_settings.CupType == 5)
            {
                float ratio = (_settings.Height5 > 0) ? (_settings.Width5 / _settings.Height5) : (203f / 290f);
                int ch = availH;
                int cw = (int)(ch * ratio);
                if (cw > availW)
                {
                    cw = availW;
                    ch = (int)(cw / ratio);
                }
                _picCanvas.Size = new Size(cw, ch);
            }
            else
            {
                _picCanvas.Size = new Size(side, side);
            }
            _picCanvas.Location = new Point((_panelEditBg.Width - _picCanvas.Width) / 2, (_panelEditBg.Height - _picCanvas.Height) / 2);
        }

        private static void LayoutHorizontalButtons(Panel panel, Button[] buttons)
        {
            int n = buttons.Length;
            int btnH = Math.Min(82, panel.Height - 20);
            int btnW = Math.Min(110, Math.Max(68, (panel.Width - (n + 1) * 14) / n));
            int gap = (panel.Width - btnW * n) / (n + 1);
            int top = (panel.Height - btnH) / 2;
            for (int i = 0; i < n; i++)
            {
                buttons[i].Size = new Size(btnW, btnH);
                buttons[i].Location = new Point(gap + i * (btnW + gap), top);
            }
        }

        private void SwitchTab(int index)
        {
            if (index >= 0 && index < _tabMain.TabPages.Count)
            {
                _tabMain.SelectedIndex = index;
                UpdateActiveNavHighlight(index);
            }
        }

        private void UpdateActiveNavHighlight(int activeTab)
        {
            Button[] navs = new Button[] { _btnTabMaterials, _btnTabUploads, _btnTabPhrases, _btnTabTemplates };
            for (int i = 0; i < navs.Length; i++)
            {
                navs[i].FlatAppearance.BorderSize = (i == activeTab) ? 3 : 0;
                navs[i].FlatAppearance.BorderColor = Color.Gold;
            }
        }

        private void UpdateHeaderStatus()
        {
            string printer = string.IsNullOrEmpty(_settings.PrinterName) ? "Sin impresora" : _settings.PrinterName;
            string com = string.IsNullOrEmpty(_settings.ComPort) ? "Elevador: Manual" : ("Elevador: " + _settings.ComPort);
            string color = (_settings.ColorType == 1) ? "Tono Café" : "Color";
            _lblStatusBadge.Text = string.Format("Modo: {0}  |  {1}  |  {2}  |  {3}",
                AppSettings.GetModeDisplayName(_settings.CupType), printer, com, color);
        }

        private void TopBar_MouseDown(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                if (e.Clicks == 2)
                {
                    this.WindowState = (this.WindowState == FormWindowState.Maximized) ? FormWindowState.Normal : FormWindowState.Maximized;
                    return;
                }
                ReleaseCapture();
                SendMessage(this.Handle, 0xA1, 0x2, 0);
            }
        }

        // ==================== SERVIDOR QR LOCAL ====================

        private void StartLocalQrServer()
        {
            _uploadServer = new LocalUploadServer(_settings.QrServerPort);
            _uploadServer.OnPhotoUploaded += delegate(string filePath, string turno)
            {
                if (this.IsHandleCreated)
                {
                    this.BeginInvoke(new Action(delegate
                    {
                        LoadUploadsGallery();
                    }));
                }
            };
            _uploadServer.Start();
            RefreshMainQrThumbnail();
        }

        private void RefreshMainQrThumbnail()
        {
            if (_uploadServer == null || !_uploadServer.IsRunning) return;
            Image old = _picQrCode.Image;
            _picQrCode.Image = QrEncoder.GenerateBitmap(_uploadServer.CurrentUploadUrl, 160);
            if (old != null) old.Dispose();
        }

        private void OpenQrDialog()
        {
            using (FormQRCode f = new FormQRCode(_uploadServer, RefreshMainQrThumbnail))
            {
                f.ShowDialog(this);
            }
        }

        // ==================== MOTOR DE LIENZO / CAPAS ====================

        private void InitCanvasBlank()
        {
            if (_backBitmap != null) _backBitmap.Dispose();
            if (_activeLayer != null) { _activeLayer.Dispose(); _activeLayer = null; }
            if (_composedCanvas != null) _composedCanvas.Dispose();

            _backBitmap = new Bitmap(ActiveCanvasW, ActiveCanvasH, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(_backBitmap)) g.Clear(Color.White);

            _composedCanvas = new Bitmap(_backBitmap);
            _hasImage = false;
            RefreshCanvasPictureBox();
        }

        private void RebuildMaskOverlay()
        {
            if (_maskOverlay != null) _maskOverlay.Dispose();
            int w = Math.Max(100, _picCanvas.Width);
            int h = Math.Max(100, _picCanvas.Height);
            _maskOverlay = ImageProcessor.CreateEditorMask(w, h, _settings.CupType, _settings.Width5, _settings.Height5);
            _picCanvas.Invalidate();
        }

        private void AddLayerFromBitmap(Bitmap layerBmp)
        {
            // Consolidar capa anterior en el fondo (mismo comportamiento multicapa que CupSHOW)
            if (_hasImage && _composedCanvas != null)
            {
                if (_backBitmap != null) _backBitmap.Dispose();
                _backBitmap = new Bitmap(_composedCanvas);
            }

            if (_activeLayer != null) _activeLayer.Dispose();
            _activeLayer = layerBmp;

            // Calcular tamaño inicial ajustado al área editable
            double targetW = (_settings.CupType == 5) ? (ActiveCanvasW * 0.92) : EditAreaRes;
            double targetH = (_settings.CupType == 5) ? (ActiveCanvasH * 0.92) : EditAreaRes;
            double ratio = Math.Min(targetW / Math.Max(1, _activeLayer.Width), targetH / Math.Max(1, _activeLayer.Height));
            _drawW = _activeLayer.Width * ratio;
            _drawH = _activeLayer.Height * ratio;
            _drawX = (ActiveCanvasW - _drawW) / 2.0;
            _drawY = (ActiveCanvasH - _drawH) / 2.0;
            _hasImage = true;
            RenderCompositeCanvas();
        }

        private void AddLayerFromFile(string path)
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return;
            try
            {
                Bitmap bmp = ImageProcessor.LoadBitmapUnlocked(path);
                AddLayerFromBitmap(bmp);
            }
            catch (Exception ex)
            {
                MessageBox.Show("No se pudo abrir la imagen: " + ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void RenderCompositeCanvas()
        {
            if (_backBitmap == null) return;
            Bitmap next = new Bitmap(_backBitmap);
            using (Graphics g = Graphics.FromImage(next))
            {
                g.SmoothingMode = SmoothingMode.HighQuality;
                g.CompositingQuality = CompositingQuality.HighQuality;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;

                if (_activeLayer != null)
                {
                    if (_settings.ColorType == 1)
                    {
                        using (Bitmap coffee = ImageProcessor.ApplyCoffeeColorFilter(_activeLayer))
                        {
                            g.DrawImage(coffee, (float)_drawX, (float)_drawY, (float)_drawW, (float)_drawH);
                        }
                    }
                    else
                    {
                        g.DrawImage(_activeLayer, (float)_drawX, (float)_drawY, (float)_drawW, (float)_drawH);
                    }
                }
            }

            if (_composedCanvas != null) _composedCanvas.Dispose();
            _composedCanvas = next;
            RefreshCanvasPictureBox();
        }

        private void RefreshCanvasPictureBox()
        {
            Image old = _picCanvas.Image;
            _picCanvas.Image = (_composedCanvas != null) ? new Bitmap(_composedCanvas) : null;
            if (old != null) old.Dispose();
            _picCanvas.Invalidate();
        }

        private void PicCanvas_Paint(object sender, PaintEventArgs e)
        {
            if (_maskOverlay != null)
            {
                e.Graphics.DrawImage(_maskOverlay, 0, 0, _picCanvas.Width, _picCanvas.Height);
            }
        }

        private void ScaleActiveLayer(double factor)
        {
            if (_activeLayer == null) return;
            double newW = Math.Max(24, Math.Min(CanvasRes * 4, _drawW * factor));
            double newH = Math.Max(24, Math.Min(CanvasRes * 4, _drawH * factor));
            _drawX -= (newW - _drawW) / 2.0;
            _drawY -= (newH - _drawH) / 2.0;
            _drawW = newW;
            _drawH = newH;
            RenderCompositeCanvas();
        }

        private void RotateActiveLayer()
        {
            if (_activeLayer == null) return;
            double cx = _drawX + _drawW / 2.0;
            double cy = _drawY + _drawH / 2.0;
            Bitmap rotated = ImageProcessor.RotateImage(_activeLayer, 90);
            _activeLayer.Dispose();
            _activeLayer = rotated;

            double oldW = _drawW;
            _drawW = _drawH;
            _drawH = oldW;
            _drawX = cx - _drawW / 2.0;
            _drawY = cy - _drawH / 2.0;
            RenderCompositeCanvas();
        }

        private void PicCanvas_MouseDown(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && _activeLayer != null)
            {
                _isDragging = true;
                _lastMousePos = e.Location;
            }
        }

        private void PicCanvas_MouseMove(object sender, MouseEventArgs e)
        {
            if (!_isDragging || _activeLayer == null) return;
            double scaleX = (double)ActiveCanvasW / Math.Max(1, _picCanvas.Width);
            double scaleY = (double)ActiveCanvasH / Math.Max(1, _picCanvas.Height);
            double dx = (e.X - _lastMousePos.X) * scaleX;
            double dy = (e.Y - _lastMousePos.Y) * scaleY;
            if (Math.Abs(dx) >= 2 || Math.Abs(dy) >= 2)
            {
                _drawX += dx;
                _drawY += dy;
                _lastMousePos = e.Location;
                RenderCompositeCanvas();
            }
        }

        private void PicCanvas_MouseUp(object sender, MouseEventArgs e)
        {
            _isDragging = false;
        }

        private void PicCanvas_MouseWheel(object sender, MouseEventArgs e)
        {
            if (_activeLayer == null) return;
            ScaleActiveLayer(e.Delta > 0 ? 1.08 : (1.0 / 1.08));
        }

        private void FormMain_DragEnter(object sender, DragEventArgs e)
        {
            if (e.Data.GetDataPresent(DataFormats.FileDrop)) e.Effect = DragDropEffects.Copy;
        }

        private void FormMain_DragDrop(object sender, DragEventArgs e)
        {
            string[] files = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (files != null && files.Length > 0) AddLayerFromFile(files[0]);
        }

        private Bitmap ExtractEditablePrintBitmap()
        {
            if (_composedCanvas == null) return null;
            Bitmap cropped;
            if (_settings.CupType == 5)
            {
                cropped = new Bitmap(_composedCanvas);
            }
            else
            {
                int margin = (CanvasRes - EditAreaRes) / 2;
                cropped = ImageProcessor.CropRect(_composedCanvas, margin, margin, EditAreaRes, EditAreaRes);
            }
            if (_settings.ColorType == 1)
            {
                Bitmap coffee = ImageProcessor.ApplyCoffeeColorFilter(cropped);
                cropped.Dispose();
                return coffee;
            }
            return cropped;
        }

        // ==================== GALERÍAS LOCALES ====================

        private void LoadAllGalleries()
        {
            LoadMaterialsGallery();
            LoadUploadsGallery();
            LoadPhrasesGallery();
            LoadTemplatesGallery();
        }

        private void LoadGalleryFromFolder(string folder, ListView lv, ImageList il, List<string> pathList, bool newestFirst)
        {
            lv.BeginUpdate();
            try
            {
                lv.Items.Clear();
                il.Images.Clear();
                pathList.Clear();

                if (!Directory.Exists(folder)) return;
                List<string> files = new List<string>();
                string[] exts = new string[] { "*.png", "*.jpg", "*.jpeg", "*.bmp", "*.gif" };
                for (int i = 0; i < exts.Length; i++)
                {
                    files.AddRange(Directory.GetFiles(folder, exts[i]));
                }

                if (newestFirst)
                {
                    files.Sort(delegate(string a, string b)
                    {
                        return File.GetLastWriteTimeUtc(b).CompareTo(File.GetLastWriteTimeUtc(a));
                    });
                }
                else
                {
                    files.Sort(StringComparer.OrdinalIgnoreCase);
                }

                int idx = 0;
                for (int i = 0; i < files.Count; i++)
                {
                    try
                    {
                        using (Bitmap bmp = ImageProcessor.LoadBitmapUnlocked(files[i]))
                        using (Bitmap thumb = ImageProcessor.ResizeImage(bmp, 100, 100))
                        {
                            il.Images.Add(new Bitmap(thumb));
                            string name = Path.GetFileNameWithoutExtension(files[i]);
                            if (name.Length > 18) name = name.Substring(0, 16) + "..";
                            ListViewItem item = new ListViewItem(name, idx);
                            lv.Items.Add(item);
                            pathList.Add(files[i]);
                            idx++;
                        }
                    }
                    catch { }
                }
            }
            finally
            {
                lv.EndUpdate();
            }
        }

        private void LoadMaterialsGallery()
        {
            LoadGalleryFromFolder(AppSettings.MaterialsDir, _lvMaterials, _ilMaterials, _pathsMaterials, false);
        }

        private void LoadUploadsGallery()
        {
            LoadGalleryFromFolder(AppSettings.UploadsDir, _lvUploads, _ilUploads, _pathsUploads, true);
        }

        private void LoadTemplatesGallery()
        {
            LoadGalleryFromFolder(AppSettings.TemplatesDir, _lvTemplates, _ilTemplates, _pathsTemplates, false);
        }

        private void LoadPhrasesGallery()
        {
            LoadGalleryFromFolder(AppSettings.PhrasesDir, _lvPhrases, _ilPhrases, _pathsPhrases, false);
            _dgvPhrases.Rows.Clear();
            if (File.Exists(AppSettings.PhrasesFilePath))
            {
                string[] lines = File.ReadAllLines(AppSettings.PhrasesFilePath, Encoding.UTF8);
                int n = 1;
                for (int i = 0; i < lines.Length; i++)
                {
                    string t = lines[i].Trim();
                    if (string.IsNullOrEmpty(t)) continue;
                    _dgvPhrases.Rows.Add(n.ToString(), t);
                    n++;
                }
            }
        }

        private void OnGalleryItemSelected(ListView lv, List<string> paths, bool isTemplate)
        {
            if (lv.SelectedIndices.Count == 0) return;
            int idx = lv.SelectedIndices[0];
            if (idx < 0 || idx >= paths.Count) return;
            AddLayerFromFile(paths[idx]);
        }

        private void ImportImagesToFolder(string targetFolder, Action onDone)
        {
            using (OpenFileDialog ofd = new OpenFileDialog())
            {
                ofd.Title = "Seleccionar Imágenes";
                ofd.Filter = "Imágenes|*.png;*.jpg;*.jpeg;*.bmp;*.gif";
                ofd.Multiselect = true;
                if (ofd.ShowDialog(this) == DialogResult.OK)
                {
                    foreach (string src in ofd.FileNames)
                    {
                        try
                        {
                            string destName = Path.GetFileName(src);
                            string dest = Path.Combine(targetFolder, destName);
                            if (File.Exists(dest))
                            {
                                dest = Path.Combine(targetFolder,
                                    Path.GetFileNameWithoutExtension(src) + "_" + DateTime.Now.ToString("HHmmss") + Path.GetExtension(src));
                            }
                            File.Copy(src, dest, false);
                        }
                        catch { }
                    }
                    if (onDone != null) onDone();
                }
            }
        }

        private void LoadImageDirectFromPc()
        {
            using (OpenFileDialog ofd = new OpenFileDialog())
            {
                ofd.Title = "Elegir Foto desde la PC";
                ofd.Filter = "Imágenes|*.png;*.jpg;*.jpeg;*.bmp;*.gif";
                if (ofd.ShowDialog(this) == DialogResult.OK)
                {
                    AddLayerFromFile(ofd.FileName);
                }
            }
        }

        private void OpenFolder(string path)
        {
            try
            {
                Directory.CreateDirectory(path);
                Process.Start("explorer.exe", path);
            }
            catch { }
        }

        // ==================== FRASES Y TEXTO ====================

        private void BtnRandomPhrase_Click(object sender, EventArgs e)
        {
            if (_pathsPhrases.Count == 0) return;
            Random rng = new Random();
            int idx = rng.Next(0, _pathsPhrases.Count);
            _lvPhrases.Items[idx].Selected = true;
            _lvPhrases.EnsureVisible(idx);
            AddLayerFromFile(_pathsPhrases[idx]);
        }

        private void BtnAddPhrase_Click(object sender, EventArgs e)
        {
            string input = ShowSimpleInputBox("Nueva Frase", "Escribí la nueva dedicatoria o frase:");
            if (string.IsNullOrEmpty(input)) return;
            File.AppendAllText(AppSettings.PhrasesFilePath, Environment.NewLine + input.Trim(), Encoding.UTF8);
            string cardPath = Path.Combine(AppSettings.PhrasesDir, "frase_" + DateTime.Now.ToString("yyyyMMddHHmmss") + ".png");
            StarterAssets.SavePhraseCard(cardPath, Color.FromArgb(255, 247, 237), Color.FromArgb(154, 52, 18), input.Trim());
            LoadPhrasesGallery();
        }

        private string ShowSimpleInputBox(string title, string prompt)
        {
            using (Form dlg = new Form())
            {
                dlg.Text = title;
                dlg.Size = new Size(400, 170);
                dlg.StartPosition = FormStartPosition.CenterParent;
                dlg.FormBorderStyle = FormBorderStyle.FixedDialog;
                dlg.MaximizeBox = false;
                dlg.MinimizeBox = false;

                Label lbl = new Label() { Text = prompt, Location = new Point(16, 16), Size = new Size(350, 22) };
                TextBox tb = new TextBox() { Location = new Point(16, 44), Size = new Size(350, 26), Font = new Font("Segoe UI", 10f) };
                Button ok = new Button() { Text = "Agregar", DialogResult = DialogResult.OK, Location = new Point(206, 86), Size = new Size(80, 32) };
                Button cancel = new Button() { Text = "Cancelar", DialogResult = DialogResult.Cancel, Location = new Point(292, 86), Size = new Size(74, 32) };
                dlg.Controls.AddRange(new Control[] { lbl, tb, ok, cancel });
                dlg.AcceptButton = ok;
                dlg.CancelButton = cancel;
                return dlg.ShowDialog(this) == DialogResult.OK ? tb.Text.Trim() : null;
            }
        }

        private void BtnGenerateText_Click(object sender, EventArgs e)
        {
            string txt = (_txtInputText.Text ?? "").Trim();
            if (string.IsNullOrEmpty(txt))
            {
                MessageBox.Show("Por favor escribí un texto primero.", "Información", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            string fontName = _cboxFontName.SelectedItem != null ? _cboxFontName.SelectedItem.ToString() : "Segoe UI";
            bool vertical = (_cboxFontDir.SelectedIndex == 1);
            float fontSize = 72f;
            float.TryParse(_cboxFontSize.SelectedItem != null ? _cboxFontSize.SelectedItem.ToString() : "72", out fontSize);

            Bitmap textImg = ImageProcessor.RenderTextImage(txt, fontName, _textColor, vertical, fontSize);
            AddLayerFromBitmap(textImg);
        }

        // ==================== GUARDAR, CONFIGURACIÓN E IMPRESIÓN ====================

        private void BtnSave_Click(object sender, EventArgs e)
        {
            if (!_hasImage)
            {
                MessageBox.Show("Todavía no seleccionaste ninguna imagen.", "Guardar Imagen", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            try
            {
                AppSettings.EnsureDirectories();
                using (Bitmap raw = ExtractEditablePrintBitmap())
                using (Bitmap finalImg = (_settings.CupType == 4 || _settings.CupType == 5) ? new Bitmap(raw) : ImageProcessor.CutCircle(raw, EditAreaRes))
                {
                    string fileName = DateTime.Now.ToString("yyyyMMddHHmmss") + ".png";
                    string fullPath = Path.Combine(AppSettings.SavedDir, fileName);
                    finalImg.Save(fullPath, ImageFormat.Png);
                    MessageBox.Show("Imagen guardada con éxito en:\n" + fullPath, "Guardar Imagen", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error al guardar: " + ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void BtnSetting_Click(object sender, EventArgs e)
        {
            int prevMode = _settings.CupType;
            using (FormSetting dlg = new FormSetting(_settings))
            {
                if (dlg.ShowDialog(this) == DialogResult.OK)
                {
                    _settings = dlg.UpdatedSettings;
                    UpdateHeaderStatus();
                    LayoutResponsiveControls();
                    RebuildMaskOverlay();
                    if ((prevMode == 5) != (_settings.CupType == 5))
                    {
                        InitCanvasBlank();
                    }
                    else if (_hasImage)
                    {
                        RenderCompositeCanvas();
                    }
                }
            }
        }

        private void BtnPrint_Click(object sender, EventArgs e)
        {
            if (_isPrinting)
            {
                MessageBox.Show("Ya hay una impresión en curso. Esperá a que finalice.", "Información", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            // Modos multi-bandeja: 2 (4 Tazas), 3 (9 Tazas), 6 (12 Huecos), 7 (40 Huecos)
            if (_settings.CupType == 2 || _settings.CupType == 3 || _settings.CupType == 6 || _settings.CupType == 7)
            {
                Bitmap currentEdit = _hasImage ? ExtractEditablePrintBitmap() : null;
                Bitmap[] existing = GetSlotArrayForCurrentMode();
                using (FormTrayComposer composer = new FormTrayComposer(_settings.CupType, currentEdit, existing))
                {
                    if (currentEdit != null) currentEdit.Dispose();
                    if (composer.ShowDialog(this) == DialogResult.OK)
                    {
                        SaveSlotArrayForCurrentMode(composer.ResultSlots);
                        PrintJobData job = new PrintJobData();
                        job.CupType = _settings.CupType;
                        job.SlotImages = CloneBitmapArray(composer.ResultSlots);
                        StartElevatorAndPrintFlow(job);
                    }
                }
                return;
            }

            // Modos individuales: 1 (1 Torta/Taza), 4 (Cuadrada), 5 (Hoja A4)
            if (!_hasImage)
            {
                MessageBox.Show("Todavía no seleccionaste ninguna imagen para imprimir.", "Imprimir", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            PrintJobData singleJob = new PrintJobData();
            singleJob.CupType = _settings.CupType;
            singleJob.SingleImage = ExtractEditablePrintBitmap();
            StartElevatorAndPrintFlow(singleJob);
        }

        private Bitmap[] GetSlotArrayForCurrentMode()
        {
            if (_settings.CupType == 2) return _traySlots4;
            if (_settings.CupType == 3) return _traySlots9;
            if (_settings.CupType == 6) return _traySlots12;
            return _traySlots40;
        }

        private void SaveSlotArrayForCurrentMode(Bitmap[] src)
        {
            Bitmap[] dest = GetSlotArrayForCurrentMode();
            for (int i = 0; i < dest.Length; i++)
            {
                if (dest[i] != null) dest[i].Dispose();
                dest[i] = (i < src.Length && src[i] != null) ? new Bitmap(src[i]) : null;
            }
        }

        private static Bitmap[] CloneBitmapArray(Bitmap[] arr)
        {
            if (arr == null) return null;
            Bitmap[] copy = new Bitmap[arr.Length];
            for (int i = 0; i < arr.Length; i++)
            {
                if (arr[i] != null) copy[i] = new Bitmap(arr[i]);
            }
            return copy;
        }

        private static void DisposePrintJob(PrintJobData job)
        {
            if (job == null) return;
            if (job.SingleImage != null) job.SingleImage.Dispose();
            if (job.SlotImages != null)
            {
                for (int i = 0; i < job.SlotImages.Length; i++)
                {
                    if (job.SlotImages[i] != null) job.SlotImages[i].Dispose();
                }
            }
        }

        /// <summary>
        /// Flujo exacto de PrePrint + Elevador COM + Impresión HP DeskJet 1110.
        /// </summary>
        private void StartElevatorAndPrintFlow(PrintJobData job)
        {
            if (string.IsNullOrEmpty(_settings.ComPort))
            {
                // Sin COM configurado: confirmar elevación manual igual que CupSHOW
                DialogResult dr = MessageBox.Show(
                    "Por favor verificá que la bandeja/torta esté elevada y confirmá la impresión.\n\nImpresora: " + _settings.PrinterName,
                    "Confirmar Impresión", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                if (dr == DialogResult.Yes)
                {
                    ExecutePrintSafe(job);
                }
                else
                {
                    DisposePrintJob(job);
                }
                return;
            }

            // Con puerto COM: elevar automáticamente en hilo secundario para no congelar la interfaz
            _isPrinting = true;
            _btnPrint.Enabled = false;
            _btnPrint.Text = "⏳\r\nElevando...";

            AppSettings snapSettings = _settings.Clone();
            ThreadPool.QueueUserWorkItem(delegate
            {
                ElevatorResult res = ElevatorController.EnsurePlatformRaised(snapSettings.ComPort);
                this.BeginInvoke(new Action(delegate
                {
                    try
                    {
                        if (res.Status == ElevatorCheckStatus.ReadyToPrint)
                        {
                            ExecutePrintSafe(job);
                        }
                        else if (res.Status == ElevatorCheckStatus.BusyPrinting)
                        {
                            DisposePrintJob(job);
                            MessageBox.Show("La máquina está imprimiendo en este momento. Intentá nuevamente en unos segundos.", "Información", MessageBoxButtons.OK, MessageBoxIcon.Information);
                        }
                        else if (res.Status == ElevatorCheckStatus.BusyWorking)
                        {
                            DisposePrintJob(job);
                            MessageBox.Show("El equipo está trabajando. Intentá nuevamente en unos segundos.", "Información", MessageBoxButtons.OK, MessageBoxIcon.Information);
                        }
                        else
                        {
                            DialogResult confirm = MessageBox.Show(
                                res.Message + "\n\n¿Confirmás que la bandeja ya está elevada para enviar la impresión?",
                                "Confirmar Elevación", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                            if (confirm == DialogResult.Yes)
                            {
                                ExecutePrintSafe(job);
                            }
                            else
                            {
                                DisposePrintJob(job);
                            }
                        }
                    }
                    finally
                    {
                        _isPrinting = false;
                        _btnPrint.Enabled = true;
                        _btnPrint.Text = "🖨\r\nImprimir";
                    }
                }));
            });
        }

        private void ExecutePrintSafe(PrintJobData job)
        {
            try
            {
                PrinterEngine.ExecutePrint(_settings, job);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error al imprimir en " + _settings.PrinterName + ":\n" + ex.Message,
                    "Error de Impresión", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                DisposePrintJob(job);
            }
        }
    }
}
