# Integrated Smart Campus System

**Course:** Modern Development Tools\
**Course Code:** CS.312\
**Team:** 31

## 1. Project Description

Integrated Smart Campus System is a Windows Forms desktop application
for managing campus students, rooms, attendance, notifications, and
reports. The application is built with C# and .NET for Windows, and
stores its data in Microsoft SQL Server through ADO.NET
(`Microsoft.Data.SqlClient`).

The project also demonstrates GDI+ visualization, background processing
with multithreading and asynchronous programming, and TCP client/server
communication.

## 2. Problem Definition

Campus staff may manage student records, room usage, attendance, and
announcements in separate files or on paper. This can lead to duplicated
or inconsistent data, difficulty tracking room availability,
time-consuming attendance summaries, announcements that are difficult to
track, and an unresponsive application during long-running operations.
It can also prevent other computers from querying campus information.

The system provides authorized staff with a centralized application to
store, search, update, and visualize campus information while keeping
the user interface responsive.

## 3. Project Objectives

-   Centralize student, room, attendance, and notification records.
-   Provide role-based access for Admin and Staff users.
-   Support searching, filtering, validation, and CRUD operations.
-   Display room status and attendance information visually.
-   Generate room utilization and department attendance reports.
-   Export data to CSV files without blocking the user interface.
-   Provide TCP-based access to selected campus information from client
    applications.
-   Maintain reliable database operations and handle application/network
    errors.

## 4. Target Users & Main Actors

-   **Admin:** Has access to all application actions.
-   **Staff:** Can manage students, rooms, and attendance, subject to
    the application's role restrictions. Staff cannot delete students or
    rooms and cannot edit or delete notifications.
-   **TCP Client:** A connected client that requests supported campus
    information from the TCP server.

## 5. Main Functional Requirements

-   User sign-in and role-based access.
-   Student management: add, edit, delete (according to role
    permissions), search, and filter.
-   Room management: add, edit, delete (according to role permissions),
    search, and filter.
-   Attendance management: record, edit, delete, search, and filter
    attendance records.
-   Notifications: create and view announcements, filter by audience and
    read status, and mark notifications as read.
-   Campus visualization: display room availability and recent
    attendance.
-   Reports: room utilization and department attendance for a selected
    date range.
-   CSV export with progress reporting and cancellation.
-   TCP server/client communication for supported requests and server
    broadcasts.

## 6. Main Project Modules & Features

  -----------------------------------------------------------------------
  Module                              Description
  ----------------------------------- -----------------------------------
  Login & Roles                       Authenticates users and applies
                                      Admin/Staff permissions.

  Students                            Manages student records and
                                      supports search and filtering.

  Rooms                               Manages campus rooms, capacity,
                                      status, and occupancy.

  Attendance                          Records and reviews attendance by
                                      date, room, status, and student.

  Notifications                       Manages announcements, audiences,
                                      priorities, and per-user read
                                      state.

  Campus Map                          Draws rooms as status-coloured
                                      tiles and shows room details.

  Reports                             Displays room utilization and
                                      department attendance reports.

  Database                            Creates and accesses the SQL Server
                                      database using ADO.NET.

  Networking                          Provides TCP server and client
                                      windows and supported request
                                      handling.

  Background Export & Logging         Runs CSV export and activity
                                      logging outside the UI thread.
  -----------------------------------------------------------------------

## 7. Technologies Used

-   C#
-   .NET 10 for Windows (`net10.0-windows`)
-   Windows Forms
-   Microsoft SQL Server
-   ADO.NET and `Microsoft.Data.SqlClient`
-   SQL migration scripts
-   GDI+ graphics
-   `async` / `await`, `Task.Run`, `Task.WhenAll`, `Progress<T>`, and
    `CancellationToken`
-   TCP sockets (`TcpListener` / `TcpClient`)
-   JSON message payloads
-   CSV export

## 8. Build & Run Instructions

### Requirements

-   Windows.
-   Visual Studio with the .NET desktop development workload and a .NET
    10 SDK.
-   Microsoft SQL Server (local or remote instance).

### Build and run using Visual Studio

1.  Download or clone this repository.
2.  Open the solution file in Visual Studio.
3.  Restore the NuGet packages if Visual Studio does not restore them
    automatically.
4.  Check the database connection configuration for the SQL Server
    instance that will be used.
5.  Build the solution using **Build → Build Solution**.
6.  Run the Windows Forms startup project.

### Build using the .NET CLI

Run these commands from the directory containing the project file:

``` bash
dotnet restore
dotnet build
dotnet run
```

The application is a Windows Forms application and must be run on
Windows.

## 9. Database Setup

The application uses Microsoft SQL Server and ADO.NET through
`Microsoft.Data.SqlClient`.

1.  Install and start a Microsoft SQL Server instance.
2.  Configure the application's database connection settings for that
    SQL Server instance before running the application.
3.  Ensure the configured SQL Server account has permission to create
    the database and apply schema changes on first run, or create the
    database and grant the required permissions in advance.
4.  Start the application. On first run, the database initializer
    creates the database if needed and applies the migration scripts in
    order.
5.  The applied migration versions are recorded in the `SchemaVersions`
    table so that a migration is not applied twice.

SQL scripts included in the project:

-   `Database/Migrations/001_InitialSchema.sql` --- initial database
    schema.
-   `Database/Migrations/002_SeedDemoData.sql` --- demonstration data.

### Database tables

The database documentation describes six tables:

-   **Users:** sign-in accounts, unique usernames, and Admin/Staff
    roles. Passwords are stored as hashes.
-   **Rooms:** campus rooms, room numbers, buildings, types, capacities,
    and availability status.
-   **Students:** student details, department, year, optional room
    assignment, active status, and creation time.
-   **Attendance:** attendance records with status, optional check-in
    time, and recording information.
-   **Notifications:** announcements with audience and priority.
-   **NotificationReads:** per-user notification read state, using a
    composite key of `NotificationId` and `UserId`.

Important documented relationships and rules:

-   A room can be associated with many students; a student's room
    assignment is optional.
-   A student can have many attendance records, but only one attendance
    record per student per date.
-   Attendance can optionally refer to a room.
-   Notifications and users have a many-to-many read relationship
    through `NotificationReads`.
-   Database constraints validate allowed status, role, audience, and
    priority values.

### Data access and reliability

-   User-supplied values, including search text, are passed as SQL
    parameters.
-   ADO.NET commands and readers are used for data operations;
    `DataTable`/`DataSet` results are bound to grids.
-   Transactions group related changes so they can be committed together
    or rolled back on failure.
-   Database exceptions are handled and presented as user-friendly
    messages.

## 10. Server Startup Instructions

1.  Run the application.
2.  Open **Network → Server Window**.
3.  Enter the TCP port to use. The supplied interface shows port `5000`
    as its initial value; verify the port is available before starting
    the server.
4.  Select **Start Server**.
5.  Confirm that the server status indicates that it is listening.
6.  Use the connected-clients list and server activity log to monitor
    connections and requests.
7.  Use the Broadcast field to send a message to connected clients.
8.  Select **Stop Server** when finished.

The server uses a TCP listener and handles connected clients
asynchronously. Each client is handled independently.

## 11. Client Connection Instructions

1.  Start the server first.
2.  Open **Network → New Client Window**.
3.  Enter the server IP address and the same port configured in the
    server window.
4.  For a client running on the same computer, use `127.0.0.1`.
5.  For a client on another computer, use the server computer's
    reachable LAN IP address.
6.  Select **Connect**.
7.  Choose a request type, optionally enter a student search term when
    applicable, and select **Send Request**.
8.  Review the response in the client communication log.
9.  Select **Disconnect** when finished.

For connections between different computers, ensure that the server is
reachable over the network and that the selected TCP port is allowed by
the server computer's firewall.

## 12. IP Address & Port Configuration

-   **Local testing:** `127.0.0.1` (loopback address).
-   **TCP port:** The server and client must use the same configured
    port. The supplied UI initially displays `5000`.
-   **LAN testing:** Use the server computer's LAN IP address in the
    client window; do not use `127.0.0.1` from a different computer.
-   **Firewall:** Allow inbound TCP traffic on the selected server port
    when remote clients need to connect.

The actual SQL Server connection settings and the server's selected port
must match the environment where the application is being run.

## 13. Multithreading & Asynchronous Programming

The application moves long-running work away from the UI thread to keep
the interface responsive.

-   **Task.Run:** Runs CSV export work on a thread-pool thread.
-   **async / await:** Used for database, disk, and network operations
    while waiting for I/O.
-   **Task.WhenAll:** Runs the export data queries concurrently.
-   **Progress`<T>`{=html}:** Reports export progress so the UI can
    update its progress bar and status.
-   **CancellationToken:** Allows the user to cancel an export.
    Cancellation is handled separately, and incomplete output is cleaned
    up.
-   **lock:** Protects shared data accessed by multiple threads.
-   **Dedicated background thread and BlockingCollection:** Used by the
    background activity logger to process queued log entries.
-   **InvokeRequired / BeginInvoke:** Marshals UI updates safely to the
    UI thread.

## 14. Network Application Features

The project includes a TCP server (`CampusTcpServer`), a TCP client
(`CampusTcpClient`), and shared message framing/protocol logic
(`NetworkProtocol`).

### Supported client requests

-   Campus Summary --- current campus statistics.
-   Room Status --- room status information.
-   Students --- student information, with an optional search term.
-   Today's Attendance --- attendance information for the current day.
-   Notifications --- latest notifications.
-   Ping --- connection check.

The server can also broadcast a text message to connected clients.

### Message protocol

TCP is a byte stream and does not preserve application message
boundaries. The application uses length-prefixed framing: each message
contains a 4-byte length followed by a UTF-8 JSON payload. The receiver
reads the complete frame before processing it. Frames are limited to 1
MB.

### Connection handling

-   The server accepts clients asynchronously.
-   Each connected client is handled by its own task.
-   Shared connected-client data is protected with synchronization.
-   A per-client semaphore prevents replies and broadcasts from
    interleaving on the same stream.
-   Disconnects and I/O errors are handled, and disconnected clients are
    removed.
-   The client uses an asynchronous connection with a 10-second
    connection timeout.

## 15. Reports, Statistics & Visualization

-   **Campus Map:** GDI+ draws each room as a tile. Green represents
    Available, red represents Occupied, and orange represents Reserved.
    Selecting a tile displays its details.
-   **Attendance Chart:** A live bar chart summarizes attendance over
    the last seven days.
-   **Room Utilization Report:** Shows room capacity, used seats, and
    usage percentage.
-   **Department Attendance Report:** Shows attendance totals by
    department, including present, absent, late, excused, and attendance
    percentage.
-   **CSV Export:** Exports students, rooms, attendance, notifications,
    attendance-history audit data, and a summary.

## 16. Error Handling & Reliability

-   SQL exceptions are caught and shown as user-friendly messages.
-   Database writes use transactions where related operations must
    succeed or fail together.
-   Parameterized SQL commands are used for user-supplied values.
-   Network disconnects and I/O failures are handled without requiring
    the application window to close.
-   CSV export cancellation and failure paths clean up incomplete
    output.
-   UI updates from background operations are marshalled to the UI
    thread.

## 17. Testing Checklist

Before evaluation, verify the following on the target Windows computer:

-   [ ] The solution opens and builds successfully in Visual Studio.
-   [ ] The application starts successfully.
-   [ ] Login and role restrictions work.
-   [ ] Student, room, attendance, and notification operations work.
-   [ ] Search, filters, validation, and DataGridView binding work.
-   [ ] The database connects and migrations complete successfully.
-   [ ] Reports and visualizations display the expected data.
-   [ ] CSV export completes, reports progress, and can be cancelled.
-   [ ] The TCP server starts and stops correctly.
-   [ ] A client can connect and receive responses for the supported
    requests.
-   [ ] Broadcast messages reach connected clients.
-   [ ] The UI remains responsive during background and network
    operations.

------------------------------------------------------------------------

**Note:** Use the database connection settings and port that match the
actual machine/environment used for evaluation. Do not commit passwords,
private connection strings, or other secrets to a public repository.
