// File: src/RemoteKeys/Auth/PairingService.cs
using System.Security.Cryptography;
using System.Text;
using RemoteKeys.Settings;

namespace RemoteKeys.Auth;

// 一時コードは5分間有効で1回だけ使える。失敗は5回まで（仕様9章）
public sealed class PairingService
{
    private static readonly TimeSpan CodeLifetime = TimeSpan.FromMinutes(5);
    private const int MaxFailures = 5;

    private readonly object _lock = new();
    private readonly AppSettings _settings;
    private string? _code;
    private DateTime _expiresAt;
    private int _failures;

    public PairingService(AppSettings settings)
    {
        _settings = settings;
    }

    // 新しい一時コードを作る。前のコードは使えなくなる
    public string CreateCode()
    {
        lock (_lock)
        {
            _code = CreateRandom(16);
            _expiresAt = DateTime.UtcNow + CodeLifetime;
            _failures = 0;
            return _code;
        }
    }

    // 成功したら新しい端末トークンを返す。失敗したら null
    public string? TryPair(string code)
    {
        lock (_lock)
        {
            if (_code is null)
            {
                return null;
            }
            if (DateTime.UtcNow > _expiresAt)
            {
                _code = null;
                return null;
            }
            if (!FixedEquals(code, _code))
            {
                _failures++;
                if (_failures >= MaxFailures)
                {
                    _code = null;
                    Console.WriteLine("Pairing code disabled after too many failures. Press Enter to create a new one.");
                }
                return null;
            }

            _code = null;
            var token = CreateRandom(32);
            var hash = Hash(token);
            _settings.TokenHashes.Add(hash);
            if (!_settings.Save())
            {
                _settings.TokenHashes.Remove(hash);
                return null;
            }
            return token;
        }
    }

    public bool IsValidToken(string token)
    {
        var hash = Hash(token);
        lock (_lock)
        {
            return _settings.TokenHashes.Any(h => FixedEquals(h, hash));
        }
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