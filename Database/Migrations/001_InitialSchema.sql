-- Smart Campus migration 001: initial database schema.
-- Safe to run on an existing SmartCampusDB database; every object is created only when missing.

IF OBJECT_ID(N'dbo.Users', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Users
    (
        UserId       INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Users PRIMARY KEY,
        Username     NVARCHAR(50)      NOT NULL CONSTRAINT UQ_Users_Username UNIQUE,
        PasswordHash NVARCHAR(64)      NOT NULL,
        FullName     NVARCHAR(100)     NOT NULL,
        Role         NVARCHAR(20)      NOT NULL
            CONSTRAINT CK_Users_Role CHECK (Role IN (N'Admin', N'Staff'))
    );
END;
GO

IF OBJECT_ID(N'dbo.Rooms', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Rooms
    (
        RoomId     INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Rooms PRIMARY KEY,
        RoomNumber NVARCHAR(20)      NOT NULL CONSTRAINT UQ_Rooms_RoomNumber UNIQUE,
        Building   NVARCHAR(80)      NOT NULL,
        Capacity   INT               NOT NULL
            CONSTRAINT CK_Rooms_Capacity CHECK (Capacity BETWEEN 1 AND 500),
        RoomType   NVARCHAR(40)      NOT NULL,
        Status     NVARCHAR(20)      NOT NULL
            CONSTRAINT DF_Rooms_Status DEFAULT N'Available'
            CONSTRAINT CK_Rooms_Status CHECK (Status IN (N'Available', N'Occupied', N'Reserved')),
        IsActive   BIT               NOT NULL CONSTRAINT DF_Rooms_IsActive DEFAULT 1
    );
END;
GO

IF OBJECT_ID(N'dbo.Students', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Students
    (
        StudentId     INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Students PRIMARY KEY,
        StudentNumber NVARCHAR(20)      NOT NULL CONSTRAINT UQ_Students_StudentNumber UNIQUE,
        FullName      NVARCHAR(100)     NOT NULL,
        Email         NVARCHAR(120)     NOT NULL CONSTRAINT UQ_Students_Email UNIQUE,
        Phone         NVARCHAR(20)      NOT NULL,
        Department    NVARCHAR(80)      NOT NULL,
        YearOfStudy   INT               NOT NULL
            CONSTRAINT CK_Students_Year CHECK (YearOfStudy BETWEEN 1 AND 6),
        RoomId        INT               NULL,
        IsActive      BIT               NOT NULL CONSTRAINT DF_Students_IsActive DEFAULT 1,
        CreatedAt     DATETIME2         NOT NULL CONSTRAINT DF_Students_CreatedAt DEFAULT SYSDATETIME(),
        CONSTRAINT FK_Students_Rooms
            FOREIGN KEY (RoomId) REFERENCES dbo.Rooms(RoomId) ON DELETE SET NULL
    );
END;
GO

IF OBJECT_ID(N'dbo.Attendance', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Attendance
    (
        AttendanceId   INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Attendance PRIMARY KEY,
        StudentId      INT               NOT NULL,
        RoomId         INT               NULL,
        AttendanceDate DATE              NOT NULL,
        Status         NVARCHAR(20)      NOT NULL
            CONSTRAINT CK_Attendance_Status CHECK (Status IN (N'Present', N'Absent', N'Late', N'Excused')),
        CheckInTime    DATETIME2         NULL,
        Notes          NVARCHAR(500)     NOT NULL CONSTRAINT DF_Attendance_Notes DEFAULT N'',
        RecordedBy     NVARCHAR(100)     NOT NULL,
        CONSTRAINT UQ_Attendance_Student_Date UNIQUE (StudentId, AttendanceDate),
        CONSTRAINT FK_Attendance_Students
            FOREIGN KEY (StudentId) REFERENCES dbo.Students(StudentId) ON DELETE CASCADE,
        CONSTRAINT FK_Attendance_Rooms
            FOREIGN KEY (RoomId) REFERENCES dbo.Rooms(RoomId) ON DELETE SET NULL
    );
END;
GO

IF OBJECT_ID(N'dbo.Notifications', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Notifications
    (
        NotificationId INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Notifications PRIMARY KEY,
        Title          NVARCHAR(100)     NOT NULL,
        Message        NVARCHAR(1000)    NOT NULL,
        Audience       NVARCHAR(20)      NOT NULL
            CONSTRAINT CK_Notifications_Audience CHECK (Audience IN (N'All', N'Admin', N'Staff')),
        Priority       NVARCHAR(20)      NOT NULL
            CONSTRAINT CK_Notifications_Priority CHECK (Priority IN (N'Low', N'Normal', N'High')),
        CreatedAt      DATETIME2         NOT NULL CONSTRAINT DF_Notifications_CreatedAt DEFAULT SYSDATETIME(),
        CreatedBy      NVARCHAR(100)     NOT NULL
    );
END;
GO

IF OBJECT_ID(N'dbo.NotificationReads', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.NotificationReads
    (
        NotificationId INT       NOT NULL,
        UserId         INT       NOT NULL,
        ReadAt         DATETIME2 NOT NULL CONSTRAINT DF_NotificationReads_ReadAt DEFAULT SYSDATETIME(),
        CONSTRAINT PK_NotificationReads PRIMARY KEY (NotificationId, UserId),
        CONSTRAINT FK_NotificationReads_Notifications
            FOREIGN KEY (NotificationId) REFERENCES dbo.Notifications(NotificationId) ON DELETE CASCADE,
        CONSTRAINT FK_NotificationReads_Users
            FOREIGN KEY (UserId) REFERENCES dbo.Users(UserId) ON DELETE CASCADE
    );
END;
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Students_Department' AND object_id = OBJECT_ID(N'dbo.Students'))
BEGIN
    CREATE INDEX IX_Students_Department ON dbo.Students(Department);
END;
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Attendance_Date' AND object_id = OBJECT_ID(N'dbo.Attendance'))
BEGIN
    CREATE INDEX IX_Attendance_Date ON dbo.Attendance(AttendanceDate);
END;
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Notifications_CreatedAt' AND object_id = OBJECT_ID(N'dbo.Notifications'))
BEGIN
    CREATE INDEX IX_Notifications_CreatedAt ON dbo.Notifications(CreatedAt DESC);
END;
GO
