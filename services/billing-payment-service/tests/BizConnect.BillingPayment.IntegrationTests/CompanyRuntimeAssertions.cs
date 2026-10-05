using System.Diagnostics;
using System.Security;
using Xunit;
namespace BizConnect.BillingPayment.IntegrationTests;

// Runtime-only reuse of the read-only Company's already-built E2E harness. No cross-service
// ProjectReference, no Company builds/writes. Its broker/db state is owned and disposable.
internal sealed class CompanyRuntimeAssertions
{
    public async Task RunCurrentBillingToReadOnlyCompany()
    {
        var directory=new DirectoryInfo(AppContext.BaseDirectory);
        while(directory is not null && !File.Exists(Path.Combine(directory.FullName,"Directory.Build.props")))directory=directory.Parent;
        var root=directory?.FullName??throw new InvalidOperationException("Billing root unavailable.");
        var company=Environment.GetEnvironmentVariable("BILLING_COMPANY_READONLY_ROOT")??root.Replace("_BE_BillingPayment","_BE",StringComparison.Ordinal);
        var source=Path.Combine(company,"services/company-membership-service/tests/BizConnect.CompanyMembership.IntegrationTests/bin/Debug/net8.0");
        Assert.True(File.Exists(Path.Combine(source,"BizConnect.CompanyMembership.IntegrationTests.dll")),"Read-only built Company Phase6 runtime is required.");
        var artifact=Path.Combine(root,".artifacts/billing-payment/phase7");var runtime=Path.Combine(artifact,"company-runtime");Directory.CreateDirectory(runtime);
        foreach(var file in Directory.EnumerateFiles(source,"*",SearchOption.AllDirectories))
        {
            var target=Path.Combine(runtime,Path.GetRelativePath(source,file));Directory.CreateDirectory(Path.GetDirectoryName(target)!);File.Copy(file,target,true);
        }
        foreach(var relative in new[]{"Directory.Build.props","deploy/docker-compose.yml","deploy/postgres/init/01-create-databases.sql"})
        {
            var target=Path.Combine(runtime,relative);Directory.CreateDirectory(Path.GetDirectoryName(target)!);File.Copy(Path.Combine(company,relative),target,true);
        }
        var probe=Path.Combine(artifact,"compose-probe");Directory.CreateDirectory(probe);
        File.Copy(Path.Combine(root,"services/billing-payment-service/tests/Shared/BillingRuntimeProbe.cs.txt"),Path.Combine(probe,"Program.cs"),true);
        var project=SecurityElement.Escape(Path.Combine(root,"services/billing-payment-service/src/BizConnect.BillingPayment.Infrastructure/BizConnect.BillingPayment.Infrastructure.csproj"));
        File.WriteAllText(Path.Combine(probe,"ComposeProbe.csproj"),"<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net8.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable></PropertyGroup><ItemGroup><ProjectReference Include=\""+project+"\" /></ItemGroup></Project>");
        await Run("dotnet",["build",Path.Combine(probe,"ComposeProbe.csproj"),"-p:BuildProjectReferences=false"],root,Path.Combine(artifact,"probe-build.log"));
        const string current="bizconnect-billing-phase7:20261004",alias="bizconnect-billing-phase6-rabbitmq:20261004";
        var previous=(await Run("docker",["image","inspect",alias,"--format","{{.Id}}"],root)).Trim();
        var currentId=(await Run("docker",["image","inspect",current,"--format","{{.Id}}"],root)).Trim();
        try
        {
            // Existing Company harness expects a Phase6 tag. Alias only during this workflow,
            // restore the previous digest in finally; the executed image is the current Phase7.
            await Run("docker",["tag",current,alias],root);
            var environment=new Dictionary<string,string>{["COMPANY_PHASE6_BILLING_PROBE"]=Path.Combine(probe,"bin/Debug/net8.0/ComposeProbe.dll")};
            await Run("dotnet",["vstest",Path.Combine(runtime,"BizConnect.CompanyMembership.IntegrationTests.dll"),
                "/Tests:BillingOutboxToCompanyPaidActivation_DuplicateAndCommitBarrier","/logger:trx;LogFileName=e2e.trx",
                "/ResultsDirectory:"+Path.Combine(artifact,"e2e")],root,Path.Combine(artifact,"e2e.log"),environment);
            File.WriteAllText(Path.Combine(artifact,"e2e-image.txt"),current+"\n"+currentId+"\nPAID -> ACTIVE, same-event duplicate and commit-before-ACK assertions passed.\n");
        }
        finally{await Run("docker",["tag",previous,alias],root);}
    }
    private static async Task<string> Run(string executable,string[] arguments,string root,string? log=null,Dictionary<string,string>? environment=null)
    {
        var start=new ProcessStartInfo(executable){WorkingDirectory=root,UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};
        foreach(var argument in arguments)start.ArgumentList.Add(argument);
        if(environment is not null)foreach(var entry in environment)start.Environment[entry.Key]=entry.Value;
        using var process=Process.Start(start)!;var output=process.StandardOutput.ReadToEndAsync();var error=process.StandardError.ReadToEndAsync();
        using var deadline=new CancellationTokenSource(TimeSpan.FromMinutes(3));
        try{await process.WaitForExitAsync(deadline.Token);}catch{process.Kill(true);throw;}
        var result=await output;await error;
        if(log is not null)File.WriteAllText(log,result);
        Assert.True(process.ExitCode==0,"Owned Company/Billing runtime operation failed; see ignored safe evidence log.");return result;
    }
}