// File: src/RemoteKeys/Tray/TrayApp.cs
using System.Windows.Forms;
using RemoteKeys.Auth;
using RemoteKeys.Server;
using RemoteKeys.Settings;

namespace RemoteKeys.Tray;

// タスクトレイのアイコンとメニュー（仕様7.5）。メニューは開くたびに今の状態で作り直す
internal sealed class TrayApp : ApplicationContext
{
    private const string Title = "RemoteKeys";

    private readonly AppSettings _settings;
    private readonly PairingService _pairing;
    private readonly SessionRegistry _registry;
    private readonly int _port;
    private readonly bool _dev;
    private readonly ContextMenuStrip _menu = new();
    private readonly NotifyIcon _icon;
    private QrForm? _qrForm;

    public TrayApp(AppSettings settings, PairingService pairing, SessionRegistry registry, int port, bool dev)
    {
        _settings = settings;
        _pairing = pairing;
        _registry = registry;
        _port = port;
        _dev = dev;

        _menu.Opening += (_, e) =>
        {
            BuildMenu();
            e.Cancel = false;
        };
        BuildMenu();

        _icon = new NotifyIcon
        {
            Icon = TrayIcon.Create(),
            Text = Title,
            ContextMenuStrip = _menu,
            Visible = true,
        };
    }

    private void BuildMenu()
    {
        foreach (var item in _menu.Items.Cast<ToolStripItem>().ToList())
        {
            item.Dispose();
        }
        _menu.Items.Clear();

        _menu.Items.Add("接続用QRコードを表示", null, (_, _) => ShowQr());
        _menu.Items.Add(new ToolStripSeparator());

        var current = _registry.CurrentDevice;
        var status = current is null ? "接続している端末はありません" : $"接続中：{current.Label}";
        _menu.Items.Add(new ToolStripMenuItem(status) { Enabled = false });
        if (current is not null)
        {
            _menu.Items.Add("この端末を切断", null, (_, _) => _ = _registry.DisconnectCurrentAsync());
        }

        var remove = new ToolStripMenuItem("登録済み端末の削除");
        var devices = _pairing.GetDevices();
        if (devices.Count == 0)
        {
            remove.DropDownItems.Add(new ToolStripMenuItem("登録済みの端末はありません") { Enabled = false });
        }
        foreach (var device in devices)
        {
            remove.DropDownItems.Add(device.Label, null, (_, _) => RemoveDevice(device));
        }
        _menu.Items.Add(remove);
        _menu.Items.Add(new ToolStripSeparator());

        // 開発中（dotnet run）は、開発用の実行ファイルが登録されないよう変更できなくする
        var autoStart = new ToolStripMenuItem(_dev ? "ログオン時に自動起動（開発中は変更できません）" : "ログオン時に自動起動")
        {
            Checked = _settings.AutoStart,
            Enabled = !_dev,
        };
        autoStart.Click += (_, _) => ToggleAutoStart();
        _menu.Items.Add(autoStart);

        _menu.Items.Add("終了", null, (_, _) => ExitThread());
    }

    private void ShowQr()
    {
        if (_qrForm is { IsDisposed: false })
        {
            _qrForm.Activate();
            return;
        }
        _qrForm = new QrForm(_pairing, _port);
        _qrForm.Show();
        _qrForm.Activate();
    }

    private void RemoveDevice(DeviceInfo device)
    {
        var answer = MessageBox.Show(
            $"「{device.Label}」の登録を削除しますか？\nこのブラウザでまた使うには、QRコードを読み取り直す必要があります。",
            Title, MessageBoxButtons.OKCancel);
        if (answer != DialogResult.OK)
        {
            return;
        }
        if (!_pairing.RemoveDevice(device))
        {
            MessageBox.Show("削除できませんでした（設定を保存できませんでした）。", Title);
            return;
        }
        Console.WriteLine("Removed a device");
        _ = _registry.DisconnectDeviceAsync(device.Hash);
    }

    private void ToggleAutoStart()
    {
        bool saved;
        lock (_settings.SyncRoot)
        {
            _settings.AutoStart = !_settings.AutoStart;
            saved = _settings.Save();
            if (!saved)
            {
                _settings.AutoStart = !_settings.AutoStart;
            }
        }
        if (!saved || !AutoStart.Apply(_settings.AutoStart))
        {
            MessageBox.Show("自動起動の設定を変更できませんでした。", Title);
        }
    }

    protected override void ExitThreadCore()
    {
        _qrForm?.Close();
        _icon.Visible = false;
        base.ExitThreadCore();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _icon.Dispose();
            _menu.Dispose();
        }
        base.Dispose(disposing);
    }
}