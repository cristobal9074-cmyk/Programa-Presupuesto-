using System.Security.Cryptography;
using System.Text;

namespace PresupuestoElectrico;

public static class CrmDataProtector
{
    public static string Protect(string plaintext)
    {
        if (string.IsNullOrEmpty(plaintext))
            return "";

        byte[] plainBytes = Encoding.UTF8.GetBytes(plaintext);
        byte[] encrypted = ProtectedData.Protect(plainBytes, null, DataProtectionScope.CurrentUser);
        return Convert.ToBase64String(encrypted);
    }

    public static string Unprotect(string ciphertext)
    {
        if (string.IsNullOrEmpty(ciphertext))
            return "";

        try
        {
            byte[] encrypted = Convert.FromBase64String(ciphertext);
            byte[] plainBytes = ProtectedData.Unprotect(encrypted, null, DataProtectionScope.CurrentUser);
            return Encoding.UTF8.GetString(plainBytes);
        }
        catch
        {
            return ciphertext;
        }
    }
}
