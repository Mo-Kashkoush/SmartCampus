using System.Text;
using SmartCampus.Client.DataAccess;
using SmartCampus.Client.Utilities;
using SmartCampus.Client.Models;

namespace SmartCampus.Client.Services;

public sealed record ReportExportProgress(int Percent, string Message);

public sealed record ReportExportResult(string FolderPath, int ProcessedRows);

public static class ReportExportService
{
    public static async Task<ReportExportResult> ExportAsync(
        ICampusDataService dataService,
        DateTime from,
        DateTime to,
        IProgress<ReportExportProgress> progress,
        CancellationToken cancellationToken)
    {
        if (from.Date > to.Date)
        {
            throw new InvalidOperationException("The From date must be before the To date.");
        }

        progress.Report(new ReportExportProgress(0, "Loading database records..."));
        cancellationToken.ThrowIfCancellationRequested();

        var studentsTask = dataService.GetStudentsAsync(new StudentQuery());
        var roomsTask = dataService.GetRoomsAsync(includeInactive: true);
        var attendanceTask = dataService.GetAttendanceAsync(new AttendanceQuery
        {
            From = from.Date,
            To = to.Date,
            Take = 1000
        });
        var notificationsTask = dataService.GetNotificationsAsync(new NotificationQuery { Take = 200 });

        await Task.WhenAll(studentsTask, roomsTask, attendanceTask, notificationsTask).ConfigureAwait(false);
        var students = await studentsTask.ConfigureAwait(false);
        var rooms = await roomsTask.ConfigureAwait(false);
        var attendance = await attendanceTask.ConfigureAwait(false);
        var notifications = await notificationsTask.ConfigureAwait(false);

        cancellationToken.ThrowIfCancellationRequested();

        var documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        if (string.IsNullOrWhiteSpace(documents))
        {
            documents = AppContext.BaseDirectory;
        }

        var folderPath = Path.Combine(
            documents,
            "SmartCampusExports",
            $"report-{DateTime.Now:yyyyMMdd-HHmmss}");
        Directory.CreateDirectory(folderPath);

        var totalRows = students.Count + rooms.Count + attendance.Count + notifications.Count + 1;
        var dayCount = (to.Date - from.Date).Days + 1;
        var historyRows = students.Count * dayCount;
        totalRows += historyRows;
        var attendanceLookup = attendance.ToDictionary(
            record => (record.StudentId, record.AttendanceDate.Date));
        var progressStep = totalRows > 500 ? 25 : 5;
        var processedRows = 0;

        try
        {
            await WriteFileAsync(
                    Path.Combine(folderPath, "students.csv"),
                    new[] { "StudentNumber", "FullName", "Email", "Phone", "Department", "Year", "Room", "Active" },
                    students.Select(student => new[]
                    {
                        student.StudentNumber,
                        student.FullName,
                        student.Email,
                        student.Phone,
                        student.Department,
                        student.YearOfStudy.ToString(),
                        student.RoomNumber ?? string.Empty,
                        student.IsActive ? "Yes" : "No"
                    }),
                    "students.csv")
                .ConfigureAwait(false);

            await WriteFileAsync(
                    Path.Combine(folderPath, "rooms.csv"),
                    new[] { "Room", "Building", "Type", "Status", "Capacity", "Occupied", "Utilization" },
                    rooms.Select(room => new[]
                    {
                        room.RoomNumber,
                        room.Building,
                        room.RoomType,
                        room.Status.ToString(),
                        room.Capacity.ToString(),
                        room.Occupied.ToString(),
                        $"{room.Utilization:0.#}%"
                    }),
                    "rooms.csv")
                .ConfigureAwait(false);

            await WriteFileAsync(
                    Path.Combine(folderPath, "attendance.csv"),
                    new[] { "Date", "StudentNumber", "Student", "Room", "Status", "CheckIn", "Notes", "RecordedBy" },
                    attendance.Select(record => new[]
                    {
                        record.AttendanceDate.ToString("yyyy-MM-dd"),
                        record.StudentNumber,
                        record.StudentName,
                        record.RoomNumber ?? string.Empty,
                        record.Status.ToString(),
                        record.CheckInTime?.ToString("HH:mm") ?? string.Empty,
                        record.Notes,
                        record.RecordedBy
                    }),
                    "attendance.csv")
                .ConfigureAwait(false);

            await WriteFileAsync(
                    Path.Combine(folderPath, "notifications.csv"),
                    new[] { "Created", "Title", "Audience", "Priority", "CreatedBy", "Read" },
                    notifications.Select(notification => new[]
                    {
                        notification.CreatedAt.ToString("yyyy-MM-dd HH:mm"),
                        notification.Title,
                        notification.Audience,
                        notification.Priority,
                        notification.CreatedBy,
                        notification.IsRead ? "Yes" : "No"
                    }),
                    "notifications.csv")
                .ConfigureAwait(false);

            await WriteFileAsync(
                    Path.Combine(folderPath, "attendance-history.csv"),
                    new[] { "Date", "StudentNumber", "Student", "Room", "Status", "CheckIn", "Notes" },
                    AttendanceHistoryRows(),
                    "attendance-history.csv")
                .ConfigureAwait(false);

            cancellationToken.ThrowIfCancellationRequested();
            var summary = new StringBuilder()
                .AppendLine("Smart Campus Export Summary")
                .AppendLine($"Generated: {DateTime.Now:yyyy-MM-dd HH:mm:ss}")
                .AppendLine($"Attendance range: {from:yyyy-MM-dd} to {to:yyyy-MM-dd}")
                .AppendLine($"Students: {students.Count}")
                .AppendLine($"Rooms: {rooms.Count}")
                .AppendLine($"Attendance records: {attendance.Count}")
                .AppendLine($"Attendance history rows: {historyRows}")
                .AppendLine($"Notifications: {notifications.Count}")
                .AppendLine($"Present: {attendance.Count(item => item.Status == AttendanceStatus.Present)}")
                .AppendLine($"Absent: {attendance.Count(item => item.Status == AttendanceStatus.Absent)}")
                .AppendLine($"Late: {attendance.Count(item => item.Status == AttendanceStatus.Late)}")
                .AppendLine($"Excused: {attendance.Count(item => item.Status == AttendanceStatus.Excused)}");

            await File.WriteAllTextAsync(
                    Path.Combine(folderPath, "summary.txt"),
                    summary.ToString(),
                    Encoding.UTF8,
                    cancellationToken)
                .ConfigureAwait(false);

            processedRows++;
            progress.Report(new ReportExportProgress(
                Percent(processedRows, totalRows),
                $"Export completed: {processedRows} rows written."));

            return new ReportExportResult(folderPath, processedRows);
        }
        catch
        {
            TryDeleteFolder(folderPath);
            throw;
        }

        async Task WriteFileAsync(
            string path,
            string[] header,
            IEnumerable<string[]> rows,
            string fileName)
        {
            await using var writer = new StreamWriter(path, false, Encoding.UTF8);
            await writer.WriteLineAsync(string.Join(",", header.Select(EscapeCsv))).ConfigureAwait(false);

            foreach (var row in rows)
            {
                cancellationToken.ThrowIfCancellationRequested();
                await writer.WriteLineAsync(string.Join(",", row.Select(EscapeCsv))).ConfigureAwait(false);
                processedRows++;
                if (processedRows % progressStep == 0 || processedRows == totalRows)
                {
                    progress.Report(new ReportExportProgress(
                        Percent(processedRows, totalRows),
                        $"Writing {fileName}: {processedRows}/{totalRows} rows..."));
                    await Task.Delay(10, cancellationToken).ConfigureAwait(false);
                }

                cancellationToken.ThrowIfCancellationRequested();
            }
        }

        IEnumerable<string[]> AttendanceHistoryRows()
        {
            for (var date = from.Date; date <= to.Date; date = date.AddDays(1))
            {
                foreach (var student in students)
                {
                    attendanceLookup.TryGetValue((student.StudentId, date), out var record);
                    yield return new[]
                    {
                        date.ToString("yyyy-MM-dd"),
                        student.StudentNumber,
                        student.FullName,
                        record?.RoomNumber ?? student.RoomNumber ?? string.Empty,
                        record?.Status.ToString() ?? "No record",
                        record?.CheckInTime?.ToString("HH:mm") ?? string.Empty,
                        record?.Notes ?? string.Empty
                    };
                }
            }
        }
    }

    private static int Percent(int processed, int total)
    {
        return total <= 0 ? 100 : Math.Clamp(processed * 100 / total, 0, 100);
    }

    private static string EscapeCsv(string value)
    {
        return $"\"{value.Replace("\"", "\"\"")}\"";
    }

    private static void TryDeleteFolder(string folderPath)
    {
        try
        {
            if (Directory.Exists(folderPath))
            {
                Directory.Delete(folderPath, recursive: true);
            }
        }
        catch (Exception ex)
        {
            ClientLog.Write($"EXPORT CLEANUP: {ex.Message}");
        }
    }
}
