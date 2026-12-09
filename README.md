# Smart Campus - Complete Windows Forms Project

A WinForms university project combining SQL Server/ADO.NET, GDI+ dashboards, background processing, and a multi-client TCP client/server module.

The application includes six database screens:

- Students
- Rooms
- Campus Map
- Attendance
- Reports
- Notifications

It also includes two network windows:

- TCP Server Window
- TCP Client Window

## Requirements

- Windows 10 or 11
- .NET 10 SDK
- SQL Server LocalDB or SQL Server Express
- `Microsoft.Data.SqlClient` NuGet package (restored automatically)

## Database setup

The default connection string uses SQL Server LocalDB:

```text
Server=(localdb)\MSSQLLocalDB;Database=SmartCampusDB;Integrated Security=True;TrustServerCertificate=True;Encrypt=False;
```

The application creates the database and applies pending migrations automatically on startup.

On the first run it:

1. Connects to SQL Server `master`.
2. Creates `SmartCampusDB` if it does not already exist.
3. Creates `dbo.SchemaVersions` if missing.
4. Applies every migration in `Database/Migrations` in numeric order.
5. Records each applied migration in `dbo.SchemaVersions`.

On later runs it reads `dbo.SchemaVersions` and applies only migrations that have not been recorded yet. Existing tables, user changes, and deleted records are never cleared. To add a future schema change, add a new file such as `Database/Migrations/003_AddSomeFeature.sql`; it will run once on the next startup.

To use a different SQL Server instance, set the `SMARTCAMPUS_CONNECTION_STRING` environment variable before running the project, for example:

```powershell
$env:SMARTCAMPUS_CONNECTION_STRING = "Server=.\SQLEXPRESS;Database=SmartCampusDB;Integrated Security=True;TrustServerCertificate=True;Encrypt=False;"
```

For a manual installation, let the application initialize the database, or execute the files in `Database/Migrations` in numeric order in SQL Server Management Studio and record the applied versions in `dbo.SchemaVersions`.

## Run

```powershell
dotnet run --project SmartCampus_GUI_Only.csproj
```

Or open `SmartCampus_GUI_Only.sln` in Visual Studio and press F5.

The application can also start directly in a network role:

```powershell
# Server window (connects to the database after login)
dotnet run --project SmartCampus_GUI_Only.csproj -- --server

# Client window only (does not need a database connection)
dotnet run --project SmartCampus_GUI_Only.csproj -- --client
```

## TCP server and client

The network module is available from the main menu:

```text
Network -> Server Window
Network -> New Client Window
```

Server steps:

1. Open `Network -> Server Window`.
2. Leave the default port `5000` or choose another port from `1024` to `65535`.
3. Click `Start Server`.
4. The server logs connections, disconnections, requests, and broadcasts.
5. Use the broadcast box to send a message to all connected clients.

Client steps:

1. Open `Network -> New Client Window` once for each client.
2. Use `127.0.0.1` for localhost testing, or the server machine's IP address.
3. Use the same port as the server.
4. Click `Connect`.
5. Select a request and click `Send Request`.

Supported requests:

- `Campus Summary` - live student, room, attendance, and notification statistics
- `Room Status` - room status and occupancy
- `Students` - student search, with an optional search term
- `Today's Attendance` - today's attendance summary and records
- `Notifications` - latest notifications
- `Ping` - connection check

Both clients can communicate at the same time. The server sends responses and broadcasts over the active connections.

## Troubleshooting the database connection

If the application reports **“Could not connect to SQL Server”**, no local SQL Server instance was found. The application tries LocalDB, `.\SQLEXPRESS`, and the default instance automatically.

Install SQL Server Express LocalDB with the Visual Studio Installer:

1. Open **Visual Studio Installer**.
2. Select **Modify** for Visual Studio Community.
3. Open **Individual components**.
4. Search for **SQL Server Express LocalDB**.
5. Select it and click **Modify**.
6. Restart Visual Studio and run the project again.

Alternatively, install SQL Server Express and set the server explicitly:

```powershell
$env:SMARTCAMPUS_CONNECTION_STRING = "Server=.\SQLEXPRESS;Database=SmartCampusDB;Integrated Security=True;TrustServerCertificate=True;Encrypt=False;"
dotnet run --project SmartCampus_GUI_Only.csproj
```

The application creates the database and sample data automatically after connecting.

## Demo accounts

| Role | Username | Password |
|---|---|---|
| Admin | admin | admin123 |
| Staff | staff | staff123 |

The Admin account can perform all actions. The Staff account can manage students, rooms, and attendance, but cannot delete students or rooms or edit and delete notifications.

## Database design

| Table | Purpose | Key relationships |
|---|---|---|
| Users | Login accounts and roles | Primary key `UserId` |
| Rooms | Campus rooms, capacity, status | Primary key `RoomId` |
| Students | Student records and room assignment | Primary key `StudentId`, foreign key `RoomId` to Rooms |
| Attendance | Daily attendance records | Primary keys/foreign keys to Students and Rooms |
| Notifications | Campus announcements | Primary key `NotificationId` |
| NotificationReads | Per-user read state | Composite primary key, foreign keys to Notifications and Users |

The script includes primary keys, unique constraints, check constraints, foreign keys, cascade actions, indexes, and sample data.

## ADO.NET features

- `Microsoft.Data.SqlClient`, `SqlConnection`, `SqlCommand`, and connection strings.
- `using` statements and `await using` for connection, command, reader, adapter, and transaction disposal.
- `SqlDataReader` with `ExecuteReader()` for student, attendance, and notification lists.
- `ExecuteScalar()` for unread notification counts, generated identity values, capacity checks, and room occupancy.
- `ExecuteNonQuery()` with affected-row checks for INSERT, UPDATE, and DELETE.
- Parameterized SQL commands for every user-supplied value, including search and filtering.
- `DataSet`, `DataTable`, `SqlDataAdapter`, and `Fill()` for the room and report queries.
- `BindingSource` and `DataTable` data binding in the Reports page.
- `BeginTransaction()`, `Commit()`, and `Rollback()` for attendance creation with its generated notification, and for notification updates with read-state cleanup.
- `SqlException` handling with user-friendly messages and logging.
- Refresh/rebind after every insert, update, or delete.
- Input validation before database operations.
- Live attendance chart and report tables calculated from database data.

## Multithreading and asynchronous features

- Reports CSV export runs in the background with `Task.Run()`.
- `IProgress<ReportExportProgress>` and `Progress<T>` update the progress bar and status label safely on the UI thread.
- Export cancellation uses `CancellationTokenSource`, `CancellationToken`, `ThrowIfCancellationRequested()`, and `OperationCanceledException`.
- Export state is guarded with `lock` to prevent concurrent exports.
- A dedicated background `Thread` and thread-safe queue write network activity logs without blocking the UI.
- TCP accept, receive, send, connect, disconnect, and broadcast operations are asynchronous.
- Network GUI events are marshalled with `InvokeRequired` and `BeginInvoke()`.
- Cancellation and exception handling restore the relevant GUI controls after completion, cancellation, or failure.

## Network features

- TCP client/server architecture using `TcpListener` and `TcpClient`.
- Length-prefixed UTF-8 JSON frames over `NetworkStream`.
- `AcceptTcpClientAsync()`, `ConnectAsync()`, `ReadAsync()`, and `WriteAsync()`.
- Multi-client server with independent asynchronous receive tasks.
- Connected-client collection protected by `lock`.
- Per-client `SemaphoreSlim` write lock prevents interleaved frames.
- Two-way request/reply communication and server-to-client broadcasts.
- Continuous receive loops with remote-disconnect detection.
- Input validation for host, port, messages, and connection state.
- `SocketException`, `IOException`, cancellation, and general network error handling.
- Graceful client disconnect and server stop with resource cleanup.
- Server and client activity logs displayed in the GUI and written to background log files.

## Project structure

```text
SmartCampus_GUI_Only/
  SmartCampus_GUI_Only.sln
  SmartCampus_GUI_Only.csproj
  Program.cs
  Database/
    DatabaseSettings.cs
    DatabaseInitializer.cs
    Migrations/
      001_InitialSchema.sql
      002_SeedDemoData.sql
  DataAccess/
    ICampusDataService.cs
    SqlCampusDataService.cs
    CampusDataChange.cs
  Models/
    Entities.cs
    Dtos.cs
    Enums.cs
  Validation/
    ValidationResult.cs
    Validators.cs
  GUI/
    LoginForm.cs
    MainForm.cs
    MainForm.resx
    Pages/
      CampusPage.cs
      StudentsPage.cs
      RoomsPage.cs
      CampusMapPage.cs
      AttendancePage.cs
      ReportsPage.cs
      NotificationsPage.cs
    Dialogs/
      StudentDialog.cs
      RoomDialog.cs
      AttendanceDialog.cs
      NotificationDialog.cs
    Network/
      NetworkServerForm.cs
      NetworkClientForm.cs
    Controls/
      BufferedPanel.cs
    Helpers/
      FormHelper.cs
  Services/
    ReportExportService.cs
  Threading/
    BackgroundActivityLogger.cs
  Networking/
    NetworkProtocol.cs
    CampusTcpServer.cs
    CampusTcpClient.cs
  Utilities/
    ClientLog.cs
```

## Implementation notes

- The main form uses a MenuStrip, header panel, TabControl, DataGridView, GroupBox, and StatusStrip.
- The StatusStrip timer updates the clock and unread notification count from the database.
- Students are filtered by the search box and by department, room, and status combo boxes.
- Selecting a student row loads the record into the inline editor for updating or deleting.
- The student and room dialogs use KeyPress/Validating handlers with ErrorProvider validation.
- The Campus Map tab uses two double-buffered Panels. The map draws room status with GDI+ and responds to MouseClick, while the chart draws a live attendance bar chart from database records.
- The Reports tab binds two `DataTable` reports through `BindingSource` controls.
- The Reports tab can export students, rooms, attendance, notifications, an attendance-history audit, and a summary to CSV in a background task.
- The export shows row-by-row progress, uses a cancel button, and cleans up partial files when cancelled.
- The Network menu hosts the TCP server and any number of TCP client windows.
- The default TCP endpoint is `127.0.0.1:5000`; change the port in both windows if needed.
- Both GDI+ panels are invalidated when room, student, or attendance data changes.
- Notifications are stored in the database, and new notification events update the status bar and refresh the list.
- Network activity is logged to `bin/<configuration>/net10.0-windows/logs/`.
- The original full client/server project in `C:\Users\acer\Desktop\222` is unchanged.
