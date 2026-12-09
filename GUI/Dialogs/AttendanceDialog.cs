using SmartCampus.Client.GUI.Helpers;
using SmartCampus.Client.Models;
using SmartCampus.Client.Validation;

namespace SmartCampus.Client.GUI.Dialogs;

public sealed class AttendanceDialog : Form
{
    private readonly AttendanceRecord? _record;
    private readonly ComboBox _studentBox = new();
    private readonly DateTimePicker _datePicker = new();
    private readonly ComboBox _statusBox = new();
    private readonly ComboBox _roomBox = new();
    private readonly CheckBox _checkInBox = new();
    private readonly DateTimePicker _checkInPicker = new();
    private readonly TextBox _notesBox = new();
    private readonly Label _errorLabel = new();
    private readonly Button _saveButton = new();

    public AttendanceDialog(AttendanceRecord? record, LookupData lookups)
    {
        _record = record;

        Text = record is null ? "Add Attendance" : "Edit Attendance";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        ClientSize = new Size(640, 440);
        Font = new Font("Segoe UI", 9f);

        var group = new GroupBox
        {
            Text = "Attendance information",
            Location = new Point(12, 12),
            Size = new Size(616, 345)
        };
        Controls.Add(group);

        var table = new TableLayoutPanel
        {
            Location = new Point(12, 24),
            Size = new Size(592, 310),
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
        table.RowStyles.Add(new RowStyle(SizeType.Absolute, 85));
        table.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        group.Controls.Add(table);

        _studentBox.Dock = DockStyle.Fill;
        _studentBox.DropDownStyle = ComboBoxStyle.DropDownList;
        foreach (var student in lookups.Students.OrderBy(item => item.FullName))
        {
            _studentBox.Items.Add(new StudentOption(student));
        }

        _datePicker.Dock = DockStyle.Fill;
        _datePicker.Format = DateTimePickerFormat.Short;
        _datePicker.MaxDate = DateTime.Today;
        _datePicker.MinDate = DateTime.Today.AddYears(-5);

        _statusBox.Dock = DockStyle.Fill;
        _statusBox.DropDownStyle = ComboBoxStyle.DropDownList;
        foreach (var status in Enum.GetValues<AttendanceStatus>())
        {
            _statusBox.Items.Add(status);
        }

        _roomBox.Dock = DockStyle.Fill;
        _roomBox.DropDownStyle = ComboBoxStyle.DropDownList;
        _roomBox.Items.Add(new Room { RoomId = 0, RoomNumber = "Use assigned room" });
        foreach (var room in lookups.Rooms.Where(item => item.IsActive))
        {
            _roomBox.Items.Add(room);
        }

        _roomBox.DisplayMember = nameof(Room.DisplayName);

        var checkInPanel = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            WrapContents = false
        };
        _checkInBox.Text = "Set time";
        _checkInBox.AutoSize = true;
        _checkInBox.Margin = new Padding(0, 7, 8, 0);
        _checkInPicker.Width = 90;
        _checkInPicker.Format = DateTimePickerFormat.Time;
        _checkInPicker.ShowUpDown = true;
        _checkInPicker.Margin = new Padding(0, 3, 0, 0);
        checkInPanel.Controls.Add(_checkInBox);
        checkInPanel.Controls.Add(_checkInPicker);

        _notesBox.Dock = DockStyle.Fill;
        _notesBox.Multiline = true;
        _notesBox.ScrollBars = ScrollBars.Vertical;

        _errorLabel.Dock = DockStyle.Fill;
        _errorLabel.ForeColor = Color.DarkRed;

        table.Controls.Add(CreateLabel("Student"), 0, 0);
        table.Controls.Add(_studentBox, 1, 0);
        table.Controls.Add(CreateLabel("Date"), 0, 1);
        table.Controls.Add(_datePicker, 1, 1);
        table.Controls.Add(CreateLabel("Status"), 0, 2);
        table.Controls.Add(_statusBox, 1, 2);
        table.Controls.Add(CreateLabel("Room"), 0, 3);
        table.Controls.Add(_roomBox, 1, 3);
        table.Controls.Add(CreateLabel("Check-in time"), 0, 4);
        table.Controls.Add(checkInPanel, 1, 4);
        table.Controls.Add(CreateLabel("Notes"), 0, 5);
        table.Controls.Add(_notesBox, 1, 5);
        table.Controls.Add(_errorLabel, 0, 6);
        table.SetColumnSpan(_errorLabel, 2);

        var cancelButton = new Button
        {
            Text = "Cancel",
            Location = new Point(430, 370),
            Size = new Size(90, 30),
            DialogResult = DialogResult.Cancel
        };
        _saveButton.Text = "Save";
        _saveButton.Location = new Point(528, 370);
        _saveButton.Size = new Size(100, 30);
        _saveButton.Click += (_, _) => SaveAttendance();
        Controls.Add(cancelButton);
        Controls.Add(_saveButton);

        AcceptButton = _saveButton;
        CancelButton = cancelButton;

        if (record is not null)
        {
            var options = _studentBox.Items.Cast<StudentOption>().ToList();
            var option = options.FirstOrDefault(item => item.Student.StudentId == record.StudentId);
            if (option is null)
            {
                option = new StudentOption(new Student
                {
                    StudentId = record.StudentId,
                    FullName = record.StudentName,
                    StudentNumber = record.StudentNumber,
                    RoomId = record.RoomId
                });
                _studentBox.Items.Add(option);
            }

            _studentBox.SelectedItem = option;
            _datePicker.Value = record.AttendanceDate.Date;
            _statusBox.SelectedItem = record.Status;
            SelectRoom(record.RoomId);
            _notesBox.Text = record.Notes;

            if (record.CheckInTime.HasValue)
            {
                _checkInBox.Checked = true;
                _checkInPicker.Value = record.CheckInTime.Value;
            }
        }
        else
        {
            if (_studentBox.Items.Count > 0)
            {
                _studentBox.SelectedIndex = 0;
            }

            _datePicker.Value = DateTime.Today;
            _statusBox.SelectedItem = AttendanceStatus.Present;
            _roomBox.SelectedIndex = 0;
            _checkInBox.Checked = true;
            _checkInPicker.Value = DateTime.Now;
        }

        _statusBox.SelectedIndexChanged += (_, _) => UpdateCheckInState();
        _checkInBox.CheckedChanged += (_, _) => _checkInPicker.Enabled = _checkInBox.Checked;
        UpdateCheckInState();
    }

    public AttendanceUpsert? Result { get; private set; }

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

    private void UpdateCheckInState()
    {
        if (_statusBox.SelectedItem is not AttendanceStatus status)
        {
            return;
        }

        var applies = status is AttendanceStatus.Present or AttendanceStatus.Late;
        _checkInBox.Enabled = applies;
        if (!applies)
        {
            _checkInBox.Checked = false;
        }

        _checkInPicker.Enabled = _checkInBox.Checked;
    }

    private void SaveAttendance()
    {
        _errorLabel.Text = string.Empty;
        if (_studentBox.SelectedItem is not StudentOption option)
        {
            _errorLabel.Text = "Select a student.";
            return;
        }

        if (_statusBox.SelectedItem is not AttendanceStatus status)
        {
            _errorLabel.Text = "Select a status.";
            return;
        }

        var request = new AttendanceUpsert
        {
            AttendanceId = _record?.AttendanceId ?? 0,
            StudentId = option.Student.StudentId,
            RoomId = _roomBox.SelectedItem is Room { RoomId: > 0 } room ? room.RoomId : null,
            AttendanceDate = _datePicker.Value.Date,
            Status = status,
            CheckInTime = _checkInBox.Checked
                ? _datePicker.Value.Date.Add(_checkInPicker.Value.TimeOfDay)
                : null,
            Notes = _notesBox.Text
        };

        var validation = Validators.ValidateAttendance(request);
        if (!validation.IsValid)
        {
            _errorLabel.Text = validation.Summary;
            return;
        }

        Result = request;
        DialogResult = DialogResult.OK;
        Close();
    }

    private sealed class StudentOption
    {
        public StudentOption(Student student)
        {
            Student = student;
        }

        public Student Student { get; }

        public override string ToString()
        {
            return $"{Student.FullName} ({Student.StudentNumber})";
        }
    }
}

