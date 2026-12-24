using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using DataHub.Api.Common;
using Microsoft.IdentityModel.Tokens;
using StackExchange.Redis;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;

namespace DataHub.Api.Auth;

/// <summary>PBKDF2-SHA256 加盐哈希，格式：PBKDF2-SHA256$iterations$base64(salt)$base64(key)。</summary>
public static class PasswordHasher
{
    private const int Iterations = 260_000;
    private const int SaltSize = 16;
    private const int KeySize = 32;

    public static string Hash(string password)
    {
        var salt = RandomNumberGenerator.GetBytes(SaltSize);
        var key = Rfc2898DeriveBytes.Pbkdf2(Encoding.UTF8.GetBytes(password), salt, Iterations, HashAlgorithmName.SHA256, KeySize);
        return $"PBKDF2-SHA256${Iterations}${Convert.ToBase64String(salt)}${Convert.ToBase64String(key)}";
    }

    public static bool Verify(string password, string? stored)
    {
        if (string.IsNullOrWhiteSpace(stored)) return false;
        var parts = stored.Split('$');
        if (parts.Length != 4 || parts[0] != "PBKDF2-SHA256") return false;
        if (!int.TryParse(parts[1], out var iterations)) return false;
        try
        {
            var salt = Convert.FromBase64String(parts[2]);
            var expected = Convert.FromBase64String(parts[3]);
            var actual = Rfc2898DeriveBytes.Pbkdf2(Encoding.UTF8.GetBytes(password), salt, iterations, HashAlgorithmName.SHA256, expected.Length);
            return CryptographicOperations.FixedTimeEquals(actual, expected);
        }
        catch
        {
            return false;
        }
    }
}

public class JwtOptions
{
    public string Secret { get; set; } = "DataHub@2026#Manufacture@DataCenter!SigningKey";
    public string Issuer { get; set; } = "datahub";
    public string Audience { get; set; } = "datahub-web";
    public int AccessMinutes { get; set; } = 30;
    public int RefreshDays { get; set; } = 7;
}

public class JwtTokenService
{
    private readonly JwtOptions _options;
    private readonly IDataCache _cache;

    public JwtTokenService(JwtOptions options, IDataCache cache)
    {
        _options = options;
        _cache = cache;
    }

    public string CreateAccessToken(long userId, string userName, string displayName)
    {
        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, userId.ToString()),
            new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
            new Claim(ClaimTypes.Name, userName),
            new Claim("display_name", displayName),
            new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString("N"))
        };
        var creds = new SigningCredentials(
            new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_options.Secret)), SecurityAlgorithms.HmacSha256);
        var token = new JwtSecurityToken(
            issuer: _options.Issuer,
            audience: _options.Audience,
            claims: claims,
            expires: DateTime.UtcNow.AddMinutes(_options.AccessMinutes),
            signingCredentials: creds);
        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    public string CreateRefreshToken(long userId)
    {
        var token = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
            .Replace("+", "-").Replace("/", "_").TrimEnd('=');
        _cache.Set($"refresh:{token}", userId, TimeSpan.FromDays(_options.RefreshDays));
        return token;
    }

    public long? ValidateRefreshToken(string token) =>
        _cache.Get<long?>(refreskKey(token));

    public void RevokeRefreshToken(string token) => _cache.Remove(refreskKey(token));

    public void RevokeAllForUser(long userId) => _cache.RemoveByPrefix("refresh:");

    private static string refreskKey(string token) => $"refresh:{token}";
}

/// <summary>缓存与分布式锁抽象：Redis 可用时走 Redis，否则退化为进程内实现。</summary>
public interface IDataCache
{
    T? Get<T>(string key);
    void Set<T>(string key, T value, TimeSpan ttl);
    void Remove(string key);
    void RemoveByPrefix(string prefix);
    bool TryLock(string key, TimeSpan ttl);
    void ReleaseLock(string key);
}

public class CacheService : IDataCache
{
    private readonly ILogger<CacheService> _logger;
    private readonly ConcurrentDictionary<string, (string Json, DateTime ExpireAt)> _store = new();
    private readonly ConcurrentDictionary<string, DateTime> _locks = new();
    private readonly IConnectionMultiplexer? _redis;

    public CacheService(IConfiguration configuration, ILogger<CacheService> logger)
    {
        _logger = logger;
        if (configuration.GetValue("Redis:Enabled", false))
        {
            try
            {
                var cs = configuration.GetValue<string>("Redis:Connection") ?? "127.0.0.1:6379";
                _redis = ConnectionMultiplexer.Connect(cs);
                _logger.LogInformation("Redis 已连接：{Connection}", cs);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Redis 连接失败，缓存与分布式锁退化为进程内实现");
            }
        }
    }

    public T? Get<T>(string key)
    {
        if (_redis is not null)
        {
            var raw = _redis.GetDatabase().StringGet(key);
            return raw.IsNullOrEmpty ? default : Json.Deserialize<T>(raw!);
        }
        if (_store.TryGetValue(key, out var entry) && entry.ExpireAt > DateTime.UtcNow)
            return Json.Deserialize<T>(entry.Json);
        return default;
    }

    public void Set<T>(string key, T value, TimeSpan ttl)
    {
        var json = Json.Serialize(value);
        if (_redis is not null)
        {
            _redis.GetDatabase().StringSet(key, json, ttl);
            return;
        }
        _store[key] = (json, DateTime.UtcNow.Add(ttl));
    }

    public void Remove(string key)
    {
        if (_redis is not null)
        {
            _redis.GetDatabase().KeyDelete(key);
            return;
        }
        _store.TryRemove(key, out _);
    }

    public void RemoveByPrefix(string prefix)
    {
        if (_redis is not null)
        {
            foreach (var endpoint in _redis.GetEndPoints())
            {
                foreach (var key in _redis.GetServer(endpoint).Keys(pattern: prefix + "*"))
                    _redis.GetDatabase().KeyDelete(key);
            }
            return;
        }
        foreach (var key in _store.Keys.Where(k => k.StartsWith(prefix, StringComparison.Ordinal)).ToList())
            _store.TryRemove(key, out _);
    }

    public bool TryLock(string key, TimeSpan ttl)
    {
        if (_redis is not null)
            return _redis.GetDatabase().StringSet(key, Environment.MachineName, ttl, When.NotExists);

        var now = DateTime.UtcNow;
        if (_locks.TryGetValue(key, out var expire) && expire > now) return false;
        _locks[key] = now.Add(ttl);
        return true;
    }

    public void ReleaseLock(string key)
    {
        if (_redis is not null)
        {
            _redis.GetDatabase().KeyDelete(key);
            return;
        }
        _locks.TryRemove(key, out _);
    }
}
