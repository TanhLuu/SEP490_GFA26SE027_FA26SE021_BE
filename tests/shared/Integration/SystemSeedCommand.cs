using System.Diagnostics;
using Npgsql;
using Xunit;

namespace BizConnect.Testing.Integration;

/// <summary>Runs the real operator command against the fixture's isolated database.</summary>
public static class SystemSeedCommand
{
    public static async Task RunAsync(string connection, string service, string name)
    {
        var admin = new NpgsqlConnectionStringBuilder(Environment.GetEnvironmentVariable("BIZCONNECT_IT_ADMIN")
            ?? throw new InvalidOperationException("Provision the isolated integration cluster first."));
        var target = new NpgsqlConnectionStringBuilder(connection);
        if (admin.ApplicationName != "bizconnect-it" || target.Host != "127.0.0.1"
            || target.Host != admin.Host || target.Port != admin.Port || target.Database == "postgres")
            throw new InvalidOperationException("System seed test must use its isolated fixture database.");
        var start = new ProcessStartInfo("dotnet")
        {
            WorkingDirectory = ServiceHost.DirectoryFor(service + "-service", "BizConnect." + name + ".API"),
            UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardOutput = true, RedirectStandardError = true
        };
        start.ArgumentList.Add(Path.Combine(AppContext.BaseDirectory, "BizConnect." + name + ".API.dll"));
        start.ArgumentList.Add("system-seed");
        start.Environment["ConnectionStrings__DefaultConnection"] = connection;
        start.Environment["ASPNETCORE_ENVIRONMENT"] = "Development";
        start.Environment["DOTNET_ENVIRONMENT"] = "Development";
        start.Environment["Redis__Enabled"] = "false";
        start.Environment["Database__AutoMigrate"] = "false";
        start.Environment["BootstrapSuperAdmin__Enabled"] = "false";
        using var process = Process.Start(start) ?? throw new InvalidOperationException("Could not start system seed.");
        var output = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEndAsync();
        try { await process.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(45)); }
        catch { process.Kill(entireProcessTree: true); throw; }
        var stdout = await output;
        var stderr = await error;
        Assert.True(process.ExitCode == 0, $"{service} system-seed exited {process.ExitCode}: {stderr}");
        Assert.DoesNotContain("Now listening on:", stdout);
        Assert.DoesNotContain("Application started.", stdout);
    }
}
