using System.Text.RegularExpressions;
using SmartCampus.Shared.Models;

namespace SmartCampus.Shared.Validation;

public static partial class Validators
{
    private static readonly Regex EmailRegex = new(
        @"^[A-Za-z0-9._%+\-]+@[A-Za-z0-9.\-]+\.[A-Za-z]{2,}$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly Regex StudentNumberRegex = new(
        @"^[A-Za-z0-9\-]{3,20}$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly Regex PhoneRegex = new(
        @"^[0-9+\-() ]{7,20}$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly Regex RoomNumberRegex = new(
        @"^[A-Za-z0-9\- ]{1,20}$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    public static ValidationResult ValidateLogin(LoginRequest request)
    {
        var result = new ValidationResult();

        if (string.IsNullOrWhiteSpace(request.Username))
        {
            result.Add(nameof(request.Username), "Username is required.");
        }
        else if (request.Username.Trim().Length > 50)
        {
            result.Add(nameof(request.Username), "Username must be 50 characters or fewer.");
        }

        if (string.IsNullOrEmpty(request.Password))
        {
            result.Add(nameof(request.Password), "Password is required.");
        }
        else if (request.Password.Length < 6)
        {
            result.Add(nameof(request.Password), "Password must be at least 6 characters.");
        }

        return result;
    }

    public static ValidationResult ValidateStudent(StudentUpsert student)
    {
        var result = new ValidationResult();

        if (string.IsNullOrWhiteSpace(student.StudentNumber))
        {
            result.Add(nameof(student.StudentNumber), "Student number is required.");
        }
        else if (!StudentNumberRegex.IsMatch(student.StudentNumber.Trim()))
        {
            result.Add(nameof(student.StudentNumber), "Use 3-20 letters, numbers, or hyphens.");
        }

        if (string.IsNullOrWhiteSpace(student.FullName))
        {
            result.Add(nameof(student.FullName), "Full name is required.");
        }
        else if (student.FullName.Trim().Length < 3 || student.FullName.Trim().Length > 100)
        {
            result.Add(nameof(student.FullName), "Full name must be 3-100 characters.");
        }

        if (string.IsNullOrWhiteSpace(student.Email))
        {
            result.Add(nameof(student.Email), "Email is required.");
        }
        else if (student.Email.Length > 120 || !EmailRegex.IsMatch(student.Email.Trim()))
        {
            result.Add(nameof(student.Email), "Enter a valid email address.");
        }

        if (string.IsNullOrWhiteSpace(student.Phone))
        {
            result.Add(nameof(student.Phone), "Phone is required.");
        }
        else if (!PhoneRegex.IsMatch(student.Phone.Trim()))
        {
            result.Add(nameof(student.Phone), "Enter a valid phone number.");
        }

        if (string.IsNullOrWhiteSpace(student.Department))
        {
            result.Add(nameof(student.Department), "Department is required.");
        }
        else if (student.Department.Trim().Length > 80)
        {
            result.Add(nameof(student.Department), "Department must be 80 characters or fewer.");
        }

        if (student.YearOfStudy is < 1 or > 6)
        {
            result.Add(nameof(student.YearOfStudy), "Year of study must be between 1 and 6.");
        }

        return result;
    }

    public static ValidationResult ValidateRoom(RoomUpsert room)
    {
        var result = new ValidationResult();

        if (string.IsNullOrWhiteSpace(room.RoomNumber))
        {
            result.Add(nameof(room.RoomNumber), "Room number is required.");
        }
        else if (!RoomNumberRegex.IsMatch(room.RoomNumber.Trim()))
        {
            result.Add(nameof(room.RoomNumber), "Use up to 20 letters, numbers, spaces, or hyphens.");
        }

        if (string.IsNullOrWhiteSpace(room.Building))
        {
            result.Add(nameof(room.Building), "Building is required.");
        }
        else if (room.Building.Trim().Length > 80)
        {
            result.Add(nameof(room.Building), "Building must be 80 characters or fewer.");
        }

        if (room.Capacity is < 1 or > 500)
        {
            result.Add(nameof(room.Capacity), "Capacity must be between 1 and 500.");
        }

        if (string.IsNullOrWhiteSpace(room.RoomType))
        {
            result.Add(nameof(room.RoomType), "Room type is required.");
        }
        else if (room.RoomType.Trim().Length > 40)
        {
            result.Add(nameof(room.RoomType), "Room type must be 40 characters or fewer.");
        }

        return result;
    }

    public static ValidationResult ValidateAttendance(AttendanceUpsert attendance)
    {
        var result = new ValidationResult();

        if (attendance.StudentId <= 0)
        {
            result.Add(nameof(attendance.StudentId), "Select a student.");
        }

        if (attendance.AttendanceDate.Date > DateTime.Today.AddDays(1))
        {
            result.Add(nameof(attendance.AttendanceDate), "Attendance cannot be recorded for a future date.");
        }
        else if (attendance.AttendanceDate.Date < DateTime.Today.AddYears(-5))
        {
            result.Add(nameof(attendance.AttendanceDate), "Attendance date is too far in the past.");
        }

        if (attendance.CheckInTime.HasValue && attendance.AttendanceDate.Date == DateTime.Today &&
            attendance.CheckInTime.Value.TimeOfDay > DateTime.Now.AddMinutes(5).TimeOfDay)
        {
            result.Add(nameof(attendance.CheckInTime), "Check-in time cannot be in the future.");
        }

        if (attendance.Notes.Length > 500)
        {
            result.Add(nameof(attendance.Notes), "Notes must be 500 characters or fewer.");
        }

        return result;
    }

    public static ValidationResult ValidateNotification(NotificationUpsert notification)
    {
        var result = new ValidationResult();

        if (string.IsNullOrWhiteSpace(notification.Title))
        {
            result.Add(nameof(notification.Title), "Title is required.");
        }
        else if (notification.Title.Trim().Length > 100)
        {
            result.Add(nameof(notification.Title), "Title must be 100 characters or fewer.");
        }

        if (string.IsNullOrWhiteSpace(notification.Message))
        {
            result.Add(nameof(notification.Message), "Message is required.");
        }
        else if (notification.Message.Trim().Length > 1000)
        {
            result.Add(nameof(notification.Message), "Message must be 1,000 characters or fewer.");
        }

        var validAudiences = new[] { NotificationAudiences.All, NotificationAudiences.Admin, NotificationAudiences.Staff };
        if (!validAudiences.Contains(notification.Audience, StringComparer.OrdinalIgnoreCase))
        {
            result.Add(nameof(notification.Audience), "Select a valid audience.");
        }

        var validPriorities = new[] { NotificationPriorities.Low, NotificationPriorities.Normal, NotificationPriorities.High };
        if (!validPriorities.Contains(notification.Priority, StringComparer.OrdinalIgnoreCase))
        {
            result.Add(nameof(notification.Priority), "Select a valid priority.");
        }

        return result;
    }

}
