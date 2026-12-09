using SmartCampus.Client.GUI.Helpers;
using SmartCampus.Client.Models;
using SmartCampus.Client.Validation;

namespace SmartCampus.Client.GUI.Dialogs;

public sealed class StudentDialog : Form
{
    private readonly Student? _student;
    private readonly TextBox _numberBox = new();
    private readonly TextBox _nameBox = new();
    private readonly TextBox _emailBox = new();
    private readonly TextBox _phoneBox = new();
    private readonly ComboBox _departmentBox = new();
    private readonly NumericUpDown _yearBox = new();
    private readonly ComboBox _roomBox = new();
    private readonly CheckBox _activeBox = new();
    private readonly ErrorProvider _errorProvider = new();
    private readonly Label _errorLabel = new();
    private readonly Button _saveButton = new();

    public StudentDialog(Student? student, LookupData lookups)
    {
        _student = student;

        Text = student is null ? "Add Student" : "Edit Student";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        ClientSize = new Size(660, 380);
        Font = new Font("Segoe UI", 9f);

        _errorProvider.ContainerControl = this;
        _errorProvider.BlinkStyle = ErrorBlinkStyle.NeverBlink;

        var group = new GroupBox
        {
            Text = "Student information",
            Location = new Point(12, 12),
            Size = new Size(636, 285)
        };
        Controls.Add(group);

        var table = new TableLayoutPanel
        {
            Location = new Point(12, 24),
            Size = new Size(612, 250),
            ColumnCount = 4,
            RowCount = 6
        };
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 105));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 95));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        table.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
        table.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
        table.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
        table.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
        table.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
        table.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        group.Controls.Add(table);

        table.Controls.Add(CreateLabel("Student number"), 0, 0);
        _numberBox.Dock = DockStyle.Fill;
        table.Controls.Add(_numberBox, 1, 0);

        table.Controls.Add(CreateLabel("Full name"), 2, 0);
        _nameBox.Dock = DockStyle.Fill;
        table.Controls.Add(_nameBox, 3, 0);

        table.Controls.Add(CreateLabel("Email"), 0, 1);
        _emailBox.Dock = DockStyle.Fill;
        table.Controls.Add(_emailBox, 1, 1);
        table.SetColumnSpan(_emailBox, 3);

        table.Controls.Add(CreateLabel("Phone"), 0, 2);
        _phoneBox.Dock = DockStyle.Fill;
        table.Controls.Add(_phoneBox, 1, 2);

        table.Controls.Add(CreateLabel("Year"), 2, 2);
        _yearBox.Minimum = 1;
        _yearBox.Maximum = 6;
        _yearBox.Value = 1;
        _yearBox.Dock = DockStyle.Fill;
        table.Controls.Add(_yearBox, 3, 2);

        table.Controls.Add(CreateLabel("Department"), 0, 3);
        _departmentBox.Dock = DockStyle.Fill;
        _departmentBox.DropDownStyle = ComboBoxStyle.DropDown;
        _departmentBox.Items.AddRange(lookups.Departments.Cast<object>().ToArray());
        table.Controls.Add(_departmentBox, 1, 3);

        table.Controls.Add(CreateLabel("Room"), 2, 3);
        _roomBox.Dock = DockStyle.Fill;
        _roomBox.DropDownStyle = ComboBoxStyle.DropDownList;
        _roomBox.Items.Add(new Room { RoomId = 0, RoomNumber = "Unassigned" });
        foreach (var room in lookups.Rooms.Where(room => room.IsActive))
        {
            _roomBox.Items.Add(room);
        }

        _roomBox.DisplayMember = nameof(Room.DisplayName);
        table.Controls.Add(_roomBox, 3, 3);

        _activeBox.Text = "Active student";
        _activeBox.AutoSize = true;
        _activeBox.Checked = true;
        table.Controls.Add(_activeBox, 1, 4);
        table.SetColumnSpan(_activeBox, 3);

        _errorLabel.Dock = DockStyle.Fill;
        _errorLabel.ForeColor = Color.DarkRed;
        table.Controls.Add(_errorLabel, 0, 5);
        table.SetColumnSpan(_errorLabel, 4);

        var cancelButton = new Button
        {
            Text = "Cancel",
            Location = new Point(450, 312),
            Size = new Size(90, 30),
            DialogResult = DialogResult.Cancel
        };
        _saveButton.Text = "Save";
        _saveButton.Location = new Point(548, 312);
        _saveButton.Size = new Size(100, 30);
        _saveButton.Click += (_, _) => SaveStudent();
        Controls.Add(cancelButton);
        Controls.Add(_saveButton);

        AcceptButton = _saveButton;
        CancelButton = cancelButton;

        _numberBox.KeyPress += StudentNumberOnKeyPress;
        _numberBox.Validating += (_, _) =>
            _errorProvider.SetError(
                _numberBox,
                string.IsNullOrWhiteSpace(_numberBox.Text) ? "Student number is required." : string.Empty);
        _nameBox.Validating += (_, _) =>
            _errorProvider.SetError(
                _nameBox,
                string.IsNullOrWhiteSpace(_nameBox.Text) ? "Full name is required." : string.Empty);
        _emailBox.Validating += (_, _) =>
            _errorProvider.SetError(
                _emailBox,
                string.IsNullOrWhiteSpace(_emailBox.Text) ? "Email is required." : string.Empty);
        _phoneBox.Validating += (_, _) =>
            _errorProvider.SetError(
                _phoneBox,
                string.IsNullOrWhiteSpace(_phoneBox.Text) ? "Phone is required." : string.Empty);
        _departmentBox.Validating += (_, _) =>
            _errorProvider.SetError(
                _departmentBox,
                string.IsNullOrWhiteSpace(_departmentBox.Text) ? "Department is required." : string.Empty);

        if (student is not null)
        {
            _numberBox.Text = student.StudentNumber;
            _nameBox.Text = student.FullName;
            _emailBox.Text = student.Email;
            _phoneBox.Text = student.Phone;
            _departmentBox.Text = student.Department;
            _yearBox.Value = Math.Clamp(student.YearOfStudy, 1, 6);
            _activeBox.Checked = student.IsActive;
            SelectRoom(student.RoomId);
        }
        else
        {
            _roomBox.SelectedIndex = 0;
        }

        Shown += (_, _) => _nameBox.Focus();
    }

    public StudentUpsert? Result { get; private set; }

    private static Label CreateLabel(string text)
    {
        return new Label
        {
            Text = text,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft
        };
    }

    private void SelectRoom(int? roomId)
    {
        if (!roomId.HasValue)
        {
            _roomBox.SelectedIndex = 0;
            return;
        }

        for (var index = 0; index < _roomBox.Items.Count; index++)
        {
            if (_roomBox.Items[index] is Room room && room.RoomId == roomId)
            {
                _roomBox.SelectedIndex = index;
                return;
            }
        }

        _roomBox.SelectedIndex = 0;
    }

    private void SaveStudent()
    {
        _errorLabel.Text = string.Empty;
        _errorProvider.Clear();
        var request = new StudentUpsert
        {
            StudentId = _student?.StudentId ?? 0,
            StudentNumber = _numberBox.Text,
            FullName = _nameBox.Text,
            Email = _emailBox.Text,
            Phone = _phoneBox.Text,
            Department = _departmentBox.Text,
            YearOfStudy = (int)_yearBox.Value,
            RoomId = _roomBox.SelectedItem is Room { RoomId: > 0 } room ? room.RoomId : null,
            IsActive = _activeBox.Checked
        };

        var validation = Validators.ValidateStudent(request);
        if (!validation.IsValid)
        {
            ShowValidationErrors(validation);
            _errorLabel.Text = validation.Summary;
            return;
        }

        Result = request;
        DialogResult = DialogResult.OK;
        Close();
    }

    private static void StudentNumberOnKeyPress(object? sender, KeyPressEventArgs e)
    {
        if (!char.IsControl(e.KeyChar) && !char.IsDigit(e.KeyChar))
        {
            e.Handled = true;
        }
    }

    private void ShowValidationErrors(ValidationResult validation)
    {
        if (validation.Errors.TryGetValue(nameof(StudentUpsert.StudentNumber), out var numberError))
        {
            _errorProvider.SetError(_numberBox, numberError);
        }

        if (validation.Errors.TryGetValue(nameof(StudentUpsert.FullName), out var nameError))
        {
            _errorProvider.SetError(_nameBox, nameError);
        }

        if (validation.Errors.TryGetValue(nameof(StudentUpsert.Email), out var emailError))
        {
            _errorProvider.SetError(_emailBox, emailError);
        }

        if (validation.Errors.TryGetValue(nameof(StudentUpsert.Phone), out var phoneError))
        {
            _errorProvider.SetError(_phoneBox, phoneError);
        }

        if (validation.Errors.TryGetValue(nameof(StudentUpsert.Department), out var departmentError))
        {
            _errorProvider.SetError(_departmentBox, departmentError);
        }
    }
}

