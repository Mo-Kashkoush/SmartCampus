using SmartCampus.Client.GUI.Helpers;
using SmartCampus.Client.Models;
using SmartCampus.Client.Validation;

namespace SmartCampus.Client.GUI.Dialogs;

public sealed class NotificationDialog : Form
{
    private readonly Notification? _notification;
    private readonly TextBox _titleBox = new();
    private readonly TextBox _messageBox = new();
    private readonly ComboBox _audienceBox = new();
    private readonly ComboBox _priorityBox = new();
    private readonly Label _errorLabel = new();
    private readonly Button _saveButton = new();

    public NotificationDialog(Notification? notification)
    {
        _notification = notification;

        Text = notification is null ? "New Notification" : "Edit Notification";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        ClientSize = new Size(600, 400);
        Font = new Font("Segoe UI", 9f);

        var group = new GroupBox
        {
            Text = "Notification information",
            Location = new Point(12, 12),
            Size = new Size(576, 305)
        };
        Controls.Add(group);

        var table = new TableLayoutPanel
        {
            Location = new Point(12, 24),
            Size = new Size(552, 270),
            ColumnCount = 2,
            RowCount = 5
        };
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 90));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        table.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
        table.RowStyles.Add(new RowStyle(SizeType.Absolute, 120));
        table.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
        table.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
        table.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        group.Controls.Add(table);

        _titleBox.Dock = DockStyle.Fill;
        _messageBox.Dock = DockStyle.Fill;
        _messageBox.Multiline = true;
        _messageBox.ScrollBars = ScrollBars.Vertical;

        _audienceBox.Dock = DockStyle.Fill;
        _audienceBox.DropDownStyle = ComboBoxStyle.DropDownList;
        _audienceBox.Items.AddRange(new object[]
        {
            NotificationAudiences.All,
            NotificationAudiences.Admin,
            NotificationAudiences.Staff
        });

        _priorityBox.Dock = DockStyle.Fill;
        _priorityBox.DropDownStyle = ComboBoxStyle.DropDownList;
        _priorityBox.Items.AddRange(new object[]
        {
            NotificationPriorities.Low,
            NotificationPriorities.Normal,
            NotificationPriorities.High
        });

        _errorLabel.Dock = DockStyle.Fill;
        _errorLabel.ForeColor = Color.DarkRed;

        table.Controls.Add(CreateLabel("Title"), 0, 0);
        table.Controls.Add(_titleBox, 1, 0);
        table.Controls.Add(CreateLabel("Message"), 0, 1);
        table.Controls.Add(_messageBox, 1, 1);
        table.Controls.Add(CreateLabel("Audience"), 0, 2);
        table.Controls.Add(_audienceBox, 1, 2);
        table.Controls.Add(CreateLabel("Priority"), 0, 3);
        table.Controls.Add(_priorityBox, 1, 3);
        table.Controls.Add(_errorLabel, 0, 4);
        table.SetColumnSpan(_errorLabel, 2);

        var cancelButton = new Button
        {
            Text = "Cancel",
            Location = new Point(390, 330),
            Size = new Size(90, 30),
            DialogResult = DialogResult.Cancel
        };
        _saveButton.Text = "Save";
        _saveButton.Location = new Point(488, 330);
        _saveButton.Size = new Size(100, 30);
        _saveButton.Click += (_, _) => SaveNotification();
        Controls.Add(cancelButton);
        Controls.Add(_saveButton);

        AcceptButton = _saveButton;
        CancelButton = cancelButton;

        if (notification is not null)
        {
            _titleBox.Text = notification.Title;
            _messageBox.Text = notification.Message;
            _audienceBox.SelectedItem = notification.Audience;
            _priorityBox.SelectedItem = notification.Priority;
        }
        else
        {
            _audienceBox.SelectedItem = NotificationAudiences.All;
            _priorityBox.SelectedItem = NotificationPriorities.Normal;
        }

        Shown += (_, _) => _titleBox.Focus();
    }

    public NotificationUpsert? Result { get; private set; }

    private static Label CreateLabel(string text)
    {
        return new Label
        {
            Text = text,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft
        };
    }

    private void SaveNotification()
    {
        _errorLabel.Text = string.Empty;
        var request = new NotificationUpsert
        {
            NotificationId = _notification?.NotificationId ?? 0,
            Title = _titleBox.Text,
            Message = _messageBox.Text,
            Audience = _audienceBox.SelectedItem?.ToString() ?? NotificationAudiences.All,
            Priority = _priorityBox.SelectedItem?.ToString() ?? NotificationPriorities.Normal
        };

        var validation = Validators.ValidateNotification(request);
        if (!validation.IsValid)
        {
            _errorLabel.Text = validation.Summary;
            return;
        }

        Result = request;
        DialogResult = DialogResult.OK;
        Close();
    }
}

