using Npgsql;

namespace SpeedLearn.Data;

public static class DatabaseConnection
{
    /// <summary>
    /// Reads DATABASE_URL from the environment and converts it to an Npgsql connection string.
    /// </summary>
    public static string FromEnvironment()
    {
        var databaseUrl = Environment.GetEnvironmentVariable("DATABASE_URL");

        if (string.IsNullOrWhiteSpace(databaseUrl))
        {
            throw new InvalidOperationException(
                "DATABASE_URL is not set. Copy .env.example to .env and fill in your PostgreSQL connection string.");
        }

        return Normalize(databaseUrl.Trim());
    }

    /// <summary>
    /// Accepts either a postgres:// URI or a native Npgsql key=value connection string.
    /// </summary>
    public static string Normalize(string databaseUrl)
    {
        if (!Uri.TryCreate(databaseUrl, UriKind.Absolute, out var uri) ||
            (uri.Scheme != "postgres" && uri.Scheme != "postgresql") ||
            string.IsNullOrEmpty(uri.Host))
        {
            return databaseUrl;
        }

        var credentials = uri.UserInfo.Split(':', 2);

        var builder = new NpgsqlConnectionStringBuilder
        {
            Host = uri.Host,
            Port = uri.IsDefaultPort ? 5432 : uri.Port,
            Database = Uri.UnescapeDataString(uri.AbsolutePath.TrimStart('/')),
        };

        if (credentials.Length > 0 && credentials[0].Length > 0)
        {
            builder.Username = Uri.UnescapeDataString(credentials[0]);
        }

        if (credentials.Length > 1)
        {
            builder.Password = Uri.UnescapeDataString(credentials[1]);
        }

        foreach (var pair in uri.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var separator = pair.IndexOf('=');
            if (separator <= 0)
            {
                continue;
            }

            var key = Uri.UnescapeDataString(pair[..separator]);
            var value = Uri.UnescapeDataString(pair[(separator + 1)..]);

            if (key.Equals("sslmode", StringComparison.OrdinalIgnoreCase))
            {
                builder.SslMode = ParseSslMode(value);
            }
            else if (key.Equals("channel_binding", StringComparison.OrdinalIgnoreCase))
            {
                builder.ChannelBinding = value.ToLowerInvariant() switch
                {
                    "require" => ChannelBinding.Require,
                    "prefer" => ChannelBinding.Prefer,
                    _ => ChannelBinding.Disable,
                };
            }
        }

        return builder.ConnectionString;
    }

    private static SslMode ParseSslMode(string value) =>
        value.ToLowerInvariant() switch
        {
            "disable" => SslMode.Disable,
            "allow" => SslMode.Allow,
            "require" => SslMode.Require,
            "verify-ca" or "verifyca" => SslMode.VerifyCA,
            "verify-full" or "verifyfull" => SslMode.VerifyFull,
            _ => SslMode.Prefer,
        };
}
