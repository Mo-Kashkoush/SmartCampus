namespace SmartCampus.Client.Models;

public enum UserRole
{
    Admin,
    Staff
}

public enum AttendanceStatus
{
    Present,
    Absent,
    Late,
    Excused
}

public enum RoomStatus
{
    Available,
    Occupied,
    Reserved
}

public static class NotificationAudiences
{
    public const string All = "All";
    public const string Admin = "Admin";
    public const string Staff = "Staff";
}

public static class NotificationPriorities
{
    public const string Low = "Low";
    public const string Normal = "Normal";
    public const string High = "High";
}
