using System;
using System.Windows.Forms;

namespace CupShowLibre
{
    static class Program
    {
        [STAThread]
        static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.ThreadException += delegate(object sender, System.Threading.ThreadExceptionEventArgs e)
            {
                MessageBox.Show("Ocurrió un error inesperado:\n" + e.Exception.Message,
                    "CupSHOW Libre", MessageBoxButtons.OK, MessageBoxIcon.Error);
            };
            Application.Run(new FormMain());
        }
    }
}
