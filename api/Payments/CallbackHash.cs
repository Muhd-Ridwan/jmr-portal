using System.Security.Cryptography;
using System.Text;

namespace api.Payments;

public static class CallbackHash
{
    // TOYYIB PAY : MD5(SECRET KEY + STATUS + ORDER ID + REFNO + "ok")
    public static bool IsValid(string secretKey, string status, string orderId, string refNo, string received)
    {
        var bytes = MD5.HashData(Encoding.UTF8.GetBytes(secretKey + status + orderId + refNo + "ok"));
        var expected = Convert.ToHexString(bytes).ToLowerInvariant();

        // Take the same time whether the first or last char is wrong, so it can't be guessed bit by bit
        return CryptographicOperations.FixedTimeEquals(
            Encoding.ASCII.GetBytes(expected),
            Encoding.ASCII.GetBytes(received.ToLowerInvariant())
        );
    }
}
