using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Microsoft.Extensions.Options;
using Moq;
using VirtoCommerce.AssetsModule.Core.Services;
using VirtoCommerce.ContentModule.Core.Exceptions;
using VirtoCommerce.ContentModule.Core.Model;
using VirtoCommerce.ContentModule.Data.Services;
using VirtoCommerce.ContentModule.FileSystem;
using VirtoCommerce.Platform.Core.Events;
using VirtoCommerce.Platform.Core.Exceptions;
using VirtoCommerce.StoreModule.Core.Services;
using Xunit;

namespace VirtoCommerce.ContentModule.Tests;

/// <summary>
/// Content storage stays inside the configured content root, whatever content type, store id or base path a request supplies.
/// </summary>
[Trait("Category", "Unit")]
public sealed class ContentStorageRootTests : IDisposable
{
    private readonly string _workFolder = Path.Combine(Path.GetTempPath(), "content-root-tests-" + Guid.NewGuid().ToString("N"));
    private readonly string _contentRoot;

    public ContentStorageRootTests()
    {
        _contentRoot = Path.Combine(_workFolder, "cms-content");
        Directory.CreateDirectory(_contentRoot);
    }

    public void Dispose()
    {
        Directory.Delete(_workFolder, recursive: true);
    }

    [Theory]
    [InlineData("themes", "Store1", "Themes/Store1/")]
    [InlineData("Pages", "Store1", "Pages/Store1/")]
    [InlineData("blogs", "Store1", "Pages/Store1/blogs/")]
    public void GetContentBasePath_KnownContentType_ReturnsItsFolder(string contentType, string storeId, string expected)
    {
        var resolver = CreateResolver();

        Assert.Equal(expected, resolver.GetContentBasePath(contentType, storeId));
    }

    [Fact]
    public void GetContentBasePath_MappedContentType_ReturnsTheMapping()
    {
        var resolver = CreateResolver(new Dictionary<string, string[]> { ["custom"] = ["Custom", "_storeId"] });

        Assert.Equal("Custom/Store1/", resolver.GetContentBasePath("custom", "Store1"));
    }

    [Theory]
    [InlineData("unknown")]
    [InlineData("")]
    public void GetContentBasePath_UnknownContentType_IsRejected(string contentType)
    {
        var resolver = CreateResolver();

        Assert.Throws<UnknownContentTypeException>(() => resolver.GetContentBasePath(contentType, "Store1"));
    }

    [Theory]
    [InlineData("..")]
    [InlineData("../Store2")]
    [InlineData("Store1/../../x")]
    [InlineData(@"..\Store2")]
    [InlineData("..%2F..")]
    [InlineData("%2E%2E")]
    [InlineData("Store1%5C..")]
    public void GetContentBasePath_StoreIdWithPathParts_IsRejected(string storeId)
    {
        var resolver = CreateResolver();

        Assert.Throws<ContentPathException>(() => resolver.GetContentBasePath("themes", storeId));
    }

    [Theory]
    [InlineData("../other")]
    [InlineData("theme/../../x")]
    public void GetContentBasePath_ThemeNameWithParentSegments_IsRejected(string themeName)
    {
        var resolver = CreateResolver(new Dictionary<string, string[]> { ["themes"] = ["Themes", "_storeId", "_theme"] });

        Assert.Throws<ContentPathException>(() => resolver.GetContentBasePath("themes", "Store1", themeName));
    }

    [Fact]
    public void GetContentBasePath_NestedThemeName_IsAllowed()
    {
        var resolver = CreateResolver(new Dictionary<string, string[]> { ["themes"] = ["Themes", "_storeId", "_theme"] });

        Assert.Equal("Themes/Store1/b2b/default/", resolver.GetContentBasePath("themes", "Store1", "b2b/default"));
    }

    [Theory]
    [InlineData("/")]
    [InlineData("")]
    public async Task CreateProvider_RootBasePath_WritesInsideTheContentRoot(string basePath)
    {
        var provider = CreateFactory().CreateProvider(basePath);

        await using (var stream = await provider.OpenWriteAsync("probe.txt"))
        {
            stream.WriteByte(1);
        }

        Assert.True(File.Exists(Path.Combine(_contentRoot, "probe.txt")));
    }

    [Fact]
    public async Task CreateProvider_RootBasePath_DoesNotReadOutsideTheContentRoot()
    {
        var outsideFile = Path.Combine(_workFolder, "outside.txt");
        await File.WriteAllTextAsync(outsideFile, "secret", TestContext.Current.CancellationToken);
        var provider = CreateFactory().CreateProvider("/");

        await Assert.ThrowsAsync<PlatformException>(() => provider.OpenReadAsync("../outside.txt"));
    }

    [Theory]
    [InlineData("Themes/../../outside/")]
    [InlineData("../")]
    public void CreateProvider_BasePathOutsideTheContentRoot_IsRejected(string basePath)
    {
        Assert.Throws<ContentPathException>(() => CreateFactory().CreateProvider(basePath));
    }

    private static ContentPathResolver CreateResolver(IDictionary<string, string[]> pathMappings = null)
    {
        return new ContentPathResolver(Options.Create(new ContentOptions { PathMappings = pathMappings }), Mock.Of<IStoreService>());
    }

    private FileSystemContentBlobStorageProviderFactory CreateFactory()
    {
        var fileExtensionService = new Mock<IFileExtensionService>();
        fileExtensionService.Setup(x => x.IsExtensionAllowedAsync(It.IsAny<string>())).ReturnsAsync(true);

        var options = Options.Create(new FileSystemContentBlobOptions { RootPath = _contentRoot, PublicUrl = "https://localhost/cms-content/" });

        return new FileSystemContentBlobStorageProviderFactory(options, fileExtensionService.Object, Mock.Of<IEventPublisher>());
    }
}
