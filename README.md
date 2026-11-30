# Smart Campus - ADO.NET Database Project

A WinForms university project connected to a SQL Server database through ADO.NET. Student, room, attendance, notification, and report data is stored persistently in the database.

The application includes six screens:

- Students
- Rooms
- Campus Map
- Attendance
- Reports
- Notifications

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

The application creates the database and runs the setup script automatically on startup. The script is idempotent: tables are only created when missing, and demo rows are only inserted when their tables are empty, so edits and deletes persist between runs. To use a different SQL Server instance, set the `SMARTCAMPUS_CONNECTION_STRING` environment variable before running the project, for example:

```powershell
$env:SMARTCAMPUS_CONNECTION_STRING = "Server=.\SQLEXPRESS;Database=SmartCampusDB;Integrated Security=True;TrustServerCertificate=True;Encrypt=False;"
```

For a manual installation, open `Database/SmartCampusDB.sql` in SQL Server Management Studio and execute the whole script. It creates the database, tables, keys, indexes, and sample data.

## Run

```powershell
dotnet run --project SmartCampus_GUI_Only.csproj
```

Or open `SmartCampus_GUI_Only.sln` in Visual Studio and press F5.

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

## Project structure

```text
SmartCampus_GUI_Only/
  SmartCampus_GUI_Only.sln
  SmartCampus_GUI_Only.csproj
  Program.cs
  Database/
    SmartCampusDB.sql
    DatabaseSettings.cs
    DatabaseInitializer.cs
  Forms/
    LoginForm.cs
    MainForm.cs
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
  Services/
    ICampusDataService.cs
    SqlCampusDataService.cs
    CampusDataChange.cs
    ClientLog.cs
  Models/
    Entities.cs
    Dtos.cs
    Enums.cs
  Validation/
    ValidationResult.cs
    Validators.cs
  Helpers/
    FormHelper.cs
    BufferedPanel.cs
```

## Implementation notes

- The main form uses a MenuStrip, header panel, TabControl, DataGridView, GroupBox, and StatusStrip.
- The StatusStrip timer updates the clock and unread notification count from the database.
- Students are filtered by the search box and by department, room, and status combo boxes.
- Selecting a student row loads the record into the inline editor for updating or deleting.
- The student and room dialogs use KeyPress/Validating handlers with ErrorProvider validation.
- The Campus Map tab uses two double-buffered Panels. The map draws room status with GDI+ and responds to MouseClick, while the chart draws a live attendance bar chart from database records.
- The Reports tab binds two `DataTable` reports through `BindingSource` controls.
- Both GDI+ panels are invalidated when room, student, or attendance data changes.
- Notifications are stored in the database, and new notification events update the status bar and refresh the list.
- The original full client/server project in `C:\Users\acer\Desktop\222` is unchanged.
