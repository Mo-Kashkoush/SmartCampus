using SmartCampus.Client.GUI.Helpers;
using SmartCampus.Client.Models;
using SmartCampus.Client.Validation;

namespace SmartCampus.Client.GUI.Dialogs;

public sealed class RoomDialog : Form
{
    private readonly Room? _room;
    private readonly TextBox _numberBox = new();
    private readonly TextBox _buildingBox = new();
    private readonly NumericUpDown _capacityBox = new();
    private readonly ComboBox _typeBox = new();
    private readonly ComboBox _statusBox = new();
    private readonly CheckBox _activeBox = new();
    private readonly ErrorProvider _errorProvider = new();
    private readonly Label _errorLabel = new();
    private readonly Button _saveButton = new();

    public RoomDialog(Room? room)
    {
        _room = room;

        Text = room is null ? "Add Room" : "Edit Room";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        ClientSize = new Size(540, 385);
        Font = new Font("Segoe UI", 9f);

        _errorProvider.ContainerControl = this;
        _errorProvider.BlinkStyle = ErrorBlinkStyle.NeverBlink;

        var group = new GroupBox
        {
            Text = "Room information",
            Location = new Point(12, 12),
            Size = new Size(516, 285)
        };
        Controls.Add(group);

        var table = new TableLayoutPanel
        {
            Location = new Point(12, 24),
            Size = new Size(492, 250),
            ColumnCount = 2,
            RowCount = 7
        };
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 100));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        table.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
        table.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
        table.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
        table.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
        table.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
        table.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
        table.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        group.Controls.Add(table);

        _numberBox.Dock = DockStyle.Fill;
        _buildingBox.Dock = DockStyle.Fill;
        _capacityBox.Minimum = 1;
        _capacityBox.Maximum = 500;
        _capacityBox.Value = 30;
        _capacityBox.Dock = DockStyle.Fill;
        _typeBox.Dock = DockStyle.Fill;
        _typeBox.DropDownStyle = ComboBoxStyle.DropDownList;
        _typeBox.Items.AddRange(new object[] { "Classroom", "Computer Lab", "Lecture Hall", "Study Room" });
        _statusBox.Dock = DockStyle.Fill;
        _statusBox.DropDownStyle = ComboBoxStyle.DropDownList;
        _statusBox.Items.AddRange(Enum.GetValues<RoomStatus>().Cast<object>().ToArray());

        _activeBox.Text = "Active room";
        _activeBox.AutoSize = true;
        _activeBox.Checked = true;
        _errorLabel.Dock = DockStyle.Fill;
        _errorLabel.ForeColor = Color.DarkRed;

        table.Controls.Add(CreateLabel("Room number"), 0, 0);
        table.Controls.Add(_numberBox, 1, 0);
        table.Controls.Add(CreateLabel("Building"), 0, 1);
        table.Controls.Add(_buildingBox, 1, 1);
        table.Controls.Add(CreateLabel("Capacity"), 0, 2);
        table.Controls.Add(_capacityBox, 1, 2);
        table.Controls.Add(CreateLabel("Room type"), 0, 3);
        table.Controls.Add(_typeBox, 1, 3);
        table.Controls.Add(CreateLabel("Status"), 0, 4);
        table.Controls.Add(_statusBox, 1, 4);
        table.Controls.Add(_activeBox, 0, 5);
        table.SetColumnSpan(_activeBox, 2);
        table.Controls.Add(_errorLabel, 0, 6);
        table.SetColumnSpan(_errorLabel, 2);

        var cancelButton = new Button
        {
            Text = "Cancel",
            Location = new Point(330, 315),
            Size = new Size(90, 30),
            DialogResult = DialogResult.Cancel
        };
        _saveButton.Text = "Save";
        _saveButton.Location = new Point(428, 315);
        _saveButton.Size = new Size(100, 30);
        _saveButton.Click += (_, _) => SaveRoom();
        Controls.Add(cancelButton);
        Controls.Add(_saveButton);

        AcceptButton = _saveButton;
        CancelButton = cancelButton;

        _numberBox.Validating += (_, _) =>
            _errorProvider.SetError(
                _numberBox,
                string.IsNullOrWhiteSpace(_numberBox.Text) ? "Room number is required." : string.Empty);
        _buildingBox.Validating += (_, _) =>
            _errorProvider.SetError(
                _buildingBox,
                string.IsNullOrWhiteSpace(_buildingBox.Text) ? "Building is required." : string.Empty);

        if (room is not null)
        {
            _numberBox.Text = room.RoomNumber;
            _buildingBox.Text = room.Building;
            _capacityBox.Value = Math.Clamp(room.Capacity, 1, 500);
            _typeBox.Text = room.RoomType;
            _statusBox.SelectedItem = room.Status;
            _activeBox.Checked = room.IsActive;
        }
        else
        {
            _typeBox.SelectedIndex = 0;
            _statusBox.SelectedItem = RoomStatus.Available;
        }

        Shown += (_, _) => _numberBox.Focus();
    }

    public RoomUpsert? Result { get; private set; }

    private static Label CreateLabel(string text)
    {
        return new Label
        {
            Text = text,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft
        };
    }

    private void SaveRoom()
    {
        _errorLabel.Text = string.Empty;
        _errorProvider.Clear();
        var request = new RoomUpsert
        {
            RoomId = _room?.RoomId ?? 0,
            RoomNumber = _numberBox.Text,
            Building = _buildingBox.Text,
            Capacity = (int)_capacityBox.Value,
            RoomType = _typeBox.Text,
            Status = _statusBox.SelectedItem is RoomStatus status ? status : RoomStatus.Available,
            IsActive = _activeBox.Checked
        };

        var validation = Validators.ValidateRoom(request);
        if (!validation.IsValid)
        {
            if (validation.Errors.TryGetValue(nameof(RoomUpsert.RoomNumber), out var numberError))
            {
                _errorProvider.SetError(_numberBox, numberError);
            }

            if (validation.Errors.TryGetValue(nameof(RoomUpsert.Building), out var buildingError))
            {
                _errorProvider.SetError(_buildingBox, buildingError);
            }

            _errorLabel.Text = validation.Summary;
            return;
        }

        Result = request;
        DialogResult = DialogResult.OK;
        Close();
    }
}

