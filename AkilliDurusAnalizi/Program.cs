using System;
using System.Windows.Forms;

namespace AkilliDurusAnalizi
{
    static class Program
    {
        [STAThread]
        static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            try
            {
                // Uygulamayı doğrudan GirişFormu ile başlatıyoruz
                Application.Run(new Form1());
            }
            catch (Exception ex)
            {
                MessageBox.Show("Uygulama kritik bir hata yüzünden kapandı:\n\n" + ex.Message, "Kritik Hata", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}