namespace SmartCampus.Shared.Models;

public sealed class LoginRequest
{
    public string Username { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
}

public sealed class StudentQuery
{
    public string? Search { get; set; }
    public string? Department { get; set; }
    public int? RoomId { get; set; }
    public bool? IsActive { get; set; }
}

public sealed class StudentUpsert
{
    public int StudentId { get; set; }
    public string StudentNumber { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public string Department { get; set; } = string.Empty;
    public int YearOfStudy { get; set; } = 1;
    public int? RoomId { get; set; }
    public bool IsActive { get; set; } = true;
}

public sealed class RoomUpsert
{
    public int RoomId { get; set; }
    public string RoomNumber { get; set; } = string.Empty;
    public string Building { get; set; } = string.Empty;
    public int Capacity { get; set; } = 30;
    public string RoomType { get; set; } = "Classroom";
    public RoomStatus Status { get; set; } = RoomStatus.Available;
    public bool IsActive { get; set; } = true;
}

public sealed class AttendanceQuery
{
    public DateTime? From { get; set; }
    public DateTime? To { get; set; }
    public int? RoomId { get; set; }
    public string? Search { get; set; }
    public AttendanceStatus? Status { get; set; }
    public int Take { get; set; } = 500;
}

public sealed class AttendanceUpsert
{
    public int AttendanceId { get; set; }
    public int StudentId { get; set; }
    public int? RoomId { get; set; }
    public DateTime AttendanceDate { get; set; } = DateTime.Today;
    public AttendanceStatus Status { get; set; } = AttendanceStatus.Present;
    public DateTime? CheckInTime { get; set; }
    public string Notes { get; set; } = string.Empty;
}

public sealed class AttendanceSaveResult
{
    public AttendanceRecord Record { get; set; } = new();
    public Notification? GeneratedAlert { get; set; }
}

public sealed class NotificationQuery
{
    public string? Search { get; set; }
    public string? Audience { get; set; }
    public bool UnreadOnly { get; set; }
    public int Take { get; set; } = 100;
}

public sealed class NotificationUpsert
{
    public int NotificationId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public string Audience { get; set; } = NotificationAudiences.All;
    public string Priority { get; set; } = NotificationPriorities.Normal;
}

public sealed class LookupData
{
    public List<Room> Rooms { get; set; } = new();
    public List<Student> Students { get; set; } = new();
    public List<string> Departments { get; set; } = new();
}

