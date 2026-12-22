using System;
using System.Linq;
using Microsoft.Extensions.Options;
using VirtoCommerce.ContentModule.Core;
using VirtoCommerce.ContentModule.Core.Exceptions;
using VirtoCommerce.ContentModule.Core.Model;
using VirtoCommerce.ContentModule.Core.Services;
using VirtoCommerce.Platform.Core.Common;
using VirtoCommerce.Platform.Core.Exceptions;
using VirtoCommerce.StoreModule.Core.Model;
using VirtoCommerce.StoreModule.Core.Services;

namespace VirtoCommerce.ContentModule.Data.Services
{
    public class ContentPathResolver : IContentPathResolver
    {
        private readonly ContentOptions _options;
        private readonly IStoreService _storeService;

        public ContentPathResolver(IOptions<ContentOptions> options, IStoreService storeService)
        {
            _options = options.Value;
            _storeService = storeService;
        }

        public string GetContentBasePath(string contentType, string storeId, string themeName = null)
        {
            // the store id and the theme name become folder names: they must not step out of their folder
            ValidatePathSegment(storeId, nameof(storeId), allowSlash: false);
            ValidatePathSegment(themeName, nameof(themeName), allowSlash: true);

            return GetContentPathFromMappings(contentType, storeId, themeName)
                ?? GetDefaultContentPath(contentType, storeId)
                ?? throw new UnknownContentTypeException(contentType);
        }

        private static void ValidatePathSegment(string value, string name, bool allowSlash)
        {
            if (string.IsNullOrEmpty(value))
            {
                return;
            }

            // the value may still be URL-encoded (%2F, %5C, %2E): a storage provider can decode it later
            if (!IsValidPathSegment(value, allowSlash) || !IsValidPathSegment(Uri.UnescapeDataString(value), allowSlash))
            {
                throw new ContentPathException($"Invalid {name} '{value}'.");
            }
        }

        private static bool IsValidPathSegment(string value, bool allowSlash)
        {
            var segments = value.Split('/');
            return !value.Contains('\\') && (allowSlash || segments.Length == 1) && !segments.Any(x => x is "." or "..");
        }

        private string GetContentPathFromMappings(string contentType, string storeId, string themeName)
        {
            if (contentType.IsNullOrEmpty() || _options.PathMappings.IsNullOrEmpty() || !_options.PathMappings.TryGetValue(contentType, out var mapping))
            {
                return null;
            }

            var parts = mapping.Select(x => x switch
            {
                "_storeId" => storeId,
                "_theme" => GetThemeName(storeId, themeName),
                "_blog" => ContentConstants.ContentTypes.Blogs,
                _ => x,
            });

            return string.Join('/', parts) + "/";
        }

        private static string GetDefaultContentPath(string contentType, string storeId)
        {
            var retVal = contentType switch
            {
                _ when contentType.EqualsIgnoreCase(ContentConstants.ContentTypes.Themes) => "Themes/" + storeId,
                _ when contentType.EqualsIgnoreCase(ContentConstants.ContentTypes.Pages) => "Pages/" + storeId,
                _ when contentType.EqualsIgnoreCase(ContentConstants.ContentTypes.Blogs) => $"Pages/{storeId}/{ContentConstants.ContentTypes.Blogs}",
                // an unknown content type has no folder; an empty base path would expose the whole content root
                _ => null,
            };

            return retVal == null ? null : retVal + "/";
        }

        private string GetThemeName(string storeId, string themeName)
        {
            if (!string.IsNullOrEmpty(themeName))
            {
                return themeName;
            }
            var store = _storeService.GetNoCloneAsync(storeId, StoreResponseGroup.DynamicProperties.ToString()).Result;
            var storeTheme = store?.DynamicProperties.FirstOrDefault(x => x.Name == "DefaultThemeName")?.Values?.FirstOrDefault()?.Value?.ToString();
            return string.IsNullOrEmpty(storeTheme) ? ContentConstants.DefaultTheme : storeTheme;
        }
    }
}
