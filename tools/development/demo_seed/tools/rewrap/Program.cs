using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Infrastructure.External;
using Microsoft.Extensions.Configuration;
// stdin line 1: sourceId|base64 ciphertext|keyVersion ; following lines: target ids. stdout: targetId|base64|version.
// The merchant secrets exist only in memory; nothing but ciphertext is printed.
var config = new ConfigurationBuilder().AddUserSecrets<Program>().Build();
var cipher = new MerchantCipher(config);
var head = Console.ReadLine()!.Split('|');
var source = new PayoutAccount { PayoutAccountId = Guid.Parse(head[0]), CredentialCiphertext = Convert.FromBase64String(head[1]), CredentialKeyVersion = head[2] };
var secrets = cipher.Unprotect(source);
string? line;
while (!string.IsNullOrWhiteSpace(line = Console.ReadLine()))
{
    var target = new PayoutAccount { PayoutAccountId = Guid.Parse(line.Trim()) };
    var p = cipher.Protect(secrets, target);
    target.CredentialCiphertext = p.Ciphertext; target.CredentialKeyVersion = p.KeyVersion;
    cipher.Unprotect(target); // round-trip check
    Console.WriteLine($"{target.PayoutAccountId:D}|{Convert.ToBase64String(p.Ciphertext)}|{p.KeyVersion}");
}
public partial class Program { }
