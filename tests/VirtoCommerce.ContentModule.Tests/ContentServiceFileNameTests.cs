using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Moq;
using VirtoCommerce.AssetsModule.Core.Assets;
using VirtoCommerce.ContentModule.Core.Services;
using VirtoCommerce.ContentModule.Data.Model;
using VirtoCommerce.ContentModule.Data.Services;
using VirtoCommerce.Platform.Core.Events;
using VirtoCommerce.Platform.Core.Exceptions;
using Xunit;

namespace VirtoCommerce.ContentModule.Tests;

[Collection(nameof(ContentCacheRegion))]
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
    public async Task UnpackAsync_WithRefusedEntry_ExpiresTheContentCache()
    {
        await using (var archive = await ZipFile.OpenAsync(Path.Combine(_storeFolder, "a.zip"), ZipArchiveMode.Create, TestContext.Current.CancellationToken))
        {
            await using (var writer = new StreamWriter(await archive.CreateEntry("a.md").OpenAsync(TestContext.Current.CancellationToken)))
            {
                await writer.WriteAsync("content");
            }

            archive.CreateEntry("c.exe");
        }

        var changeToken = ContentCacheRegion.CreateChangeToken();

        await Assert.ThrowsAsync<PlatformException>(() => CreateService().UnpackAsync(ContentType, StoreId, "a.zip", "dest"));

        Assert.Equal("content", ReadFile(Path.Combine("dest", "a.md")));
        Assert.True(changeToken.HasChanged);
    }

    [Fact]
    public async Task DownloadContentAsync_WithPlusInUrl_KeepsTheName()
    {
        await File.WriteAllTextAsync(Path.Combine(_storeFolder, "a b.md"), "other", TestContext.Current.CancellationToken);
        using var client = new HttpClient(new StubHandler());

        await CreateService(CreateHttpClientFactory(client)).DownloadContentAsync(ContentType, StoreId, "https://host/files/a+b.md?v=2", "");

        Assert.Equal("new", ReadFile("a+b.md"));
        Assert.Equal("other", ReadFile("a b.md"));
    }

    [Fact]
    public async Task DownloadContentAsync_WithNoExtensionInUrl_KeepsTheQueryInTheName()
    {
        var written = new List<string>();
        var provider = new Mock<IBlobContentStorageProvider>();
        provider.Setup(x => x.OpenWriteAsync(It.IsAny<string>())).Callback<string>(written.Add).ReturnsAsync(() => new MemoryStream());
        provider.Setup(x => x.GetBlobInfoAsync(It.IsAny<string>())).ReturnsAsync(new BlobInfo { Url = "https://localhost/cms-content/get" });
        var factory = new Mock<IBlobContentStorageProviderFactory>();
        factory.Setup(x => x.CreateProvider(It.IsAny<string>())).Returns(provider.Object);
        using var client = new HttpClient(new StubHandler());
        var service = new ContentService(factory.Object, ContentStorageTestServices.CreateResolver(), Mock.Of<IEventPublisher>(), CreateHttpClientFactory(client));

        await service.DownloadContentAsync(ContentType, StoreId, "https://host/files/get?id=1", "");
        await service.DownloadContentAsync(ContentType, StoreId, "https://host/files/get?id=2", "");

        Assert.NotEqual(written[0], written[1]);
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
        var factory = ContentStorageTestServices.CreateFactory(_contentRoot, publicUrl);
        var resolver = ContentStorageTestServices.CreateResolver();

        return new ContentService(factory, resolver, Mock.Of<IEventPublisher>(), httpClientFactory ?? Mock.Of<IHttpClientFactory>());
    }

    private static IHttpClientFactory CreateHttpClientFactory(HttpClient client)
    {
        var httpClientFactory = new Mock<IHttpClientFactory>();
        httpClientFactory.Setup(x => x.CreateClient(It.IsAny<string>())).Returns(client);

        return httpClientFactory.Object;
    }

    private sealed class StubHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("new") });
        }
    }
}
