using System;
using System.Data;
using System.Configuration;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Collections.Generic;
using Microsoft.Data.SqlClient;
using iTextSharp.text;
using iTextSharp.text.pdf;
using System.Linq;

namespace GUI_DesigoCC_db
{
    public partial class MainForm : Form
    {
        private string connectionString;
        private string currentTable = "AlarmLog4";
        private string baseQuery = "SELECT * FROM {0} WHERE 1=1";

        private DateTime? currentDateFrom = null;
        private DateTime? currentDateTo = null;
        private string currentSearchText = null;

        private List<string> selectedExportColumns = new List<string>();
        private const int MaxExportColumns = 10;

        public MainForm(string connStr)
        {
            InitializeComponent();
            InitializeColumnSelector();

            connectionString = connStr; // строка передаётся из StartForm
            LogMessage("Строка подключения получена от стартового окна");

            // обработчик количества строк
            this.dataGridView1.DataBindingComplete -= DataGridView1_DataBindingComplete;
            this.dataGridView1.DataBindingComplete += DataGridView1_DataBindingComplete;
        }

        private void InitializeColumnSelector()
        {
            // Настройка CheckedListBox для выбора столбцов
            checkedListBoxColumns.CheckOnClick = true;
            checkedListBoxColumns.Visible = false;
            checkedListBoxColumns.ItemCheck += CheckedListBoxColumns_ItemCheck;

            // Скрываем элементы управления столбцами до загрузки данных
            labelColumns.Visible = false;
            btnDeselectAllColumns.Visible = false; // Оставили только кнопку "Снять все"
        }

        private async void MainForm_Load(object sender, EventArgs e)
        {
            await LoadAvailableTables();
            await LoadDataWithFilters();
        }

        private async Task LoadAvailableTables()
        {
            try
            {
                string query = @"
                    SELECT TABLE_NAME 
                    FROM INFORMATION_SCHEMA.TABLES 
                    WHERE TABLE_TYPE = 'BASE TABLE' 
                    AND TABLE_NAME NOT LIKE 'sys%'
                    ORDER BY TABLE_NAME";

                using (var conn = new SqlConnection(connectionString))
                using (var cmd = new SqlCommand(query, conn))
                {
                    await conn.OpenAsync();
                    LogMessage("Подключение к БД успешно");

                    using (var reader = await cmd.ExecuteReaderAsync())
                    {
                        comboBoxTables.Items.Clear();
                        while (await reader.ReadAsync())
                        {
                            comboBoxTables.Items.Add(reader["TABLE_NAME"].ToString());
                        }
                    }
                }

                if (comboBoxTables.Items.Count > 0)
                {
                    var defaultTableIndex = comboBoxTables.Items.IndexOf(currentTable);
                    comboBoxTables.SelectedIndex = defaultTableIndex >= 0 ? defaultTableIndex : 0;
                    currentTable = comboBoxTables.SelectedItem.ToString();
                }

                LogMessage("Список таблиц успешно загружен");
            }
            catch (Exception ex)
            {
                LogMessage("Ошибка загрузки списка таблиц: " + ex.Message, true);
                MessageBox.Show($"Ошибка загрузки списка таблиц: {ex.Message}", "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private async void comboBoxTables_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (comboBoxTables.SelectedItem != null)
            {
                currentTable = comboBoxTables.SelectedItem.ToString();
                await LoadDataWithFilters();
            }
        }

        private async Task LoadDataWithFilters()
        {
            if (string.IsNullOrEmpty(currentTable)) return;

            ShowLoading(true);

            try
            {
                string query = string.Format(baseQuery, currentTable);

                // Проверяем валидность диапазона дат
                if (currentDateFrom.HasValue && currentDateTo.HasValue && currentDateFrom > currentDateTo)
                {
                    MessageBox.Show("Дата начала не может быть позже даты окончания!", "Ошибка дат",
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);

                    // Сбрасываем невалидные фильтры
                    currentDateFrom = null;
                    currentDateTo = null;
                }

                if (currentDateFrom.HasValue)
                    query += " AND [TransTime] >= @DateFrom";
                if (currentDateTo.HasValue)
                    query += " AND [TransTime] < @DateToPlusOne";
                if (!string.IsNullOrWhiteSpace(currentSearchText))
                    query += " AND ([AlertValue2] LIKE @Search OR [EventMessageTextLang1] LIKE @Search)";

                query += " ORDER BY [TransTime] DESC";

                using (var conn = new SqlConnection(connectionString))
                using (var cmd = new SqlCommand(query, conn))
                {
                    cmd.CommandTimeout = 120;

                    if (currentDateFrom.HasValue)
                        cmd.Parameters.Add("@DateFrom", SqlDbType.DateTime2).Value = currentDateFrom.Value.Date;

                    if (currentDateTo.HasValue)
                        cmd.Parameters.Add("@DateToPlusOne", SqlDbType.DateTime2).Value = currentDateTo.Value.Date.AddDays(1);

                    if (!string.IsNullOrWhiteSpace(currentSearchText))
                        cmd.Parameters.Add("@Search", SqlDbType.NVarChar).Value = $"%{currentSearchText}%";

                    await conn.OpenAsync();
                    LogMessage($"Выполнение запроса к БД: {currentTable}");

                    var dataTable = new DataTable();
                    using (var reader = await cmd.ExecuteReaderAsync())
                    {
                        dataTable.Load(reader);
                    }

                    dataGridView1.Invoke(new Action(() =>
                    {
                        dataGridView1.DataSource = dataTable;
                        // labelStatus теперь отображает ТОЛЬКО информацию о загрузке/готовности
                        labelStatus.Text = $"Таблица: {currentTable} | Загружено {dataTable.Rows.Count} строк";

                        // Отдельный label для количества строк (обновляется и при других событиях)
                        labelRowCount.Text = $"Отображено строк: {dataTable.Rows.Count}";

                        UpdateWindowTitle();
                        UpdateColumnsList(dataTable);
                    }));
                }

                LogMessage("Загрузка данных завершена успешно");
            }
            catch (Exception ex)
            {
                LogMessage("Ошибка загрузки данных: " + ex.Message, true);
                MessageBox.Show($"Ошибка загрузки данных: {ex.Message}", "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Error);
                labelStatus.Text = "Ошибка загрузки";
            }
            finally
            {
                ShowLoading(false);
            }
        }

        private void UpdateColumnsList(DataTable dataTable)
        {
            // Сохраняем ранее выбранные столбцы
            var prevSelected = new HashSet<string>(selectedExportColumns);

            checkedListBoxColumns.Items.Clear();

            foreach (DataColumn column in dataTable.Columns)
            {
                // Восстанавливаем галочку, если столбец был выбран ранее
                bool isChecked = prevSelected.Contains(column.ColumnName);
                checkedListBoxColumns.Items.Add(column.ColumnName, isChecked);
            }

            // Показываем элементы управления столбцами только если есть данные
            bool hasColumns = dataTable.Columns.Count > 0;
            checkedListBoxColumns.Visible = hasColumns;
            labelColumns.Visible = hasColumns;
            btnDeselectAllColumns.Visible = hasColumns;

            UpdateColumnsStatus();
        }

        private void CheckedListBoxColumns_ItemCheck(object sender, ItemCheckEventArgs e)
        {
            string columnName = checkedListBoxColumns.Items[e.Index].ToString();

            if (e.NewValue == CheckState.Checked)
            {
                // Проверяем лимит только для новых столбцов
                if (!selectedExportColumns.Contains(columnName) && selectedExportColumns.Count >= MaxExportColumns)
                {
                    MessageBox.Show($"Можно выбрать не более {MaxExportColumns} столбцов для экспорта",
                                    "Ограничение",
                                    MessageBoxButtons.OK,
                                    MessageBoxIcon.Warning);
                    e.NewValue = CheckState.Unchecked;
                    return;
                }

                if (!selectedExportColumns.Contains(columnName))
                    selectedExportColumns.Add(columnName);
            }
            else
            {
                selectedExportColumns.Remove(columnName);
            }

            UpdateColumnsStatus();
        }

        private void UpdateColumnsStatus()
        {
            labelColumns.Text = $"Выберите столбцы для экспорта: {selectedExportColumns.Count}/{MaxExportColumns}";
        }

        private void btnDeselectAllColumns_Click(object sender, EventArgs e)
        {
            for (int i = 0; i < checkedListBoxColumns.Items.Count; i++)
            {
                checkedListBoxColumns.SetItemChecked(i, false);
            }
            selectedExportColumns.Clear();
            UpdateColumnsStatus();
            LogMessage("Все столбцы сняты с выбора");
        }

        private async void btnShowFilters_Click(object sender, EventArgs e)
        {
            using (var filterForm = new FilterForm())
            {
                if (currentDateFrom.HasValue)
                {
                    filterForm.dateTimePickerFrom.Value = currentDateFrom.Value;
                    filterForm.dateTimePickerFrom.Checked = true;
                }
                if (currentDateTo.HasValue)
                {
                    filterForm.dateTimePickerTo.Value = currentDateTo.Value;
                    filterForm.dateTimePickerTo.Checked = true;
                }

                filterForm.textBoxSearch.Text = currentSearchText;

                if (filterForm.ShowDialog() == DialogResult.OK)
                {
                    // Проверяем валидность дат перед установкой
                    if (filterForm.DateFrom.HasValue && filterForm.DateTo.HasValue &&
                        filterForm.DateFrom > filterForm.DateTo)
                    {
                        MessageBox.Show("Дата начала не может быть позже даты окончания!", "Ошибка дат",
                            MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return; // Не применяем невалидные фильтры
                    }

                    currentDateFrom = filterForm.DateFrom;
                    currentDateTo = filterForm.DateTo;
                    currentSearchText = filterForm.SearchText;

                    LogMessage("Применены новые фильтры");
                    await LoadDataWithFilters();
                }
            }
        }

        private void UpdateWindowTitle()
        {
            string filtersInfo = "";

            if (currentDateFrom.HasValue)
                filtersInfo += $" с {currentDateFrom.Value:dd.MM.yyyy}";
            if (currentDateTo.HasValue)
                filtersInfo += $" по {currentDateTo.Value:dd.MM.yyyy}";
            if (!string.IsNullOrWhiteSpace(currentSearchText))
                filtersInfo += $", поиск: '{currentSearchText}'";

            this.Text = $"Desigo CC Data Viewer - {currentTable}" +
                       (string.IsNullOrEmpty(filtersInfo) ? "" : $" [Фильтры: {filtersInfo}]");
        }

        private void ShowLoading(bool isLoading)
        {
            if (InvokeRequired)
            {
                Invoke(new Action(() => ShowLoading(isLoading)));
                return;
            }

            progressBar1.Visible = isLoading;
            progressBar1.Style = isLoading ? ProgressBarStyle.Marquee : ProgressBarStyle.Blocks;
            progressBar1.MarqueeAnimationSpeed = 30;

            labelStatus.Text = isLoading ? "Загрузка..." : $"Таблица: {currentTable} | Готово";

            comboBoxTables.Enabled = !isLoading;
            btnShowFilters.Enabled = !isLoading;
            btnExportPDF.Enabled = !isLoading;
            btnRefresh.Enabled = !isLoading;
            dataGridView1.Enabled = !isLoading;
            checkedListBoxColumns.Enabled = !isLoading;
            btnDeselectAllColumns.Enabled = !isLoading;
        }

        private async void btnRefresh_Click(object sender, EventArgs e)
        {
            LogMessage("Обновление данных вручную");
            await LoadDataWithFilters();
        }

        private async void btnClearFilters_Click(object sender, EventArgs e)
        {
            currentDateFrom = null;
            currentDateTo = null;
            currentSearchText = null;

            await LoadDataWithFilters();
            LogMessage("Фильтры сброшены");
        }

        private async void btnExportPDF_Click(object sender, EventArgs e)
        {
            if (dataGridView1.Rows.Count == 0)
            {
                LogMessage("Попытка экспорта: нет данных для экспорта", true);
                MessageBox.Show("Нет данных для экспорта");
                return;
            }

            if (selectedExportColumns.Count == 0)
            {
                LogMessage("Попытка экспорта: не выбрано ни одного столбца", true);
                MessageBox.Show("Не выбрано ни одного столбца для экспорта");
                return;
            }

            using (var saveDialog = new SaveFileDialog())
            {
                saveDialog.Filter = "PDF files (*.pdf)|*.pdf";
                saveDialog.FileName = $"{currentTable}_{DateTime.Now:yyyyMMdd_HHmmss}.pdf";

                if (saveDialog.ShowDialog() == DialogResult.OK)
                {
                    await ExportToPdf(saveDialog.FileName);
                }
            }
        }

        private async Task ExportToPdf(string filePath)
        {
            try
            {
                // показываем процесс в labelStatus
                labelStatus.Text = "Экспорт в PDF...";
                progressBar1.Style = ProgressBarStyle.Marquee;

                await Task.Run(() =>
                {
                    using (var stream = new FileStream(filePath, FileMode.Create))
                    {
                        var document = new Document(PageSize.A4.Rotate(), 10f, 10f, 10f, 10f);
                        var writer = PdfWriter.GetInstance(document, stream);
                        document.Open();

                        // Загружаем шрифт (убедись, что файл существует)
                        string fontPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Fonts", "DejaVuSans.ttf");
                        var baseFont = BaseFont.CreateFont(fontPath, BaseFont.IDENTITY_H, BaseFont.EMBEDDED);
                        var font = new iTextSharp.text.Font(baseFont, 10);

                        int rowCount = dataGridView1.Rows.Cast<DataGridViewRow>().Count(r => !r.IsNewRow);

                        var title = new Paragraph(
                            $"Отчет по таблице: {currentTable}\n" +
                            $"Дата формирования: {DateTime.Now:dd.MM.yyyy HH:mm}\n" +
                            $"Фильтры: {GetFiltersDescription()}\n" +
                            $"Столбцов в отчете: {selectedExportColumns.Count}\n" +
                            $"Количество строк: {rowCount}",
                            font
                        );
                        title.Alignment = Element.ALIGN_CENTER;
                        document.Add(title);
                        document.Add(new Paragraph("\n", font));

                        var pdfTable = new PdfPTable(selectedExportColumns.Count)
                        {
                            WidthPercentage = 100
                        };
                        pdfTable.DefaultCell.Padding = 3;

                        // Заголовки
                        foreach (var columnName in selectedExportColumns)
                        {
                            pdfTable.AddCell(new Phrase(columnName, font));
                        }

                        // Данные
                        foreach (DataGridViewRow row in dataGridView1.Rows)
                        {
                            if (!row.IsNewRow)
                            {
                                foreach (var columnName in selectedExportColumns)
                                {
                                    var cellValue = row.Cells[columnName]?.Value?.ToString() ?? "";
                                    pdfTable.AddCell(new Phrase(cellValue, font));
                                }
                            }
                        }

                        document.Add(pdfTable);
                        document.Close();
                    }
                });

                // Убираем индикацию прогресса
                progressBar1.Style = ProgressBarStyle.Blocks;
                labelStatus.Text = $"Таблица: {currentTable} | Готово";

                // Логируем успех в listBoxLog (вместо всплывающего MessageBox)
                LogMessage($"Экспорт в PDF выполнен: {filePath}");
            }
            catch (Exception ex)
            {
                LogMessage("Ошибка экспорта: " + ex.Message, true);
                MessageBox.Show($"Ошибка экспорта: {ex.Message}", "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Error);
                labelStatus.Text = "Ошибка экспорта";
            }
            finally
            {
                progressBar1.Style = ProgressBarStyle.Blocks;
            }
        }

        private string GetFiltersDescription()
        {
            string description = "";
            if (currentDateFrom.HasValue) description += $"с {currentDateFrom.Value:dd.MM.yyyy} ";
            if (currentDateTo.HasValue) description += $"по {currentDateTo.Value:dd.MM.yyyy} ";
            if (!string.IsNullOrWhiteSpace(currentSearchText)) description += $"поиск: '{currentSearchText}'";
            return string.IsNullOrEmpty(description) ? "нет" : description;
        }

        private void dataGridView1_CellDoubleClick(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex >= 0 && e.ColumnIndex >= 0)
            {
                var cell = dataGridView1.Rows[e.RowIndex].Cells[e.ColumnIndex];
                var header = dataGridView1.Columns[e.ColumnIndex].HeaderText;

                MessageBox.Show($"Столбец: {header}\nЗначение: {cell.Value}", "Детальная информация");
            }
        }

        private void btnInfo_Click(object sender, EventArgs e)
        {
            InfoForm infoForm = new InfoForm();
            infoForm.ShowDialog(); // откроется как модальное окно
        }

        // Обновление количества строк при биндинге данных (вызов прикреплён в конструкторе)
        private void DataGridView1_DataBindingComplete(object sender, DataGridViewBindingCompleteEventArgs e)
        {
            int rowCount = dataGridView1.Rows.Cast<DataGridViewRow>().Count(r => !r.IsNewRow);
            labelRowCount.Text = $"Отображено строк: {rowCount}";
        }

        // Универсальный логгер
        private void LogMessage(string message, bool isError = false)
        {
            if (listBoxLog == null) return; // защитная проверка, если элемент не создан в дизайнере

            if (listBoxLog.InvokeRequired)
            {
                listBoxLog.Invoke(new Action(() => LogMessage(message, isError)));
                return;
            }

            string timeStamp = DateTime.Now.ToString("HH:mm:ss");
            string prefix = isError ? "❌" : "✔";
            string fullMessage = $"{prefix} [{timeStamp}] {message}";

            listBoxLog.Items.Add(fullMessage);

            // Автопрокрутка
            if (listBoxLog.Items.Count > 0)
                listBoxLog.TopIndex = listBoxLog.Items.Count - 1;
        }
    }
}
