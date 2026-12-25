using System;
using System.IO;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using VirtoCommerce.AssetsModule.Core.Services;
using VirtoCommerce.ContentModule.Core.Services;
using VirtoCommerce.ContentModule.FileSystem;
using VirtoCommerce.ContentModule.FileSystem.Extensions;
using VirtoCommerce.FileSystemAssetsModule.Core;
using VirtoCommerce.Platform.Core.Events;
using Xunit;

namespace VirtoCommerce.ContentModule.Tests;

[Trait("Category", "Unit")]
public sealed class FileSystemContentBlobProviderRegistrationTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("content-registration-tests-").FullName;

    public void Dispose()
    {
        Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public async Task AddFileSystemContentBlobProvider_ResolvedProvider_UsesTheContentRoot()
    {
        var assetsRoot = Path.Combine(_root, "assets");
        var contentRoot = Path.Combine(_root, "cms-content");
        var fileExtensionService = new Mock<IFileExtensionService>();
        fileExtensionService.Setup(x => x.IsExtensionAllowedAsync(It.IsAny<string>())).ReturnsAsync(true);
        var services = new ServiceCollection();
        services.AddFileSystemContentBlobProvider();
        services.Configure<FileSystemBlobOptions>(x =>
        {
            x.RootPath = assetsRoot;
            x.PublicUrl = "https://localhost/assets/";
        });
        services.Configure<FileSystemContentBlobOptions>(x =>
        {
            x.RootPath = contentRoot;
            x.PublicUrl = "https://localhost/cms-content/";
        });
        services.AddSingleton(fileExtensionService.Object);
        services.AddSingleton(Mock.Of<IEventPublisher>());
        await using var serviceProvider = services.BuildServiceProvider();
        var provider = serviceProvider.GetRequiredService<IBlobContentStorageProvider>();

        await using (var stream = await provider.OpenWriteAsync("Pages/Store1/a.md"))
        {
            stream.WriteByte(1);
        }

        Assert.True(File.Exists(Path.Combine(contentRoot, "Pages", "Store1", "a.md")));
    }
}
