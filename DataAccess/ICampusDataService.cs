using System.Data;
using SmartCampus.Client.Models;

namespace SmartCampus.Client.DataAccess;

public interface ICampusDataService
{
    UserSession? CurrentUser { get; }

    event Action<Notification>? NotificationPublished;
    event Action<CampusDataChange>? DataChanged;

    Task<UserSession> LoginAsync(string username, string password);
    Task<LookupData> GetLookupsAsync();

    Task<List<Student>> GetStudentsAsync(StudentQuery query);
    Task<Student> CreateStudentAsync(StudentUpsert request);
    Task<Student> UpdateStudentAsync(StudentUpsert request);
    Task DeleteStudentAsync(int studentId);

    Task<List<Room>> GetRoomsAsync(bool includeInactive);
    Task<Room> CreateRoomAsync(RoomUpsert request);
    Task<Room> UpdateRoomAsync(RoomUpsert request);
    Task DeleteRoomAsync(int roomId);

    Task<List<AttendanceRecord>> GetAttendanceAsync(AttendanceQuery query);
    Task<AttendanceSaveResult> CreateAttendanceAsync(AttendanceUpsert request);
    Task<AttendanceSaveResult> UpdateAttendanceAsync(AttendanceUpsert request);
    Task DeleteAttendanceAsync(int attendanceId);

    Task<List<Notification>> GetNotificationsAsync(NotificationQuery query);
    Task<Notification> CreateNotificationAsync(NotificationUpsert request);
    Task<Notification> UpdateNotificationAsync(NotificationUpsert request);
    Task DeleteNotificationAsync(int notificationId);
    Task MarkNotificationReadAsync(int notificationId);
    Task<int> MarkAllNotificationsReadAsync();
    Task<int> GetUnreadNotificationCountAsync();

    Task<DataSet> GetReportsAsync(DateTime from, DateTime to);
}
