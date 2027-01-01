using System.Drawing;
using Forms = System.Windows.Forms;

namespace Prybin.App.Services;

public sealed class TrayService : IDisposable
{
    private readonly Forms.NotifyIcon _notifyIcon;
    private readonly Forms.ToolStripMenuItem _openItem;
    private readonly Forms.ToolStripMenuItem _exitItem;
    private readonly Icon? _appIcon;

    public TrayService(Action onOpenRequested, Action onExitRequested)
    {
        _appIcon = LoadEmbeddedIcon();
        _openItem = new Forms.ToolStripMenuItem("Prybin", null, (_, _) => onOpenRequested());
        _exitItem = new Forms.ToolStripMenuItem("Exit", null, (_, _) => onExitRequested());

        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add(_openItem);
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add(_exitItem);

        _notifyIcon = new Forms.NotifyIcon
        {
            Text = "Prybin",
            Icon = _appIcon ?? SystemIcons.Application,
            ContextMenuStrip = menu,
            Visible = false
        };

        _notifyIcon.MouseClick += (_, e) =>
        {
            if (e.Button == Forms.MouseButtons.Left)
            {
                onOpenRequested();
            }
        };
    }

    public void SetVisible(bool visible)
    {
        _notifyIcon.Visible = visible;
    }

    public void UpdateLabels(string openLabel, string exitLabel)
    {
        _openItem.Text = openLabel;
        _exitItem.Text = exitLabel;
    }

    private static Icon? LoadEmbeddedIcon()
    {
        try
        {
            var streamInfo = System.Windows.Application.GetResourceStream(
                new Uri("pack://application:,,,/Assets/Prybin.ico", UriKind.Absolute));
            if (streamInfo?.Stream is not null)
            {
                using var s = streamInfo.Stream;
                return new Icon(s);
            }
        }
        catch
        {
            // Fallback to SystemIcons
        }

        return null;
    }

    public void Dispose()
    {
        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
        _appIcon?.Dispose();
    }
}
