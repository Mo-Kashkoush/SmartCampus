namespace SmartCampus.Client.GUI.Helpers;

internal static class FormHelper
{
    public static readonly Color HeaderColor = Color.FromArgb(51, 65, 85);

    public static void StyleGrid(DataGridView grid)
    {
        grid.AutoGenerateColumns = false;
        grid.AllowUserToAddRows = false;
        grid.AllowUserToDeleteRows = false;
        grid.AllowUserToResizeRows = false;
        grid.ReadOnly = true;
        grid.RowHeadersVisible = false;
        grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        grid.MultiSelect = false;
        grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        grid.BackgroundColor = Color.White;
        grid.BorderStyle = BorderStyle.FixedSingle;
        grid.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
        grid.ColumnHeadersHeight = 32;
        grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
        grid.RowTemplate.Height = 30;
        grid.EnableHeadersVisualStyles = false;
        grid.ColumnHeadersDefaultCellStyle.BackColor = HeaderColor;
        grid.ColumnHeadersDefaultCellStyle.ForeColor = Color.White;
        grid.ColumnHeadersDefaultCellStyle.SelectionBackColor = HeaderColor;
        grid.ColumnHeadersDefaultCellStyle.SelectionForeColor = Color.White;
        grid.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
        grid.ColumnHeadersDefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
        grid.DefaultCellStyle.BackColor = Color.White;
        grid.DefaultCellStyle.ForeColor = Color.Black;
        grid.DefaultCellStyle.SelectionBackColor = Color.FromArgb(226, 232, 240);
        grid.DefaultCellStyle.SelectionForeColor = Color.Black;
        grid.DefaultCellStyle.Padding = new Padding(4, 0, 4, 0);
        grid.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(248, 250, 252);
        grid.ColumnAdded += (_, e) =>
        {
            e.Column.HeaderCell.Style.BackColor = HeaderColor;
            e.Column.HeaderCell.Style.ForeColor = Color.White;
            e.Column.HeaderCell.Style.SelectionBackColor = HeaderColor;
            e.Column.HeaderCell.Style.SelectionForeColor = Color.White;
        };
    }

    public static DataGridViewTextBoxColumn TextColumn(
        string property,
        string header,
        int fillWeight = 100,
        int minimumWidth = 70,
        bool center = false)
    {
        return new DataGridViewTextBoxColumn
        {
            Name = property,
            DataPropertyName = property,
            HeaderText = header,
            FillWeight = fillWeight,
            MinimumWidth = minimumWidth,
            SortMode = DataGridViewColumnSortMode.NotSortable,
            DefaultCellStyle = new DataGridViewCellStyle
            {
                Alignment = center
                    ? DataGridViewContentAlignment.MiddleCenter
                    : DataGridViewContentAlignment.MiddleLeft
            }
        };
    }

    public static void ShowError(IWin32Window? owner, string message)
    {
        MessageBox.Show(owner, message, "Smart Campus", MessageBoxButtons.OK, MessageBoxIcon.Warning);
    }

    public static bool Confirm(IWin32Window? owner, string message)
    {
        return MessageBox.Show(owner, message, "Confirm", MessageBoxButtons.YesNo, MessageBoxIcon.Question) ==
               DialogResult.Yes;
    }
}
