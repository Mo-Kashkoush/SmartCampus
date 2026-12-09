using SmartCampus.Client.GUI.Dialogs;
using SmartCampus.Client.GUI.Helpers;
using SmartCampus.Client.DataAccess;
using SmartCampus.Client.Models;
using SmartCampus.Client.Validation;

namespace SmartCampus.Client.GUI.Pages;

public sealed class StudentsPage : CampusPage
{
    private readonly TextBox _searchBox = new();
    private readonly ComboBox _departmentBox = new();
    private readonly ComboBox _roomBox = new();
    private readonly ComboBox _statusBox = new();
    private readonly Button _addButton = new();
    private readonly Button _deleteButton = new();
    private readonly Button _refreshButton = new();
    private readonly DataGridView _grid = new();
    private readonly Label _summaryLabel = new();

    private readonly TextBox _editNumberBox = new();
    private readonly TextBox _editNameBox = new();
    private readonly TextBox _editEmailBox = new();
    private readonly TextBox _editPhoneBox = new();
    private readonly ComboBox _editDepartmentBox = new();
    private readonly NumericUpDown _editYearBox = new();
    private readonly ComboBox _editRoomBox = new();
    private readonly CheckBox _editActiveBox = new();
    private readonly Button _saveEditButton = new();
    private readonly Label _editHintLabel = new();
    private readonly ErrorProvider _errorProvider = new();

    private LookupData? _lookups;
    private List<Student> _students = new();
    private bool _suppressFilters;
    private bool _loadingEditor;
    private bool _loaded;

    public StudentsPage(ICampusDataService dataService) : base(dataService)
    {
        Padding = new Padding(6);

        _errorProvider.ContainerControl = this;
        _errorProvider.BlinkStyle = ErrorBlinkStyle.NeverBlink;

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 4
        };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 68));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 22));
        Controls.Add(root);

        var filterGroup = new GroupBox
        {
            Text = "Filters",
            Dock = DockStyle.Fill,
            Padding = new Padding(8, 6, 8, 6)
        };
        var filters = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            WrapContents = false,
            AutoScroll = true
        };
        _searchBox.Width = 180;
        _departmentBox.Width = 150;
        _departmentBox.DropDownStyle = ComboBoxStyle.DropDownList;
        _roomBox.Width = 130;
        _roomBox.DropDownStyle = ComboBoxStyle.DropDownList;
        _statusBox.Width = 100;
        _statusBox.DropDownStyle = ComboBoxStyle.DropDownList;
        _statusBox.Items.AddRange(new object[] { "All", "Active", "Inactive" });
        _statusBox.SelectedIndex = 0;

        var resetButton = new Button
        {
            Text = "Reset",
            Width = 70,
            Height = 25
        };
        resetButton.Click += (_, _) =>
        {
            _suppressFilters = true;
            _searchBox.Clear();
            if (_departmentBox.Items.Count > 0)
            {
                _departmentBox.SelectedIndex = 0;
            }

            if (_roomBox.Items.Count > 0)
            {
                _roomBox.SelectedIndex = 0;
            }

            _statusBox.SelectedIndex = 0;
            _suppressFilters = false;
            ApplyFilter();
        };

        filters.Controls.Add(CreateFilterLabel("Search:"));
        filters.Controls.Add(_searchBox);
        filters.Controls.Add(CreateFilterLabel("Department:"));
        filters.Controls.Add(_departmentBox);
        filters.Controls.Add(CreateFilterLabel("Room:"));
        filters.Controls.Add(_roomBox);
        filters.Controls.Add(CreateFilterLabel("Status:"));
        filters.Controls.Add(_statusBox);
        filters.Controls.Add(resetButton);
        filterGroup.Controls.Add(filters);
        root.Controls.Add(filterGroup, 0, 0);

        var actions = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            WrapContents = false,
            Padding = new Padding(0, 6, 0, 0)
        };
        _addButton.Text = "Add Student";
        _addButton.Width = 110;
        _addButton.Height = 28;
        _deleteButton.Text = "Delete";
        _deleteButton.Width = 80;
        _deleteButton.Height = 28;
        _refreshButton.Text = "Refresh";
        _refreshButton.Width = 80;
        _refreshButton.Height = 28;
        _addButton.Click += async (_, _) => await AddStudentAsync();
        _deleteButton.Click += async (_, _) => await DeleteStudentAsync();
        _refreshButton.Click += async (_, _) => await RefreshAsync();
        actions.Controls.Add(_addButton);
        actions.Controls.Add(_deleteButton);
        actions.Controls.Add(_refreshButton);
        root.Controls.Add(actions, 0, 1);

        var content = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1
        };
        content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 68));
        content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 32));

        var gridGroup = new GroupBox
        {
            Text = "Student list",
            Dock = DockStyle.Fill,
            Padding = new Padding(8)
        };
        FormHelper.StyleGrid(_grid);
        _grid.Dock = DockStyle.Fill;
        _grid.Columns.Add(FormHelper.TextColumn(nameof(Student.StudentNumber), "Student No.", 70, 80));
        _grid.Columns.Add(FormHelper.TextColumn(nameof(Student.FullName), "Name", 120, 120));
        _grid.Columns.Add(FormHelper.TextColumn(nameof(Student.Department), "Department", 120, 110));
        _grid.Columns.Add(FormHelper.TextColumn(nameof(Student.YearOfStudy), "Year", 45, 55, true));
        _grid.Columns.Add(FormHelper.TextColumn(nameof(Student.RoomNumber), "Room", 60, 65, true));
        _grid.Columns.Add(FormHelper.TextColumn(nameof(Student.Email), "Email", 150, 140));
        _grid.Columns.Add(FormHelper.TextColumn(nameof(Student.Phone), "Phone", 85, 90));
        _grid.Columns.Add(FormHelper.TextColumn(nameof(Student.IsActive), "Active", 50, 55, true));
        _grid.CellFormatting += GridOnCellFormatting;
        _grid.SelectionChanged += GridOnSelectionChanged;
        _grid.CellClick += GridOnCellClick;
        gridGroup.Controls.Add(_grid);
        content.Controls.Add(gridGroup, 0, 0);

        var editorGroup = new GroupBox
        {
            Text = "Selected student",
            Dock = DockStyle.Fill,
            Padding = new Padding(10)
        };
        var editor = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 10
        };
        editor.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 92));
        editor.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        for (var row = 0; row < 8; row++)
        {
            editor.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
        }

        editor.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
        editor.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        _editNumberBox.Dock = DockStyle.Fill;
        _editNumberBox.MaxLength = 20;
        _editNameBox.Dock = DockStyle.Fill;
        _editEmailBox.Dock = DockStyle.Fill;
        _editPhoneBox.Dock = DockStyle.Fill;
        _editDepartmentBox.Dock = DockStyle.Fill;
        _editDepartmentBox.DropDownStyle = ComboBoxStyle.DropDown;
        _editYearBox.Dock = DockStyle.Fill;
        _editYearBox.Minimum = 1;
        _editYearBox.Maximum = 6;
        _editYearBox.Value = 1;
        _editRoomBox.Dock = DockStyle.Fill;
        _editRoomBox.DropDownStyle = ComboBoxStyle.DropDownList;
        _editActiveBox.Text = "Active student";
        _editActiveBox.AutoSize = true;
        _editActiveBox.Margin = new Padding(3, 6, 3, 0);
        _saveEditButton.Text = "Save Changes";
        _saveEditButton.Dock = DockStyle.Fill;
        _saveEditButton.Click += async (_, _) => await SaveSelectedStudentAsync();
        _editHintLabel.Dock = DockStyle.Fill;
        _editHintLabel.ForeColor = SystemColors.GrayText;
        _editHintLabel.Text = "Select a student from the list.";
        _editHintLabel.TextAlign = ContentAlignment.TopLeft;

        editor.Controls.Add(CreateEditorLabel("Student number"), 0, 0);
        editor.Controls.Add(_editNumberBox, 1, 0);
        editor.Controls.Add(CreateEditorLabel("Full name"), 0, 1);
        editor.Controls.Add(_editNameBox, 1, 1);
        editor.Controls.Add(CreateEditorLabel("Email"), 0, 2);
        editor.Controls.Add(_editEmailBox, 1, 2);
        editor.Controls.Add(CreateEditorLabel("Phone"), 0, 3);
        editor.Controls.Add(_editPhoneBox, 1, 3);
        editor.Controls.Add(CreateEditorLabel("Department"), 0, 4);
        editor.Controls.Add(_editDepartmentBox, 1, 4);
        editor.Controls.Add(CreateEditorLabel("Year"), 0, 5);
        editor.Controls.Add(_editYearBox, 1, 5);
        editor.Controls.Add(CreateEditorLabel("Room"), 0, 6);
        editor.Controls.Add(_editRoomBox, 1, 6);
        editor.Controls.Add(_editActiveBox, 0, 7);
        editor.SetColumnSpan(_editActiveBox, 2);
        editor.Controls.Add(_saveEditButton, 0, 8);
        editor.SetColumnSpan(_saveEditButton, 2);
        editor.Controls.Add(_editHintLabel, 0, 9);
        editor.SetColumnSpan(_editHintLabel, 2);
        editorGroup.Controls.Add(editor);
        content.Controls.Add(editorGroup, 1, 0);
        root.Controls.Add(content, 0, 2);

        _summaryLabel.Dock = DockStyle.Fill;
        _summaryLabel.TextAlign = ContentAlignment.MiddleLeft;
        _summaryLabel.ForeColor = SystemColors.GrayText;
        root.Controls.Add(_summaryLabel, 0, 3);

        _searchBox.TextChanged += OnFilterChanged;
        _departmentBox.SelectedIndexChanged += OnFilterChanged;
        _roomBox.SelectedIndexChanged += OnFilterChanged;
        _statusBox.SelectedIndexChanged += OnFilterChanged;

        _editNumberBox.KeyPress += StudentNumberOnKeyPress;
        _editNumberBox.Validating += (_, _) =>
            _errorProvider.SetError(
                _editNumberBox,
                string.IsNullOrWhiteSpace(_editNumberBox.Text) ? "Student number is required." : string.Empty);
        _editNameBox.Validating += (_, _) =>
            _errorProvider.SetError(
                _editNameBox,
                string.IsNullOrWhiteSpace(_editNameBox.Text) ? "Full name is required." : string.Empty);
        _editEmailBox.Validating += (_, _) =>
            _errorProvider.SetError(
                _editEmailBox,
                string.IsNullOrWhiteSpace(_editEmailBox.Text) ? "Email is required." : string.Empty);
        _editPhoneBox.Validating += (_, _) =>
            _errorProvider.SetError(
                _editPhoneBox,
                string.IsNullOrWhiteSpace(_editPhoneBox.Text) ? "Phone is required." : string.Empty);
        _editDepartmentBox.Validating += (_, _) =>
            _errorProvider.SetError(
                _editDepartmentBox,
                string.IsNullOrWhiteSpace(_editDepartmentBox.Text) ? "Department is required." : string.Empty);

        UpdateButtons();
        ClearEditor();
    }

    public override IReadOnlyCollection<CampusDataChange> WatchedChanges => new[]
    {
        CampusDataChange.Students,
        CampusDataChange.Rooms
    };

    protected override async Task LoadAsync()
    {
        _addButton.Enabled = false;
        _refreshButton.Enabled = false;
        try
        {
            var selectedId = (_grid.CurrentRow?.DataBoundItem as Student)?.StudentId;
            await LoadLookupsAsync();

            _students = await DataService.GetStudentsAsync(new StudentQuery());
            _loaded = true;
            ApplyFilter(selectedId);
        }
        finally
        {
            _addButton.Enabled = true;
            _refreshButton.Enabled = true;
            UpdateButtons();
        }
    }

    private async Task LoadLookupsAsync()
    {
        var department = _departmentBox.SelectedItem?.ToString();
        var roomId = (_roomBox.SelectedItem as Room)?.RoomId;
        _lookups = await DataService.GetLookupsAsync();

        _suppressFilters = true;
        try
        {
            _departmentBox.Items.Clear();
            _departmentBox.Items.Add("All departments");
            foreach (var item in _lookups.Departments)
            {
                _departmentBox.Items.Add(item);
            }

            _departmentBox.SelectedIndex = 0;
            if (!string.IsNullOrWhiteSpace(department) && department != "All departments")
            {
                var index = _departmentBox.Items.IndexOf(department);
                if (index >= 0)
                {
                    _departmentBox.SelectedIndex = index;
                }
            }

            _roomBox.Items.Clear();
            _roomBox.Items.Add(new Room { RoomId = 0, RoomNumber = "All rooms" });
            foreach (var room in _lookups.Rooms)
            {
                _roomBox.Items.Add(room);
            }

            _roomBox.DisplayMember = nameof(Room.DisplayName);
            _roomBox.SelectedIndex = 0;

            if (roomId is > 0)
            {
                for (var index = 0; index < _roomBox.Items.Count; index++)
                {
                    if (_roomBox.Items[index] is Room candidate && candidate.RoomId == roomId)
                    {
                        _roomBox.SelectedIndex = index;
                        break;
                    }
                }
            }

            _editDepartmentBox.Items.Clear();
            foreach (var item in _lookups.Departments)
            {
                _editDepartmentBox.Items.Add(item);
            }

            _editRoomBox.Items.Clear();
            _editRoomBox.Items.Add(new Room { RoomId = 0, RoomNumber = "Unassigned" });
            foreach (var room in _lookups.Rooms)
            {
                _editRoomBox.Items.Add(room);
            }

            _editRoomBox.DisplayMember = nameof(Room.DisplayName);
        }
        finally
        {
            _suppressFilters = false;
        }
    }

    private static Label CreateFilterLabel(string text)
    {
        return new Label
        {
            Text = text,
            AutoSize = true,
            Margin = new Padding(0, 6, 4, 0)
        };
    }

    private static Label CreateEditorLabel(string text)
    {
        return new Label
        {
            Text = text,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft
        };
    }

    private void OnFilterChanged(object? sender, EventArgs e)
    {
        if (!_suppressFilters && _loaded)
        {
            ApplyFilter();
        }
    }

    private void ApplyFilter(int? selectedId = null)
    {
        if (!_loaded)
        {
            return;
        }

        selectedId ??= (_grid.CurrentRow?.DataBoundItem as Student)?.StudentId;
        IEnumerable<Student> students = _students;

        var search = _searchBox.Text.Trim();
        if (search.Length > 0)
        {
            students = students.Where(student =>
                student.FullName.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                student.StudentNumber.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                student.Email.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                student.Phone.Contains(search, StringComparison.OrdinalIgnoreCase));
        }

        var department = _departmentBox.SelectedIndex > 0 ? _departmentBox.SelectedItem?.ToString() : null;
        if (!string.IsNullOrWhiteSpace(department))
        {
            students = students.Where(student =>
                student.Department.Equals(department, StringComparison.OrdinalIgnoreCase));
        }

        if (_roomBox.SelectedItem is Room { RoomId: > 0 } room)
        {
            students = students.Where(student => student.RoomId == room.RoomId);
        }

        students = _statusBox.SelectedIndex switch
        {
            1 => students.Where(student => student.IsActive),
            2 => students.Where(student => !student.IsActive),
            _ => students
        };

        var list = students.OrderBy(student => student.FullName).ToList();
        _grid.DataSource = list;
        _summaryLabel.Text = $"{list.Count} students shown. {list.Count(student => student.IsActive)} active.";
        SelectStudent(selectedId);
    }

    private void GridOnSelectionChanged(object? sender, EventArgs e)
    {
        UpdateButtons();
        LoadSelectedStudent();
    }

    private void GridOnCellClick(object? sender, DataGridViewCellEventArgs e)
    {
        if (e.RowIndex >= 0)
        {
            LoadSelectedStudent();
        }
    }

    private void GridOnCellFormatting(object? sender, DataGridViewCellFormattingEventArgs e)
    {
        if (e.RowIndex < 0)
        {
            return;
        }

        var column = _grid.Columns[e.ColumnIndex].Name;
        if (column == nameof(Student.YearOfStudy) && e.Value is int year)
        {
            e.Value = $"Year {year}";
            e.FormattingApplied = true;
        }
        else if (column == nameof(Student.IsActive) && e.Value is bool active)
        {
            e.Value = active ? "Yes" : "No";
            e.FormattingApplied = true;
        }
        else if (column == nameof(Student.RoomNumber) && (e.Value is null || e.Value == DBNull.Value))
        {
            e.Value = "-";
            e.FormattingApplied = true;
        }
    }

    private void SelectStudent(int? studentId)
    {
        if (studentId is null)
        {
            LoadSelectedStudent();
            UpdateButtons();
            return;
        }

        foreach (DataGridViewRow row in _grid.Rows)
        {
            if (row.DataBoundItem is Student student && student.StudentId == studentId)
            {
                row.Selected = true;
                _grid.CurrentCell = row.Cells[0];
                break;
            }
        }

        UpdateButtons();
    }

    private void LoadSelectedStudent()
    {
        if (_loadingEditor)
        {
            return;
        }

        _loadingEditor = true;
        try
        {
            if (_grid.CurrentRow?.DataBoundItem is not Student student)
            {
                ClearEditor();
                return;
            }

            _editNumberBox.Text = student.StudentNumber;
            _editNameBox.Text = student.FullName;
            _editEmailBox.Text = student.Email;
            _editPhoneBox.Text = student.Phone;
            _editDepartmentBox.Text = student.Department;
            _editYearBox.Value = Math.Clamp(student.YearOfStudy, 1, 6);
            _editActiveBox.Checked = student.IsActive;
            SelectEditorRoom(student.RoomId);
            _saveEditButton.Enabled = true;
            _editHintLabel.Text = $"Editing {student.FullName}.";
            _errorProvider.Clear();
        }
        finally
        {
            _loadingEditor = false;
        }
    }

    private void ClearEditor()
    {
        _editNumberBox.Clear();
        _editNameBox.Clear();
        _editEmailBox.Clear();
        _editPhoneBox.Clear();
        _editDepartmentBox.Text = string.Empty;
        _editYearBox.Value = 1;
        if (_editRoomBox.Items.Count > 0)
        {
            _editRoomBox.SelectedIndex = 0;
        }

        _editActiveBox.Checked = false;
        _saveEditButton.Enabled = false;
        _editHintLabel.Text = "Select a student from the list.";
        _errorProvider.Clear();
    }

    private void SelectEditorRoom(int? roomId)
    {
        if (_editRoomBox.Items.Count == 0)
        {
            return;
        }

        if (!roomId.HasValue)
        {
            _editRoomBox.SelectedIndex = 0;
            return;
        }

        for (var index = 0; index < _editRoomBox.Items.Count; index++)
        {
            if (_editRoomBox.Items[index] is Room room && room.RoomId == roomId)
            {
                _editRoomBox.SelectedIndex = index;
                return;
            }
        }

        _editRoomBox.SelectedIndex = 0;
    }

    private void UpdateButtons()
    {
        var selected = _grid.CurrentRow?.DataBoundItem is Student;
        _deleteButton.Enabled = selected && DataService.CurrentUser?.Role == UserRole.Admin;
    }

    private async Task SaveSelectedStudentAsync()
    {
        if (_grid.CurrentRow?.DataBoundItem is not Student student)
        {
            return;
        }

        var request = new StudentUpsert
        {
            StudentId = student.StudentId,
            StudentNumber = _editNumberBox.Text,
            FullName = _editNameBox.Text,
            Email = _editEmailBox.Text,
            Phone = _editPhoneBox.Text,
            Department = _editDepartmentBox.Text,
            YearOfStudy = (int)_editYearBox.Value,
            RoomId = _editRoomBox.SelectedItem is Room { RoomId: > 0 } room ? room.RoomId : null,
            IsActive = _editActiveBox.Checked
        };

        var validation = Validators.ValidateStudent(request);
        ShowValidationErrors(validation);
        if (!validation.IsValid)
        {
            _summaryLabel.Text = "Please correct the highlighted fields.";
            return;
        }

        try
        {
            _saveEditButton.Enabled = false;
            await DataService.UpdateStudentAsync(request);
            await RefreshAsync();
            _summaryLabel.Text = "Student updated.";
        }
        catch (Exception ex)
        {
            FormHelper.ShowError(FindForm(), ex.Message);
        }
        finally
        {
            _saveEditButton.Enabled = true;
        }
    }

    private void ShowValidationErrors(ValidationResult validation)
    {
        _errorProvider.Clear();
        if (validation.Errors.TryGetValue(nameof(StudentUpsert.StudentNumber), out var numberError))
        {
            _errorProvider.SetError(_editNumberBox, numberError);
        }

        if (validation.Errors.TryGetValue(nameof(StudentUpsert.FullName), out var nameError))
        {
            _errorProvider.SetError(_editNameBox, nameError);
        }

        if (validation.Errors.TryGetValue(nameof(StudentUpsert.Email), out var emailError))
        {
            _errorProvider.SetError(_editEmailBox, emailError);
        }

        if (validation.Errors.TryGetValue(nameof(StudentUpsert.Phone), out var phoneError))
        {
            _errorProvider.SetError(_editPhoneBox, phoneError);
        }

        if (validation.Errors.TryGetValue(nameof(StudentUpsert.Department), out var departmentError))
        {
            _errorProvider.SetError(_editDepartmentBox, departmentError);
        }
    }

    private static void StudentNumberOnKeyPress(object? sender, KeyPressEventArgs e)
    {
        if (!char.IsControl(e.KeyChar) && !char.IsDigit(e.KeyChar))
        {
            e.Handled = true;
        }
    }

    private async Task AddStudentAsync()
    {
        _lookups ??= await DataService.GetLookupsAsync();
        using var dialog = new StudentDialog(null, _lookups);
        if (dialog.ShowDialog(FindForm()) != DialogResult.OK || dialog.Result is null)
        {
            return;
        }

        try
        {
            await DataService.CreateStudentAsync(dialog.Result);
            await RefreshAsync();
            _summaryLabel.Text = "Student added.";
        }
        catch (Exception ex)
        {
            FormHelper.ShowError(FindForm(), ex.Message);
        }
    }

    private async Task DeleteStudentAsync()
    {
        if (_grid.CurrentRow?.DataBoundItem is not Student student)
        {
            return;
        }

        if (!FormHelper.Confirm(
                FindForm(),
                $"Delete {student.FullName} ({student.StudentNumber}) and all related attendance records?"))
        {
            return;
        }

        try
        {
            await DataService.DeleteStudentAsync(student.StudentId);
            await RefreshAsync();
            _summaryLabel.Text = "Student deleted.";
        }
        catch (Exception ex)
        {
            FormHelper.ShowError(FindForm(), ex.Message);
        }
    }
}
