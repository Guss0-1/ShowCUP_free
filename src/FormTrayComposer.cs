using System;
using System.Drawing;
using System.Windows.Forms;

namespace CupShowLibre
{
    /// <summary>
    /// Compositor multi-bandeja unificado para los modos:
    /// - Modo 2: 4 Tazas (2x2)
    /// - Modo 3: 9 Tazas (3x3)
    /// - Modo 6: 12 Huecos (3x4)
    /// - Modo 7: 40 Huecos (5 columnas x 8 filas, asignación por fila igual que CupSHOW)
    /// </summary>
    public class FormTrayComposer : Form
    {
        private int _cupType;
        private Bitmap _currentEditorImage;
        private Bitmap[] _slots;
        private PictureBox[][] _slotBoxes;
        private int _logicalSlotCount;

        public Bitmap[] ResultSlots { get { return _slots; } }

        public FormTrayComposer(int cupType, Bitmap currentEditorImage, Bitmap[] existingSlots)
        {
            _cupType = cupType;
            _currentEditorImage = currentEditorImage;

            if (cupType == 2) _logicalSlotCount = 4;
            else if (cupType == 3) _logicalSlotCount = 9;
            else if (cupType == 6) _logicalSlotCount = 12;
            else _logicalSlotCount = 8; // 8 filas x 5 columnas = 40 huecos

            _slots = new Bitmap[_logicalSlotCount];
            if (existingSlots != null)
            {
                for (int i = 0; i < Math.Min(existingSlots.Length, _logicalSlotCount); i++)
                {
                    if (existingSlots[i] != null) _slots[i] = new Bitmap(existingSlots[i]);
                }
            }

            BuildUi();
            RefreshPreviews();
        }

        private void BuildUi()
        {
            string modeName = AppSettings.GetModeDisplayName(_cupType);
            this.Text = "Selección de Bandeja - " + modeName;
            this.StartPosition = FormStartPosition.CenterParent;
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.BackColor = Color.FromArgb(248, 246, 242);

            if (_cupType == 2) this.Size = new Size(560, 580);
            else if (_cupType == 3) this.Size = new Size(640, 640);
            else if (_cupType == 6) this.Size = new Size(640, 720);
            else this.Size = new Size(700, 740);

            Panel header = new Panel();
            header.Dock = DockStyle.Top;
            header.Height = 46;
            header.BackColor = Color.FromArgb(24, 24, 27);

            Label lblTitle = new Label();
            lblTitle.Text = "Posiciones de Impresión - " + modeName;
            lblTitle.ForeColor = Color.Gold;
            lblTitle.Font = new Font("Segoe UI", 12f, FontStyle.Bold);
            lblTitle.Dock = DockStyle.Fill;
            lblTitle.TextAlign = ContentAlignment.MiddleCenter;
            header.Controls.Add(lblTitle);

            Label lblHint = new Label();
            lblHint.Dock = DockStyle.Top;
            lblHint.Height = 32;
            lblHint.TextAlign = ContentAlignment.MiddleCenter;
            lblHint.Font = new Font("Segoe UI", 9.5f);
            lblHint.ForeColor = Color.FromArgb(75, 75, 75);
            lblHint.Text = (_cupType == 7)
                ? "Hacé clic en una fila (1 a 8) para asignar el diseño actual a los 5 huecos de esa fila."
                : "Hacé clic en cada posición para colocar el diseño actual del editor (o usá 'Llenar Todos').";

            Panel gridPanel = new Panel();
            gridPanel.Dock = DockStyle.Fill;
            gridPanel.AutoScroll = true;
            gridPanel.Padding = new Padding(16);

            if (_cupType == 7)
            {
                Build40HoleGrid(gridPanel);
            }
            else
            {
                int cols = (_cupType == 2) ? 2 : 3;
                int rows = (_cupType == 2) ? 2 : ((_cupType == 3) ? 3 : 4);
                BuildStandardGrid(gridPanel, rows, cols);
            }

            Panel footer = new Panel();
            footer.Dock = DockStyle.Bottom;
            footer.Height = 62;
            footer.BackColor = Color.FromArgb(235, 232, 226);

            Button btnFillAll = CreateActionBtn("Llenar Todos", Color.FromArgb(37, 99, 235), 18, 12, 125);
            btnFillAll.Click += delegate
            {
                if (_currentEditorImage == null)
                {
                    MessageBox.Show("Primero seleccioná una imagen en el editor.", "Información", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                for (int i = 0; i < _logicalSlotCount; i++)
                {
                    AssignSlot(i);
                }
            };

            Button btnClearAll = CreateActionBtn("Vaciar Todos", Color.FromArgb(107, 114, 128), 152, 12, 120);
            btnClearAll.Click += delegate
            {
                for (int i = 0; i < _logicalSlotCount; i++) ClearSlot(i);
            };

            Button btnConfirm = CreateActionBtn("Confirmar e Imprimir", Color.FromArgb(22, 163, 74), this.ClientSize.Width - 305, 12, 175);
            btnConfirm.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnConfirm.Click += delegate
            {
                bool any = false;
                for (int i = 0; i < _logicalSlotCount; i++)
                {
                    if (_slots[i] != null) { any = true; break; }
                }
                if (!any)
                {
                    MessageBox.Show("Asigná al menos una posición antes de imprimir.", "Información", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                this.DialogResult = DialogResult.OK;
                this.Close();
            };

            Button btnCancel = CreateActionBtn("Cancelar", Color.FromArgb(220, 38, 38), this.ClientSize.Width - 120, 12, 102);
            btnCancel.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnCancel.Click += delegate
            {
                this.DialogResult = DialogResult.Cancel;
                this.Close();
            };

            footer.Controls.Add(btnFillAll);
            footer.Controls.Add(btnClearAll);
            footer.Controls.Add(btnConfirm);
            footer.Controls.Add(btnCancel);

            this.Controls.Add(gridPanel);
            this.Controls.Add(lblHint);
            this.Controls.Add(header);
            this.Controls.Add(footer);
        }

        private Button CreateActionBtn(string text, Color bg, int x, int y, int w)
        {
            Button b = new Button();
            b.Text = text;
            b.BackColor = bg;
            b.ForeColor = Color.White;
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderSize = 0;
            b.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
            b.Location = new Point(x, y);
            b.Size = new Size(w, 38);
            b.Cursor = Cursors.Hand;
            return b;
        }

        private void BuildStandardGrid(Panel container, int rows, int cols)
        {
            _slotBoxes = new PictureBox[_logicalSlotCount][];
            int cellW = (_cupType == 2) ? 230 : 185;
            int cellH = (_cupType == 2) ? 200 : ((_cupType == 3) ? 160 : 135);
            int imgSize = (_cupType == 2) ? 140 : ((_cupType == 3) ? 105 : 88);
            int startX = Math.Max(15, (this.ClientSize.Width - cols * cellW) / 2);

            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < cols; c++)
                {
                    int idx = r * cols + c;
                    Panel card = new Panel();
                    card.Location = new Point(startX + c * cellW, 12 + r * cellH);
                    card.Size = new Size(cellW - 14, cellH - 10);
                    card.BackColor = Color.White;
                    card.BorderStyle = BorderStyle.FixedSingle;

                    PictureBox pb = new PictureBox();
                    pb.Location = new Point((card.Width - imgSize) / 2, 8);
                    pb.Size = new Size(imgSize, imgSize);
                    pb.SizeMode = PictureBoxSizeMode.Zoom;
                    pb.BackColor = Color.FromArgb(243, 244, 246);
                    pb.Cursor = Cursors.Hand;
                    int captured = idx;
                    pb.Click += delegate { AssignSlot(captured); };

                    Button btnAssign = new Button();
                    btnAssign.Text = "Colocar #" + (idx + 1);
                    btnAssign.Location = new Point(8, card.Height - 32);
                    btnAssign.Size = new Size((card.Width - 22) / 2 + 12, 26);
                    btnAssign.FlatStyle = FlatStyle.Flat;
                    btnAssign.BackColor = Color.FromArgb(245, 158, 11);
                    btnAssign.ForeColor = Color.White;
                    btnAssign.Font = new Font("Segoe UI", 8f, FontStyle.Bold);
                    btnAssign.Click += delegate { AssignSlot(captured); };

                    Button btnDel = new Button();
                    btnDel.Text = "Borrar";
                    btnDel.Location = new Point(btnAssign.Right + 6, card.Height - 32);
                    btnDel.Size = new Size(card.Width - btnAssign.Right - 14, 26);
                    btnDel.FlatStyle = FlatStyle.Flat;
                    btnDel.BackColor = Color.FromArgb(239, 68, 68);
                    btnDel.ForeColor = Color.White;
                    btnDel.Font = new Font("Segoe UI", 8f, FontStyle.Bold);
                    btnDel.Click += delegate { ClearSlot(captured); };

                    card.Controls.Add(pb);
                    card.Controls.Add(btnAssign);
                    card.Controls.Add(btnDel);
                    container.Controls.Add(card);

                    _slotBoxes[idx] = new PictureBox[] { pb };
                }
            }
        }

        private void Build40HoleGrid(Panel container)
        {
            _slotBoxes = new PictureBox[8][];
            int rowH = 68;
            for (int r = 0; r < 8; r++)
            {
                int rowIdx = r;
                Panel rowPanel = new Panel();
                rowPanel.Location = new Point(16, 8 + r * rowH);
                rowPanel.Size = new Size(645, 62);
                rowPanel.BackColor = Color.White;
                rowPanel.BorderStyle = BorderStyle.FixedSingle;

                Button btnRow = new Button();
                btnRow.Text = "Fila " + (r + 1);
                btnRow.Location = new Point(8, 15);
                btnRow.Size = new Size(76, 32);
                btnRow.FlatStyle = FlatStyle.Flat;
                btnRow.BackColor = Color.FromArgb(245, 158, 11);
                btnRow.ForeColor = Color.White;
                btnRow.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
                btnRow.Click += delegate { AssignSlot(rowIdx); };
                rowPanel.Controls.Add(btnRow);

                PictureBox[] boxes = new PictureBox[5];
                for (int c = 0; c < 5; c++)
                {
                    PictureBox pb = new PictureBox();
                    pb.Location = new Point(98 + c * 90, 5);
                    pb.Size = new Size(52, 52);
                    pb.SizeMode = PictureBoxSizeMode.Zoom;
                    pb.BackColor = Color.FromArgb(243, 244, 246);
                    pb.BorderStyle = BorderStyle.FixedSingle;
                    pb.Cursor = Cursors.Hand;
                    pb.Click += delegate { AssignSlot(rowIdx); };
                    rowPanel.Controls.Add(pb);
                    boxes[c] = pb;
                }
                _slotBoxes[r] = boxes;

                Button btnDel = new Button();
                btnDel.Text = "Borrar";
                btnDel.Location = new Point(558, 15);
                btnDel.Size = new Size(76, 32);
                btnDel.FlatStyle = FlatStyle.Flat;
                btnDel.BackColor = Color.FromArgb(239, 68, 68);
                btnDel.ForeColor = Color.White;
                btnDel.Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
                btnDel.Click += delegate { ClearSlot(rowIdx); };
                rowPanel.Controls.Add(btnDel);

                container.Controls.Add(rowPanel);
            }
        }

        private void AssignSlot(int index)
        {
            if (_currentEditorImage == null)
            {
                MessageBox.Show("Primero seleccioná o creá una imagen en el editor principal.", "Información", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (_slots[index] != null) _slots[index].Dispose();
            _slots[index] = new Bitmap(_currentEditorImage);
            UpdateSlotPreview(index);
        }

        private void ClearSlot(int index)
        {
            if (_slots[index] != null)
            {
                _slots[index].Dispose();
                _slots[index] = null;
            }
            UpdateSlotPreview(index);
        }

        private void RefreshPreviews()
        {
            for (int i = 0; i < _logicalSlotCount; i++) UpdateSlotPreview(i);
        }

        private void UpdateSlotPreview(int index)
        {
            if (_slotBoxes == null || index < 0 || index >= _slotBoxes.Length) return;
            Bitmap thumb = null;
            if (_slots[index] != null)
            {
                thumb = ImageProcessor.CutCircle(_slots[index], 120);
            }
            for (int j = 0; j < _slotBoxes[index].Length; j++)
            {
                PictureBox pb = _slotBoxes[index][j];
                Image old = pb.Image;
                pb.Image = (thumb != null) ? new Bitmap(thumb) : null;
                if (old != null) old.Dispose();
            }
            if (thumb != null) thumb.Dispose();
        }
    }
}
