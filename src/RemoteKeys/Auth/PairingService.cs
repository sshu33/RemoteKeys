// File: src/RemoteKeys/Auth/PairingService.cs
using System.Security.Cryptography;
using System.Text;
using RemoteKeys.Settings;

namespace RemoteKeys.Auth;

public enum PairingCodeState
{
    None,
    Active,
    Expired,
    Locked,
}

// 一時コードは5分間有効で1回だけ使える。失敗は5回まで（仕様9章）
public sealed class PairingService
{
    private static readonly TimeSpan CodeLifetime = TimeSpan.FromMinutes(5);
    private const int MaxFailures = 5;

    private readonly AppSettings _settings;
    private string? _code;
    private DateTime _expiresAt;
    private int _failures;
    private bool _locked;

    public PairingService(AppSettings settings)
    {
        _settings = settings;
    }

    // ペアリングに成功したとき（Webサーバーのスレッドから呼ばれる）
    public event Action? Paired;

    // 新しい一時コードを作る。前のコードは使えなくなる
    public string CreateCode()
    {
        lock (_settings.SyncRoot)
        {
            _code = CreateRandom(16);
            _expiresAt = DateTime.UtcNow + CodeLifetime;
            _failures = 0;
            _locked = false;
            return _code;
        }
    }

    // QRコードの画面を閉じたとき。コードを使えなくする
    public void CancelCode()
    {
        lock (_settings.SyncRoot)
        {
            _code = null;
            _locked = false;
        }
    }

    public PairingCodeState GetCodeState()
    {
        lock (_settings.SyncRoot)
        {
            if (_locked)
            {
                return PairingCodeState.Locked;
            }
            if (_code is null)
            {
                return PairingCodeState.None;
            }
            return DateTime.UtcNow > _expiresAt ? PairingCodeState.Expired : PairingCodeState.Active;
        }
    }

    // 成功したら新しい端末トークンを返す。失敗したら null
    public string? TryPair(string code, string deviceName)
    {
        string token;
        lock (_settings.SyncRoot)
        {
            if (_code is null || DateTime.UtcNow > _expiresAt)
            {
                return null;
            }
            if (!FixedEquals(code, _code))
            {
                _failures++;
                if (_failures >= MaxFailures)
                {
                    _code = null;
                    _locked = true;
                    Console.WriteLine("Pairing code disabled after too many failures");
                }
                return null;
            }

            _code = null;
            token = CreateRandom(32);
            var device = new DeviceInfo { Hash = Hash(token), Name = deviceName, RegisteredAt = DateTime.Now };
            _settings.Devices.Add(device);
            if (!_settings.Save())
            {
                _settings.Devices.Remove(device);
                return null;
            }
        }
        Paired?.Invoke();
        return token;
    }

    // トークンに対応する登録済みの端末。なければ null
    public DeviceInfo? FindDevice(string token)
    {
        var hash = Hash(token);
        lock (_settings.SyncRoot)
        {
            return _settings.Devices.FirstOrDefault(d => FixedEquals(d.Hash, hash));
        }
    }

    public IReadOnlyList<DeviceInfo> GetDevices()
    {
        lock (_settings.SyncRoot)
        {
            return _settings.Devices.ToList();
        }
    }

    // 保存に失敗したら元に戻して false を返す
    public bool RemoveDevice(DeviceInfo device)
    {
        lock (_settings.SyncRoot)
        {
            var index = _settings.Devices.IndexOf(device);
            if (index < 0)
            {
                return true;
            }
            _settings.Devices.RemoveAt(index);
            if (_settings.Save())
            {
                return true;
            }
            _settings.Devices.Insert(index, device);
            return false;
        }
    }

    // 登録した端末の見分けに使う名前。BraveはChromeと同じ名乗り方をするため「Chrome」になる
    public static string BrowserName(string userAgent)
    {
        if (userAgent.Contains("SamsungBrowser"))
        {
            return "Samsung Internet";
        }
        if (userAgent.Contains("Firefox"))
        {
            return "Firefox";
        }
        if (userAgent.Contains("EdgA"))
        {
            return "Edge";
        }
        if (userAgent.Contains("Chrome"))
        {
            return "Chrome";
        }
        return "ブラウザ";
    }

    private static string CreateRandom(int byteCount)
    {
        return Convert.ToHexString(RandomNumberGenerator.GetBytes(byteCount));
    }

    // PCにはハッシュだけを保存する
    private static string Hash(string token)
    {
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
    }

    private static bool FixedEquals(string a, string b)
    {
        return CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(a), Encoding.UTF8.GetBytes(b));
    }
}