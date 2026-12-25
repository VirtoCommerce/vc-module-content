using System;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using System.Web;
using Microsoft.Extensions.Options;
using VirtoCommerce.AssetsModule.Core.Assets;
using VirtoCommerce.AssetsModule.Core.Services;
using VirtoCommerce.AzureBlobAssetsModule.Core;
using VirtoCommerce.ContentModule.Core.Exceptions;
using VirtoCommerce.ContentModule.Core.Services;
using VirtoCommerce.Platform.Core.Common;
using VirtoCommerce.Platform.Core.Events;
using VirtoCommerce.Platform.Core.Extensions;

[assembly: InternalsVisibleTo("VirtoCommerce.ContentModule.Tests")]

namespace VirtoCommerce.ContentModule.Azure
{
    public class AzureContentBlobStorageProvider : AzureBlobProvider, IBlobContentStorageProvider
    {
        private const string DraftSuffix = "-draft";

        private readonly AzureContentBlobOptions _options;
        public AzureContentBlobStorageProvider(IOptions<AzureContentBlobOptions> options, IFileExtensionService fileExtensionService, IEventPublisher eventPublisher)
            : base(options, fileExtensionService, eventPublisher)
        {
            _options = options.Value;
        }

        public override async Task<BlobInfo> GetBlobInfoAsync(string blobUrl)
        {
            var result = await base.GetBlobInfoAsync(NormalizeUrl(blobUrl));
            if (result != null)
            {
                var rootAzurePath = _options.RootPath.Replace('\\', '/').Trim('/').Length;
                result.RelativeUrl = result.RelativeUrl.TrimStart('/')[rootAzurePath..];
            }
            return result;
        }

        public override Task MoveAsyncPublic(string srcUrl, string destUrl)
        {
            var from = NormalizeUrl(srcUrl);
            var to = NormalizeUrl(destUrl);
            return base.MoveAsyncPublic(from, to);
        }

        public override Task CopyAsync(string srcUrl, string destUrl)
        {
            var from = NormalizeUrl(srcUrl);
            var to = NormalizeUrl(destUrl);
            return base.CopyAsync(from, to);
        }

        public override Task CreateFolderAsync(BlobFolder folder)
        {
            if (folder == null)
                throw new ArgumentNullException(nameof(folder));

            if (folder.ParentUrl.IsNullOrEmpty())
            {
                folder.Name = NormalizeUrl(folder.Name);
            }
            return base.CreateFolderAsync(folder);
        }

        public override Task<Stream> OpenWriteAsync(string blobUrl)
        {
            return base.OpenWriteAsync(NormalizeUrl(blobUrl));
        }

        public override Task<Stream> OpenReadAsync(string blobUrl)
        {
            return base.OpenReadAsync(NormalizeUrl(blobUrl));
        }

        public override Task RemoveAsync(string[] urls)
        {
            urls = urls.Select(NormalizeUrl).ToArray();

            return base.RemoveAsync(urls);
        }

        public override async Task<BlobEntrySearchResult> SearchAsync(string folderUrl, string keyword)
        {
            folderUrl = NormalizeUrl(folderUrl);

            var result = await base.SearchAsync(folderUrl, keyword);

            var rootAzurePath = _options.RootPath.Trim('/').Length + 1;

            foreach (var blobEntry in result.Results)
            {
                blobEntry.RelativeUrl = blobEntry.RelativeUrl[rootAzurePath..];
            }

            return result;
        }

        /// <summary>
        /// Chroot url (artificial add parent 'chroot' folder)
        /// </summary>
        /// <param name="url"></param>
        /// <returns></returns>
        internal string NormalizeUrl(string url)
        {
            var result = _options.RootPath;
            if (!string.IsNullOrEmpty(url))
            {
                // url must not be absolute here (but sometime it is so, f.i. in sitemap module)
                // we need another function to get blobs by full url
                if (url.IsAbsoluteUrl())
                {
                    var uri = new Uri(url);
                    EnsureNameIsNotCut(uri);
                    result = uri.AbsolutePath;
                    if (uri.Query.EndsWith(DraftSuffix, StringComparison.Ordinal) && !result.EndsWith('/'))
                    {
                        result += DraftSuffix;
                    }
                }
                else
                {
                    result = UrlHelperExtensions.Combine(_options.RootPath, url);
                }

                // An absolute URL discards the configured RootPath and lets the first path
                // segment select the storage container. Enforce that the normalized path
                // stays within the configured content root to prevent cross-container access.
                EnsureWithinConfiguredRoot(Uri.UnescapeDataString(result));
            }
            return result;
        }

        // A file name may hold a '#' or '?'. Unescaped in a url, it ends the path, and what is left names the file's
        // folder, or other files whose names start the same way: a delete or a move would take those.
        private void EnsureNameIsNotCut(Uri uri)
        {
            if (uri.Fragment.Length > 0 || (uri.Query.Length > 0 && !IsStorageQuery(uri.Query)))
            {
                throw new ContentPathException($"The url '{uri.GetLeftPart(UriPartial.Path)}' is cut at an unescaped '#' or '?', so it does not name a file or a folder.");
            }
        }

        private bool IsStorageQuery(string query)
        {
            query = WithoutDraftSuffix(query);
            if (query == WithoutDraftSuffix(new Uri(GetAbsoluteUrl("/")).Query))
            {
                return true;
            }

            var parameters = HttpUtility.ParseQueryString(query);

            return parameters["sv"] != null && parameters["sig"] != null && !query.Contains('/');
        }

        // The content API appends "-draft" to the whole url, so after a query it is a part of the query
        private static string WithoutDraftSuffix(string query)
        {
            return query.EndsWith(DraftSuffix, StringComparison.Ordinal) ? query[..^DraftSuffix.Length] : query;
        }

        private void EnsureWithinConfiguredRoot(string normalizedUrl)
        {
            var root = _options.RootPath?.Replace('\\', '/').Trim('/');
            if (string.IsNullOrEmpty(root))
            {
                return;
            }

            var normalized = normalizedUrl.Replace('\\', '/').TrimStart('/');

            if (!normalized.Equals(root, StringComparison.OrdinalIgnoreCase) &&
                !normalized.StartsWith(root + "/", StringComparison.OrdinalIgnoreCase))
            {
                throw new ContentPathException($"Access to '{normalizedUrl}' is outside the configured content root '{_options.RootPath}'.");
            }
        }
    }
}
