using System;
using System.Configuration;
using System.Windows.Forms;
using Microsoft.Data.SqlClient;
using System.Threading.Tasks;

namespace GUI_DesigoCC_db
{
    public class StartForm : Form
    {
        public string ConnectionString { get; private set; }

        private Label labelTitle;
        private Label labelServer;
        private Label labelDatabase;
        private Label labelUser;
        private Label labelStatus;
        private ProgressBar progressBar1;
        private Button btnConnect;
        private Button btnCancel;

        public StartForm()
        {
            InitializeComponent();
            LoadConnectionInfoFromConfig();
        }

        private void InitializeComponent()
        {
            this.Text = "Подключение к базе данных";
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.StartPosition = FormStartPosition.CenterScreen;
            this.ClientSize = new System.Drawing.Size(460, 300); // Увеличена высота с 220 до 300
            this.MaximizeBox = false;
            this.MinimizeBox = false;

            labelTitle = new Label()
            {
                Text = "Параметры подключения",
                AutoSize = false,
                TextAlign = System.Drawing.ContentAlignment.MiddleCenter,
                Dock = DockStyle.Top,
                Height = 40,
                Font = new System.Drawing.Font("Segoe UI", 11F, System.Drawing.FontStyle.Bold)
            };
            this.Controls.Add(labelTitle);

            var panel = new Panel() { Dock = DockStyle.Top, Height = 130, Padding = new Padding(10) }; // Увеличена высота панели
            this.Controls.Add(panel);

            labelServer = new Label() { Left = 12, Top = 8, Width = 420, AutoSize = false };
            labelDatabase = new Label() { Left = 12, Top = 40, Width = 420, AutoSize = false }; // Сдвинут вниз
            labelUser = new Label() { Left = 12, Top = 72, Width = 420, AutoSize = false }; // Сдвинут вниз

            panel.Controls.Add(labelServer);
            panel.Controls.Add(labelDatabase);
            panel.Controls.Add(labelUser);

            labelStatus = new Label() { Left = 12, Top = 180, Width = 420, AutoSize = false }; // Сдвинут вниз
            this.Controls.Add(labelStatus);

            progressBar1 = new ProgressBar() { Left = 12, Top = 202, Width = 420, Height = 12, Visible = false }; // Сдвинут вниз
            this.Controls.Add(progressBar1);

            btnConnect = new Button() { Text = "Подключиться", Left = 240, Width = 110, Top = 230 }; // Сдвинут вниз
            btnConnect.Click += BtnConnect_Click;
            this.Controls.Add(btnConnect);

            btnCancel = new Button() { Text = "Отмена", Left = 360, Width = 70, Top = 230 }; // Сдвинут вниз
            btnCancel.Click += BtnCancel_Click;
            this.Controls.Add(btnCancel);
        }

        private void LoadConnectionInfoFromConfig()
        {
            try
            {
                var conn = ConfigurationManager.ConnectionStrings["DesigoConnection"]?.ConnectionString;
                if (string.IsNullOrWhiteSpace(conn))
                {
                    labelServer.Text = "Строка подключения в app.config не найдена.";
                    labelDatabase.Text = "";
                    labelUser.Text = "";
                    btnConnect.Enabled = false;
                    return;
                }

                ConnectionString = conn;

                var builder = new SqlConnectionStringBuilder(conn);

                labelServer.Text = $"Сервер: {builder.DataSource}";
                labelDatabase.Text = $"База данных: {builder.InitialCatalog}";
                labelUser.Text = builder.IntegratedSecurity ? "Авторизация: Windows (Trusted)" : $"Пользователь: {builder.UserID}";
                labelStatus.Text = "Нажмите «Подключиться», чтобы проверить соединение.";
            }
            catch (Exception ex)
            {
                labelServer.Text = "Ошибка при разборе строки подключения";
                labelDatabase.Text = ex.Message;
                labelUser.Text = "";
                btnConnect.Enabled = false;
            }
        }

        private async void BtnConnect_Click(object sender, EventArgs e)
        {
            btnConnect.Enabled = false;
            labelStatus.Text = "Проверка подключения...";
            progressBar1.Style = ProgressBarStyle.Marquee;
            progressBar1.Visible = true;

            bool ok = await TestConnectionAsync(ConnectionString);

            progressBar1.Visible = false;
            progressBar1.Style = ProgressBarStyle.Blocks;

            if (ok)
            {
                labelStatus.Text = "Подключение успешно.";
                this.DialogResult = DialogResult.OK;
                this.Close();
            }
            else
            {
                labelStatus.Text = "Ошибка подключения. Проверьте параметры и сеть.";
                btnConnect.Enabled = true;
            }
        }

        private async Task<bool> TestConnectionAsync(string connStr)
        {
            try
            {
                using (var conn = new SqlConnection(connStr))
                {
                    await conn.OpenAsync().ConfigureAwait(false);
                    // Close синхронно — CloseAsync недоступен на .NET Framework
                    conn.Close();
                }

                return true;
            }
            catch (Exception ex)
            {
                // Показываем сообщение пользователю (в модальном виде)
                MessageBox.Show($"Не удалось подключиться:\n{ex.Message}", "Ошибка подключения", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return false;
            }
        }

        private void BtnCancel_Click(object sender, EventArgs e)
        {
            this.DialogResult = DialogResult.Cancel;
            this.Close();
        }
    }
}