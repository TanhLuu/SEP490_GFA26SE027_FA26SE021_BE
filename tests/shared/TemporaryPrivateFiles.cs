using BizConnect.Storage;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;

namespace BizConnect.Testing;

public sealed class TemporaryPrivateFiles : IDisposable
{
    public string Root { get; } = Path.Combine(Path.GetTempPath(), "bizconnect-private-files-test-" + Guid.NewGuid().ToString("N"));
    public IPrivateFileStorage Storage { get; }
    public TemporaryPrivateFiles()
    {
        var configuration=new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?>{{"PrivateFileStorage:RootPath",Root}}).Build();
        Storage=new PrivateFileStorage(configuration,new Environment());
    }
    public void Dispose()
    {
        var path=Path.GetFullPath(Root);var parent=Path.GetFullPath(Path.GetTempPath()).TrimEnd(Path.DirectorySeparatorChar)+Path.DirectorySeparatorChar;
        if(!path.StartsWith(parent,StringComparison.OrdinalIgnoreCase)||!Path.GetFileName(path).StartsWith("bizconnect-private-files-test-",StringComparison.Ordinal))
            throw new InvalidOperationException("Unsafe private test file cleanup.");
        if(Directory.Exists(path))Directory.Delete(path,true);
    }
    private sealed class Environment : IHostEnvironment
    {
        public string EnvironmentName{get;set;}="Testing";
        public string ApplicationName{get;set;}="PrivateFileTests";
        public string ContentRootPath{get;set;}=Path.GetTempPath();
        public IFileProvider ContentRootFileProvider{get;set;}=new NullFileProvider();
    }
}
