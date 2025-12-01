using System;
using System.Windows.Forms;

namespace GUI_DesigoCC_db
{
    internal static class Program
    {
        [STAThread]
        static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            // Показываем стартовое окно — в нём происходит проверка подключения
            using (var startForm = new StartForm())
            {
                var dr = startForm.ShowDialog();
                if (dr == DialogResult.OK)
                {
                    // Получаем строку подключения из StartForm и передаём в MainForm
                    string connStr = startForm.ConnectionString ?? "";
                    Application.Run(new MainForm(connStr));
                }
                else
                {
                    // Пользователь отменил или подключение не прошло — завершаем приложение
                    return;
                }
            }
        }
    }
}
