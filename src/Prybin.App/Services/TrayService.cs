using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using Forms = System.Windows.Forms;

namespace Prybin.App.Services;

public sealed class TrayService : IDisposable
{
    private const int DwmwaWindowCornerPreference = 33;
    private const int DwmwcpRound = 2;

    private readonly Forms.NotifyIcon _notifyIcon;
    private readonly Forms.ContextMenuStrip _menu;
    private readonly Forms.ToolStripMenuItem _openItem;
    private readonly Forms.ToolStripMenuItem _exitItem;
    private readonly PrybinMenuRenderer _renderer;
    private readonly Font _menuFont;
    private readonly Icon? _appIcon;

    public TrayService(Action onOpenRequested, Action onExitRequested)
    {
        _appIcon = LoadEmbeddedIcon();
        _menuFont = new Font("Segoe UI", 9.5f, FontStyle.Regular);
        _renderer = new PrybinMenuRenderer();

        _openItem = new Forms.ToolStripMenuItem("Prybin", null, (_, _) => onOpenRequested())
        {
            Padding = new Forms.Padding(8, 5, 14, 5)
        };
        _exitItem = new Forms.ToolStripMenuItem("Exit", null, (_, _) => onExitRequested())
        {
            Padding = new Forms.Padding(8, 5, 14, 5)
        };

        _menu = new Forms.ContextMenuStrip
        {
            ShowImageMargin = false,
            ShowCheckMargin = false,
            DropShadowEnabled = true,
            Padding = new Forms.Padding(5),
            Font = _menuFont,
            Renderer = _renderer
        };
        _menu.Items.Add(_openItem);
        _menu.Items.Add(new Forms.ToolStripSeparator());
        _menu.Items.Add(_exitItem);
        _menu.Opening += (_, _) => TryApplyRoundedCorners(_menu.Handle);

        _notifyIcon = new Forms.NotifyIcon
        {
            Text = "Prybin",
            Icon = _appIcon ?? SystemIcons.Application,
            ContextMenuStrip = _menu,
            Visible = false
        };

        _notifyIcon.MouseClick += (_, e) =>
        {
            if (e.Button == Forms.MouseButtons.Left)
            {
                onOpenRequested();
            }
        };

        UpdateTheme(isDark: true);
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

    public void UpdateTheme(bool isDark)
    {
        _renderer.IsDark = isDark;
        _menu.BackColor = _renderer.SurfaceColor;
        _menu.ForeColor = _renderer.TextColor;
        _openItem.ForeColor = _renderer.TextColor;
        _exitItem.ForeColor = _renderer.TextColor;
        _menu.Invalidate();
    }

    private static void TryApplyRoundedCorners(IntPtr handle)
    {
        if (handle == IntPtr.Zero)
        {
            return;
        }

        try
        {
            var preference = DwmwcpRound;
            _ = DwmSetWindowAttribute(handle, DwmwaWindowCornerPreference, ref preference, sizeof(int));
        }
        catch
        {
            // Ignore on older Windows versions without DWM corner preference
        }
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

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
        _menu.Dispose();
        _menuFont.Dispose();
        _appIcon?.Dispose();
    }

    private sealed class PrybinMenuRenderer : Forms.ToolStripProfessionalRenderer
    {
        public bool IsDark { get; set; } = true;

        public Color SurfaceColor => IsDark ? Color.FromArgb(0x20, 0x20, 0x24) : Color.FromArgb(0xFA, 0xFA, 0xFC);
        private Color BorderColor => IsDark ? Color.FromArgb(0x3F, 0x3F, 0x46) : Color.FromArgb(0xD4, 0xD4, 0xD8);
        public Color TextColor => IsDark ? Color.FromArgb(0xF4, 0xF4, 0xF5) : Color.FromArgb(0x18, 0x18, 0x1B);
        private Color HoverFillColor => IsDark ? Color.FromArgb(0x33, 0x63, 0x66, 0xF1) : Color.FromArgb(0x22, 0x63, 0x66, 0xF1);
        private Color HoverBorderColor => Color.FromArgb(0x63, 0x66, 0xF1);
        private Color SeparatorColor => IsDark ? Color.FromArgb(0x32, 0x32, 0x38) : Color.FromArgb(0xE4, 0xE4, 0xE7);

        public PrybinMenuRenderer()
        {
            RoundedEdges = false;
        }

        protected override void OnRenderToolStripBackground(Forms.ToolStripRenderEventArgs e)
        {
            using var brush = new SolidBrush(SurfaceColor);
            e.Graphics.FillRectangle(brush, e.AffectedBounds);
        }

        protected override void OnRenderToolStripBorder(Forms.ToolStripRenderEventArgs e)
        {
            var rect = new Rectangle(0, 0, e.AffectedBounds.Width - 1, e.AffectedBounds.Height - 1);
            using var pen = new Pen(BorderColor, 1f);
            e.Graphics.DrawRectangle(pen, rect);
        }

        protected override void OnRenderMenuItemBackground(Forms.ToolStripItemRenderEventArgs e)
        {
            if (!e.Item.Selected && !e.Item.Pressed)
            {
                return;
            }

            var rect = new Rectangle(2, 1, e.Item.Width - 5, e.Item.Height - 3);
            if (rect.Width <= 0 || rect.Height <= 0)
            {
                return;
            }

            var prevMode = e.Graphics.SmoothingMode;
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            try
            {
                using var path = CreateRoundedRect(rect, 6);
                using var fill = new SolidBrush(HoverFillColor);
                using var border = new Pen(HoverBorderColor, 1f);
                e.Graphics.FillPath(fill, path);
                e.Graphics.DrawPath(border, path);
            }
            finally
            {
                e.Graphics.SmoothingMode = prevMode;
            }
        }

        protected override void OnRenderItemText(Forms.ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = TextColor;
            base.OnRenderItemText(e);
        }

        protected override void OnRenderSeparator(Forms.ToolStripSeparatorRenderEventArgs e)
        {
            var y = e.Item.Height / 2;
            using var pen = new Pen(SeparatorColor, 1f);
            e.Graphics.DrawLine(pen, 8, y, e.Item.Width - 9, y);
        }

        private static GraphicsPath CreateRoundedRect(Rectangle bounds, int radius)
        {
            var d = radius * 2;
            var path = new GraphicsPath();
            path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
            path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
            path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
            path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }
}
