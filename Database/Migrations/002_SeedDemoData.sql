-- Smart Campus migration 002: demo data.
-- Inserts demo rows only when the target tables are empty.

-- Demo users. Passwords are SHA-256 hashes of admin123 and staff123.
IF NOT EXISTS (SELECT 1 FROM dbo.Users)
BEGIN
    INSERT INTO dbo.Users (Username, PasswordHash, FullName, Role)
    VALUES
        (N'admin', N'240be518fabd2724ddb6f04eeb1da5967448d7e831c08c8fa822809f74c720a9', N'Mahmoud Al-Sayed', N'Admin'),
        (N'staff', N'10176e7b7b24d317acfcf8d2064cfd2f24e154f7b5a96603077d5ef813d6a6b6', N'Rana Khalil', N'Staff');
END;
GO

IF NOT EXISTS (SELECT 1 FROM dbo.Rooms)
BEGIN
    INSERT INTO dbo.Rooms (RoomNumber, Building, Capacity, RoomType, Status, IsActive)
    VALUES
        (N'CS301', N'Computer Science Building', 40, N'Classroom', N'Occupied', 1),
        (N'CS302', N'Computer Science Building', 35, N'Classroom', N'Available', 1),
        (N'Lab 4B', N'IT Building', 30, N'Computer Lab', N'Occupied', 1),
        (N'Lab 4C', N'IT Building', 30, N'Computer Lab', N'Reserved', 1),
        (N'Hall 102', N'Main Hall', 60, N'Lecture Hall', N'Available', 1),
        (N'Hall 201', N'Main Hall', 50, N'Lecture Hall', N'Reserved', 1);
END;
GO

DECLARE @CS301 INT = (SELECT RoomId FROM dbo.Rooms WHERE RoomNumber = N'CS301');
DECLARE @CS302 INT = (SELECT RoomId FROM dbo.Rooms WHERE RoomNumber = N'CS302');
DECLARE @Lab4B INT = (SELECT RoomId FROM dbo.Rooms WHERE RoomNumber = N'Lab 4B');
DECLARE @Lab4C INT = (SELECT RoomId FROM dbo.Rooms WHERE RoomNumber = N'Lab 4C');
DECLARE @Hall102 INT = (SELECT RoomId FROM dbo.Rooms WHERE RoomNumber = N'Hall 102');
DECLARE @Hall201 INT = (SELECT RoomId FROM dbo.Rooms WHERE RoomNumber = N'Hall 201');

IF NOT EXISTS (SELECT 1 FROM dbo.Students)
BEGIN
    INSERT INTO dbo.Students (StudentNumber, FullName, Email, Phone, Department, YearOfStudy, RoomId, IsActive, CreatedAt)
    VALUES
        (N'2023001', N'Ahmed Mohamed', N'ahmed.mohamed@campus.edu', N'0791110201', N'Computer Science', 2, @CS301, 1, DATEADD(DAY, -30, SYSDATETIME())),
        (N'2023002', N'Youssef Ali', N'youssef.ali@campus.edu', N'0791110202', N'Software Engineering', 3, @CS302, 1, DATEADD(DAY, -30, SYSDATETIME())),
        (N'2023003', N'Sara Hassan', N'sara.hassan@campus.edu', N'0791110203', N'Computer Science', 1, @Lab4B, 1, DATEADD(DAY, -30, SYSDATETIME())),
        (N'2023004', N'Nour Ibrahim', N'nour.ibrahim@campus.edu', N'0791110204', N'Cybersecurity', 4, @Lab4C, 1, DATEADD(DAY, -30, SYSDATETIME())),
        (N'2023005', N'Omar Khaled', N'omar.khaled@campus.edu', N'0791110205', N'Information Systems', 2, @Hall102, 1, DATEADD(DAY, -30, SYSDATETIME())),
        (N'2023006', N'Mariam Adel', N'mariam.adel@campus.edu', N'0791110206', N'Software Engineering', 2, @Hall201, 1, DATEADD(DAY, -30, SYSDATETIME())),
        (N'2023007', N'Zaid Mahmoud', N'zaid.mahmoud@campus.edu', N'0791110207', N'Cybersecurity', 3, @CS301, 1, DATEADD(DAY, -30, SYSDATETIME())),
        (N'2023008', N'Hana Sami', N'hana.sami@campus.edu', N'0791110208', N'Computer Science', 4, @CS302, 1, DATEADD(DAY, -30, SYSDATETIME())),
        (N'2023009', N'Karim Nasser', N'karim.nasser@campus.edu', N'0791110209', N'Information Systems', 1, @Lab4B, 1, DATEADD(DAY, -30, SYSDATETIME())),
        (N'2023010', N'Lina Farah', N'lina.farah@campus.edu', N'0791110210', N'Software Engineering', 3, @Lab4C, 1, DATEADD(DAY, -30, SYSDATETIME())),
        (N'2023011', N'Tariq Saleh', N'tariq.saleh@campus.edu', N'0791110211', N'Computer Science', 2, @Hall102, 1, DATEADD(DAY, -30, SYSDATETIME())),
        (N'2023012', N'Rania Yousef', N'rania.yousef@campus.edu', N'0791110212', N'Cybersecurity', 2, @Hall201, 1, DATEADD(DAY, -30, SYSDATETIME()));
END;
GO

IF NOT EXISTS (SELECT 1 FROM dbo.Attendance)
BEGIN
    DECLARE @Day INT = 0;
    WHILE @Day < 7
    BEGIN
        INSERT INTO dbo.Attendance
        (
            StudentId, RoomId, AttendanceDate, Status, CheckInTime, Notes, RecordedBy
        )
        SELECT
            s.StudentId,
            s.RoomId,
            DATEADD(DAY, -@Day, CAST(SYSDATETIME() AS DATE)),
            CASE (s.StudentId + @Day) % 10
                WHEN 0 THEN N'Absent'
                WHEN 1 THEN N'Late'
                WHEN 2 THEN N'Excused'
                ELSE N'Present'
            END,
            CASE
                WHEN (s.StudentId + @Day) % 10 IN (0, 2) THEN NULL
                ELSE DATEADD(
                    MINUTE,
                    480 + ((s.StudentId + @Day) % 30),
                    CAST(DATEADD(DAY, -@Day, CAST(SYSDATETIME() AS DATE)) AS DATETIME2))
            END,
            CASE WHEN (s.StudentId + @Day) % 10 = 2 THEN N'Excused absence on file.' ELSE N'' END,
            N'Demo Data'
        FROM dbo.Students s
        WHERE s.IsActive = 1
          AND NOT EXISTS
          (
              SELECT 1
              FROM dbo.Attendance a
              WHERE a.StudentId = s.StudentId
                AND a.AttendanceDate = DATEADD(DAY, -@Day, CAST(SYSDATETIME() AS DATE))
          );

        SET @Day = @Day + 1;
    END;
END;
GO

IF NOT EXISTS (SELECT 1 FROM dbo.Notifications)
BEGIN
    INSERT INTO dbo.Notifications (Title, Message, Audience, Priority, CreatedAt, CreatedBy)
    VALUES
        (N'Welcome to Smart Campus', N'The database workspace is ready. Data is stored in SQL Server.', N'All', N'Normal', DATEADD(HOUR, -2, SYSDATETIME()), N'Mahmoud Al-Sayed'),
        (N'Lab 4B maintenance', N'Lab 4B will be closed today from 14:00 to 17:00 for maintenance.', N'All', N'High', DATEADD(HOUR, -8, SYSDATETIME()), N'Mahmoud Al-Sayed'),
        (N'Attendance follow-up', N'Several students have unexcused absences this week. Please review the attendance records.', N'Admin', N'Normal', DATEADD(HOUR, -20, SYSDATETIME()), N'Mahmoud Al-Sayed'),
        (N'Room allocation reminder', N'Room allocation updates for the new semester should be completed before Sunday.', N'Staff', N'Low', DATEADD(HOUR, -30, SYSDATETIME()), N'Mahmoud Al-Sayed');
END;
GO
