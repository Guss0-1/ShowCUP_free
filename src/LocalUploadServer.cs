using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace CupShowLibre
{
    /// <summary>
    /// Servidor HTTP local Wi-Fi (basado en TcpListener, NO requiere permisos de Administrador)
    /// para que clientes escaneen el QR y suban fotos gratis desde su celular sin nube de pago.
    /// Incluye endurecimiento de seguridad: token rotativo, validación de magic bytes, límite 10MB,
    /// re-codificación limpia (elimina EXIF/payloads) y rate-limiting por IP.
    /// </summary>
    public class LocalUploadServer : IDisposable
    {
        private const int MaxBodyBytes = 10 * 1024 * 1024; // 10 MB
        private const int MaxHeaderBytes = 16 * 1024;      // 16 KB
        private const int MaxUploadsPerMinutePerIp = 20;

        private TcpListener _listener;
        private Thread _acceptThread;
        private volatile bool _running;
        private int _port;
        private string _token;
        private readonly object _rateLock = new object();
        private readonly Dictionary<string, List<DateTime>> _ipRate = new Dictionary<string, List<DateTime>>();

        public event Action<string, string> OnPhotoUploaded;

        public int Port { get { return _port; } }
        public string SessionToken { get { return _token; } }
        public bool IsRunning { get { return _running; } }

        public string CurrentUploadUrl
        {
            get
            {
                string ip = GetLocalLanIp();
                return string.Format("http://{0}:{1}/subir?t={2}", ip, _port, _token);
            }
        }

        public LocalUploadServer(int port)
        {
            _port = (port >= 1024 && port <= 65535) ? port : 8787;
            _token = GenerateToken();
        }

        public void RotateToken()
        {
            _token = GenerateToken();
        }

        private static string GenerateToken()
        {
            byte[] buf = new byte[6];
            using (RNGCryptoServiceProvider rng = new RNGCryptoServiceProvider())
            {
                rng.GetBytes(buf);
            }
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < buf.Length; i++) sb.Append(buf[i].ToString("x2"));
            return sb.ToString();
        }

        public static string GetLocalLanIp()
        {
            try
            {
                foreach (NetworkInterface ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != OperationalStatus.Up) continue;
                    if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                    if (ni.Description.IndexOf("Virtual", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        ni.Description.IndexOf("Hyper-V", StringComparison.OrdinalIgnoreCase) >= 0) continue;

                    IPInterfaceProperties props = ni.GetIPProperties();
                    foreach (UnicastIPAddressInformation addr in props.UnicastAddresses)
                    {
                        if (addr.Address.AddressFamily == AddressFamily.InterNetwork &&
                            !IPAddress.IsLoopback(addr.Address))
                        {
                            string s = addr.Address.ToString();
                            if (!s.StartsWith("169.254.")) return s;
                        }
                    }
                }
            }
            catch { }
            return "127.0.0.1";
        }

        public bool Start()
        {
            if (_running) return true;
            try
            {
                _listener = new TcpListener(IPAddress.Any, _port);
                _listener.Start();
                _running = true;
                _acceptThread = new Thread(AcceptLoop);
                _acceptThread.IsBackground = true;
                _acceptThread.Start();
                return true;
            }
            catch
            {
                // Intentar puerto alterno si el puerto está ocupado
                try
                {
                    _port = 0;
                    _listener = new TcpListener(IPAddress.Any, 0);
                    _listener.Start();
                    _port = ((IPEndPoint)_listener.LocalEndpoint).Port;
                    _running = true;
                    _acceptThread = new Thread(AcceptLoop);
                    _acceptThread.IsBackground = true;
                    _acceptThread.Start();
                    return true;
                }
                catch
                {
                    _running = false;
                    return false;
                }
            }
        }

        public void Stop()
        {
            _running = false;
            try { if (_listener != null) _listener.Stop(); } catch { }
        }

        public void Dispose()
        {
            Stop();
        }

        private void AcceptLoop()
        {
            while (_running)
            {
                try
                {
                    TcpClient client = _listener.AcceptTcpClient();
                    ThreadPool.QueueUserWorkItem(delegate { HandleClient(client); });
                }
                catch
                {
                    if (!_running) break;
                }
            }
        }

        private bool CheckRateLimit(string ip)
        {
            DateTime now = DateTime.UtcNow;
            DateTime cutoff = now.AddMinutes(-1);
            lock (_rateLock)
            {
                List<DateTime> list;
                if (!_ipRate.TryGetValue(ip, out list))
                {
                    list = new List<DateTime>();
                    _ipRate[ip] = list;
                }
                list.RemoveAll(delegate(DateTime d) { return d < cutoff; });
                if (list.Count >= MaxUploadsPerMinutePerIp) return false;
                list.Add(now);
                return true;
            }
        }

        private static bool ConstantTimeEquals(string a, string b)
        {
            if (a == null || b == null || a.Length != b.Length) return false;
            int diff = 0;
            for (int i = 0; i < a.Length; i++) diff |= (a[i] ^ b[i]);
            return diff == 0;
        }

        private void HandleClient(TcpClient client)
        {
            try
            {
                using (client)
                {
                    client.ReceiveTimeout = 12000;
                    client.SendTimeout = 12000;
                    string remoteIp = "unknown";
                    try { remoteIp = ((IPEndPoint)client.Client.RemoteEndPoint).Address.ToString(); } catch { }

                    using (NetworkStream stream = client.GetStream())
                    {
                        byte[] headerBuf;
                        byte[] leftover;
                        if (!ReadHeaders(stream, out headerBuf, out leftover))
                        {
                            SendResponse(stream, 400, "text/plain; charset=utf-8", "Solicitud inválida.");
                            return;
                        }

                        string headerText = Encoding.ASCII.GetString(headerBuf);
                        string[] lines = headerText.Split(new string[] { "\r\n" }, StringSplitOptions.None);
                        if (lines.Length == 0) return;

                        string[] reqParts = lines[0].Split(' ');
                        if (reqParts.Length < 2) return;
                        string method = reqParts[0].ToUpperInvariant();
                        string rawUrl = reqParts[1];

                        string path = rawUrl;
                        string query = "";
                        int qIdx = rawUrl.IndexOf('?');
                        if (qIdx >= 0)
                        {
                            path = rawUrl.Substring(0, qIdx);
                            query = rawUrl.Substring(qIdx + 1);
                        }

                        Dictionary<string, string> headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                        for (int i = 1; i < lines.Length; i++)
                        {
                            int colon = lines[i].IndexOf(':');
                            if (colon > 0)
                            {
                                string k = lines[i].Substring(0, colon).Trim();
                                string v = lines[i].Substring(colon + 1).Trim();
                                headers[k] = v;
                            }
                        }

                        string token = GetQueryParam(query, "t");
                        if (!ConstantTimeEquals(token, _token))
                        {
                            SendResponse(stream, 403, "text/html; charset=utf-8",
                                "<!DOCTYPE html><html><head><meta charset='utf-8'><meta name='viewport' content='width=device-width,initial-scale=1'></head>" +
                                "<body style='font-family:sans-serif;text-align:center;padding:40px'><h2>Código QR expirado o inválido</h2>" +
                                "<p>Por favor escaneá nuevamente el código QR en pantalla.</p></body></html>");
                            return;
                        }

                        if (method == "GET" && (path == "/" || path == "/subir"))
                        {
                            SendResponse(stream, 200, "text/html; charset=utf-8", BuildMobileUploadPage(_token));
                            return;
                        }

                        if (method == "POST" && path == "/api/subir")
                        {
                            if (!CheckRateLimit(remoteIp))
                            {
                                SendResponse(stream, 429, "application/json; charset=utf-8", "{\"ok\":false,\"error\":\"Demasiadas subidas. Esperá un minuto.\"}");
                                return;
                            }

                            int contentLength = 0;
                            string clStr;
                            if (headers.TryGetValue("Content-Length", out clStr))
                            {
                                int.TryParse(clStr, out contentLength);
                            }
                            if (contentLength <= 0 || contentLength > MaxBodyBytes)
                            {
                                SendResponse(stream, 413, "application/json; charset=utf-8", "{\"ok\":false,\"error\":\"Imagen demasiado grande (máximo 10 MB).\"}");
                                return;
                            }

                            byte[] body = ReadExactBody(stream, leftover, contentLength);
                            if (body == null)
                            {
                                SendResponse(stream, 400, "application/json; charset=utf-8", "{\"ok\":false,\"error\":\"Datos incompletos.\"}");
                                return;
                            }

                            string turno = SanitizeQueueNumber(GetQueryParam(query, "turno"));
                            string savedPath;
                            string errMsg;
                            if (!ValidateAndSaveImage(body, turno, out savedPath, out errMsg))
                            {
                                SendResponse(stream, 400, "application/json; charset=utf-8", "{\"ok\":false,\"error\":\"" + errMsg + "\"}");
                                return;
                            }

                            Action<string, string> cb = OnPhotoUploaded;
                            if (cb != null)
                            {
                                try { cb(savedPath, turno); } catch { }
                            }

                            SendResponse(stream, 200, "application/json; charset=utf-8", "{\"ok\":true,\"mensaje\":\"¡Foto enviada a la impresora!\"}");
                            return;
                        }

                        SendResponse(stream, 404, "text/plain; charset=utf-8", "No encontrado.");
                    }
                }
            }
            catch { }
        }

        private static bool ReadHeaders(NetworkStream stream, out byte[] headerBytes, out byte[] leftover)
        {
            headerBytes = null;
            leftover = new byte[0];
            using (MemoryStream ms = new MemoryStream())
            {
                byte[] buf = new byte[4096];
                while (ms.Length < MaxHeaderBytes)
                {
                    int r = stream.Read(buf, 0, buf.Length);
                    if (r <= 0) return false;
                    ms.Write(buf, 0, r);
                    byte[] arr = ms.ToArray();
                    int sep = FindHeaderEnd(arr);
                    if (sep >= 0)
                    {
                        headerBytes = new byte[sep];
                        Array.Copy(arr, 0, headerBytes, 0, sep);
                        int rem = arr.Length - (sep + 4);
                        leftover = new byte[rem];
                        if (rem > 0) Array.Copy(arr, sep + 4, leftover, 0, rem);
                        return true;
                    }
                }
            }
            return false;
        }

        private static int FindHeaderEnd(byte[] arr)
        {
            for (int i = 0; i <= arr.Length - 4; i++)
            {
                if (arr[i] == 13 && arr[i + 1] == 10 && arr[i + 2] == 13 && arr[i + 3] == 10)
                    return i;
            }
            return -1;
        }

        private static byte[] ReadExactBody(NetworkStream stream, byte[] leftover, int totalLength)
        {
            byte[] body = new byte[totalLength];
            int offset = Math.Min(leftover.Length, totalLength);
            if (offset > 0) Array.Copy(leftover, 0, body, 0, offset);
            while (offset < totalLength)
            {
                int r = stream.Read(body, offset, totalLength - offset);
                if (r <= 0) return null;
                offset += r;
            }
            return body;
        }

        private static string GetQueryParam(string query, string name)
        {
            if (string.IsNullOrEmpty(query)) return "";
            string[] pairs = query.Split('&');
            for (int i = 0; i < pairs.Length; i++)
            {
                int eq = pairs[i].IndexOf('=');
                if (eq > 0)
                {
                    string k = Uri.UnescapeDataString(pairs[i].Substring(0, eq));
                    if (string.Equals(k, name, StringComparison.OrdinalIgnoreCase))
                    {
                        return Uri.UnescapeDataString(pairs[i].Substring(eq + 1));
                    }
                }
            }
            return "";
        }

        private static string SanitizeQueueNumber(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return "";
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < raw.Length && sb.Length < 12; i++)
            {
                char c = raw[i];
                if (char.IsLetterOrDigit(c) || c == '-' || c == '_') sb.Append(c);
            }
            return sb.ToString();
        }

        private static bool HasValidImageMagicBytes(byte[] data)
        {
            if (data == null || data.Length < 12) return false;
            // JPEG: FF D8 FF
            if (data[0] == 0xFF && data[1] == 0xD8 && data[2] == 0xFF) return true;
            // PNG: 89 50 4E 47 0D 0A 1A 0A
            if (data[0] == 0x89 && data[1] == 0x50 && data[2] == 0x4E && data[3] == 0x47) return true;
            // GIF: GIF87a / GIF89a
            if (data[0] == 0x47 && data[1] == 0x49 && data[2] == 0x46 && data[3] == 0x38) return true;
            // BMP: BM
            if (data[0] == 0x42 && data[1] == 0x4D) return true;
            return false;
        }

        private static bool ValidateAndSaveImage(byte[] rawBytes, string turno, out string savedPath, out string errorMsg)
        {
            savedPath = null;
            errorMsg = "";

            if (!HasValidImageMagicBytes(rawBytes))
            {
                errorMsg = "Formato no soportado. Enviá una foto JPG, PNG, GIF o BMP.";
                return false;
            }

            try
            {
                using (MemoryStream ms = new MemoryStream(rawBytes))
                using (Image img = Image.FromStream(ms, false, true))
                {
                    if (img.Width < 10 || img.Height < 10 || img.Width > 8000 || img.Height > 8000)
                    {
                        errorMsg = "Dimensiones de imagen fuera de rango permitido.";
                        return false;
                    }

                    // Re-codificar limpiamente a PNG (limita tamaño máximo a 1600px y elimina metadatos EXIF)
                    int maxDim = 1600;
                    int tw = img.Width;
                    int th = img.Height;
                    if (tw > maxDim || th > maxDim)
                    {
                        double ratio = Math.Min((double)maxDim / tw, (double)maxDim / th);
                        tw = Math.Max(1, (int)Math.Round(tw * ratio));
                        th = Math.Max(1, (int)Math.Round(th * ratio));
                    }

                    AppSettings.EnsureDirectories();
                    string prefix = string.IsNullOrEmpty(turno) ? "" : ("T" + turno + "_");
                    string fileName = string.Format("{0}_{1}{2}.png",
                        DateTime.Now.ToString("yyyyMMddHHmmss"),
                        prefix,
                        Guid.NewGuid().ToString("N").Substring(0, 6));
                    savedPath = Path.Combine(AppSettings.UploadsDir, fileName);

                    using (Bitmap clean = new Bitmap(tw, th, PixelFormat.Format32bppArgb))
                    using (Graphics g = Graphics.FromImage(clean))
                    {
                        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.HighQuality;
                        g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                        g.DrawImage(img, 0, 0, tw, th);
                        clean.Save(savedPath, ImageFormat.Png);
                    }
                    return true;
                }
            }
            catch
            {
                errorMsg = "El archivo no es una imagen válida.";
                return false;
            }
        }

        private static void SendResponse(NetworkStream stream, int code, string contentType, string bodyText)
        {
            byte[] body = Encoding.UTF8.GetBytes(bodyText ?? "");
            string reason = (code == 200) ? "OK" : (code == 403 ? "Forbidden" : (code == 413 ? "Payload Too Large" : (code == 429 ? "Too Many Requests" : "Error")));
            string header = string.Format(
                "HTTP/1.1 {0} {1}\r\n" +
                "Content-Type: {2}\r\n" +
                "Content-Length: {3}\r\n" +
                "X-Content-Type-Options: nosniff\r\n" +
                "X-Frame-Options: DENY\r\n" +
                "Connection: close\r\n\r\n",
                code, reason, contentType, body.Length);
            byte[] hBytes = Encoding.ASCII.GetBytes(header);
            stream.Write(hBytes, 0, hBytes.Length);
            stream.Write(body, 0, body.Length);
            stream.Flush();
        }

        private static string BuildMobileUploadPage(string token)
        {
            return "<!DOCTYPE html><html lang='es'><head><meta charset='utf-8'>" +
                "<meta name='viewport' content='width=device-width,initial-scale=1'>" +
                "<title>CupSHOW Libre - Enviar Foto</title>" +
                "<style>" +
                "body{font-family:Segoe UI,Arial,sans-serif;background:#1c1917;color:#f5f5f4;margin:0;padding:20px;display:flex;justify-content:center;}" +
                ".card{background:#292524;border-radius:16px;padding:24px;max-width:420px;width:100%;box-shadow:0 8px 24px rgba(0,0,0,.4);text-align:center;}" +
                "h1{color:#fbbf24;margin:0 0 8px;font-size:24px;} p{color:#d6d3d1;font-size:14px;}" +
                "input[type=text]{width:100%;box-sizing:border-box;padding:12px;border-radius:10px;border:1px solid #57534e;background:#1c1917;color:#fff;font-size:16px;margin:10px 0;}" +
                ".btn{display:block;width:100%;padding:14px;border:none;border-radius:10px;background:#f59e0b;color:#1c1917;font-weight:bold;font-size:16px;cursor:pointer;margin-top:12px;}" +
                ".btn:disabled{opacity:.5;}" +
                "#preview{max-width:220px;max-height:220px;border-radius:50%;object-fit:cover;margin:14px auto;display:none;border:4px solid #fbbf24;}" +
                "#msg{margin-top:14px;font-weight:bold;min-height:24px;}" +
                "</style></head><body><div class='card'>" +
                "<h1>CupSHOW Libre</h1><p>Elegí tu foto para imprimir en tu torta o bebida</p>" +
                "<input id='turno' type='text' maxlength='12' placeholder='Tu nombre o número de pedido (opcional)'>" +
                "<input id='file' type='file' accept='image/jpeg,image/png,image/bmp,image/gif' style='width:100%;margin:10px 0;color:#fff;'>" +
                "<img id='preview' alt='Vista previa'>" +
                "<button id='sendBtn' class='btn' onclick='enviar()'>Enviar Foto</button>" +
                "<div id='msg'></div></div>" +
                "<script>" +
                "const fIn=document.getElementById('file'), prev=document.getElementById('preview'), msg=document.getElementById('msg'), btn=document.getElementById('sendBtn');" +
                "let curBlob=null;" +
                "fIn.onchange=()=>{const f=fIn.files[0]; if(!f)return; const r=new FileReader(); r.onload=e=>{prev.src=e.target.result; prev.style.display='block';}; r.readAsDataURL(f); curBlob=f; msg.textContent='';};" +
                "async function enviar(){if(!curBlob){msg.style.color='#f87171';msg.textContent='Primero seleccioná una foto.';return;}" +
                "btn.disabled=true; msg.style.color='#fbbf24'; msg.textContent='Enviando imagen...';" +
                "try{const turno=encodeURIComponent(document.getElementById('turno').value||'');" +
                "const res=await fetch('/api/subir?t=" + token + "&turno='+turno,{method:'POST',headers:{'Content-Type':'application/octet-stream'},body:curBlob});" +
                "const j=await res.json(); if(j.ok){msg.style.color='#4ade80';msg.textContent='✓ ¡Foto enviada con éxito!';}else{msg.style.color='#f87171';msg.textContent=j.error||'Error al enviar';}}" +
                "catch(e){msg.style.color='#f87171';msg.textContent='Error de conexión con la PC.';} finally{btn.disabled=false;}}" +
                "</script></body></html>";
        }
    }
}
