using System.Security.Cryptography;

namespace VeeyaDB.Core;

/// <summary>
/// 用当前 Windows 用户的 DPAPI 保护连接密码。
/// </summary>
public static class SecretProtector
{
    /// <summary>加密明文密码。</summary>
    public static byte[] Protect(string plain)
    {
        var bytes = System.Text.Encoding.UTF8.GetBytes(plain);
        return ProtectedData.Protect(bytes, optionalEntropy: null, DataProtectionScope.CurrentUser);
    }

    /// <summary>解密密文。空密文返回空字符串。</summary>
    public static string Unprotect(byte[]? protectedBytes)
    {
        if (protectedBytes is null || protectedBytes.Length == 0)
        {
            return string.Empty;
        }

        var bytes = ProtectedData.Unprotect(protectedBytes, optionalEntropy: null, DataProtectionScope.CurrentUser);
        return System.Text.Encoding.UTF8.GetString(bytes);
    }
}
