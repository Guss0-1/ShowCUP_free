using System;
using System.Drawing;
using System.Windows.Forms;

namespace CupShowLibre
{
    public class FormQRCode : Form
    {
        private LocalUploadServer _server;
        private PictureBox _picQr;
        private Label _lblUrl;
        private Label _lblStatus;
        private Action _onTokenRotated;

        public FormQRCode(LocalUploadServer server, Action onTokenRotated)
        {
            _server = server;
            _onTokenRotated = onTokenRotated;
            BuildUi();
            RefreshQr();
        }

        private void BuildUi()
        {
            this.Text = "Código QR - Envío de Fotos por Wi-Fi";
            this.Size = new Size(460, 560);
            this.StartPosition = FormStartPosition.CenterParent;
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.BackColor = Color.White;

            Panel header = new Panel();
            header.Dock = DockStyle.Top;
            header.Height = 48;
            header.BackColor = Color.FromArgb(24, 24, 27);
            Label lblTitle = new Label();
            lblTitle.Text = "Escanear Código QR desde el Celular";
            lblTitle.ForeColor = Color.Gold;
            lblTitle.Font = new Font("Segoe UI", 12f, FontStyle.Bold);
            lblTitle.Dock = DockStyle.Fill;
            lblTitle.TextAlign = ContentAlignment.MiddleCenter;
            header.Controls.Add(lblTitle);

            Label lblHint = new Label();
            lblHint.Text = "Conectá tu celular al mismo Wi-Fi que esta PC y escaneá el código para enviar tu foto gratis:";
            lblHint.Font = new Font("Segoe UI", 9.5f);
            lblHint.ForeColor = Color.FromArgb(60, 60, 60);
            lblHint.Location = new Point(24, 58);
            lblHint.Size = new Size(400, 38);
            lblHint.TextAlign = ContentAlignment.MiddleCenter;

            _picQr = new PictureBox();
            _picQr.Location = new Point(75, 102);
            _picQr.Size = new Size(300, 300);
            _picQr.SizeMode = PictureBoxSizeMode.Zoom;
            _picQr.BorderStyle = BorderStyle.FixedSingle;

            _lblUrl = new Label();
            _lblUrl.Location = new Point(20, 410);
            _lblUrl.Size = new Size(408, 24);
            _lblUrl.Font = new Font("Consolas", 9f, FontStyle.Bold);
            _lblUrl.ForeColor = Color.FromArgb(30, 64, 175);
            _lblUrl.TextAlign = ContentAlignment.MiddleCenter;

            _lblStatus = new Label();
            _lblStatus.Location = new Point(20, 436);
            _lblStatus.Size = new Size(408, 22);
            _lblStatus.Font = new Font("Segoe UI", 8.5f);
            _lblStatus.ForeColor = Color.ForestGreen;
            _lblStatus.TextAlign = ContentAlignment.MiddleCenter;

            Button btnCopy = new Button();
            btnCopy.Text = "Copiar Enlace";
            btnCopy.Location = new Point(35, 468);
            btnCopy.Size = new Size(120, 36);
            btnCopy.FlatStyle = FlatStyle.Flat;
            btnCopy.BackColor = Color.FromArgb(245, 158, 11);
            btnCopy.ForeColor = Color.White;
            btnCopy.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
            btnCopy.Click += delegate
            {
                if (_server != null)
                {
                    Clipboard.SetText(_server.CurrentUploadUrl);
                    _lblStatus.Text = "Enlace copiado al portapapeles.";
                }
            };

            Button btnRotate = new Button();
            btnRotate.Text = "Renovar Código";
            btnRotate.Location = new Point(165, 468);
            btnRotate.Size = new Size(135, 36);
            btnRotate.FlatStyle = FlatStyle.Flat;
            btnRotate.BackColor = Color.FromArgb(55, 65, 81);
            btnRotate.ForeColor = Color.White;
            btnRotate.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
            btnRotate.Click += delegate
            {
                if (_server != null)
                {
                    _server.RotateToken();
                    RefreshQr();
                    if (_onTokenRotated != null) _onTokenRotated();
                    _lblStatus.Text = "Nuevo código de seguridad generado.";
                }
            };

            Button btnClose = new Button();
            btnClose.Text = "Cerrar";
            btnClose.Location = new Point(310, 468);
            btnClose.Size = new Size(105, 36);
            btnClose.FlatStyle = FlatStyle.Flat;
            btnClose.BackColor = Color.FromArgb(220, 38, 38);
            btnClose.ForeColor = Color.White;
            btnClose.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
            btnClose.Click += delegate { this.Close(); };

            this.Controls.Add(header);
            this.Controls.Add(lblHint);
            this.Controls.Add(_picQr);
            this.Controls.Add(_lblUrl);
            this.Controls.Add(_lblStatus);
            this.Controls.Add(btnCopy);
            this.Controls.Add(btnRotate);
            this.Controls.Add(btnClose);
        }

        private void RefreshQr()
        {
            if (_server == null || !_server.IsRunning)
            {
                _lblUrl.Text = "Servidor local detenido";
                _lblStatus.ForeColor = Color.Red;
                _lblStatus.Text = "No se pudo iniciar el servidor Wi-Fi local.";
                return;
            }
            string url = _server.CurrentUploadUrl;
            _lblUrl.Text = url;
            _lblStatus.ForeColor = Color.ForestGreen;
            _lblStatus.Text = "Servidor Wi-Fi local activo (100% gratuito, sin internet).";
            Image old = _picQr.Image;
            _picQr.Image = QrEncoder.GenerateBitmap(url, 300);
            if (old != null) old.Dispose();
        }
    }
}
