using System;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using Moq;
using Newtonsoft.Json;
using VirtoCommerce.ContentModule.Core.Services;
using VirtoCommerce.ContentModule.Data.ExportImport;
using VirtoCommerce.ContentModule.Data.Model;
using VirtoCommerce.Platform.Core.Exceptions;
using VirtoCommerce.Platform.Core.ExportImport;
using Xunit;

namespace VirtoCommerce.ContentModule.Tests;

[Collection(nameof(ContentCacheRegion))]
[Trait("Category", "Unit")]
public sealed class ContentExportImportTests : IDisposable
{
    private const string StoreId = "Store1";

    private readonly string _contentRoot = Directory.CreateTempSubdirectory("content-export-import-tests-").FullName;

    public void Dispose()
    {
        Directory.Delete(_contentRoot, recursive: true);
    }

    [Fact]
    public async Task DoImportAsync_WithRefusedFile_ExpiresTheContentCache()
    {
        var storeFolder = Path.Combine(_contentRoot, "Pages", StoreId);
        Directory.CreateDirectory(storeFolder);
        var provider = ContentStorageTestServices.CreateFactory(_contentRoot).CreateProvider(string.Empty);
        var exportImport = new ContentExportImport(Mock.Of<IMenuLinkListService>(), Mock.Of<IMenuLinkListSearchService>(), provider, JsonSerializer.CreateDefault());
        var json = JsonConvert.SerializeObject(new
        {
            CmsContent = new[]
            {
                new ContentFolder
                {
                    Url = $"Pages/{StoreId}",
                    Files =
                    [
                        new ContentFile { Url = $"Pages/{StoreId}/a.md", Data = Encoding.UTF8.GetBytes("content") },
                        new ContentFile { Url = $"Pages/{StoreId}/c.exe", Data = Encoding.UTF8.GetBytes("content") },
                    ],
                },
            },
        });
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(json));
        var changeToken = ContentCacheRegion.CreateChangeToken();

        await Assert.ThrowsAsync<PlatformException>(() =>
            exportImport.DoImportAsync(stream, new ExportImportOptions { HandleBinaryData = true }, _ => { }, TestContext.Current.CancellationToken));

        Assert.Equal("content", await File.ReadAllTextAsync(Path.Combine(storeFolder, "a.md"), TestContext.Current.CancellationToken));
        Assert.True(changeToken.HasChanged);
    }
}
