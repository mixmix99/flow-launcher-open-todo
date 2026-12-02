using System.Security.Cryptography;
using System.Text;

namespace Flow.Launcher.Plugin.OpenTodo.Helpers
{
    /// <summary>
    ///     Encrypts and decrypts sensitive settings (the API token) with Windows DPAPI for the current user.
    /// </summary>
    internal static class SecureValueProtector
    {
        #region Constants + Static Fields

        /// <summary>
        ///     Additional entropy used for protecting secrets.
        /// </summary>
        private static readonly byte[] Entropy = Encoding.UTF8.GetBytes("FlowLauncher.OpenTodo");

        #endregion

        #region Public Method Decrypt

        /// <summary>
        ///     Decrypts the specified encrypted value.
        /// </summary>
        /// <param name="value">The encrypted, base64 encoded string.</param>
        /// <returns>The decrypted value, an empty string if it cannot be decrypted, or the input if it is empty.</returns>
        public static string? Decrypt(string? value)
        {
            if (string.IsNullOrWhiteSpace(value)) return value;

            try
            {
                var protectedBytes = Convert.FromBase64String(value);
                var rawBytes = ProtectedData.Unprotect(protectedBytes, Entropy, DataProtectionScope.CurrentUser);

                return Encoding.UTF8.GetString(rawBytes);
            }
            catch (CryptographicException)
            {
                return string.Empty;
            }
            catch (FormatException)
            {
                return string.Empty;
            }
        }

        #endregion

        #region Public Method Encrypt

        /// <summary>
        ///     Encrypts the specified value for storage.
        /// </summary>
        /// <param name="value">The value to encrypt.</param>
        /// <returns>The encrypted, base64 encoded string, or the input if it is empty.</returns>
        public static string? Encrypt(string? value)
        {
            if (string.IsNullOrWhiteSpace(value)) return value;

            var rawBytes = Encoding.UTF8.GetBytes(value);
            var protectedBytes = ProtectedData.Protect(rawBytes, Entropy, DataProtectionScope.CurrentUser);

            return Convert.ToBase64String(protectedBytes);
        }

        #endregion
    }
}
