using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace GameBoost.UI;

public sealed class TrayManager : IDisposable
{
    private readonly NotifyIcon _notifyIcon;
    private readonly ToolStripMenuItem _restoreItem;
    private readonly Icon _idleIcon;
    private readonly Icon _activeIcon;

    public event Action? OpenRequested;
    public event Action? RestoreRequested;
    public event Action? ExitRequested;

    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    private static extern bool DestroyIcon(IntPtr handle);

    public TrayManager()
    {
        _idleIcon = LoadEmbeddedAppIcon(32) ?? CreateCircleIcon(Color.FromArgb(255, 143, 186), Color.FromArgb(194, 48, 107));
        _activeIcon = CreateActiveBadgedIcon(_idleIcon);

        var menu = new ContextMenuStrip();
        var openItem = new ToolStripMenuItem("Open GameBoost");
        openItem.Click += (_, _) => OpenRequested?.Invoke();

        _restoreItem = new ToolStripMenuItem("Turn Game Mode OFF && Restore")
        {
            Enabled = false
        };
        _restoreItem.Click += (_, _) => RestoreRequested?.Invoke();

        var exitItem = new ToolStripMenuItem("Exit");
        exitItem.Click += (_, _) => ExitRequested?.Invoke();

        menu.Items.Add(openItem);
        menu.Items.Add(_restoreItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(exitItem);

        _notifyIcon = new NotifyIcon
        {
            Icon = _idleIcon,
            Text = "GameBoost — Idle",
            ContextMenuStrip = menu,
            Visible = true
        };

        _notifyIcon.DoubleClick += (_, _) => OpenRequested?.Invoke();
    }

    public void SetActiveState(bool isActive)
    {
        _notifyIcon.Icon = isActive ? _activeIcon : _idleIcon;
        _notifyIcon.Text = isActive ? "GameBoost — Game Mode ACTIVE" : "GameBoost — Idle";
        _restoreItem.Enabled = isActive;
    }

    public void ShowBalloon(string title, string message, int timeoutMs = 3000)
    {
        _notifyIcon.ShowBalloonTip(timeoutMs, title, message, ToolTipIcon.Info);
    }

    private static Icon? LoadEmbeddedAppIcon(int size)
    {
        try
        {
            var resource = System.Windows.Application.GetResourceStream(new Uri("pack://application:,,,/Assets/app.ico"));
            if (resource?.Stream is null) return null;
            using var stream = resource.Stream;
            using var raw = new Icon(stream, size, size);
            return (Icon)raw.Clone();
        }
        catch
        {
            return null;
        }
    }

    private static Icon CreateActiveBadgedIcon(Icon baseIcon)
    {
        using var bmp = new Bitmap(32, 32);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.DrawIcon(baseIcon, new Rectangle(0, 0, 32, 32));

        // Bright emerald active dot with white ring so the cat logo stays visible and synced
        using var ringBrush = new SolidBrush(Color.White);
        g.FillEllipse(ringBrush, 19, 19, 13, 13);
        using var dotBrush = new SolidBrush(Color.FromArgb(16, 185, 129));
        g.FillEllipse(dotBrush, 21, 21, 9, 9);

        IntPtr hIcon = bmp.GetHicon();
        try
        {
            return (Icon)Icon.FromHandle(hIcon).Clone();
        }
        finally
        {
            DestroyIcon(hIcon);
        }
    }

    private static Icon CreateCircleIcon(Color accent, Color inner)
    {
        using var bmp = new Bitmap(32, 32);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Color.Transparent);

        using var outerBrush = new SolidBrush(accent);
        g.FillEllipse(outerBrush, 2, 2, 28, 28);

        using var innerBrush = new SolidBrush(inner);
        g.FillEllipse(innerBrush, 7, 7, 18, 18);

        // Minimal lightning / play chevron
        using var boltBrush = new SolidBrush(Color.White);
        var pts = new[]
        {
            new PointF(17, 9),
            new PointF(11, 17),
            new PointF(16, 17),
            new PointF(15, 23),
            new PointF(21, 15),
            new PointF(16, 15)
        };
        g.FillPolygon(boltBrush, pts);

        IntPtr hIcon = bmp.GetHicon();
        try
        {
            return (Icon)Icon.FromHandle(hIcon).Clone();
        }
        finally
        {
            DestroyIcon(hIcon);
        }
    }

    public void Dispose()
    {
        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
        _idleIcon.Dispose();
        _activeIcon.Dispose();
    }
}
