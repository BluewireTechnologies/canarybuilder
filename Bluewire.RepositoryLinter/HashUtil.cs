using System.Security.Cryptography;

namespace Bluewire.RepositoryLinter
{
    public static class HashUtil
    {
        public static byte[] Hash(byte[] bytes)
        {
            using (var sha = SHA256.Create())
            {
                return sha.ComputeHash(bytes);
            }
        }
    }
}
