using System.IO;
using System.Text;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using VirtoCommerce.ContentModule.Core.Search;
using VirtoCommerce.ContentModule.Core.Services;
using VirtoCommerce.ContentModule.Web.Controllers.Api;
using VirtoCommerce.StoreModule.Core.Services;
using Xunit;

namespace VirtoCommerce.ContentModule.Tests;

/// <summary>
/// A content file read through the content API is returned without MIME sniffing and without script rights;
/// HTML, SVG and XML documents only as a download.
/// </summary>
[Trait("Category", "Unit")]
public class ContentFileResponseTests
{
    private const string StoreId = "Store1";

    [Theory]
    [InlineData("pages/page.html")]
    [InlineData("assets/logo.svg")]
    [InlineData("assets/feed.xml")]
    public async Task GetContentItemDataStream_ActiveDocument_IsADownload(string relativeUrl)
    {
        var (controller, response) = CreateController(relativeUrl);

        var result = await controller.GetContentItemDataStream("themes", StoreId, relativeUrl);

        var file = Assert.IsType<FileStreamResult>(result.Result);
        Assert.Equal(Path.GetFileName(relativeUrl), file.FileDownloadName);
        AssertSandboxed(response);
    }

    [Theory]
    [InlineData("assets/logo.png")]
    [InlineData("assets/site.css")]
    public async Task GetContentItemDataStream_OtherFile_IsInlineAndSandboxed(string relativeUrl)
    {
        var (controller, response) = CreateController(relativeUrl);

        var result = await controller.GetContentItemDataStream("themes", StoreId, relativeUrl);

        var file = Assert.IsType<FileStreamResult>(result.Result);
        Assert.True(string.IsNullOrEmpty(file.FileDownloadName));
        AssertSandboxed(response);
    }

    private static void AssertSandboxed(HttpResponse response)
    {
        Assert.Equal("nosniff", response.Headers["X-Content-Type-Options"]);
        Assert.Equal("sandbox", response.Headers["Content-Security-Policy"]);
    }

    private static (ContentController, HttpResponse) CreateController(string relativeUrl)
    {
        var contentService = new Mock<IContentService>();
        contentService.Setup(x => x.ItemExistsAsync("themes", StoreId, relativeUrl)).ReturnsAsync(true);
        contentService.Setup(x => x.GetItemStreamAsync("themes", StoreId, relativeUrl))
            .ReturnsAsync(() => new MemoryStream(Encoding.UTF8.GetBytes("<svg onload=alert(1)>")));

        var controller = new ContentController(
            Mock.Of<IContentStatisticService>(),
            contentService.Object,
            Mock.Of<IContentFileService>(),
            Mock.Of<IFullTextContentSearchService>(),
            Mock.Of<IPublishingService>(),
            Mock.Of<IStoreService>(),
            NullLogger<ContentController>.Instance,
            new ConfigurationBuilder().Build())
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() },
        };

        return (controller, controller.ControllerContext.HttpContext.Response);
    }
}
