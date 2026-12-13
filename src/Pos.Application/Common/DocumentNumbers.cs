using System.Security.Cryptography;

namespace Pos.Application.Common;

public static class DocumentNumbers
{
    public static string NewOrderNumber() => $"ORD-{DateTime.UtcNow:yyyyMMddHHmmss}-{Suffix()}";

    public static string NewReceiptNumber() => $"RCPT-{DateTime.UtcNow:yyyyMMddHHmmss}-{Suffix()}";

    private static string Suffix() =>
        Convert.ToHexString(RandomNumberGenerator.GetBytes(3));
}
