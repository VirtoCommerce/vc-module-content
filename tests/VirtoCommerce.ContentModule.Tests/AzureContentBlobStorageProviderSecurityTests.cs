using System;
using Microsoft.Extensions.Options;
using Moq;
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
        [InlineData("https://acc.blob.core.windows.net/cms/pages/?v=1/a.md")]
        [InlineData("https://acc.blob.core.windows.net/cms/pages/?sig=1.md")]
        [InlineData("https://acc.blob.core.windows.net/cms/pages/?sv=2022-11-02&sig=c2ln/a.md")]
        [InlineData("https://acc.blob.core.windows.net/cms/pages/?1.md", "https://cdn.example.net/?")]
        public void NormalizeUrl_WithUnescapedHashOrQuestionMarkInName_IsRejected(string url, string publicUrl = "https://cdn.example.net/?v=1")
        {
            var provider = BuildProvider(ConfiguredContainer, publicUrl: publicUrl);

            Assert.Throws<ContentPathException>(() => provider.NormalizeUrl(url));
        }

        [Theory]
        [InlineData("https://acc.blob.core.windows.net/cms/pages/p%2520q.md", "/cms/pages/p%2520q.md")]
        [InlineData("https://acc.blob.core.windows.net/cms/pages/a%23b.md", "/cms/pages/a%23b.md")]
        public void NormalizeUrl_WithEscapedName_StaysEscaped(string url, string expected)
        {
            var provider = BuildProvider(ConfiguredContainer);

            Assert.Equal(expected, provider.NormalizeUrl(url));
        }

        [Theory]
        [InlineData("https://acc.blob.core.windows.net/cms/pages/?sv=2022-11-02&sig=c2ln")]
        [InlineData("https://acc.blob.core.windows.net/cms/pages/?sv=2022-11-02&sig=c2ln-draft")]
        [InlineData("https://cdn.example.net/cms/pages/?v=1")]
        [InlineData("https://cdn.example.net/cms/pages/?v=1-draft")]
        public void NormalizeUrl_WithSasOrPublicUrlQuery_IsTheFolder(string url)
        {
            var provider = BuildProvider(ConfiguredContainer, publicUrl: "https://cdn.example.net/?v=1");

            Assert.Equal("/cms/pages/", provider.NormalizeUrl(url));
        }

        [Fact]
        public void NormalizeUrl_WithDraftSuffixAfterQuery_IsTheDraft()
        {
            var provider = BuildProvider(ConfiguredContainer);

            var result = provider.NormalizeUrl("https://acc.blob.core.windows.net/cms/pages/a.md?sv=2022-11-02&sig=c2ln-draft");

            Assert.Equal("/cms/pages/a.md-draft", result);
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
