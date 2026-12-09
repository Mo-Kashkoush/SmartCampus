using System.Drawing.Drawing2D;
using SmartCampus.Client.GUI.Controls;
using SmartCampus.Client.GUI.Helpers;
using SmartCampus.Client.DataAccess;
using SmartCampus.Client.Models;

namespace SmartCampus.Client.GUI.Pages;

public sealed class CampusMapPage : CampusPage
{
    private readonly BufferedPanel _mapPanel = new();
    private readonly BufferedPanel _chartPanel = new();
    private readonly Label _selectedTitleLabel = new();
    private readonly Label _selectedDetailsLabel = new();
    private readonly Dictionary<Rectangle, Room> _roomHitAreas = new();
    private List<Room> _rooms = new();
    private List<AttendanceRecord> _attendance = new();
    private Room? _selectedRoom;

    public CampusMapPage(ICampusDataService dataService) : base(dataService)
    {
        Padding = new Padding(6);

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2
        };
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 92));
        Controls.Add(root);

        var content = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1
        };
        content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 62));
        content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 38));

        var mapGroup = new GroupBox
        {
            Text = "Interactive room status map",
            Dock = DockStyle.Fill,
            Padding = new Padding(8)
        };
        _mapPanel.Dock = DockStyle.Fill;
        _mapPanel.BackColor = Color.White;
        _mapPanel.Paint += MapPanelOnPaint;
        _mapPanel.MouseClick += MapPanelOnMouseClick;
        _mapPanel.Resize += (_, _) => _mapPanel.Invalidate();
        mapGroup.Controls.Add(_mapPanel);
        content.Controls.Add(mapGroup, 0, 0);

        var chartGroup = new GroupBox
        {
            Text = "Attendance summary (last 7 days)",
            Dock = DockStyle.Fill,
            Padding = new Padding(8)
        };
        _chartPanel.Dock = DockStyle.Fill;
        _chartPanel.BackColor = Color.White;
        _chartPanel.Paint += ChartPanelOnPaint;
        _chartPanel.Resize += (_, _) => _chartPanel.Invalidate();
        chartGroup.Controls.Add(_chartPanel);
        content.Controls.Add(chartGroup, 1, 0);
        root.Controls.Add(content, 0, 0);

        var detailsGroup = new GroupBox
        {
            Text = "Selected room",
            Dock = DockStyle.Fill,
            Padding = new Padding(10, 6, 10, 6)
        };
        var details = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2
        };
        details.RowStyles.Add(new RowStyle(SizeType.Absolute, 26));
        details.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        _selectedTitleLabel.Dock = DockStyle.Fill;
        _selectedTitleLabel.Font = new Font("Segoe UI", 10f, FontStyle.Bold);
        _selectedDetailsLabel.Dock = DockStyle.Fill;
        _selectedDetailsLabel.TextAlign = ContentAlignment.MiddleLeft;
        details.Controls.Add(_selectedTitleLabel, 0, 0);
        details.Controls.Add(_selectedDetailsLabel, 0, 1);
        detailsGroup.Controls.Add(details);
        root.Controls.Add(detailsGroup, 0, 1);

        DataService.DataChanged += OnCampusDataChanged;
        Disposed += (_, _) => DataService.DataChanged -= OnCampusDataChanged;

        UpdateDetails(null);
    }

    public override IReadOnlyCollection<CampusDataChange> WatchedChanges => new[]
    {
        CampusDataChange.Rooms,
        CampusDataChange.Students,
        CampusDataChange.Attendance
    };

    protected override async Task LoadAsync()
    {
        _rooms = await DataService.GetRoomsAsync(includeInactive: true);
        _attendance = await DataService.GetAttendanceAsync(new AttendanceQuery
        {
            From = DateTime.Today.AddDays(-6),
            To = DateTime.Today,
            Take = 1000
        });

        if (_selectedRoom is not null)
        {
            _selectedRoom = _rooms.FirstOrDefault(room => room.RoomId == _selectedRoom.RoomId);
        }

        UpdateDetails(_selectedRoom);
        _mapPanel.Invalidate();
        _chartPanel.Invalidate();
    }

    private async void OnCampusDataChanged(CampusDataChange change)
    {
        if (!WatchedChanges.Contains(change))
        {
            return;
        }

        await RefreshAsync();
        _mapPanel.Invalidate();
        _chartPanel.Invalidate();
    }

    private void MapPanelOnPaint(object? sender, PaintEventArgs e)
    {
        var graphics = e.Graphics;
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        graphics.Clear(Color.White);
        _roomHitAreas.Clear();

        using var codeFont = new Font("Segoe UI", 11f, FontStyle.Bold);
        using var textFont = new Font("Segoe UI", 8.5f);
        using var smallFont = new Font("Segoe UI", 8f);
        using var whiteBrush = new SolidBrush(Color.White);
        using var darkBrush = new SolidBrush(Color.FromArgb(51, 65, 85));
        using var borderPen = new Pen(Color.FromArgb(71, 85, 105), 1.5f);
        using var selectedPen = new Pen(Color.FromArgb(30, 64, 175), 3f);
        using var centered = new StringFormat
        {
            Alignment = StringAlignment.Center,
            LineAlignment = StringAlignment.Center
        };

        DrawLegend(graphics, smallFont);

        if (_rooms.Count == 0)
        {
            graphics.DrawString("No rooms available.", textFont, darkBrush, new PointF(16, 40));
            return;
        }

        var columns = 2;
        var rows = (int)Math.Ceiling(_rooms.Count / (double)columns);
        var area = new Rectangle(16, 40, _mapPanel.ClientSize.Width - 32, _mapPanel.ClientSize.Height - 56);
        if (area.Width < 40 || area.Height < 40)
        {
            return;
        }

        const int gap = 12;
        var cellWidth = (area.Width - gap * (columns - 1)) / columns;
        var cellHeight = (area.Height - gap * (rows - 1)) / rows;

        for (var index = 0; index < _rooms.Count; index++)
        {
            var room = _rooms[index];
            var column = index % columns;
            var row = index / columns;
            var cell = new Rectangle(
                area.Left + column * (cellWidth + gap),
                area.Top + row * (cellHeight + gap),
                cellWidth,
                cellHeight);

            using var fillBrush = new SolidBrush(GetStatusColor(room.Status));
            graphics.FillRectangle(fillBrush, cell);
            graphics.DrawRectangle(room == _selectedRoom ? selectedPen : borderPen, cell);

            var codeRect = new Rectangle(cell.X, cell.Y + cell.Height / 2 - 28, cell.Width, 24);
            var statusRect = new Rectangle(cell.X, cell.Y + cell.Height / 2 - 2, cell.Width, 20);
            var seatsRect = new Rectangle(cell.X, cell.Y + cell.Height / 2 + 18, cell.Width, 20);
            graphics.DrawString(room.RoomNumber, codeFont, whiteBrush, codeRect, centered);
            graphics.DrawString(room.Status.ToString(), textFont, whiteBrush, statusRect, centered);
            graphics.DrawString(
                $"{room.Occupied} / {room.Capacity} seats",
                smallFont,
                whiteBrush,
                seatsRect,
                centered);

            _roomHitAreas[cell] = room;
        }
    }

    private static void DrawLegend(Graphics graphics, Font font)
    {
        var items = new (RoomStatus Status, string Text)[]
        {
            (RoomStatus.Available, "Available"),
            (RoomStatus.Occupied, "Occupied"),
            (RoomStatus.Reserved, "Reserved")
        };

        var x = 16;
        foreach (var item in items)
        {
            using var brush = new SolidBrush(GetStatusColor(item.Status));
            var marker = new Rectangle(x, 12, 12, 12);
            graphics.FillRectangle(brush, marker);
            graphics.DrawRectangle(Pens.DimGray, marker);
            graphics.DrawString(item.Text, font, Brushes.Black, x + 18, 9);
            x += 18 + (int)graphics.MeasureString(item.Text, font).Width + 20;
        }
    }

    private void MapPanelOnMouseClick(object? sender, MouseEventArgs e)
    {
        foreach (var pair in _roomHitAreas)
        {
            if (!pair.Key.Contains(e.Location))
            {
                continue;
            }

            _selectedRoom = pair.Value;
            UpdateDetails(_selectedRoom);
            _mapPanel.Invalidate();
            return;
        }
    }

    private void ChartPanelOnPaint(object? sender, PaintEventArgs e)
    {
        var graphics = e.Graphics;
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        graphics.Clear(Color.White);

        using var labelFont = new Font("Segoe UI", 8f);
        using var axisPen = new Pen(Color.FromArgb(71, 85, 105), 1f);
        using var gridPen = new Pen(Color.FromArgb(226, 232, 240), 1f);
        using var labelBrush = new SolidBrush(Color.FromArgb(51, 65, 85));
        using var centered = new StringFormat
        {
            Alignment = StringAlignment.Center,
            LineAlignment = StringAlignment.Center,
            FormatFlags = StringFormatFlags.NoWrap,
            Trimming = StringTrimming.EllipsisCharacter
        };
        using var rightAligned = new StringFormat
        {
            Alignment = StringAlignment.Far,
            LineAlignment = StringAlignment.Center
        };

        var statuses = Enum.GetValues<AttendanceStatus>();
        var counts = statuses.Select(status => _attendance.Count(item => item.Status == status)).ToArray();
        var total = counts.Sum();
        if (total == 0)
        {
            graphics.DrawString("No attendance data.", labelFont, labelBrush, new PointF(16, 16));
            return;
        }

        var plot = new Rectangle(
            46,
            30,
            _chartPanel.ClientSize.Width - 60,
            _chartPanel.ClientSize.Height - 74);
        if (plot.Width < 60 || plot.Height < 60)
        {
            return;
        }

        graphics.DrawString(
            $"{total} records",
            labelFont,
            labelBrush,
            new RectangleF(plot.Right - 110, 6, 110, 16),
            rightAligned);

        for (var step = 0; step <= 4; step++)
        {
            var y = plot.Bottom - plot.Height * step / 4;
            graphics.DrawLine(gridPen, plot.Left, y, plot.Right, y);
            var labelRect = new Rectangle(0, y - 8, 40, 16);
            graphics.DrawString($"{step * 25}%", labelFont, labelBrush, labelRect, rightAligned);
        }

        graphics.DrawLine(axisPen, plot.Left, plot.Top, plot.Left, plot.Bottom);
        graphics.DrawLine(axisPen, plot.Left, plot.Bottom, plot.Right, plot.Bottom);

        var slotWidth = plot.Width / (float)statuses.Length;
        var barWidth = Math.Max(10f, slotWidth * 0.5f);

        for (var index = 0; index < statuses.Length; index++)
        {
            var percent = counts[index] * 100d / total;
            var height = (int)Math.Round(plot.Height * percent / 100d);
            var x = plot.Left + slotWidth * index + (slotWidth - barWidth) / 2f;
            var bar = new Rectangle((int)x, plot.Bottom - height, (int)barWidth, Math.Max(1, height));

            using var barBrush = new SolidBrush(GetAttendanceColor(statuses[index]));
            graphics.FillRectangle(barBrush, bar);
            graphics.DrawRectangle(axisPen, bar);

            var percentRect = new Rectangle(bar.X - 8, bar.Y - 18, bar.Width + 16, 16);
            graphics.DrawString($"{percent:0.#}%", labelFont, labelBrush, percentRect, centered);

            var nameRect = new RectangleF(
                plot.Left + slotWidth * index - 8,
                plot.Bottom + 6,
                slotWidth + 16,
                30);
            graphics.DrawString(statuses[index].ToString(), labelFont, labelBrush, nameRect, centered);
        }
    }

    private void UpdateDetails(Room? room)
    {
        if (room is null)
        {
            _selectedTitleLabel.Text = "No room selected";
            _selectedDetailsLabel.Text = "Click a room on the map to view its details.";
            return;
        }

        _selectedTitleLabel.Text = $"{room.RoomNumber} - {room.Building}";
        _selectedDetailsLabel.Text =
            $"Type: {room.RoomType}     Status: {room.Status}     Capacity: {room.Capacity}     " +
            $"Occupied: {room.Occupied}     Utilization: {room.Utilization:0.#}%";
    }

    private static Color GetStatusColor(RoomStatus status)
    {
        return status switch
        {
            RoomStatus.Available => Color.FromArgb(22, 163, 74),
            RoomStatus.Occupied => Color.FromArgb(220, 38, 38),
            RoomStatus.Reserved => Color.FromArgb(234, 88, 12),
            _ => Color.Gray
        };
    }

    private static Color GetAttendanceColor(AttendanceStatus status)
    {
        return status switch
        {
            AttendanceStatus.Present => Color.FromArgb(22, 163, 74),
            AttendanceStatus.Absent => Color.FromArgb(220, 38, 38),
            AttendanceStatus.Late => Color.FromArgb(234, 88, 12),
            AttendanceStatus.Excused => Color.FromArgb(100, 116, 139),
            _ => Color.Gray
        };
    }
}
