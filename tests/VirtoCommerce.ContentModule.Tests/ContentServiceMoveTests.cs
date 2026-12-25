using System;
using System.IO;
using System.Net.Http;
using System.Threading.Tasks;
using Moq;
using VirtoCommerce.ContentModule.Data.Model;
using VirtoCommerce.ContentModule.Data.Services;
using VirtoCommerce.Platform.Core.Events;
using Xunit;

namespace VirtoCommerce.ContentModule.Tests;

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
}
