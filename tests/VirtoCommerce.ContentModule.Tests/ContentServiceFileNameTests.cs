using System;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Options;
using Moq;
using VirtoCommerce.AssetsModule.Core.Services;
using VirtoCommerce.ContentModule.Core.Model;
using VirtoCommerce.ContentModule.Data.Services;
using VirtoCommerce.ContentModule.FileSystem;
using VirtoCommerce.Platform.Core.Events;
using VirtoCommerce.StoreModule.Core.Services;
using Xunit;

namespace VirtoCommerce.ContentModule.Tests;

[Trait("Category", "Unit")]
public sealed class ContentServiceFileNameTests : IDisposable
{
    private const string ContentType = "pages";
    private const string StoreId = "Store1";

    private readonly string _contentRoot = Directory.CreateTempSubdirectory("content-file-name-tests-").FullName;
    private readonly string _storeFolder;

    public ContentServiceFileNameTests()
    {
        _storeFolder = Path.Combine(_contentRoot, "Pages", StoreId);
        Directory.CreateDirectory(_storeFolder);
        File.WriteAllText(Path.Combine(_storeFolder, "p q.md"), "other");
    }

    public void Dispose()
    {
        Directory.Delete(_contentRoot, recursive: true);
    }

    [Fact]
    public async Task SaveContentAsync_WithEscapeInName_KeepsTheName()
    {
        using var content = new MemoryStream(Encoding.UTF8.GetBytes("new"));

        await CreateService().SaveContentAsync(ContentType, StoreId, "", "p%20q.md", content);

        Assert.Equal("new", ReadFile("p%20q.md"));
        Assert.Equal("other", ReadFile("p q.md"));
    }

    [Fact]
    public async Task UnpackAsync_WithEscapeInEntryName_KeepsTheName()
    {
        await using (var archive = await ZipFile.OpenAsync(Path.Combine(_storeFolder, "a.zip"), ZipArchiveMode.Create, TestContext.Current.CancellationToken))
        {
            archive.CreateEntry("root/sub/p%20q.md");
        }

        await CreateService().UnpackAsync(ContentType, StoreId, "a.zip", "dest");

        Assert.True(File.Exists(Path.Combine(_storeFolder, "dest", "sub", "p%20q.md")));
    }

    [Fact]
    public async Task DownloadContentAsync_WithPlusInUrl_KeepsTheName()
    {
        await File.WriteAllTextAsync(Path.Combine(_storeFolder, "a b.md"), "other", TestContext.Current.CancellationToken);
        using var client = new HttpClient(new StubHandler());
        var httpClientFactory = new Mock<IHttpClientFactory>();
        httpClientFactory.Setup(x => x.CreateClient(It.IsAny<string>())).Returns(client);

        await CreateService(httpClientFactory.Object).DownloadContentAsync(ContentType, StoreId, "https://host/files/a+b.md?v=2", "");

        Assert.Equal("new", ReadFile("a+b.md"));
        Assert.Equal("other", ReadFile("a b.md"));
    }

    [Fact]
    public async Task GetFileContentAsync_WithEscapedUrl_ReturnsThatFile()
    {
        await File.WriteAllTextAsync(Path.Combine(_storeFolder, "p%20q.md"), "content", TestContext.Current.CancellationToken);

        var result = await CreateService().GetFileContentAsync(ContentType, StoreId, "/p%2520q.md");

        Assert.Equal("p%20q.md", result.Name);
    }

    [Fact]
    public async Task SaveContentAsync_WithQueryInStorageUrl_ReturnsTheUrlWithoutIt()
    {
        using var content = new MemoryStream(Encoding.UTF8.GetBytes("new"));
        var service = CreateService(publicUrl: "https://localhost/cms-content/?sv=1&sig=secret");

        var result = await service.SaveContentAsync(ContentType, StoreId, "", "a.md", content);

        Assert.DoesNotContain("?", result.Url);
    }

    private string ReadFile(string name)
    {
        return File.ReadAllText(Path.Combine(_storeFolder, name));
    }

    private ContentService CreateService(IHttpClientFactory httpClientFactory = null, string publicUrl = "https://localhost/cms-content/")
    {
        var fileExtensionService = new Mock<IFileExtensionService>();
        fileExtensionService.Setup(x => x.IsExtensionAllowedAsync(It.IsAny<string>())).ReturnsAsync(true);

        var options = Options.Create(new FileSystemContentBlobOptions { RootPath = _contentRoot, PublicUrl = publicUrl });
        var factory = new FileSystemContentBlobStorageProviderFactory(options, fileExtensionService.Object, Mock.Of<IEventPublisher>());
        var resolver = new ContentPathResolver(Options.Create(new ContentOptions()), Mock.Of<IStoreService>());

        return new ContentService(factory, resolver, Mock.Of<IEventPublisher>(), httpClientFactory ?? Mock.Of<IHttpClientFactory>());
    }

    private sealed class StubHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("new") });
        }
    }
}
