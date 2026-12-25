using System;
using System.Collections.Generic;
using Microsoft.Extensions.Options;
using Moq;
using VirtoCommerce.AssetsModule.Core.Services;
using VirtoCommerce.ContentModule.Core.Model;
using VirtoCommerce.ContentModule.Data.Services;
using VirtoCommerce.ContentModule.FileSystem;
using VirtoCommerce.Platform.Core.Events;
using VirtoCommerce.StoreModule.Core.Services;

namespace VirtoCommerce.ContentModule.Tests;

internal static class ContentStorageTestServices
{
    public static ContentPathResolver CreateResolver(IDictionary<string, string[]> pathMappings = null)
    {
        return new ContentPathResolver(Options.Create(new ContentOptions { PathMappings = pathMappings }), Mock.Of<IStoreService>());
    }

    public static FileSystemContentBlobStorageProviderFactory CreateFactory(string contentRoot, string publicUrl = "https://localhost/cms-content/")
    {
        var fileExtensionService = new Mock<IFileExtensionService>();
        fileExtensionService.Setup(x => x.IsExtensionAllowedAsync(It.IsAny<string>())).ReturnsAsync((string x) => !x.EndsWith(".exe", StringComparison.OrdinalIgnoreCase));

        var options = Options.Create(new FileSystemContentBlobOptions { RootPath = contentRoot, PublicUrl = publicUrl });

        return new FileSystemContentBlobStorageProviderFactory(options, fileExtensionService.Object, Mock.Of<IEventPublisher>());
    }
}
