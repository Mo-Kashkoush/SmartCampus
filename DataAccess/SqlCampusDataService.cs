using System.Data;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Data.SqlClient;
using SmartCampus.Client.Database;
using SmartCampus.Client.Utilities;
using SmartCampus.Client.Models;
using SmartCampus.Client.Validation;

namespace SmartCampus.Client.DataAccess;

public sealed class SqlCampusDataService : ICampusDataService
{
    private readonly string _connectionString;

    public SqlCampusDataService()
    {
        _connectionString = DatabaseSettings.ConnectionString;
    }

    public UserSession? CurrentUser { get; private set; }

    public event Action<Notification>? NotificationPublished;
    public event Action<CampusDataChange>? DataChanged;

    public Task<UserSession> LoginAsync(string username, string password)
    {
        return GuardAsync(async () =>
        {
            await using var connection = await OpenConnectionAsync();
            using var command = new SqlCommand(
                """
                SELECT UserId, Username, FullName, Role
                FROM dbo.Users
                WHERE Username = @Username AND PasswordHash = @PasswordHash;
                """,
                connection);

            AddParameter(command, "@Username", SqlDbType.NVarChar, username?.Trim() ?? string.Empty, 50);
            AddParameter(command, "@PasswordHash", SqlDbType.NVarChar, HashPassword(password ?? string.Empty), 64);

            await using var reader = await command.ExecuteReaderAsync();
            if (!await reader.ReadAsync())
            {
                throw new InvalidOperationException("Invalid username or password.");
            }

            var roleText = reader.GetString(3);
            if (!Enum.TryParse<UserRole>(roleText, true, out var role))
            {
                role = UserRole.Staff;
            }

            CurrentUser = new UserSession
            {
                UserId = reader.GetInt32(0),
                Username = reader.GetString(1),
                FullName = reader.GetString(2),
                Role = role,
                LoggedInAt = DateTime.Now
            };

            return CurrentUser;
        });
    }

    public async Task<LookupData> GetLookupsAsync()
    {
        var rooms = await GetRoomsAsync(includeInactive: false);
        var students = await GetStudentsAsync(new StudentQuery { IsActive = true });

        return new LookupData
        {
            Rooms = rooms,
            Students = students,
            Departments = students
                .Select(student => student.Department)
                .Where(department => !string.IsNullOrWhiteSpace(department))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(department => department)
                .ToList()
        };
    }

    public Task<List<Student>> GetStudentsAsync(StudentQuery query)
    {
        return GuardAsync(async () =>
        {
            await using var connection = await OpenConnectionAsync();
            using var command = new SqlCommand(
                """
                SELECT s.StudentId, s.StudentNumber, s.FullName, s.Email, s.Phone,
                       s.Department, s.YearOfStudy, s.RoomId, r.RoomNumber, s.IsActive, s.CreatedAt
                FROM dbo.Students s
                LEFT JOIN dbo.Rooms r ON r.RoomId = s.RoomId
                WHERE (@Search IS NULL
                       OR s.FullName LIKE '%' + @Search + '%'
                       OR s.StudentNumber LIKE '%' + @Search + '%'
                       OR s.Email LIKE '%' + @Search + '%'
                       OR s.Phone LIKE '%' + @Search + '%')
                  AND (@Department IS NULL OR s.Department = @Department)
                  AND (@RoomId IS NULL OR s.RoomId = @RoomId)
                  AND (@IsActive IS NULL OR s.IsActive = @IsActive)
                ORDER BY s.FullName;
                """,
                connection);

            AddParameter(command, "@Search", SqlDbType.NVarChar,
                string.IsNullOrWhiteSpace(query.Search) ? null : query.Search.Trim(), 100);
            AddParameter(command, "@Department", SqlDbType.NVarChar,
                string.IsNullOrWhiteSpace(query.Department) ? null : query.Department.Trim(), 80);
            AddParameter(command, "@RoomId", SqlDbType.Int, query.RoomId);
            AddParameter(command, "@IsActive", SqlDbType.Bit, query.IsActive);

            var students = new List<Student>();
            await using var reader = await command.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                students.Add(MapStudent(reader));
            }

            return students;
        });
    }

    public Task<List<Room>> GetRoomsAsync(bool includeInactive)
    {
        return GuardAsync(async () =>
        {
            await using var connection = await OpenConnectionAsync();
            using var command = new SqlCommand(
                """
                SELECT r.RoomId, r.RoomNumber, r.Building, r.Capacity, r.RoomType,
                       r.Status, r.IsActive,
                       (SELECT COUNT(*) FROM dbo.Students s
                        WHERE s.RoomId = r.RoomId AND s.IsActive = 1) AS Occupied
                FROM dbo.Rooms r
                WHERE (@IncludeInactive = 1 OR r.IsActive = 1)
                ORDER BY r.Building, r.RoomNumber;
                """,
                connection);

            AddParameter(command, "@IncludeInactive", SqlDbType.Bit, includeInactive);

            using var adapter = new SqlDataAdapter(command);
            var table = new DataTable();
            adapter.Fill(table);

            return table.Rows.Cast<DataRow>().Select(MapRoom).ToList();
        });
    }

    public Task<Student> CreateStudentAsync(StudentUpsert request)
    {
        var createdAt = DateTime.Now;
        return GuardAsync(async () =>
        {
            Validate(Validators.ValidateStudent(request));
            await using var connection = await OpenConnectionAsync();
            await EnsureStudentRoomAvailableAsync(connection, request, null);

            using var command = new SqlCommand(
                """
                INSERT INTO dbo.Students
                    (StudentNumber, FullName, Email, Phone, Department, YearOfStudy, RoomId, IsActive, CreatedAt)
                OUTPUT INSERTED.StudentId
                VALUES
                    (@StudentNumber, @FullName, @Email, @Phone, @Department, @YearOfStudy, @RoomId, @IsActive, @CreatedAt);
                """,
                connection);

            AddStudentParameters(command, request);
            AddParameter(command, "@CreatedAt", SqlDbType.DateTime2, createdAt);

            var studentId = Convert.ToInt32(await command.ExecuteScalarAsync());
            RaiseChange(CampusDataChange.Students);

            return new Student
            {
                StudentId = studentId,
                StudentNumber = request.StudentNumber.Trim(),
                FullName = request.FullName.Trim(),
                Email = request.Email.Trim(),
                Phone = request.Phone.Trim(),
                Department = request.Department.Trim(),
                YearOfStudy = request.YearOfStudy,
                RoomId = request.RoomId,
                IsActive = request.IsActive,
                CreatedAt = createdAt
            };
        });
    }

    public Task<Student> UpdateStudentAsync(StudentUpsert request)
    {
        return GuardAsync(async () =>
        {
            Validate(Validators.ValidateStudent(request));
            await using var connection = await OpenConnectionAsync();
            await EnsureStudentRoomAvailableAsync(connection, request, request.StudentId);

            using var command = new SqlCommand(
                """
                UPDATE dbo.Students
                SET StudentNumber = @StudentNumber,
                    FullName = @FullName,
                    Email = @Email,
                    Phone = @Phone,
                    Department = @Department,
                    YearOfStudy = @YearOfStudy,
                    RoomId = @RoomId,
                    IsActive = @IsActive
                WHERE StudentId = @StudentId;
                """,
                connection);

            AddStudentParameters(command, request);
            AddParameter(command, "@StudentId", SqlDbType.Int, request.StudentId);

            var affected = await command.ExecuteNonQueryAsync();
            if (affected == 0)
            {
                throw new InvalidOperationException("Student not found.");
            }

            RaiseChange(CampusDataChange.Students);
            RaiseChange(CampusDataChange.Attendance);

            return new Student
            {
                StudentId = request.StudentId,
                StudentNumber = request.StudentNumber.Trim(),
                FullName = request.FullName.Trim(),
                Email = request.Email.Trim(),
                Phone = request.Phone.Trim(),
                Department = request.Department.Trim(),
                YearOfStudy = request.YearOfStudy,
                RoomId = request.RoomId,
                IsActive = request.IsActive
            };
        });
    }

    public Task DeleteStudentAsync(int studentId)
    {
        RequireAdmin();
        return GuardAsync(async () =>
        {
            await using var connection = await OpenConnectionAsync();
            using var command = new SqlCommand(
                "DELETE FROM dbo.Students WHERE StudentId = @StudentId;",
                connection);
            AddParameter(command, "@StudentId", SqlDbType.Int, studentId);

            var affected = await command.ExecuteNonQueryAsync();
            if (affected == 0)
            {
                throw new InvalidOperationException("Student not found.");
            }

            RaiseChange(CampusDataChange.Students);
            RaiseChange(CampusDataChange.Attendance);
        });
    }

    public Task<Room> CreateRoomAsync(RoomUpsert request)
    {
        return GuardAsync(async () =>
        {
            Validate(Validators.ValidateRoom(request));
            await using var connection = await OpenConnectionAsync();

            using var command = new SqlCommand(
                """
                INSERT INTO dbo.Rooms (RoomNumber, Building, Capacity, RoomType, Status, IsActive)
                OUTPUT INSERTED.RoomId
                VALUES (@RoomNumber, @Building, @Capacity, @RoomType, @Status, @IsActive);
                """,
                connection);

            AddRoomParameters(command, request);
            var roomId = Convert.ToInt32(await command.ExecuteScalarAsync());
            RaiseChange(CampusDataChange.Rooms);

            return new Room
            {
                RoomId = roomId,
                RoomNumber = request.RoomNumber.Trim(),
                Building = request.Building.Trim(),
                Capacity = request.Capacity,
                RoomType = request.RoomType.Trim(),
                Status = request.Status,
                IsActive = request.IsActive
            };
        });
    }

    public Task<Room> UpdateRoomAsync(RoomUpsert request)
    {
        return GuardAsync(async () =>
        {
            Validate(Validators.ValidateRoom(request));
            await using var connection = await OpenConnectionAsync();

            using (var countCommand = new SqlCommand(
                       "SELECT COUNT(*) FROM dbo.Students WHERE RoomId = @RoomId AND IsActive = 1;",
                       connection))
            {
                AddParameter(countCommand, "@RoomId", SqlDbType.Int, request.RoomId);
                var occupied = Convert.ToInt32(await countCommand.ExecuteScalarAsync());
                if (request.Capacity < occupied)
                {
                    throw new InvalidOperationException(
                        $"Capacity cannot be lower than the {occupied} students currently assigned to this room.");
                }
            }

            using var command = new SqlCommand(
                """
                UPDATE dbo.Rooms
                SET RoomNumber = @RoomNumber,
                    Building = @Building,
                    Capacity = @Capacity,
                    RoomType = @RoomType,
                    Status = @Status,
                    IsActive = @IsActive
                WHERE RoomId = @RoomId;
                """,
                connection);

            AddRoomParameters(command, request);
            AddParameter(command, "@RoomId", SqlDbType.Int, request.RoomId);

            var affected = await command.ExecuteNonQueryAsync();
            if (affected == 0)
            {
                throw new InvalidOperationException("Room not found.");
            }

            RaiseChange(CampusDataChange.Rooms);
            RaiseChange(CampusDataChange.Students);
            RaiseChange(CampusDataChange.Attendance);

            return new Room
            {
                RoomId = request.RoomId,
                RoomNumber = request.RoomNumber.Trim(),
                Building = request.Building.Trim(),
                Capacity = request.Capacity,
                RoomType = request.RoomType.Trim(),
                Status = request.Status,
                IsActive = request.IsActive,
                Occupied = Convert.ToInt32(
                    await GetRoomOccupiedAsync(connection, request.RoomId))
            };
        });
    }

    public Task DeleteRoomAsync(int roomId)
    {
        RequireAdmin();
        return GuardAsync(async () =>
        {
            await using var connection = await OpenConnectionAsync();
            using var command = new SqlCommand(
                "DELETE FROM dbo.Rooms WHERE RoomId = @RoomId;",
                connection);
            AddParameter(command, "@RoomId", SqlDbType.Int, roomId);

            var affected = await command.ExecuteNonQueryAsync();
            if (affected == 0)
            {
                throw new InvalidOperationException("Room not found.");
            }

            RaiseChange(CampusDataChange.Rooms);
            RaiseChange(CampusDataChange.Students);
            RaiseChange(CampusDataChange.Attendance);
        });
    }

    public Task<List<AttendanceRecord>> GetAttendanceAsync(AttendanceQuery query)
    {
        return GuardAsync(async () =>
        {
            await using var connection = await OpenConnectionAsync();
            using var command = new SqlCommand(
                """
                SELECT TOP (@Take)
                       a.AttendanceId, a.StudentId, s.FullName, s.StudentNumber,
                       a.RoomId, r.RoomNumber, a.AttendanceDate, a.Status,
                       a.CheckInTime, a.Notes, a.RecordedBy
                FROM dbo.Attendance a
                INNER JOIN dbo.Students s ON s.StudentId = a.StudentId
                LEFT JOIN dbo.Rooms r ON r.RoomId = a.RoomId
                WHERE (@From IS NULL OR a.AttendanceDate >= @From)
                  AND (@To IS NULL OR a.AttendanceDate <= @To)
                  AND (@RoomId IS NULL OR a.RoomId = @RoomId)
                  AND (@Status IS NULL OR a.Status = @Status)
                  AND (@Search IS NULL
                       OR s.FullName LIKE '%' + @Search + '%'
                       OR s.StudentNumber LIKE '%' + @Search + '%')
                ORDER BY a.AttendanceDate DESC, s.FullName;
                """,
                connection);

            AddParameter(command, "@Take", SqlDbType.Int, Math.Clamp(query.Take, 1, 1000));
            AddParameter(command, "@From", SqlDbType.Date, query.From?.Date);
            AddParameter(command, "@To", SqlDbType.Date, query.To?.Date);
            AddParameter(command, "@RoomId", SqlDbType.Int, query.RoomId);
            AddParameter(command, "@Status", SqlDbType.NVarChar, query.Status?.ToString(), 20);
            AddParameter(command, "@Search", SqlDbType.NVarChar,
                string.IsNullOrWhiteSpace(query.Search) ? null : query.Search.Trim(), 100);

            var records = new List<AttendanceRecord>();
            await using var reader = await command.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                records.Add(MapAttendance(reader));
            }

            return records;
        });
    }

    public Task<AttendanceSaveResult> CreateAttendanceAsync(AttendanceUpsert request)
    {
        return GuardAsync(async () =>
        {
            var user = RequireUser();
            Validate(Validators.ValidateAttendance(request));
            var now = DateTime.Now;

            await using var connection = await OpenConnectionAsync();
            using var transaction = connection.BeginTransaction();

            AttendanceRecord record;
            Notification? alert = null;

            try
            {
                var student = await GetStudentForAttendanceAsync(connection, transaction, request.StudentId);
                if (!student.IsActive)
                {
                    throw new InvalidOperationException("Attendance cannot be recorded for an inactive student.");
                }

                var roomId = request.RoomId ?? student.RoomId;
                var roomNumber = roomId.HasValue
                    ? await GetRoomNumberAsync(connection, transaction, roomId.Value)
                    : null;
                var checkIn = ResolveCheckIn(request);

                using var attendanceCommand = new SqlCommand(
                    """
                    INSERT INTO dbo.Attendance
                        (StudentId, RoomId, AttendanceDate, Status, CheckInTime, Notes, RecordedBy)
                    OUTPUT INSERTED.AttendanceId
                    VALUES
                        (@StudentId, @RoomId, @AttendanceDate, @Status, @CheckInTime, @Notes, @RecordedBy);
                    """,
                    connection,
                    transaction);

                AddParameter(attendanceCommand, "@StudentId", SqlDbType.Int, request.StudentId);
                AddParameter(attendanceCommand, "@RoomId", SqlDbType.Int, roomId);
                AddParameter(attendanceCommand, "@AttendanceDate", SqlDbType.Date, request.AttendanceDate.Date);
                AddParameter(attendanceCommand, "@Status", SqlDbType.NVarChar, request.Status.ToString(), 20);
                AddParameter(attendanceCommand, "@CheckInTime", SqlDbType.DateTime2, checkIn);
                AddParameter(attendanceCommand, "@Notes", SqlDbType.NVarChar, request.Notes.Trim(), 500);
                AddParameter(attendanceCommand, "@RecordedBy", SqlDbType.NVarChar, user.FullName, 100);

                var attendanceId = Convert.ToInt32(await attendanceCommand.ExecuteScalarAsync());
                record = new AttendanceRecord
                {
                    AttendanceId = attendanceId,
                    StudentId = student.StudentId,
                    StudentName = student.FullName,
                    StudentNumber = student.StudentNumber,
                    RoomId = roomId,
                    RoomNumber = roomNumber,
                    AttendanceDate = request.AttendanceDate.Date,
                    Status = request.Status,
                    CheckInTime = checkIn,
                    Notes = request.Notes.Trim(),
                    RecordedBy = user.FullName
                };

                if (request.Status is AttendanceStatus.Absent or AttendanceStatus.Late)
                {
                    alert = new Notification
                    {
                        Title = $"Attendance alert: {request.Status}",
                        Message = $"{student.FullName} ({student.StudentNumber}) was marked {request.Status} on " +
                                  $"{request.AttendanceDate:dd MMM yyyy}{FormatRoom(roomNumber)}.",
                        Audience = NotificationAudiences.Admin,
                        Priority = request.Status == AttendanceStatus.Absent
                            ? NotificationPriorities.High
                            : NotificationPriorities.Normal,
                        CreatedAt = now,
                        CreatedBy = user.FullName
                    };

                    using var notificationCommand = new SqlCommand(
                        """
                        INSERT INTO dbo.Notifications
                            (Title, Message, Audience, Priority, CreatedAt, CreatedBy)
                        OUTPUT INSERTED.NotificationId
                        VALUES
                            (@Title, @Message, @Audience, @Priority, @CreatedAt, @CreatedBy);
                        """,
                        connection,
                        transaction);

                    AddParameter(notificationCommand, "@Title", SqlDbType.NVarChar, alert.Title, 100);
                    AddParameter(notificationCommand, "@Message", SqlDbType.NVarChar, alert.Message, 1000);
                    AddParameter(notificationCommand, "@Audience", SqlDbType.NVarChar, alert.Audience, 20);
                    AddParameter(notificationCommand, "@Priority", SqlDbType.NVarChar, alert.Priority, 20);
                    AddParameter(notificationCommand, "@CreatedAt", SqlDbType.DateTime2, alert.CreatedAt);
                    AddParameter(notificationCommand, "@CreatedBy", SqlDbType.NVarChar, alert.CreatedBy, 100);

                    alert.NotificationId = Convert.ToInt32(await notificationCommand.ExecuteScalarAsync());
                }

                transaction.Commit();
            }
            catch
            {
                transaction.Rollback();
                throw;
            }

            if (alert is not null)
            {
                PublishIfVisible(alert);
            }

            RaiseChange(CampusDataChange.Attendance);
            if (alert is not null)
            {
                RaiseChange(CampusDataChange.Notifications);
            }

            return new AttendanceSaveResult { Record = record, GeneratedAlert = alert };
        });
    }

    public Task<AttendanceSaveResult> UpdateAttendanceAsync(AttendanceUpsert request)
    {
        return GuardAsync(async () =>
        {
            var user = RequireUser();
            Validate(Validators.ValidateAttendance(request));

            await using var connection = await OpenConnectionAsync();
            var student = await GetStudentForAttendanceAsync(connection, null, request.StudentId);
            if (!student.IsActive)
            {
                throw new InvalidOperationException("Attendance cannot be recorded for an inactive student.");
            }

            var roomId = request.RoomId ?? student.RoomId;
            var roomNumber = roomId.HasValue
                ? await GetRoomNumberAsync(connection, null, roomId.Value)
                : null;
            var checkIn = ResolveCheckIn(request);

            using var command = new SqlCommand(
                """
                UPDATE dbo.Attendance
                SET StudentId = @StudentId,
                    RoomId = @RoomId,
                    AttendanceDate = @AttendanceDate,
                    Status = @Status,
                    CheckInTime = @CheckInTime,
                    Notes = @Notes,
                    RecordedBy = @RecordedBy
                WHERE AttendanceId = @AttendanceId;
                """,
                connection);

            AddParameter(command, "@StudentId", SqlDbType.Int, request.StudentId);
            AddParameter(command, "@RoomId", SqlDbType.Int, roomId);
            AddParameter(command, "@AttendanceDate", SqlDbType.Date, request.AttendanceDate.Date);
            AddParameter(command, "@Status", SqlDbType.NVarChar, request.Status.ToString(), 20);
            AddParameter(command, "@CheckInTime", SqlDbType.DateTime2, checkIn);
            AddParameter(command, "@Notes", SqlDbType.NVarChar, request.Notes.Trim(), 500);
            AddParameter(command, "@RecordedBy", SqlDbType.NVarChar, user.FullName, 100);
            AddParameter(command, "@AttendanceId", SqlDbType.Int, request.AttendanceId);

            var affected = await command.ExecuteNonQueryAsync();
            if (affected == 0)
            {
                throw new InvalidOperationException("Attendance record not found.");
            }

            RaiseChange(CampusDataChange.Attendance);

            return new AttendanceSaveResult
            {
                Record = new AttendanceRecord
                {
                    AttendanceId = request.AttendanceId,
                    StudentId = student.StudentId,
                    StudentName = student.FullName,
                    StudentNumber = student.StudentNumber,
                    RoomId = roomId,
                    RoomNumber = roomNumber,
                    AttendanceDate = request.AttendanceDate.Date,
                    Status = request.Status,
                    CheckInTime = checkIn,
                    Notes = request.Notes.Trim(),
                    RecordedBy = user.FullName
                }
            };
        });
    }

    public Task DeleteAttendanceAsync(int attendanceId)
    {
        return GuardAsync(async () =>
        {
            _ = RequireUser();
            await using var connection = await OpenConnectionAsync();
            using var command = new SqlCommand(
                "DELETE FROM dbo.Attendance WHERE AttendanceId = @AttendanceId;",
                connection);
            AddParameter(command, "@AttendanceId", SqlDbType.Int, attendanceId);

            var affected = await command.ExecuteNonQueryAsync();
            if (affected == 0)
            {
                throw new InvalidOperationException("Attendance record not found.");
            }

            RaiseChange(CampusDataChange.Attendance);
        });
    }

    public Task<List<Notification>> GetNotificationsAsync(NotificationQuery query)
    {
        return GuardAsync(async () =>
        {
            var user = RequireUser();
            await using var connection = await OpenConnectionAsync();
            using var command = new SqlCommand(
                """
                SELECT TOP (@Take)
                       n.NotificationId, n.Title, n.Message, n.Audience, n.Priority,
                       n.CreatedAt, n.CreatedBy,
                       CASE WHEN nr.NotificationId IS NULL THEN CAST(0 AS BIT) ELSE CAST(1 AS BIT) END AS IsRead
                FROM dbo.Notifications n
                LEFT JOIN dbo.NotificationReads nr
                    ON nr.NotificationId = n.NotificationId AND nr.UserId = @UserId
                WHERE (n.Audience = N'All' OR n.Audience = @Role)
                  AND (@Search IS NULL OR n.Title LIKE '%' + @Search + '%' OR n.Message LIKE '%' + @Search + '%')
                  AND (@Audience IS NULL OR n.Audience = @Audience)
                  AND (@UnreadOnly = 0 OR nr.NotificationId IS NULL)
                ORDER BY CASE n.Priority
                             WHEN N'High' THEN 0
                             WHEN N'Normal' THEN 1
                             ELSE 2
                         END,
                         n.CreatedAt DESC;
                """,
                connection);

            AddParameter(command, "@Take", SqlDbType.Int, Math.Clamp(query.Take, 1, 250));
            AddParameter(command, "@UserId", SqlDbType.Int, user.UserId);
            AddParameter(command, "@Role", SqlDbType.NVarChar, user.Role.ToString(), 20);
            AddParameter(command, "@Search", SqlDbType.NVarChar,
                string.IsNullOrWhiteSpace(query.Search) ? null : query.Search.Trim(), 100);
            AddParameter(command, "@Audience", SqlDbType.NVarChar,
                string.IsNullOrWhiteSpace(query.Audience) ? null : query.Audience.Trim(), 20);
            AddParameter(command, "@UnreadOnly", SqlDbType.Bit, query.UnreadOnly);

            var notifications = new List<Notification>();
            await using var reader = await command.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                notifications.Add(MapNotification(reader));
            }

            return notifications;
        });
    }

    public Task<Notification> CreateNotificationAsync(NotificationUpsert request)
    {
        return GuardAsync(async () =>
        {
            var user = RequireUser();
            Validate(Validators.ValidateNotification(request));
            var createdAt = DateTime.Now;

            await using var connection = await OpenConnectionAsync();
            using var command = new SqlCommand(
                """
                INSERT INTO dbo.Notifications (Title, Message, Audience, Priority, CreatedAt, CreatedBy)
                OUTPUT INSERTED.NotificationId
                VALUES (@Title, @Message, @Audience, @Priority, @CreatedAt, @CreatedBy);
                """,
                connection);

            AddParameter(command, "@Title", SqlDbType.NVarChar, request.Title.Trim(), 100);
            AddParameter(command, "@Message", SqlDbType.NVarChar, request.Message.Trim(), 1000);
            AddParameter(command, "@Audience", SqlDbType.NVarChar, request.Audience, 20);
            AddParameter(command, "@Priority", SqlDbType.NVarChar, request.Priority, 20);
            AddParameter(command, "@CreatedAt", SqlDbType.DateTime2, createdAt);
            AddParameter(command, "@CreatedBy", SqlDbType.NVarChar, user.FullName, 100);

            var notificationId = Convert.ToInt32(await command.ExecuteScalarAsync());
            var notification = new Notification
            {
                NotificationId = notificationId,
                Title = request.Title.Trim(),
                Message = request.Message.Trim(),
                Audience = request.Audience,
                Priority = request.Priority,
                CreatedAt = createdAt,
                CreatedBy = user.FullName
            };

            PublishIfVisible(notification);
            RaiseChange(CampusDataChange.Notifications);
            return notification;
        });
    }

    public Task<Notification> UpdateNotificationAsync(NotificationUpsert request)
    {
        return GuardAsync(async () =>
        {
            _ = RequireUser();
            RequireAdmin();
            Validate(Validators.ValidateNotification(request));

            await using var connection = await OpenConnectionAsync();
            using var transaction = connection.BeginTransaction();

            try
            {
                using var command = new SqlCommand(
                    """
                    UPDATE dbo.Notifications
                    SET Title = @Title,
                        Message = @Message,
                        Audience = @Audience,
                        Priority = @Priority
                    WHERE NotificationId = @NotificationId;
                    """,
                    connection,
                    transaction);

                AddParameter(command, "@Title", SqlDbType.NVarChar, request.Title.Trim(), 100);
                AddParameter(command, "@Message", SqlDbType.NVarChar, request.Message.Trim(), 1000);
                AddParameter(command, "@Audience", SqlDbType.NVarChar, request.Audience, 20);
                AddParameter(command, "@Priority", SqlDbType.NVarChar, request.Priority, 20);
                AddParameter(command, "@NotificationId", SqlDbType.Int, request.NotificationId);

                var affected = await command.ExecuteNonQueryAsync();
                if (affected == 0)
                {
                    throw new InvalidOperationException("Notification not found.");
                }

                using var clearCommand = new SqlCommand(
                    "DELETE FROM dbo.NotificationReads WHERE NotificationId = @NotificationId;",
                    connection,
                    transaction);
                AddParameter(clearCommand, "@NotificationId", SqlDbType.Int, request.NotificationId);
                await clearCommand.ExecuteNonQueryAsync();

                transaction.Commit();
            }
            catch
            {
                transaction.Rollback();
                throw;
            }

            RaiseChange(CampusDataChange.Notifications);

            return new Notification
            {
                NotificationId = request.NotificationId,
                Title = request.Title.Trim(),
                Message = request.Message.Trim(),
                Audience = request.Audience,
                Priority = request.Priority,
                CreatedAt = DateTime.Now,
                CreatedBy = CurrentUser?.FullName ?? string.Empty
            };
        });
    }

    public Task DeleteNotificationAsync(int notificationId)
    {
        RequireAdmin();
        return GuardAsync(async () =>
        {
            await using var connection = await OpenConnectionAsync();
            using var command = new SqlCommand(
                "DELETE FROM dbo.Notifications WHERE NotificationId = @NotificationId;",
                connection);
            AddParameter(command, "@NotificationId", SqlDbType.Int, notificationId);

            var affected = await command.ExecuteNonQueryAsync();
            if (affected == 0)
            {
                throw new InvalidOperationException("Notification not found.");
            }

            RaiseChange(CampusDataChange.Notifications);
        });
    }

    public Task MarkNotificationReadAsync(int notificationId)
    {
        return GuardAsync(async () =>
        {
            var user = RequireUser();
            await using var connection = await OpenConnectionAsync();
            using var command = new SqlCommand(
                """
                INSERT INTO dbo.NotificationReads (NotificationId, UserId)
                SELECT @NotificationId, @UserId
                WHERE EXISTS
                (
                    SELECT 1 FROM dbo.Notifications n
                    WHERE n.NotificationId = @NotificationId
                      AND (n.Audience = N'All' OR n.Audience = @Role)
                )
                AND NOT EXISTS
                (
                    SELECT 1 FROM dbo.NotificationReads nr
                    WHERE nr.NotificationId = @NotificationId AND nr.UserId = @UserId
                );
                """,
                connection);

            AddParameter(command, "@NotificationId", SqlDbType.Int, notificationId);
            AddParameter(command, "@UserId", SqlDbType.Int, user.UserId);
            AddParameter(command, "@Role", SqlDbType.NVarChar, user.Role.ToString(), 20);

            var affected = await command.ExecuteNonQueryAsync();
            if (affected > 0)
            {
                RaiseChange(CampusDataChange.Notifications);
            }
        });
    }

    public Task<int> MarkAllNotificationsReadAsync()
    {
        return GuardAsync(async () =>
        {
            var user = RequireUser();
            await using var connection = await OpenConnectionAsync();
            using var command = new SqlCommand(
                """
                INSERT INTO dbo.NotificationReads (NotificationId, UserId)
                SELECT n.NotificationId, @UserId
                FROM dbo.Notifications n
                WHERE (n.Audience = N'All' OR n.Audience = @Role)
                  AND NOT EXISTS
                  (
                      SELECT 1 FROM dbo.NotificationReads nr
                      WHERE nr.NotificationId = n.NotificationId AND nr.UserId = @UserId
                  );
                """,
                connection);

            AddParameter(command, "@UserId", SqlDbType.Int, user.UserId);
            AddParameter(command, "@Role", SqlDbType.NVarChar, user.Role.ToString(), 20);

            var affected = await command.ExecuteNonQueryAsync();
            if (affected > 0)
            {
                RaiseChange(CampusDataChange.Notifications);
            }

            return affected;
        });
    }

    public Task<int> GetUnreadNotificationCountAsync()
    {
        return GuardAsync(async () =>
        {
            var user = RequireUser();
            await using var connection = await OpenConnectionAsync();
            using var command = new SqlCommand(
                """
                SELECT COUNT(*)
                FROM dbo.Notifications n
                WHERE (n.Audience = N'All' OR n.Audience = @Role)
                  AND NOT EXISTS
                  (
                      SELECT 1 FROM dbo.NotificationReads nr
                      WHERE nr.NotificationId = n.NotificationId AND nr.UserId = @UserId
                  );
                """,
                connection);

            AddParameter(command, "@UserId", SqlDbType.Int, user.UserId);
            AddParameter(command, "@Role", SqlDbType.NVarChar, user.Role.ToString(), 20);

            return Convert.ToInt32(await command.ExecuteScalarAsync());
        });
    }

    public Task<DataSet> GetReportsAsync(DateTime from, DateTime to)
    {
        return GuardAsync(async () =>
        {
            await using var connection = await OpenConnectionAsync();
            var dataSet = new DataSet("CampusReports");

            using (var roomCommand = new SqlCommand(
                       """
                       SELECT r.RoomNumber AS [Room],
                              r.Building,
                              r.RoomType AS [Type],
                              r.Status,
                              r.Capacity,
                              COUNT(s.StudentId) AS [Used],
                              CAST(CASE WHEN r.Capacity = 0 THEN 0
                                        ELSE COUNT(s.StudentId) * 100.0 / r.Capacity END AS DECIMAL(5,1)) AS [Use %]
                       FROM dbo.Rooms r
                       LEFT JOIN dbo.Students s ON s.RoomId = r.RoomId AND s.IsActive = 1
                       GROUP BY r.RoomNumber, r.Building, r.RoomType, r.Status, r.Capacity
                       ORDER BY r.Building, r.RoomNumber;
                       """,
                       connection))
            using (var roomAdapter = new SqlDataAdapter(roomCommand))
            {
                var roomTable = new DataTable("RoomUtilization");
                roomAdapter.Fill(roomTable);
                dataSet.Tables.Add(roomTable);
            }

            using (var attendanceCommand = new SqlCommand(
                       """
                       SELECT s.Department,
                              COUNT(*) AS [Records],
                              SUM(CASE WHEN a.Status = N'Present' THEN 1 ELSE 0 END) AS [Present],
                              SUM(CASE WHEN a.Status = N'Absent' THEN 1 ELSE 0 END) AS [Absent],
                              SUM(CASE WHEN a.Status = N'Late' THEN 1 ELSE 0 END) AS [Late],
                              SUM(CASE WHEN a.Status = N'Excused' THEN 1 ELSE 0 END) AS [Excused],
                              CAST(AVG(CASE WHEN a.Status = N'Present' THEN 100.0 ELSE 0.0 END) AS DECIMAL(5,1)) AS [Att. %]
                       FROM dbo.Attendance a
                       INNER JOIN dbo.Students s ON s.StudentId = a.StudentId
                       WHERE a.AttendanceDate BETWEEN @From AND @To
                       GROUP BY s.Department
                       ORDER BY s.Department;
                       """,
                       connection))
            {
                AddParameter(attendanceCommand, "@From", SqlDbType.Date, from.Date);
                AddParameter(attendanceCommand, "@To", SqlDbType.Date, to.Date);

                using var attendanceAdapter = new SqlDataAdapter(attendanceCommand);
                var attendanceTable = new DataTable("DepartmentAttendance");
                attendanceAdapter.Fill(attendanceTable);
                dataSet.Tables.Add(attendanceTable);
            }

            return dataSet;
        });
    }

    private async Task<SqlConnection> OpenConnectionAsync()
    {
        var connection = new SqlConnection(_connectionString);
        try
        {
            await connection.OpenAsync();
            return connection;
        }
        catch
        {
            await connection.DisposeAsync();
            throw;
        }
    }

    private static void AddParameter(SqlCommand command, string name, SqlDbType type, object? value, int size = 0)
    {
        var parameter = command.Parameters.Add(name, type);
        if (size > 0)
        {
            parameter.Size = size;
        }

        parameter.Value = value ?? DBNull.Value;
    }

    private static void AddStudentParameters(SqlCommand command, StudentUpsert request)
    {
        AddParameter(command, "@StudentNumber", SqlDbType.NVarChar, request.StudentNumber.Trim(), 20);
        AddParameter(command, "@FullName", SqlDbType.NVarChar, request.FullName.Trim(), 100);
        AddParameter(command, "@Email", SqlDbType.NVarChar, request.Email.Trim(), 120);
        AddParameter(command, "@Phone", SqlDbType.NVarChar, request.Phone.Trim(), 20);
        AddParameter(command, "@Department", SqlDbType.NVarChar, request.Department.Trim(), 80);
        AddParameter(command, "@YearOfStudy", SqlDbType.Int, request.YearOfStudy);
        AddParameter(command, "@RoomId", SqlDbType.Int, request.RoomId);
        AddParameter(command, "@IsActive", SqlDbType.Bit, request.IsActive);
    }

    private static void AddRoomParameters(SqlCommand command, RoomUpsert request)
    {
        AddParameter(command, "@RoomNumber", SqlDbType.NVarChar, request.RoomNumber.Trim(), 20);
        AddParameter(command, "@Building", SqlDbType.NVarChar, request.Building.Trim(), 80);
        AddParameter(command, "@Capacity", SqlDbType.Int, request.Capacity);
        AddParameter(command, "@RoomType", SqlDbType.NVarChar, request.RoomType.Trim(), 40);
        AddParameter(command, "@Status", SqlDbType.NVarChar, request.Status.ToString(), 20);
        AddParameter(command, "@IsActive", SqlDbType.Bit, request.IsActive);
    }

    private static Student MapStudent(SqlDataReader reader)
    {
        return new Student
        {
            StudentId = reader.GetInt32(0),
            StudentNumber = reader.GetString(1),
            FullName = reader.GetString(2),
            Email = reader.GetString(3),
            Phone = reader.GetString(4),
            Department = reader.GetString(5),
            YearOfStudy = reader.GetInt32(6),
            RoomId = reader.IsDBNull(7) ? null : reader.GetInt32(7),
            RoomNumber = reader.IsDBNull(8) ? null : reader.GetString(8),
            IsActive = reader.GetBoolean(9),
            CreatedAt = reader.GetDateTime(10)
        };
    }

    private static Room MapRoom(DataRow row)
    {
        return new Room
        {
            RoomId = Convert.ToInt32(row["RoomId"]),
            RoomNumber = Convert.ToString(row["RoomNumber"]) ?? string.Empty,
            Building = Convert.ToString(row["Building"]) ?? string.Empty,
            Capacity = Convert.ToInt32(row["Capacity"]),
            RoomType = Convert.ToString(row["RoomType"]) ?? string.Empty,
            Status = ParseEnum(Convert.ToString(row["Status"]), RoomStatus.Available),
            IsActive = Convert.ToBoolean(row["IsActive"]),
            Occupied = Convert.ToInt32(row["Occupied"])
        };
    }

    private static AttendanceRecord MapAttendance(SqlDataReader reader)
    {
        return new AttendanceRecord
        {
            AttendanceId = reader.GetInt32(0),
            StudentId = reader.GetInt32(1),
            StudentName = reader.GetString(2),
            StudentNumber = reader.GetString(3),
            RoomId = reader.IsDBNull(4) ? null : reader.GetInt32(4),
            RoomNumber = reader.IsDBNull(5) ? null : reader.GetString(5),
            AttendanceDate = reader.GetDateTime(6).Date,
            Status = ParseEnum(reader.GetString(7), AttendanceStatus.Present),
            CheckInTime = reader.IsDBNull(8) ? null : reader.GetDateTime(8),
            Notes = reader.GetString(9),
            RecordedBy = reader.GetString(10)
        };
    }

    private static Notification MapNotification(SqlDataReader reader)
    {
        return new Notification
        {
            NotificationId = reader.GetInt32(0),
            Title = reader.GetString(1),
            Message = reader.GetString(2),
            Audience = reader.GetString(3),
            Priority = reader.GetString(4),
            CreatedAt = reader.GetDateTime(5),
            CreatedBy = reader.GetString(6),
            IsRead = reader.GetBoolean(7)
        };
    }

    private static T ParseEnum<T>(string? value, T fallback) where T : struct, Enum
    {
        return Enum.TryParse<T>(value, true, out var result) ? result : fallback;
    }

    private static async Task EnsureStudentRoomAvailableAsync(
        SqlConnection connection,
        StudentUpsert request,
        int? studentId)
    {
        if (!request.IsActive || !request.RoomId.HasValue)
        {
            return;
        }

        using var command = new SqlCommand(
            """
            SELECT r.Capacity,
                   (SELECT COUNT(*) FROM dbo.Students s
                    WHERE s.RoomId = r.RoomId AND s.IsActive = 1
                      AND (@StudentId IS NULL OR s.StudentId <> @StudentId))
            FROM dbo.Rooms r
            WHERE r.RoomId = @RoomId AND r.IsActive = 1;
            """,
            connection);

        AddParameter(command, "@RoomId", SqlDbType.Int, request.RoomId);
        AddParameter(command, "@StudentId", SqlDbType.Int, studentId);

        await using var reader = await command.ExecuteReaderAsync();
        if (!await reader.ReadAsync())
        {
            throw new InvalidOperationException("The selected room is not available.");
        }

        var capacity = reader.GetInt32(0);
        var occupied = reader.GetInt32(1);
        if (occupied >= capacity)
        {
            throw new InvalidOperationException("The selected room is already at full capacity.");
        }
    }

    private static async Task<StudentLookup> GetStudentForAttendanceAsync(
        SqlConnection connection,
        SqlTransaction? transaction,
        int studentId)
    {
        using var command = new SqlCommand(
            """
            SELECT StudentId, FullName, StudentNumber, RoomId, IsActive
            FROM dbo.Students
            WHERE StudentId = @StudentId;
            """,
            connection,
            transaction);

        AddParameter(command, "@StudentId", SqlDbType.Int, studentId);
        await using var reader = await command.ExecuteReaderAsync();
        if (!await reader.ReadAsync())
        {
            throw new InvalidOperationException("Student not found.");
        }

        return new StudentLookup(
            reader.GetInt32(0),
            reader.GetString(1),
            reader.GetString(2),
            reader.IsDBNull(3) ? null : reader.GetInt32(3),
            reader.GetBoolean(4));
    }

    private static async Task<string> GetRoomNumberAsync(
        SqlConnection connection,
        SqlTransaction? transaction,
        int roomId)
    {
        using var command = new SqlCommand(
            "SELECT RoomNumber FROM dbo.Rooms WHERE RoomId = @RoomId;",
            connection,
            transaction);
        AddParameter(command, "@RoomId", SqlDbType.Int, roomId);

        var value = await command.ExecuteScalarAsync();
        return value is null
            ? throw new InvalidOperationException("The selected room is not available.")
            : Convert.ToString(value) ?? string.Empty;
    }

    private static async Task<int> GetRoomOccupiedAsync(SqlConnection connection, int roomId)
    {
        using var command = new SqlCommand(
            "SELECT COUNT(*) FROM dbo.Students WHERE RoomId = @RoomId AND IsActive = 1;",
            connection);
        AddParameter(command, "@RoomId", SqlDbType.Int, roomId);
        return Convert.ToInt32(await command.ExecuteScalarAsync());
    }

    private static DateTime? ResolveCheckIn(AttendanceUpsert request)
    {
        if (request.Status is not (AttendanceStatus.Present or AttendanceStatus.Late))
        {
            return null;
        }

        if (request.CheckInTime.HasValue)
        {
            return request.CheckInTime;
        }

        return request.AttendanceDate.Date == DateTime.Today ? DateTime.Now : null;
    }

    private static string HashPassword(string password)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(password));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }

    private static string FormatRoom(string? roomNumber)
    {
        return string.IsNullOrWhiteSpace(roomNumber) ? string.Empty : $" in room {roomNumber}";
    }

    private static void Validate(ValidationResult result)
    {
        if (!result.IsValid)
        {
            throw new InvalidOperationException(result.Summary);
        }
    }

    private UserSession RequireUser()
    {
        return CurrentUser ?? throw new InvalidOperationException("Please sign in first.");
    }

    private void RequireAdmin()
    {
        if (CurrentUser?.Role != UserRole.Admin)
        {
            throw new InvalidOperationException("This action requires an administrator account.");
        }
    }

    private void PublishIfVisible(Notification notification)
    {
        if (CurrentUser is not null && IsVisibleTo(notification, CurrentUser))
        {
            NotificationPublished?.Invoke(notification);
        }
    }

    private static bool IsVisibleTo(Notification notification, UserSession user)
    {
        return notification.Audience == NotificationAudiences.All ||
               notification.Audience.Equals(user.Role.ToString(), StringComparison.OrdinalIgnoreCase);
    }

    private void RaiseChange(CampusDataChange change)
    {
        DataChanged?.Invoke(change);
    }

    private static async Task<T> GuardAsync<T>(Func<Task<T>> action)
    {
        try
        {
            return await action();
        }
        catch (SqlException ex)
        {
            throw TranslateSqlException(ex);
        }
    }

    private static async Task GuardAsync(Func<Task> action)
    {
        try
        {
            await action();
        }
        catch (SqlException ex)
        {
            throw TranslateSqlException(ex);
        }
    }

    private static InvalidOperationException TranslateSqlException(SqlException ex)
    {
        ClientLog.Write($"SQL ERROR {ex.Number}: {ex}");

        var message = ex.Number switch
        {
            2601 or 2627 => "A record with the same unique value already exists.",
            547 => "The operation conflicts with related records in the database.",
            -2 => "The database request timed out. Please try again.",
            4060 or 18456 => "The database login failed. Check the connection string.",
            2 or 53 or -1 => "The SQL Server instance could not be reached. Check that the server is running.",
            _ => $"A database error occurred: {ex.Message}"
        };

        return new InvalidOperationException(message, ex);
    }

    private sealed record StudentLookup(
        int StudentId,
        string FullName,
        string StudentNumber,
        int? RoomId,
        bool IsActive);
}
