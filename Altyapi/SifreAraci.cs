using System.Security.Cryptography;
using System.Text;

namespace RestoranAPI.Altyapi
{
    public class SifreAraci
    {
        public static string Hashle(string sifre)
        {
            using (var sha = SHA256.Create())
            {
                byte[] baytlar = sha.ComputeHash(Encoding.UTF8.GetBytes(sifre));
                return Convert.ToBase64String(baytlar);
            }
        }

        public static bool Dogrula(string sifre, string hash)
        {
            return Hashle(sifre) == hash;
        }
    }
}