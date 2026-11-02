// File: src/RemoteKeys/Tray/TrayIcon.cs
using System.Drawing;
using System.Drawing.Drawing2D;

namespace RemoteKeys.Tray;

// トレイのアイコン。セージの角丸の板に、キーを白で描く（明るいタスクバーでも暗いタスクバーでも見えるように）
internal static class TrayIcon
{
    private static readonly Color Accent = ColorTranslator.FromHtml("#7A9E7E");

    // 起動時に1回だけ作る（アイコンのハンドルは終了まで使う）
    public static Icon Create()
    {
        using var bitmap = new Bitmap(32, 32);
        using (var g = Graphics.FromImage(bitmap))
        {
            g.Clear(Color.Transparent);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var body = RoundedRect(new RectangleF(1, 6, 30, 20), 5))
            using (var brush = new SolidBrush(Accent))
            {
                g.FillPath(brush, body);
            }

            g.SmoothingMode = SmoothingMode.None;
            for (var row = 0; row < 2; row++)
            {
                for (var col = 0; col < 5; col++)
                {
                    g.FillRectangle(Brushes.White, 5 + col * 5, 10 + row * 5, 3, 3);
                }
            }
            g.FillRectangle(Brushes.White, 9, 20, 14, 3);
        }
        return Icon.FromHandle(bitmap.GetHicon());
    }

    private static GraphicsPath RoundedRect(RectangleF rect, float radius)
    {
        var d = radius * 2;
        var path = new GraphicsPath();
        path.AddArc(rect.X, rect.Y, d, d, 180, 90);
        path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
        path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
        path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }
}