using SmartCampus.Client.GUI.Helpers;
using SmartCampus.Client.DataAccess;
using SmartCampus.Client.Models;
using SmartCampus.Client.Validation;

namespace SmartCampus.Client.GUI;

public sealed class LoginForm : Form
{
    private readonly ICampusDataService _dataService;
    private readonly TextBox _usernameBox = new();
    private readonly TextBox _passwordBox = new();
    private readonly CheckBox _showPasswordBox = new();
    private readonly Label _errorLabel = new();
    private readonly Button _loginButton = new();

    public LoginForm(ICampusDataService dataService)
    {
        _dataService = dataService;

        Text = "Integrated Smart Campus System - Login";
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        MinimizeBox = false;
        ClientSize = new Size(760, 470);
        BackColor = SystemColors.Control;
        Font = new Font("Segoe UI", 9f);

        var header = new Panel
        {
            Dock = DockStyle.Top,
            Height = 64,
            BackColor = FormHelper.HeaderColor
        };
        var titleLabel = new Label
        {
            Text = "Integrated Smart Campus System",
            AutoSize = true,
            Font = new Font("Segoe UI", 15f, FontStyle.Bold),
            ForeColor = Color.White,
            Location = new Point(24, 10)
        };
        var subtitleLabel = new Label
        {
            Text = "Students, rooms, attendance, reports and notifications - SQL Server database",
            AutoSize = true,
            Font = new Font("Segoe UI", 9f),
            ForeColor = Color.FromArgb(203, 213, 225),
            Location = new Point(26, 37)
        };
        header.Controls.Add(titleLabel);
        header.Controls.Add(subtitleLabel);
        Controls.Add(header);

        var signInGroup = new GroupBox
        {
            Text = "Sign in",
            Location = new Point(80, 100),
            Size = new Size(600, 290)
        };
        Controls.Add(signInGroup);

        var usernameLabel = new Label
        {
            Text = "Username",
            AutoSize = true,
            Location = new Point(35, 35)
        };
        _usernameBox.Location = new Point(35, 57);
        _usernameBox.Size = new Size(360, 23);
        _usernameBox.Text = "admin";

        var passwordLabel = new Label
        {
            Text = "Password",
            AutoSize = true,
            Location = new Point(35, 96)
        };
        _passwordBox.Location = new Point(35, 118);
        _passwordBox.Size = new Size(360, 23);
        _passwordBox.UseSystemPasswordChar = true;
        _passwordBox.Text = "admin123";

        _showPasswordBox.Text = "Show password";
        _showPasswordBox.AutoSize = true;
        _showPasswordBox.Location = new Point(35, 151);
        _showPasswordBox.CheckedChanged += (_, _) =>
        {
            _passwordBox.UseSystemPasswordChar = !_showPasswordBox.Checked;
        };

        _errorLabel.Location = new Point(35, 180);
        _errorLabel.Size = new Size(520, 36);
        _errorLabel.ForeColor = Color.DarkRed;

        _loginButton.Text = "Sign in";
        _loginButton.Location = new Point(35, 225);
        _loginButton.Size = new Size(130, 32);
        _loginButton.Click += async (_, _) => await LoginAsync();

        var demoLabel = new Label
        {
            Text = "Demo accounts: admin / admin123 and staff / staff123",
            AutoSize = true,
            ForeColor = SystemColors.GrayText,
            Location = new Point(185, 232)
        };

        signInGroup.Controls.Add(usernameLabel);
        signInGroup.Controls.Add(_usernameBox);
        signInGroup.Controls.Add(passwordLabel);
        signInGroup.Controls.Add(_passwordBox);
        signInGroup.Controls.Add(_showPasswordBox);
        signInGroup.Controls.Add(_errorLabel);
        signInGroup.Controls.Add(_loginButton);
        signInGroup.Controls.Add(demoLabel);


        AcceptButton = _loginButton;
        _passwordBox.KeyDown += async (_, e) =>
        {
            if (e.KeyCode != Keys.Enter)
            {
                return;
            }

            e.SuppressKeyPress = true;
            await LoginAsync();
        };

        Shown += (_, _) =>
        {
            _usernameBox.Focus();
            _usernameBox.SelectAll();
        };
    }

    public UserSession? AuthenticatedUser { get; private set; }

    private async Task LoginAsync()
    {
        _errorLabel.Text = string.Empty;
        var request = new LoginRequest
        {
            Username = _usernameBox.Text.Trim(),
            Password = _passwordBox.Text
        };

        var validation = Validators.ValidateLogin(request);
        if (!validation.IsValid)
        {
            _errorLabel.Text = validation.Summary;
            return;
        }

        _loginButton.Enabled = false;
        _loginButton.Text = "Signing in...";

        try
        {
            AuthenticatedUser = await _dataService.LoginAsync(request.Username, request.Password);
            DialogResult = DialogResult.OK;
            Close();
        }
        catch (Exception ex)
        {
            _errorLabel.Text = ex.Message;
        }
        finally
        {
            _loginButton.Enabled = true;
            _loginButton.Text = "Sign in";
        }
    }
}


