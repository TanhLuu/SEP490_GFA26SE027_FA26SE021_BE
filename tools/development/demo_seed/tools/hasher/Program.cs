using BizConnect.IAM.Infrastructure.Security;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
// stdin: password, count. stdout: one hash per line (verified against the password).
var password = Console.ReadLine() ?? throw new InvalidOperationException();
var count = int.Parse(Console.ReadLine() ?? "1");
var hasher = new AccountPasswordHasher(Options.Create(new PasswordHasherOptions { IterationCount = 210000 }));
for (var i = 0; i < count; i++)
{
    var h = hasher.HashPassword(password);
    if (hasher.Verify(h, password).ToString() != "Success") throw new InvalidOperationException("verify failed");
    Console.WriteLine(h);
}
