using System;
using System.IO.Ports;
using System.Text;
using System.Threading;

namespace CupShowLibre
{
    public enum ElevatorCheckStatus
    {
        ReadyToPrint,
        NeedManualConfirm,
        BusyPrinting,
        BusyWorking
    }

    public class ElevatorResult
    {
        public ElevatorCheckStatus Status;
        public string RawResponse;
        public string Message;
    }

    /// <summary>
    /// Controlador serie COM para el elevador motorizado integrado de la impresora.
    /// Protocolo exacto compatible con CupSHOW: 9600 8N1 ASCII (#loca\r\n, #up\r\n).
    /// </summary>
    public static class ElevatorController
    {
        private static readonly object SerialLock = new object();

        public static string[] GetAvailablePorts()
        {
            try
            {
                string[] ports = SerialPort.GetPortNames();
                Array.Sort(ports, StringComparer.OrdinalIgnoreCase);
                return ports;
            }
            catch
            {
                return new string[0];
            }
        }

        private static string SendCommand(SerialPort sp, string asciiCommand)
        {
            byte[] data = Encoding.ASCII.GetBytes(asciiCommand);
            try { sp.DiscardInBuffer(); } catch { }
            sp.Write(data, 0, data.Length);
            Thread.Sleep(100);
            int avail = sp.BytesToRead;
            if (avail <= 0)
            {
                Thread.Sleep(120);
                avail = sp.BytesToRead;
            }
            if (avail <= 0) return "";
            byte[] buf = new byte[avail];
            int read = sp.Read(buf, 0, avail);
            return Encoding.ASCII.GetString(buf, 0, read);
        }

        /// <summary>
        /// Verifica posición del elevador y lo sube automáticamente si está abajo o a mitad de camino.
        /// </summary>
        public static ElevatorResult EnsurePlatformRaised(string portName)
        {
            ElevatorResult res = new ElevatorResult();
            res.Status = ElevatorCheckStatus.NeedManualConfirm;
            res.RawResponse = "";
            res.Message = "";

            if (string.IsNullOrEmpty(portName) || !AppSettings.IsValidComPort(portName))
            {
                res.Message = "Sin puerto COM configurado.";
                return res;
            }

            lock (SerialLock)
            {
                SerialPort sp = null;
                try
                {
                    sp = new SerialPort();
                    sp.PortName = portName;
                    sp.BaudRate = 9600;
                    sp.Parity = Parity.None;
                    sp.DataBits = 8;
                    sp.StopBits = StopBits.One;
                    sp.Handshake = Handshake.None;
                    sp.ReadTimeout = 500;
                    sp.WriteTimeout = 500;
                    sp.Open();

                    string reply = SendCommand(sp, "#loca\r\n");
                    res.RawResponse = reply;

                    if (string.IsNullOrEmpty(reply))
                    {
                        res.Status = ElevatorCheckStatus.NeedManualConfirm;
                        res.Message = "El puerto " + portName + " no respondió.";
                        return res;
                    }

                    if (reply.IndexOf("loca_bottom", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        reply.IndexOf("loca_mid", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        SendCommand(sp, "#up\r\n");

                        // Esperar mientras el elevador sube (máximo 20 segundos para evitar bloqueo infinito)
                        int maxPolls = 180;
                        string pollReply = "";
                        for (int i = 0; i < maxPolls; i++)
                        {
                            pollReply = SendCommand(sp, "#loca\r\n");
                            if (pollReply.IndexOf("loca_up", StringComparison.OrdinalIgnoreCase) < 0)
                            {
                                break;
                            }
                        }

                        string finalReply = SendCommand(sp, "#loca\r\n");
                        res.RawResponse = finalReply;
                        if (finalReply.IndexOf("loca_top", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            pollReply.IndexOf("loca_top", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            res.Status = ElevatorCheckStatus.ReadyToPrint;
                            res.Message = "Bandeja elevada correctamente (loca_top).";
                        }
                        else
                        {
                            res.Status = ElevatorCheckStatus.NeedManualConfirm;
                            res.Message = "No se pudo confirmar el tope superior del elevador.";
                        }
                        return res;
                    }

                    if (reply.IndexOf("loca_top", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        res.Status = ElevatorCheckStatus.ReadyToPrint;
                        res.Message = "Bandeja ya se encuentra arriba (loca_top).";
                        return res;
                    }

                    if (reply.IndexOf("loca_work", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        res.Status = ElevatorCheckStatus.BusyPrinting;
                        res.Message = "La impresora está imprimiendo en este momento. Intente nuevamente en unos segundos.";
                        return res;
                    }

                    res.Status = ElevatorCheckStatus.BusyWorking;
                    res.Message = "El equipo está ocupado (" + reply.Trim() + "). Intente nuevamente en unos segundos.";
                    return res;
                }
                catch (Exception ex)
                {
                    res.Status = ElevatorCheckStatus.NeedManualConfirm;
                    res.Message = "Error en puerto " + portName + ": " + ex.Message;
                    return res;
                }
                finally
                {
                    if (sp != null)
                    {
                        try { if (sp.IsOpen) sp.Close(); } catch { }
                        try { sp.Dispose(); } catch { }
                    }
                }
            }
        }
    }
}
