using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using VirtoCommerce.ContentModule.Core.Search;
using VirtoCommerce.ContentModule.Core.Services;
using VirtoCommerce.ContentModule.Data.Services;
using VirtoCommerce.ContentModule.Web.Controllers.Api;
using VirtoCommerce.StoreModule.Core.Services;
using Xunit;

namespace VirtoCommerce.ContentModule.Tests;

[Trait("Category", "Unit")]
public class ContentControllerCopyFileTests
{
    private const string ContentType = "pages";
    private const string StoreId = "Store1";

    [Fact]
    public async Task CopyFile_WithQueryInUrl_KeepsEarlierCopy()
    {
        const string source = "https://acc.blob.core.windows.net/cms/a.md?sv=1&sip=1.2.3.4&sig=2";
        var contentService = new Mock<IContentService>();
        contentService
            .Setup(x => x.ItemExistsAsync(ContentType, StoreId, "https://acc.blob.core.windows.net/cms/a_1.md-draft?sv=1&sip=1.2.3.4&sig=2"))
            .ReturnsAsync(true);
        var controller = new ContentController(
            Mock.Of<IContentStatisticService>(),
            contentService.Object,
            Mock.Of<IContentFileService>(),
            Mock.Of<IFullTextContentSearchService>(),
            new PublishingServices(contentService.Object),
            Mock.Of<IStoreService>(),
            NullLogger<ContentController>.Instance,
            new ConfigurationBuilder().Build());

        await controller.CopyFile(ContentType, StoreId, source, destFile: null);

        contentService.Verify(x => x.CopyFileAsync(ContentType, StoreId, source, "https://acc.blob.core.windows.net/cms/a_2.md-draft?sv=1&sip=1.2.3.4&sig=2"), Times.Once);
    }
}
