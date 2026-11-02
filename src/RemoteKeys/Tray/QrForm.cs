// File: src/RemoteKeys/Tray/QrForm.cs
using System.Collections;
using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;
using QRCoder;
using RemoteKeys.Auth;
using RemoteKeys.Server;

namespace RemoteKeys.Tray;

// ペアリング用のQRコードの画面（仕様9章）。成功したら自動で閉じる。閉じたらコードも使えなくする
internal sealed class QrForm : Form
{
    private const int ContentWidth = 280;

    private readonly PairingService _pairing;
    private readonly int _port;
    private readonly QrView _qr = new() { Size = new Size(ContentWidth, ContentWidth), Margin = new Padding(16, 16, 16, 8) };
    private readonly TextBox _url = new() { ReadOnly = true, Width = ContentWidth, Margin = new Padding(16, 0, 16, 8) };
    private readonly Label _message = new() { AutoSize = true, MaximumSize = new Size(ContentWidth, 0), Margin = new Padding(16, 0, 16, 8) };
    private readonly Button _renew = new() { Text = "作り直す", AutoSize = true, Margin = new Padding(16, 0, 16, 16) };
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 1000 };
    // 読み取れるコードを表示しているか
    private bool _showing;

    public QrForm(PairingService pairing, int port)
    {
        _pairing = pairing;
        _port = port;

        AutoScaleDimensions = new SizeF(96F, 96F);
        AutoScaleMode = AutoScaleMode.Dpi;
        Text = "RemoteKeys - 接続用QRコード";
        Font = SystemFonts.MessageBoxFont;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;

        var layout = new TableLayoutPanel
        {
            ColumnCount = 1,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Dock = DockStyle.Fill,
        };
        layout.Controls.Add(_qr);
        layout.Controls.Add(_url);
        layout.Controls.Add(_message);
        layout.Controls.Add(_renew);
        Controls.Add(layout);

        _renew.Click += (_, _) => CreateCode();
        _timer.Tick += (_, _) => UpdateState();
        _pairing.Paired += OnPaired;

        CreateCode();
        _timer.Start();
    }

    private void CreateCode()
    {
        var address = AddressRules.FindTailscaleAddress();
        if (address is null)
        {
            _pairing.CancelCode();
            ShowMessage("Tailscaleのアドレスが見つかりません。Tailscaleが動いているか確認して、「作り直す」を押してください。");
            return;
        }

        var url = $"http://{address}:{_port}/?pair={_pairing.CreateCode()}";
        _qr.Modules = CreateModules(url);
        _url.Text = url;
        _showing = true;
        UpdateState();
    }

    private void UpdateState()
    {
        if (!_showing)
        {
            return;
        }
        switch (_pairing.GetCodeState())
        {
            case PairingCodeState.Active:
                _message.Text = "スマホで読み取ってください。5分間、1回だけ使えます。";
                break;
            case PairingCodeState.Expired:
                ShowMessage("期限が切れました。「作り直す」を押してください。");
                break;
            case PairingCodeState.Locked:
                ShowMessage("失敗が続いたため、このコードは使えなくなりました。「作り直す」を押してください。");
                break;
            default:
                ShowMessage("このコードは使えなくなりました。「作り直す」を押してください。");
                break;
        }
    }

    // 使えないコードを読み取らないよう、QRコードとURLを消してから知らせる
    private void ShowMessage(string text)
    {
        _showing = false;
        _qr.Modules = null;
        _url.Text = "";
        _message.Text = text;
    }

    // Webサーバーのスレッドから呼ばれるので、画面のスレッドで閉じる
    private void OnPaired()
    {
        try
        {
            BeginInvoke(new Action(Close));
        }
        catch (Exception e) when (e is InvalidOperationException or ObjectDisposedException)
        {
        }
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        _pairing.Paired -= OnPaired;
        _timer.Dispose();
        _pairing.CancelCode();
        base.OnFormClosed(e);
    }

    private static List<BitArray> CreateModules(string text)
    {
        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(text, QRCodeGenerator.ECCLevel.M);
        return data.ModuleMatrix.Select(row => new BitArray(row)).ToList();
    }
}

// QRコードを描く。周りの余白（クワイエットゾーン）も含めて白で塗る
internal sealed class QrView : Control
{
    private List<BitArray>? _modules;

    public QrView()
    {
        DoubleBuffered = true;
        ResizeRedraw = true;
    }

    // 画面デザイナーでは使わないので、保存の対象にしない
    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public List<BitArray>? Modules
    {
        get => _modules;
        set
        {
            _modules = value;
            Invalidate();
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (_modules is null)
        {
            e.Graphics.Clear(Parent?.BackColor ?? SystemColors.Control);
            return;
        }

        e.Graphics.Clear(Color.White);
        var count = _modules.Count;
        var scale = Math.Min(Width, Height) / count;
        if (scale < 1)
        {
            return;
        }
        var left = (Width - scale * count) / 2;
        var top = (Height - scale * count) / 2;
        for (var y = 0; y < count; y++)
        {
            for (var x = 0; x < count; x++)
            {
                if (_modules[y][x])
                {
                    e.Graphics.FillRectangle(Brushes.Black, left + x * scale, top + y * scale, scale, scale);
                }
            }
        }
    }
}