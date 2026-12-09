using SmartCampus.Client.GUI.Helpers;
using SmartCampus.Client.DataAccess;

namespace SmartCampus.Client.GUI.Pages;

public abstract class CampusPage : UserControl
{
    private bool _loading;

    protected CampusPage(ICampusDataService dataService)
    {
        DataService = dataService;
        Dock = DockStyle.Fill;
        BackColor = SystemColors.Control;
        Font = new Font("Segoe UI", 9f);
    }

    protected ICampusDataService DataService { get; }
    public virtual IReadOnlyCollection<CampusDataChange> WatchedChanges => Array.Empty<CampusDataChange>();

    public async Task RefreshAsync()
    {
        if (_loading || IsDisposed)
        {
            return;
        }

        _loading = true;
        try
        {
            await LoadAsync();
        }
        catch (Exception ex)
        {
            if (!IsDisposed && Visible)
            {
                FormHelper.ShowError(FindForm(), ex.Message);
            }
        }
        finally
        {
            _loading = false;
        }
    }

    protected abstract Task LoadAsync();
}
