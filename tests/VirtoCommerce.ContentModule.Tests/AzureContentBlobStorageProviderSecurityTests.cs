using System;
using System.Threading.Tasks;
using Microsoft.Extensions.Options;
using Moq;
using VirtoCommerce.AssetsModule.Core.Assets;
using VirtoCommerce.AssetsModule.Core.Services;
using VirtoCommerce.ContentModule.Azure;
using VirtoCommerce.ContentModule.Core.Exceptions;
using VirtoCommerce.Platform.Core.Events;
using VirtoCommerce.Platform.Core.Exceptions;
using Xunit;

namespace VirtoCommerce.ContentModule.Tests
{
    /// <summary>
    /// VCST-6016 (Defect 4): NormalizeUrl must not let a request-supplied absolute URL
    /// escape the configured content root (container) and reach a foreign container.
    /// </summary>
    [Trait("Category", "Unit")]
    public class AzureContentBlobStorageProviderSecurityTests
    {
        private const string ConfiguredContainer = "cms";

        [Fact]
        public void NormalizeUrl_WithForeignAbsoluteUrl_IsRejected()
        {
            var provider = BuildProvider(ConfiguredContainer);

            // An absolute URL whose first path segment names a DIFFERENT container must not
            // be honoured - otherwise a request parameter selects the storage container.
            Assert.Throws<ContentPathException>(() =>
                provider.NormalizeUrl("http://attacker.invalid/othercontainer/vault/"));
        }

        [Fact]
        public void NormalizeUrl_WithAbsoluteUrlInsideConfiguredRoot_IsAllowed()
        {
            var provider = BuildProvider(ConfiguredContainer);

            // A legitimate absolute URL that points inside the configured container is preserved
            // (e.g. the sitemap module passes full URLs).
            var result = provider.NormalizeUrl("https://acc.blob.core.windows.net/cms/pages/index.html");

            Assert.StartsWith("/cms", result, StringComparison.OrdinalIgnoreCase);
        }

        [Fact]
        public void NormalizeUrl_WithRelativeUrl_StaysWithinConfiguredRoot()
        {
            var provider = BuildProvider(ConfiguredContainer);

            var result = provider.NormalizeUrl("pages/index.html");

            Assert.Contains(ConfiguredContainer, result, StringComparison.OrdinalIgnoreCase);
        }

        [Theory]
        [InlineData("https://acc.blob.core.windows.net/cms/pages/#1.md")]
        [InlineData("https://acc.blob.core.windows.net/cms/pages/?1.md")]
        [InlineData("https://acc.blob.core.windows.net/cms/pages/a#1.md")]
        [InlineData("https://acc.blob.core.windows.net/cms/pages/a?1.md")]
        [InlineData("https://acc.blob.core.windows.net/cms/pages/?sv=2022-11-02&sig=c2ln#1.md")]
        [InlineData("https://cdn.example.net/cms/pages/?v=1#1.md")]
        [InlineData("https://acc.blob.core.windows.net/cms/pages/?v=1.md")]
        [InlineData("https://acc.blob.core.windows.net/cms/pages/?sig=1.md")]
        [InlineData("https://acc.blob.core.windows.net/cms/pages/?sv=1.md")]
        [InlineData("https://acc.blob.core.windows.net/cms/pages/?sv=2022-11-02&sig=c2ln/a.md")]
        public void NormalizeUrl_WithUnescapedHashOrQuestionMarkInName_IsRejected(string url)
        {
            var provider = BuildProvider(ConfiguredContainer, publicUrl: "https://cdn.example.net/?v=1");

            Assert.Throws<ContentPathException>(() => provider.NormalizeUrl(url));
        }

        [Fact]
        public void NormalizeUrl_WithEscapedName_StaysEscaped()
        {
            var provider = BuildProvider(ConfiguredContainer);

            var result = provider.NormalizeUrl("https://acc.blob.core.windows.net/cms/pages/p%2520q.md");

            Assert.Equal("/cms/pages/p%2520q.md", result);
        }

        [Theory]
        [InlineData("https://acc.blob.core.windows.net/cms/pages/?sv=2022-11-02&sig=c2ln")]
        [InlineData("https://cdn.example.net/cms/pages/?v=1")]
        public void NormalizeUrl_WithSasOrPublicUrlQuery_IsTheFolder(string url)
        {
            var provider = BuildProvider(ConfiguredContainer, publicUrl: "https://cdn.example.net/?v=1");

            Assert.Equal("/cms/pages/", provider.NormalizeUrl(url));
        }

        [Fact]
        public void NormalizeUrl_WithAbsoluteUrlNotWellFormed_IsNotRelative()
        {
            var provider = BuildProvider(ConfiguredContainer);

            var result = provider.NormalizeUrl("https://acc.blob.core.windows.net/cms/pages/a b.md");

            Assert.Equal("/cms/pages/a%20b.md", result);
        }

        [Theory]
        [InlineData("https://acc.blob.core.windows.net/othercontainer/pages/")]
        [InlineData("http://127.0.0.1:10000/devstoreaccount1/othercontainer/pages/")]
        public async Task CreateFolderAsync_WithParentOutsideRoot_IsRejected(string parentUrl)
        {
            var provider = BuildProvider(ConfiguredContainer);

            await Assert.ThrowsAsync<ContentPathException>(() => provider.CreateFolderAsync(new BlobFolder { Name = "new", ParentUrl = parentUrl })
                .WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken));
        }

        private static AzureContentBlobStorageProvider BuildProvider(string rootPath, string publicUrl = null)
        {
            var options = Options.Create(new AzureContentBlobOptions
            {
                // Parsed but never connected to - NormalizeUrl performs no network I/O.
                ConnectionString = "UseDevelopmentStorage=true",
                RootPath = rootPath,
                PublicUrl = publicUrl,
            });

            var fileExtensionService = new Mock<IFileExtensionService>();
            fileExtensionService.Setup(s => s.IsExtensionAllowedAsync(It.IsAny<string>())).ReturnsAsync(true);

            return new AzureContentBlobStorageProvider(options, fileExtensionService.Object, Mock.Of<IEventPublisher>());
        }
    }
}
