using System;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Moq;
using VirtoCommerce.ContentModule.Core.Events;
using VirtoCommerce.ContentModule.Data.Model;
using VirtoCommerce.ContentModule.Data.Services;
using VirtoCommerce.Platform.Core.Events;
using Xunit;

namespace VirtoCommerce.ContentModule.Tests;

[Collection(nameof(ContentCacheRegion))]
[Trait("Category", "Unit")]
public sealed class ContentServiceMoveTests : IDisposable
{
    private const string ContentType = "pages";
    private const string StoreId = "Store1";

    private readonly string _contentRoot = Directory.CreateTempSubdirectory("content-move-tests-").FullName;

    public void Dispose()
    {
        Directory.Delete(_contentRoot, recursive: true);
    }

    [Fact]
    public async Task MoveContentAsync_ExpiresTheContentCache()
    {
        var storeFolder = Path.Combine(_contentRoot, "Pages", StoreId);
        Directory.CreateDirectory(storeFolder);
        await File.WriteAllTextAsync(Path.Combine(storeFolder, "a.md"), "content", TestContext.Current.CancellationToken);
        var factory = ContentStorageTestServices.CreateFactory(_contentRoot);
        var service = new ContentService(factory, ContentStorageTestServices.CreateResolver(), Mock.Of<IEventPublisher>(), Mock.Of<IHttpClientFactory>());
        var changeToken = ContentCacheRegion.CreateChangeToken();

        await service.MoveContentAsync(ContentType, StoreId, "a.md", "b.md");

        Assert.True(changeToken.HasChanged);
    }

    [Fact]
    public async Task SaveContentAsync_ExpiresTheCacheAndPublishesTheEventAfterTheFileIsWritten()
    {
        var storeFolder = Path.Combine(_contentRoot, "Pages", StoreId);
        Directory.CreateDirectory(storeFolder);
        string publishedContent = null;
        var service = CreateService(() => publishedContent = File.ReadAllText(Path.Combine(storeFolder, "a.md")));
        using var content = new MemoryStream(Encoding.UTF8.GetBytes("content"));
        var changeToken = ContentCacheRegion.CreateChangeToken();

        await service.SaveContentAsync(ContentType, StoreId, "", "a.md", content);

        Assert.Equal("content", publishedContent);
        Assert.True(changeToken.HasChanged);
    }

    [Fact]
    public async Task CopyFileAsync_PublishesTheEventAfterTheFileIsWritten()
    {
        var storeFolder = Path.Combine(_contentRoot, "Pages", StoreId);
        Directory.CreateDirectory(storeFolder);
        await File.WriteAllTextAsync(Path.Combine(storeFolder, "a.md"), "content", TestContext.Current.CancellationToken);
        string publishedContent = null;
        var service = CreateService(() => publishedContent = File.ReadAllText(Path.Combine(storeFolder, "b.md")));

        await service.CopyFileAsync(ContentType, StoreId, "a.md", "b.md");

        Assert.Equal("content", publishedContent);
    }

    private ContentService CreateService(Action onContentFileChanged)
    {
        var eventPublisher = new Mock<IEventPublisher>();
        eventPublisher.Setup(x => x.Publish(It.IsAny<ContentFileChangedEvent>(), It.IsAny<CancellationToken>()))
            .Callback(onContentFileChanged);
        var factory = ContentStorageTestServices.CreateFactory(_contentRoot);

        return new ContentService(factory, ContentStorageTestServices.CreateResolver(), eventPublisher.Object, Mock.Of<IHttpClientFactory>());
    }
}
