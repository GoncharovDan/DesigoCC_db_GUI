using System;
using System.Windows.Forms;

namespace GUI_DesigoCC_db
{
    public partial class FilterForm : Form
    {
        public DateTime? DateFrom { get; private set; }
        public DateTime? DateTo { get; private set; }
        public string SearchText { get; private set; }

        public FilterForm()
        {
            InitializeComponent();

            // Устанавливаем начальные значения
            dateTimePickerFrom.Value = DateTime.Today.AddDays(-7);
            dateTimePickerTo.Value = DateTime.Today.AddDays(1);

            // По умолчанию чекбоксы не отмечены
            dateTimePickerFrom.Checked = false;
            dateTimePickerTo.Checked = false;
        }

        private void btnApply_Click(object sender, EventArgs e)
        {
            // Сохраняем значения фильтров
            DateFrom = dateTimePickerFrom.Checked ? dateTimePickerFrom.Value : (DateTime?)null;
            DateTo = dateTimePickerTo.Checked ? dateTimePickerTo.Value : (DateTime?)null;
            SearchText = textBoxSearch.Text;

            this.DialogResult = DialogResult.OK;
            this.Close();
        }

        private void btnClear_Click(object sender, EventArgs e)
        {
            // Сброс фильтров
            dateTimePickerFrom.Checked = false;
            dateTimePickerTo.Checked = false;
            textBoxSearch.Text = string.Empty;

            // Можно сразу обновить свойства, чтобы при Apply уже были пустые значения
            DateFrom = null;
            DateTo = null;
            SearchText = string.Empty;
        }
    }
}