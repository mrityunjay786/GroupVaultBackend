using System.Security.Cryptography;
using System.Text;

namespace GroupVaultBackend.Services
{
    public static class SecurityHelper
    {
        public static string HashPassword(string plainPassword)
        {
            byte[] bytes = SHA256.HashData(Encoding.UTF8.GetBytes(plainPassword));
            return Convert.ToHexString(bytes).ToLowerInvariant();
        }
    }
}